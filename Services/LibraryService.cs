using System.IO;
using System.Text.Json;
using ChillyLauncher.Models;

namespace ChillyLauncher.Services;

public sealed class LauncherSettings
{
    public string DiscordApplicationId { get; set; } = "";
    public string LastSearch { get; set; } = "";
}

public sealed class LibraryService
{
    private readonly string _root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ChillyLauncher");
    private string DataFile => Path.Combine(_root, "library.json");
    private string SettingsFile => Path.Combine(_root, "settings.json");
    public string GamesDirectory => Path.Combine(_root, "Games");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public LibraryService()
    {
        Directory.CreateDirectory(_root);
        Directory.CreateDirectory(GamesDirectory);
    }

    public List<GameEntry> Load()
    {
        try
        {
            if (!File.Exists(DataFile)) return [];
            return JsonSerializer.Deserialize<List<GameEntry>>(File.ReadAllText(DataFile)) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public void Save(IEnumerable<GameEntry> games)
    {
        Directory.CreateDirectory(_root);
        var tempFile = DataFile + ".tmp";
        File.WriteAllText(tempFile, JsonSerializer.Serialize(games, JsonOptions));
        File.Move(tempFile, DataFile, overwrite: true);
    }

    public LauncherSettings LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return new LauncherSettings();
            return JsonSerializer.Deserialize<LauncherSettings>(File.ReadAllText(SettingsFile)) ?? new LauncherSettings();
        }
        catch
        {
            return new LauncherSettings();
        }
    }

    public void SaveSettings(LauncherSettings settings)
    {
        Directory.CreateDirectory(_root);
        var tempFile = SettingsFile + ".tmp";
        File.WriteAllText(tempFile, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(tempFile, SettingsFile, overwrite: true);
    }

    public async Task<string> ImportZipAsync(string zipPath)
    {
        var safeName = Path.GetFileNameWithoutExtension(zipPath);
        foreach (var c in Path.GetInvalidFileNameChars()) safeName = safeName.Replace(c, '_');
        if (string.IsNullOrWhiteSpace(safeName)) safeName = "ImportedGame";

        var destination = Path.Combine(GamesDirectory, $"{safeName}_{DateTime.Now:yyyyMMdd_HHmmss}");
        Directory.CreateDirectory(destination);

        await Task.Run(() => System.IO.Compression.ZipFile.ExtractToDirectory(zipPath, destination, overwriteFiles: false));
        return destination;
    }
}
