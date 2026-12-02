# Chilly Launcher

A personal Windows game launcher built with C# and WPF.

## Requirements
- Windows 10/11
- .NET 8 SDK (or newer compatible SDK)
- VS Code with the C# extension (or Visual Studio)

## Run
Open the `ChillyLauncher` folder in VS Code, then run:

```powershell
dotnet restore
dotnet run
```

## Importing games
- Drag a `.zip` archive onto the app, or click **Add games**.
- Chilly Launcher extracts it to `%LOCALAPPDATA%\ChillyLauncher\Games`.
- It searches for `.exe` files. If there are multiple, choose the main game executable.
- The library is saved automatically to `%LOCALAPPDATA%\ChillyLauncher\library.json`.

## Saved data
Chilly Launcher saves your library and settings locally:
- `library.json` — imported games, paths, names, last-played dates, and playtime.
- `settings.json` — Discord Application ID and your last search.
- `Games` — extracted game files.

The launcher autosaves every 30 seconds, when you change library items, when a game closes, and when the launcher closes. Removing a game from the library does not delete its extracted files.

## Discord Rich Presence
1. Open https://discord.com/developers/applications and create a Discord application.
2. Give the application the name **Chilly Launcher** (this is the app name friends will see).
3. Copy its **Application ID** from General Information.
4. Open Chilly Launcher and click **Discord Rich Presence** in the sidebar.
5. Paste the Application ID and save.
6. Keep the Discord desktop app and Chilly Launcher open, then launch a game from Chilly Launcher.

Your Discord status will show `Playing [game name]` with the state `Launched with Chilly Launcher`. Friends can see it according to your Discord activity privacy settings. Discord Rich Presence requires the desktop Discord client; it does not work through the Discord website alone.

If Discord does not show the activity, check that Discord desktop is running, the Application ID is correct, and your Discord activity privacy settings allow activity sharing.

## Notes
- This version supports Windows `.exe` games and applications packaged inside ZIP files it will work with other types of applications aswell in the futer there will be updates and this is not the full updated version of the software. 
- It does not run APKs or Android apps yet.
- Keep Chilly Launcher open while playing if you want its Rich Presence activity to remain active.
