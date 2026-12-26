# Palworld Dedicated Server Launcher

A lightweight, standalone Windows GUI launcher (`PalServerLauncher.exe`) for running a **Palworld Dedicated Server** with an embedded console instead of a separate popup command window.

> **Important:** This program **does not** download or install the Palworld Dedicated Server files.  
> You must install the server first by following the official Palworld Dedicated Server guide:  
> https://docs.palworldgame.com/getting-started/deploy-dedicated-server/

---

## Features

- **Server Folder Selector** — Browse, type, paste, or drag-and-drop your Palworld Dedicated Server directory. Your last selected folder is automatically remembered in `PalServerLauncher.cfg` next to the `.exe`.
- **Start and Save / Stop Controls** — Live server status (`Stopped`, `Starting...`, `Running (PID ...)`, `Saving & Stopping...`), uptime counter, and a `Save API` indicator read from `PalWorldSettings.ini`.
- **3-Tier Graceful Save / Stop**:
  1. **REST API (Recommended)** — Sends `POST /v1/api/save`, waits briefly, then sends `POST /v1/api/shutdown` if `RESTAPIEnabled=True` and `AdminPassword` are set.
  2. **RCON (Fallback)** — Sends `Save`, waits briefly, then sends `Shutdown 3 Server_stopping` if `RCONEnabled=True` and `AdminPassword` are set.
  3. **Ctrl+C (Last-resort fallback)** — Sends a console Ctrl+C signal if neither API is enabled (does **not** send an explicit save command beforehand). If the server hasn't exited after 45 seconds, you'll be prompted before any force close.
- **Embedded Server Console** — Runs `Pal\Binaries\Win64\PalServer-Win64-Shipping-Cmd.exe` with the console window hidden (`CreateNoWindow`) and streams stdout/stderr live inside the launcher with UTF-8 support, ANSI color-code stripping, color-coded warnings/errors/launcher events, a 5,000-line rolling buffer, **Auto-scroll**, and **Clear**. If the wrapper `PalServer.exe` is used or stdout produces no lines, it automatically falls back to tailing `Pal\Saved\Logs\Pal.log`.
- **Quick REST API & Full Settings UI** — Once `Pal\Saved\Config\WindowsServer\PalWorldSettings.ini` is detected, configure `AdminPassword`, `RESTAPIEnabled` (live green/red indicator), and `RESTAPIPort` directly in the main window, or click the **gear icon** next to `Save` to edit all other `PalWorldSettings.ini` options with ON/OFF toggles, dropdowns, textboxes, descriptions, and search filtering.
- **Close Guard** — Closing the launcher while the server is running prompts you to **Save & Stop** first so you don't accidentally leave a process running or lose progress.

---

## How to Use

1. **Install the Palworld Dedicated Server** using the official guide if you haven't already:  
   https://docs.palworldgame.com/getting-started/deploy-dedicated-server/
2. **Run `PalServerLauncher.exe`**. (No extra runtimes or installers required on Windows with .NET Framework 4.x.)
3. **Select your server folder**:
   - Click **`Browse...`** (or paste/drag-and-drop) the folder containing `PalServer.exe` (e.g., `C:\steamapps\common\PalServer`).
   - Selecting `Pal\Binaries\Win64` or an `.exe` directly also works — the launcher automatically resolves the server root directory.
   - If you place `PalServerLauncher.exe` directly inside your PalServer folder, it auto-detects that directory on startup.
4. **Check the `Save API:` badge** on the right side of the control bar:
   - `Save API: REST (:8212)` — Ready for guaranteed save before shutdown (recommended).
   - `Save API: RCON (:25575)` — Will save and shut down via RCON.
   - `Save API: None (Ctrl+C)` — No remote API detected; see **Recommended Setup** below.
5. **Click `Start`** to launch the server. Output appears in the embedded **SERVER CONSOLE** instead of a separate command window.
6. **Click `Save / Stop`** when you want to shut down. Wait until the status changes back to **`Stopped`** before closing the window or shutting down your PC.

---

## Recommended Setup (Guaranteed Save Before Stop)

To make sure **`Save / Stop`** explicitly saves your world before shutting down, configure `AdminPassword`, `RESTAPIEnabled`, and `RESTAPIPort` directly in the launcher panel (it automatically appears once `Pal\Saved\Config\WindowsServer\PalWorldSettings.ini` is detected) and click **`Save`**.

Or edit `<YourServerFolder>\Pal\Saved\Config\WindowsServer\PalWorldSettings.ini` manually inside `OptionSettings=(...)`:

```ini
AdminPassword="YourStrongPassword",RESTAPIEnabled=True,RESTAPIPort=8212
```

Restart the server after editing `PalWorldSettings.ini`. The launcher reads these values automatically (no password needs to be typed into the launcher).

---

## Launch Arguments Used

When launching `Pal\Binaries\Win64\PalServer-Win64-Shipping-Cmd.exe` directly, the launcher passes:

```text
Pal -useperfthreads -NoAsyncLoadingThread -UseMultithreadForDS -stdout -FullStdOutLogOutput
```

---

## Configuration File (`PalServerLauncher.cfg`)

- `PalServerLauncher.cfg` is **automatically created** in the same folder as `PalServerLauncher.exe` when you pick a folder with `Browse...`, drag-and-drop a folder, or click `Start` with a valid folder.
- It stores only the `ServerDirectory=` path. You can delete it anytime to reset the saved path.

---

## Troubleshooting

- **Server not found error**: Make sure the selected path contains `Pal\Binaries\Win64\PalServer-Win64-Shipping-Cmd.exe` (or `PalServer.exe`). Again, this launcher does not download server files — follow the [official deployment guide](https://docs.palworldgame.com/getting-started/deploy-dedicated-server/) to install them.
- **Steamworks `threadtools.cpp (3807)` assertion during shutdown**: Valve's Steamworks library (`tier0_s64.dll`) commonly prints `Illegal termination of worker thread` when a Windows dedicated server exits. During `Save / Stop`, the launcher suppresses duplicate copies of this harmless teardown message and displays a single informational note.
- **Antivirus / SmartScreen warning**: Because `PalServerLauncher.exe` is an unsigned locally compiled executable, Windows may show a SmartScreen prompt on first launch or if downloaded from another machine. You can inspect the source files in `src\` and rebuild it yourself anytime.

---

## Building from Source

Requires only the built-in Windows .NET Framework 4.x C# compiler (`csc.exe`). Run:

```bat
build.bat
```

This compiles `src\Program.cs`, `src\ServerConfig.cs`, `src\ServerController.cs`, and `src\MainForm.cs` into `PalServerLauncher.exe` and embeds `logo\lamball.ico` as the application icon.
