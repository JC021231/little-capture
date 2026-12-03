# Little Capture

[简体中文](README.md)

**Lightweight Windows screenshots with smooth drag-to-select capture.** Press a hotkey, drag to select a region, then mark it up, copy it, save it, or pin it to your desktop.

[Download Little Capture for Windows](https://github.com/JC021231/little-capture/releases/latest/download/Little-Capture.exe) · [Release notes](https://github.com/JC021231/little-capture/releases)

![Little Capture toolbar with English labels for selection, annotations, undo, rotation, pinning, saving, and copying](design/toolbar-preview-en.png)

*The toolbar preview uses translated labels. The app interface is currently in Simplified Chinese.*

## Highlights

- **Smooth region capture**. Start with a global hotkey and see the pixel dimensions as you drag in any direction. Redraw the selection or export it at its original pixel size.
- **Editable annotations**. Draw rectangles, ellipses, arrows, and freehand strokes, or add text. Select an existing annotation to recolor, move, or delete it. Double-click text to edit it or adjust its size.
- **Rotation and PNG saving**. Rotate the capture and its annotations 90° clockwise at a time. The toolbar stays in place. Choose the PNG location and filename in the Windows dialog each time you save.
- **Pin multiple screenshots**. Keep captures above your other windows. Drag to move them, pull a corner to resize them proportionally, and double-click to edit in place.
- **Editable capture history**. Reopen any of your last 50 copied captures with the original image and editable annotations.
- **Portable and offline**. Run a single `.exe` with native Windows Forms. Close the main window to keep the app in the system tray. Captures and settings stay on your computer.

## Quick start

1. On Windows 10 or 11, download and open [Little-Capture.exe](https://github.com/JC021231/little-capture/releases/latest/download/Little-Capture.exe). It uses the built-in .NET Framework.
2. Press **Ctrl + Alt + A**. Drag with the left mouse button, then release to open the toolbar.
3. Pick a color, then draw an annotation. To recolor an existing annotation, choose **Select** (`选择`), click the annotation, then choose a swatch. While typing, choose a swatch to preview the new text color and press **Enter** to apply it.
4. Choose **Rotate** (`旋转`) to change the orientation. Press **Ctrl + Z** to undo a rotation or color change.
5. Choose **Save** (`保存`) or press **Ctrl + S** to pick a location and filename for the PNG. Cancel the dialog to resume editing. You can also choose **Copy** (`复制`) and paste with **Ctrl + V**, or choose **Pin** (`钉住`) to keep the image on top.

Change the global hotkey in the main window. The hotkey uses **Ctrl** or **Alt** plus a letter, with **Shift** as an optional modifier. Open **Capture History** (`截图历史`) from the main window or the tray menu.

| Shortcut | Action |
| --- | --- |
| `Ctrl + Alt + A` | Start a capture. This shortcut is configurable. |
| `Ctrl + C` / `Enter` | Copy the capture. While entering text, `Enter` confirms the text first. |
| `Ctrl + S` | Open the PNG save dialog |
| `Ctrl + Z` | Undo the last edit, including recoloring or rotation |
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

The build uses the built-in .NET Framework C# compiler and produces `Little Capture.exe`. Tests cover pixel-accurate crops, drag selection, annotation colors and undo, toolbar positioning during rotation, PNG output, pinning, and capture history. Run `.\tools\preview.ps1` to regenerate the Chinese toolbar preview, or add `-English` for the English preview.

## Feedback

Ideas and bug reports are welcome. For capture issues, include your Windows version, display scaling and the steps to reproduce the issue. [GitHub Issues](https://github.com/JC021231/little-capture/issues)
