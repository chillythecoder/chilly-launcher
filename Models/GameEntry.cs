using System.Text.Json.Serialization;

namespace ChillyLauncher.Models;

public sealed class GameEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Untitled game";
    public string ExePath { get; set; } = "";
    public string InstallDirectory { get; set; } = "";
    public string OriginalZip { get; set; } = "";
    public long TotalPlaySeconds { get; set; }
    public DateTime? LastPlayedUtc { get; set; }

    [JsonIgnore]
    public string PlaytimeText
    {
        get
        {
            var t = TimeSpan.FromSeconds(TotalPlaySeconds);
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes}m played" : $"{t.TotalMinutes:0}m played";
        }
    }
}
