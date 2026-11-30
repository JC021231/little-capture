# Little Capture

[简体中文](README.md)

**Lightweight Windows screenshots with smooth drag-to-select capture.** Press a hotkey, drag to select a region, then mark it up, copy it, save it, or pin it to your desktop.

[Download Little Capture for Windows](https://github.com/JC021231/little-capture/releases/latest/download/Little-Capture.exe) · [Release notes](https://github.com/JC021231/little-capture/releases)

![Little Capture toolbar with English labels for selection, annotations, undo, pinning, reselection, saving, and copying](design/toolbar-preview-en.png)

*The toolbar preview uses translated labels. The app interface is currently in Simplified Chinese.*

## Highlights

- **Smooth region capture**. Start with a global hotkey and see the pixel dimensions as you drag in any direction. Redraw the selection or export it at its original pixel size.
- **Built-in annotation tools**. Draw rectangles, ellipses, arrows, and freehand strokes, or add text. Pick a color, set the text size, and select, move, delete, or undo annotations. Double-click text to edit it.
- **Pin multiple screenshots**. Keep captures above your other windows. Drag to move them, pull a corner to resize them proportionally, and double-click to edit in place.
- **Editable capture history**. Reopen any of your last 50 copied captures with the original image and editable annotations.
- **Portable and offline**. Run a single `.exe` with native Windows Forms. Close the main window to keep the app in the system tray. Captures and settings stay on your computer.

## Quick start

1. On Windows 10 or 11, download and open [Little-Capture.exe](https://github.com/JC021231/little-capture/releases/latest/download/Little-Capture.exe). It uses the built-in .NET Framework.
2. Press **Ctrl + Alt + A**. Drag with the left mouse button, then release to open the toolbar.
3. Add annotations as needed, then choose **Copy** (`复制`), **Save** (`保存`), or **Pin** (`钉住`). Paste copied images into another app with **Ctrl + V**.

Change the global hotkey or PNG save folder in the main window. The hotkey uses **Ctrl** or **Alt** plus a letter, with **Shift** as an optional modifier. PNGs go to the `截图` folder beside the executable by default. Open **Capture History** (`截图历史`) from the main window or the tray menu.

| Shortcut | Action |
| --- | --- |
| `Ctrl + Alt + A` | Start a capture. This shortcut is configurable. |
| `Ctrl + C` / `Enter` | Copy the capture. While entering text, `Enter` confirms the text first. |
| `Ctrl + S` | Save as PNG |
| `Ctrl + Z` | Undo the last annotation action |
| `Delete` | Remove the selected annotation or close the selected pinned capture |
| `F2` | Edit the selected text |
| `Esc` | Cancel text entry, dismiss the capture, or close the selected pinned capture |

Settings and capture history are stored under `%LOCALAPPDATA%\LittleCapture`. Launch with `--tray` to start in the system tray. Region selection uses virtual desktop coordinates across monitors. Mixed-DPI setups still need testing on physical displays. Windows may block capture of protected content.

## Build from source

Run the following from the repository root in Windows PowerShell.

```powershell
.\build.ps1
.\tests\run.ps1
```

The build uses the built-in .NET Framework C# compiler and produces `Little Capture.exe`. The tests cover pixel-accurate crops, drag selection, annotation editing and undo, PNG output, pinned windows, and capture history. Run `.\tools\preview.ps1 -English` to regenerate the English toolbar preview.

## Feedback

Ideas and bug reports are welcome. For capture issues, include your Windows version, display scaling and the steps to reproduce the issue. [GitHub Issues](https://github.com/JC021231/little-capture/issues)
