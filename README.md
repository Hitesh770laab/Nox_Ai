<p align="center">
  <img src="docs/tab.png" width="122" alt="Nox's mint eyes">
</p>

<h1 align="center">Nox Dock</h1>
<p align="center">A small Windows assistant that lives at the top of your screen.</p>

<p align="center">
  <img src="docs/chat.png" width="31%" alt="The offline chat panel">
  <img src="docs/agents.png" width="31%" alt="The local agent selector">
  <img src="docs/arcade.png" width="31%" alt="The two built-in games">
</p>

Click the eyes under the webcam or press **Ctrl + Alt + Space**. Nox opens over your desktop for a question, a reminder or a quick game. Click outside the panel to tuck it away. The dock hides when a full-screen app takes over your primary display.

## Run on Windows

1. Under **Releases**, download the asset named `Nox-Dock-1.2.0-win-x64.zip`. GitHub's automatic source archives contain the project files for developers.
2. Use **Extract All** in File Explorer. Open the extracted `Nox` folder.
3. Launch **NoxDock.exe**. Keep the `Engine` and `Licenses` folders beside it.

The Windows ZIP includes the model and CPU runtime for offline chat. Allow about 1.2 GB for the extracted files plus the archive. Nox runs on x64 Windows 10 or 11 with [.NET Framework 4.8 or later](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48). The native worker requires the [Microsoft Visual C++ v14 x64 runtime](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist?view=msvc-170). The distribution is unsigned.

## What you can do

| Shortcut | Action |
| --- | --- |
| **Ctrl + Alt + Space** | Show or tuck away the dock. If already assigned, check Settings for the fallback shortcut. |
| **Ctrl + Alt + K** | Search Quick Actions for apps, workspaces, notes, timers and games. |
| **Ctrl + Alt + X** | Bring selected text into a draft. For apps with limited accessibility support, copy it and choose **Paste clipboard to chat**. |
| **Ctrl + Alt + V** | Hold to dictate after enabling **Push-to-talk**. Windows needs an installed desktop speech recognizer and microphone access. |

- **Chat and agents.** Nox, Byte and Echo use different instructions with the same local model. Add profiles or switch project workspaces to keep conversations separate.
- **Desktop tools.** Enter `/status` for Windows battery, memory and disk readings. Pin a checklist, save a note or set a reminder. Nox checks for missed reminders at launch.
- **Arcade.** Play Pulse Grid or Orbit Rally against the computer. Add PC games to the library and track sessions by selecting each game's executable.

See the [quick-start guide](Quick%20start.txt) for controls, optional integrations and removal instructions.

## Privacy and optional integrations

The camera tab is an on-screen control. Nox uses pointer position for its animations. Quiet mode pauses mascot motion. Dictation uses the default microphone when activated. Selected text and dictation appear in a draft for review.

The local model runs in a short-lived llama.cpp worker. The app passes each prompt to the worker through a local named pipe. It keeps the last 24 turns per conversation, with up to 160 across a profile. Saving completed chats between sessions is optional. Profiles, notes, reminders, workspaces and settings are stored in `%LOCALAPPDATA%\NoxDock\profiles.dat` under Windows account protection.

Codex and Claude are optional separate installations. The app checks the Windows x64 npm installation of Codex under `%APPDATA%\npm` and Claude at `%USERPROFILE%\.local\bin\claude.exe`. Opening a terminal starts it in the selected folder. **Hand off a task** sends the reviewed preview as a command-line argument to the chosen tool, which may use an external service.

## Build from source

Run these commands in Windows PowerShell from the repository root. The scripts use the .NET Framework compiler on Windows and write to ignored folders.

| Command | Result |
| --- | --- |
| `.\Build.ps1` | Compile the app and copy the guide and notices into `build\Nox`. |
| `.\Build.ps1 -WithEngine` | Also fetch the pinned runtime and model, about 1.15 GB on the first build. Requires Windows curl.exe. |
| `.\Build.ps1 -OfflineEngine 'D:\Nox\Engine'` | Use a previously extracted engine folder instead of downloading. Substitute the path on your PC. |
| `.\Build.ps1 -Package` | Assemble the full Windows ZIP and its SHA-256 file in `dist`. Can be combined with `-OfflineEngine`. |

The build checks the upstream runtime archive and each file in [the engine manifest](scripts/engine.sha256). The Git repository contains code, tests, artwork and notices. The downloadable runtime and model belong in release assets.

### Checks

- `.\Test.ps1` runs layout, organizer and game checks with temporary test profiles under `build\tests`.
- `.\Test.ps1 -WithAI` adds local inference, history, cancellation and queue checks after an engine build.
- `.\Test.ps1 -Interactive` also opens a sample editor to exercise Windows selection capture and process matching.

## Licensing

The project owner has left the license for the original Nox code and artwork undecided. The bundled model, runtime and their dependencies have separate [third-party notices](THIRD-PARTY.md).
