

https://github.com/user-attachments/assets/69cf437f-b691-45d7-a2ab-56cb97f074a4

# Terminal Themes

Animated pixel-art scenes behind the text of Windows Terminal and File Explorer, for less than 1% of your CPU and GPU.

<!-- DRAG-AND-DROP 8.56 MB TRAILER MP4 HERE ON GITHUB -->

[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
[![Windows 11](https://img.shields.io/badge/Windows-11-0078D4)](#what-you-need)
[![Download size: 471 KB](https://img.shields.io/badge/download-471%20KB-brightgreen)](../../releases/latest)

### [⬇ Download v1.0.0 (471 KB ZIP)](../../releases/latest)

Unzip anywhere, double-click `TerminalThemes.exe`. No installer, no admin rights.

> **Why does Windows SmartScreen warn me?** The exe is not code-signed, so Windows does not recognise it yet: choose **More info**, then **Run anyway**. Every release is built from this source by a public [GitHub Actions workflow](.github/workflows/release.yml), and its SHA-256 checksum is on the [Releases page](../../releases/latest). You can also read the small C# source and build it yourself in seconds with `build.cmd`, using the C# compiler built into Windows (no Visual Studio needed).

Rain over a city, a campfire in a blizzard, an aurora, an aquarium, code rain, a lava lamp and more. You pick the look in a small picker window; your terminal keeps working exactly as before.

![The picker: a live preview, the presets and the controls](docs/picker.png)

## Real measured performance

Measured live on a Ryzen 5 5600X + RTX 3060 Ti, with the backdrop running at 30 frames a second:

| | Terminal Themes |
| --- | --- |
| CPU | **0.4%** (0.34% measured) |
| GPU | **0.5%** (0.53% measured) |
| Memory | **34.2 MB**, less than Task Manager itself (88.3 MB) |
| Disk | **0 MB/s** |
| Network | **0 Mbps** |
| Download | **471 KB** ZIP: a 220 KB C# `.exe`. No Electron, no services. |
| Minimised, covered, or a full-screen game running | **pauses to 0%** |

- **Nothing to install.** Unzip, run. No services, no admin rights, no background program when no themed terminal is open.
- **Easy to undo.** One switch per terminal profile. Switching it off puts the profile back the way it was.

## What you need

- **Windows 11** and **Windows Terminal** (both come together on Windows 11).
- Windows 10 is **not really supported**: there Windows Terminal can only be see-through with a blur ("acrylic"), so the picture shows as a soft glow instead of sharp pixels. This has not been tested on a real Windows 10 PC.

## Get started

1. Download `TerminalThemes-vX.Y.Z.zip` from the [Releases](../../releases/latest) page and unzip it anywhere you like (a folder you will keep, for example `Documents\TerminalThemes`).
2. Double-click **TerminalThemes.exe**. The picker opens.
3. Scroll to **Terminals** and switch on the profile you want themed (PowerShell, Command Prompt, Ubuntu, your own ones).
4. Open a new tab or window of that profile. Pick a look and press **Apply to terminal**, or switch **Live** on and watch the terminal follow as you play with the controls.

Windows may show a "Windows protected your PC" notice the first time (see [why](#-download-v100-471-kb-zip)): choose **More info**, then **Run anyway**, or build it yourself (below). To check a download, compare `Get-FileHash TerminalThemes-vX.Y.Z.zip` in PowerShell with the SHA-256 on the Releases page.

## What switching a profile on does

Terminal Themes changes at most three settings of that one profile in Windows Terminal's `settings.json`, and nothing else in the file:

| Setting | Change |
| --- | --- |
| `commandline` | Starts with `TerminalThemesTab.exe`, a small launcher that starts the backdrop and then runs the profile's own command in the tab. |
| `opacity` | Set to 70 if the profile was fully solid, so the picture can show through. |
| `useAcrylic` | Set to `false` (sharp instead of blurred) if it was on. |

Comments, formatting and every other profile stay byte for byte as they were. Before the first change a copy of your settings file is saved in `%LOCALAPPDATA%\TerminalThemes\backup`. Switching the profile off restores what was there before (a value you changed yourself in the meantime is left alone).

Profiles that another program generates without a visible command (Azure Cloud Shell, the Visual Studio developer prompts, Git Bash and the like) cannot be switched on directly. Duplicate such a profile in Windows Terminal's settings and switch on the copy.

## How it works

The picture is not a terminal shader. It is an ordinary see-through window that Terminal Themes keeps exactly behind the terminal window; the terminal's own slightly see-through background lets it show, and your text stays on top. (An animated shader makes Windows Terminal redraw at the full refresh rate of the screen, which costs far more.)

- `TerminalThemes.exe`: the picker, and the backdrop helper (one per terminal window, gone when the themed tabs close).
- `TerminalThemesTab.exe`: the launcher a themed profile runs.
- Your chosen look and the backups live in `%LOCALAPPDATA%\TerminalThemes`.
- The picker is a local page shown in the WebView2 control that comes with Windows. Nothing listens on the network. The page loads two fonts from Google Fonts; no other connection is made, and the backdrop helper makes none at all.

## Good to know

- The backdrop shows behind **every tab** of a window that has a themed tab.
- Tabs that were open before you switched a profile on keep what they had; open a new one.
- If you move the folder, open the picker once from its new place. It repoints your themed profiles (and the File Explorer helper's start-up entry) to the new location.
- For scripts: `TerminalThemes.exe --on "Profile name"`, `--off "Profile name"`, and `--remove` (everything off).

## File Explorer

The picker has a **File Explorer** panel. Switch on **Theme File Explorer windows** and every Explorer window gets the same look behind it as your terminal.

- File Explorer has no see-through setting of its own, so each window is faded as a whole: file names and icons fade a little along with the background. **See-through** sets how much.
- **Hide what is behind** puts a solid base under the picture, so the desktop and other windows do not show through an Explorer window.
- The preview has two tabs, **Terminal** and **File Explorer**: the second shows the look the way an Explorer window shows it.
- To give File Explorer a different look from the terminal, pick the **File Explorer** tab and press **Apply to File Explorer only** (or switch **Same look as the terminal** off). Each tab then holds its own look, and **Apply** and **Live** go to the tab you are on. **Use the terminal's look again** undoes it.
- Nothing is installed into Explorer and none of its files are changed. A small helper (`TerminalThemes.exe --explorer`) starts with Windows while the switch is on, to look after new Explorer windows.
- Switching it off makes every window solid again, stops the helper and removes its start-up entry. `--remove` and Uninstall do the same.

## Uninstall

Double-click **Uninstall.cmd** in the folder and press **Y**. It puts your terminal profiles back the way they were, removes the Start menu entry, switches File Explorer back to normal, deletes your saved looks and the settings backups (`%LOCALAPPDATA%\TerminalThemes`), and then deletes the program's own files. If a themed terminal is still open it asks you to close it first. A taskbar pin, if you made one, you unpin yourself.

By hand instead: open the picker, switch every profile off under **Terminals**, switch **File Explorer** off if you had it on, switch off the Start menu entry if you added it, and delete the folder. To also forget your saved look and the settings backups, delete `%LOCALAPPDATA%\TerminalThemes`.

## Build it yourself

You need nothing but Windows: the build uses the C# compiler that ships with it.

```
git clone <this repository>
cd TerminalThemes
build.cmd
```

The first build downloads Microsoft's WebView2 SDK package from nuget.org (a pinned version, checked against a known SHA-256) for the three DLLs the picker window needs. The result is in `app\`; `tools\release.cmd` also runs the tests and packs the zip into `dist\`. `tests\run.cmd` and `tests\run-profiles.cmd` run the tests for the settings editing; they work on made-up files in a scratch folder and never touch your real settings.

| Path | What |
| --- | --- |
| `src\Fx.cs` | All the drawing: weather, scenes, extras, tint and rainbow. |
| `src\App.cs` | The backdrop window: following the terminal, pausing, frame timing. |
| `src\Picker.cs` | The picker window (WebView2) and its messages. |
| `src\Profiles.cs`, `src\Wt.cs` | Reading Windows Terminal's settings and changing one profile without disturbing the rest of the file. |
| `src\Tab.cs` | The launcher. |
| `assets\picker.html` | The picker page, with the same effects in JavaScript for the preview. |
| `assets\presets.json` | The built-in presets. |
| `.github\workflows\release.yml` | Builds, tests and publishes each release (zip + `SHA256SUMS.txt`) when a `v*` tag is pushed. |

## License

[MIT](LICENSE). The release zip also contains Microsoft's WebView2 SDK files (`Microsoft.Web.WebView2.*.dll`, `WebView2Loader.dll`), which are under their own BSD-style license: see `WebView2-LICENSE.txt`.

Terminal Themes is a hobby project and is not affiliated with Microsoft.
