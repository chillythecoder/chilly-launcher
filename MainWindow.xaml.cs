
using ChillyLauncher.Models;
using ChillyLauncher.Services;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;

namespace ChillyLauncher;

public partial class MainWindow : Window
{
    private readonly LibraryService _library = new();
    private readonly DiscordPresenceService _discord = new();
    private readonly LauncherSettings _settings;

    private readonly ObservableCollection<GameCard> _cards = [];
    private readonly List<GameEntry> _games = [];

    private readonly Dictionary<Guid, DateTime> _runningSince = [];

    private readonly DispatcherTimer _autosaveTimer = new()
    {
        Interval = TimeSpan.FromSeconds(30)
    };

    private Guid? _activePresenceGameId;

    public MainWindow()
    {
        InitializeComponent();

        GamesList.ItemsSource = _cards;

        _settings = _library.LoadSettings();

        _games.AddRange(_library.Load());

        SearchBox.Text = _settings.LastSearch;

        RefreshCards();

        _autosaveTimer.Tick += (_, _) =>
        {
            UpdateRunningPlaytime();
            SaveAll();
            RefreshCards();
        };

        _autosaveTimer.Start();

        StatusText.Text = string.IsNullOrWhiteSpace(
            _settings.DiscordApplicationId)
            ? "Ready · Set up Discord Rich Presence in the sidebar"
            : "Ready · Discord Rich Presence is configured";
    }

    // ZIP drag and drop

    private async void Window_Drop(
        object sender,
        System.Windows.DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(
            System.Windows.DataFormats.FileDrop))
            return;

        var paths = (string[])e.Data.GetData(
            System.Windows.DataFormats.FileDrop)!;

        foreach (var path in paths.Where(p =>
            string.Equals(
                Path.GetExtension(p),
                ".zip",
                StringComparison.OrdinalIgnoreCase)))
        {
            await ImportZipAsync(path);
        }
    }

    private void Window_DragEnter(
        object sender,
        System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(
            System.Windows.DataFormats.FileDrop)
            ? System.Windows.DragDropEffects.Copy
            : System.Windows.DragDropEffects.None;

        e.Handled = true;
    }

    // Import ZIP button

    private async void Add_Click(
        object sender,
        RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import a game ZIP",
            Filter = "ZIP archives (*.zip)|*.zip",
            Multiselect = true
        };

        if (dialog.ShowDialog() != true)
            return;

        foreach (var file in dialog.FileNames)
        {
            await ImportZipAsync(file);
        }
    }

    private async Task ImportZipAsync(string zipPath)
    {
        try
        {
            StatusText.Text =
                $"Extracting {Path.GetFileName(zipPath)}...";

            var folder = await _library.ImportZipAsync(zipPath);

            var executables = Directory.GetFiles(
                    folder,
                    "*.exe",
                    SearchOption.AllDirectories)
                .Where(p => !Path.GetFileName(p).Equals(
                    "uninstall.exe",
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (executables.Length == 0)
            {
                MessageBox.Show(
                    "The ZIP was extracted, but no .exe file was found.",
                    "No executable found",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                StatusText.Text = "ZIP extracted · No EXE found";
                return;
            }

            string selectedExe;

            if (executables.Length == 1)
            {
                selectedExe = executables[0];
            }
            else
            {
                var picker = new ExecutablePicker(executables)
                {
                    Owner = this
                };

                if (picker.ShowDialog() != true ||
                    picker.SelectedPath is null)
                {
                    StatusText.Text =
                        "Import cancelled · Files were extracted";

                    return;
                }

                selectedExe = picker.SelectedPath;
            }

            var entry = new GameEntry
            {
                Name = Path.GetFileNameWithoutExtension(selectedExe),
                ExePath = selectedExe,
                InstallDirectory = folder,
                OriginalZip = zipPath
            };

            _games.Add(entry);

            SaveAll();
            RefreshCards();

            StatusText.Text = $"Added {entry.Name} to your library";
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Couldn't import this ZIP.\n\n{ex.Message}",
                "Import failed",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            StatusText.Text = "Import failed";
        }
    }

    // Launch game

    private async void Play_Click(
        object sender,
        RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not GameCard card)
            return;

        var game = _games.FirstOrDefault(
            g => g.Id == card.Entry.Id);

        if (game is null || !File.Exists(game.ExePath))
        {
            MessageBox.Show(
                "The game's EXE could not be found.",
                "Game not found",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            return;
        }

        try
        {
            var process = Process.Start(new ProcessStartInfo
            {
                FileName = game.ExePath,
                WorkingDirectory = Path.GetDirectoryName(
                    game.ExePath)!,
                UseShellExecute = true
            });

            if (process is null)
                return;

            game.LastPlayedUtc = DateTime.UtcNow;

            _runningSince[game.Id] = DateTime.UtcNow;
            _activePresenceGameId = game.Id;

            SaveAll();

            if (!string.IsNullOrWhiteSpace(
                _settings.DiscordApplicationId))
            {
                var connected = await _discord.SetActivityAsync(
                    _settings.DiscordApplicationId,
                    game.Name);

                StatusText.Text = connected
                    ? $"Launched {game.Name} · Discord activity shared"
                    : $"Launched {game.Name} · Discord couldn't connect";
            }
            else
            {
                StatusText.Text =
                    $"Launched {game.Name} · Set up Discord to share activity";
            }

            _ = MonitorProcessAsync(game, process);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Couldn't launch {game.Name}.\n\n{ex.Message}",
                "Launch failed",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    // Monitor game process and playtime

    private async Task MonitorProcessAsync(
        GameEntry game,
        Process process)
    {
        try
        {
            await process.WaitForExitAsync();

            var shouldClearPresence = false;

            await Dispatcher.InvokeAsync(() =>
            {
                if (_runningSince.Remove(
                    game.Id,
                    out var started))
                {
                    game.TotalPlaySeconds += Math.Max(
                        0,
                        (long)(DateTime.UtcNow - started).TotalSeconds);
                }

                if (_activePresenceGameId == game.Id)
                {
                    _activePresenceGameId = null;
                    shouldClearPresence = true;
                }

                SaveAll();
                RefreshCards();

                StatusText.Text = $"{game.Name} closed";
            }).Task;

            if (shouldClearPresence)
            {
                await _discord.ClearActivityAsync();
            }
        }
        catch
        {
            // Ignore process monitoring errors.
        }
    }

    // Discord Rich Presence setup

    private void DiscordSetup_Click(
        object sender,
        RoutedEventArgs e)
    {
        var current = _settings.DiscordApplicationId;

        var entered = Microsoft.VisualBasic.Interaction.InputBox(
            "Paste your Discord Application ID.\n\n" +
            "Create an application at discord.com/developers/applications, " +
            "then copy its Application ID from General Information.",
            "Discord Rich Presence setup",
            current);

        if (string.IsNullOrWhiteSpace(entered))
            return;

        entered = entered.Trim();

        if (!ulong.TryParse(entered, out _))
        {
            MessageBox.Show(
                "That doesn't look like a valid Discord Application ID.",
                "Invalid Application ID",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            return;
        }

        _settings.DiscordApplicationId = entered;

        SaveAll();

        StatusText.Text = "Discord Rich Presence settings saved";

        MessageBox.Show(
            "Discord Rich Presence is configured. Keep Discord desktop open, " +
            "then launch a game from Chilly Launcher.",
            "Discord setup saved",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    // Game options

    private void More_Click(
        object sender,
        RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not GameCard card)
            return;

        var game = _games.FirstOrDefault(
            g => g.Id == card.Entry.Id);

        if (game is null)
            return;

        var menu = new ContextMenu();

        var rename = new MenuItem
        {
            Header = "Rename"
        };

        rename.Click += (_, _) =>
        {
            var name = Microsoft.VisualBasic.Interaction.InputBox(
                "Enter a display name:",
                "Rename game",
                game.Name);

            if (!string.IsNullOrWhiteSpace(name))
            {
                game.Name = name.Trim();

                SaveAll();
                RefreshCards();
            }
        };

        var chooseExe = new MenuItem
        {
            Header = "Choose launch EXE..."
        };

        chooseExe.Click += (_, _) =>
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Applications (*.exe)|*.exe",
                InitialDirectory = game.InstallDirectory
            };

            if (dialog.ShowDialog() == true)
            {
                game.ExePath = dialog.FileName;

                SaveAll();
                RefreshCards();
            }
        };

        var remove = new MenuItem
        {
            Header = "Remove from library"
        };

        remove.Click += (_, _) =>
        {
            if (MessageBox.Show(
                $"Remove {game.Name} from your library? " +
                "Extracted files will remain on disk.",
                "Remove game",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) ==
                MessageBoxResult.Yes)
            {
                _games.Remove(game);

                SaveAll();
                RefreshCards();
            }
        };

        menu.Items.Add(rename);
        menu.Items.Add(chooseExe);
        menu.Items.Add(new Separator());
        menu.Items.Add(remove);

        menu.IsOpen = true;
    }

    // Search

    private void SearchBox_TextChanged(
        object sender,
        TextChangedEventArgs e)
    {
        if (_settings is not null)
        {
            _settings.LastSearch = SearchBox.Text;
            _library.SaveSettings(_settings);
        }

        RefreshCards();
    }

    private void Library_Click(
        object sender,
        RoutedEventArgs e)
    {
        SearchBox.Clear();
        RefreshCards();
    }

    // Refresh game cards

    private void RefreshCards()
    {
        if (!IsInitialized)
            return;

        var query = SearchBox?.Text?.Trim() ?? "";

        _cards.Clear();

        foreach (var game in _games.Where(
            g => g.Name.Contains(
                query,
                StringComparison.OrdinalIgnoreCase)))
        {
            _cards.Add(new GameCard(
                game,
                ExtractIcon(game.ExePath)));
        }

        EmptyState.Visibility = _cards.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    // Update playtime

    private void UpdateRunningPlaytime()
    {
        var now = DateTime.UtcNow;

        foreach (var pair in _runningSince.ToArray())
        {
            var game = _games.FirstOrDefault(
                g => g.Id == pair.Key);

            if (game is null)
                continue;

            game.TotalPlaySeconds += Math.Max(
                0,
                (long)(now - pair.Value).TotalSeconds);

            _runningSince[pair.Key] = now;
        }
    }

    // Save library and settings

    private void SaveAll()
    {
        _library.Save(_games);
        _library.SaveSettings(_settings);
    }

    // Extract Windows application icon

    private static BitmapSource? ExtractIcon(string exePath)
    {
        try
        {
            using (System.Drawing.Icon? gameIcon =
                   System.Drawing.Icon.ExtractAssociatedIcon(exePath))
            {
                if (gameIcon is null)
                    return null;

                var bitmap =
                    System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                        gameIcon.Handle,
                        System.Windows.Int32Rect.Empty,
                        BitmapSizeOptions.FromWidthAndHeight(96, 96));

                bitmap.Freeze();

                return bitmap;
            }
        }
        catch
        {
            return null;
        }
    }

    // Close launcher

    protected override async void OnClosed(EventArgs e)
    {
        _autosaveTimer.Stop();

        UpdateRunningPlaytime();
        SaveAll();

        await _discord.ClearActivityAsync();

        _discord.Dispose();

        base.OnClosed(e);
    }
}

// Game card model

public sealed class GameCard
{
    public GameEntry Entry { get; }

    public string Name => Entry.Name;

    public string PlaytimeText => Entry.PlaytimeText;

    public BitmapSource? Icon { get; }

    public GameCard(GameEntry entry, BitmapSource? icon)
    {
        Entry = entry;
        Icon = icon;
    }
}
