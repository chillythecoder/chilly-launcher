using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace ChillyLauncher.Services;

/// <summary>
/// Minimal Discord Rich Presence IPC client. Discord desktop must be running,
/// and DiscordApplicationId must be set in MainWindow.xaml.cs.
/// </summary>
public sealed class DiscordPresenceService : IDisposable
{
    private NamedPipeClientStream? _pipe;
    private CancellationTokenSource? _heartbeatCts;
    private int _nonce;

    public async Task<bool> SetActivityAsync(string applicationId, string gameName)
    {
        if (string.IsNullOrWhiteSpace(applicationId) || applicationId.Contains("PUT_")) return false;

        try
        {
            await DisconnectAsync();
            for (var i = 0; i < 10; i++)
            {
                _pipe = new NamedPipeClientStream(".", $"discord-ipc-{i}", PipeDirection.InOut, PipeOptions.Asynchronous);
                try
                {
                    await _pipe.ConnectAsync(500);
                    break;
                }
                catch
                {
                    _pipe.Dispose();
                    _pipe = null;
                }
            }

            if (_pipe is null || !_pipe.IsConnected) return false;

            await SendFrameAsync(0, new { v = 1, client_id = applicationId });
            var handshake = await ReadFrameAsync();
            if (handshake.opcode != 1) return false;

            await SendFrameAsync(1, new
            {
                cmd = "SET_ACTIVITY",
                args = new
                {
                    pid = Environment.ProcessId,
                    activity = new
                    {
                        details = $"Playing {gameName}",
                        state = "Launched with Chilly Launcher",
                        timestamps = new { start = DateTimeOffset.UtcNow.ToUnixTimeSeconds() }
                    }
                },
                nonce = (++_nonce).ToString()
            });

            _heartbeatCts = new CancellationTokenSource();
            _ = HeartbeatLoopAsync(_heartbeatCts.Token);
            return true;
        }
        catch
        {
            await DisconnectAsync();
            return false;
        }
    }

    public async Task ClearActivityAsync()
    {
        try
        {
            if (_pipe?.IsConnected == true)
            {
                await SendFrameAsync(1, new
                {
                    cmd = "SET_ACTIVITY",
                    args = new { pid = Environment.ProcessId, activity = (object?)null },
                    nonce = (++_nonce).ToString()
                });
            }
        }
        catch { }
        await DisconnectAsync();
    }

    private async Task HeartbeatLoopAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && _pipe?.IsConnected == true)
            {
                await Task.Delay(TimeSpan.FromSeconds(15), token);
                await SendFrameAsync(1, new
                {
                    cmd = "PING",
                    nonce = (++_nonce).ToString()
                });
                _ = await ReadFrameAsync();
            }
        }
        catch { }
    }

    private async Task SendFrameAsync(int opcode, object payload)
    {
        if (_pipe is null) return;
        var json = JsonSerializer.Serialize(payload);
        var bytes = Encoding.UTF8.GetBytes(json);
        var header = BitConverter.GetBytes(bytes.Length);
        var op = BitConverter.GetBytes(opcode);
        await _pipe.WriteAsync(op);
        await _pipe.WriteAsync(header);
        await _pipe.WriteAsync(bytes);
        await _pipe.FlushAsync();
    }

    private async Task<(int opcode, string payload)> ReadFrameAsync()
    {
        if (_pipe is null) throw new IOException("Discord IPC is disconnected.");
        var header = new byte[8];
        await ReadExactlyAsync(_pipe, header);
        var opcode = BitConverter.ToInt32(header, 0);
        var length = BitConverter.ToInt32(header, 4);
        if (length < 0 || length > 1024 * 1024) throw new IOException("Invalid Discord IPC frame.");
        var payload = new byte[length];
        await ReadExactlyAsync(_pipe, payload);
        return (opcode, Encoding.UTF8.GetString(payload));
    }

    private static async Task ReadExactlyAsync(Stream stream, byte[] buffer)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset));
            if (read == 0) throw new EndOfStreamException();
            offset += read;
        }
    }

    private async Task DisconnectAsync()
    {
        _heartbeatCts?.Cancel();
        _heartbeatCts?.Dispose();
        _heartbeatCts = null;
        if (_pipe is not null)
        {
            await _pipe.DisposeAsync();
            _pipe = null;
        }
    }

    public void Dispose()
    {
        _heartbeatCts?.Cancel();
        _pipe?.Dispose();
    }
}
