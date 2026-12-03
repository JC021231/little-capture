# 小而美截图 · Little Capture

[English](README.en.md)

**轻巧、丝滑的 Windows 截图工具。** 按下快捷键就能框选，松手即可标注，画完一键复制、保存或置顶。

[下载最新版 Little Capture](https://github.com/JC021231/little-capture/releases/latest/download/Little-Capture.exe) · [查看版本记录](https://github.com/JC021231/little-capture/releases)

![Little Capture 工具栏预览，包含选择、标注、撤销、旋转、置顶、保存和复制](design/toolbar-preview.png)

## 功能亮点

- **丝滑框选**：全局快捷键唤起截图，拖动时实时显示像素尺寸。支持反向框选和重新框选，按选区的原始像素尺寸输出。
- **可编辑的标注**。支持矩形、椭圆、箭头、自由画笔和文字。标注完成后可以选中并换色、移动或删除，文字还可双击编辑和调整字号。
- **旋转与 PNG 保存**。每次顺时针旋转 90°，标注随截图一起转，工具栏留在原位。每次保存时可在 Windows 窗口中选择 PNG 的位置和文件名。
- **多图置顶**：可以同时把多张截图钉在桌面上，拖动移动，拉四角等比缩放，双击即可就地继续标注。
- **可重编辑的历史**：保留最近 50 次成功复制的截图。双击缩略图可找回原图和标注图层，继续修改后再复制。
- **免安装、本地运行**：Windows 原生 WinForms，下载单个 `.exe` 即可启动，关闭主页后常驻系统托盘。应用无需联网，待机时不轮询屏幕。

## 下载与使用

1. 在 Windows 10 或 11 上下载并双击 [Little-Capture.exe](https://github.com/JC021231/little-capture/releases/latest/download/Little-Capture.exe)。应用使用系统自带的 .NET Framework。
2. 按 **Ctrl + Alt + A**，按住鼠标左键拖出选区，松手显示工具栏。
3. 先选色再画标注。要给已有标注换色，点 **选择**，点中标注，再点击色块。输入文字时也可点色块预览颜色，按 **Enter** 确认。
4. 点击 **旋转** 调整方向，按 **Ctrl + Z** 可撤销上一次旋转或换色。
5. 点击 **保存** 或按 **Ctrl + S**，然后选定 PNG 的保存位置和文件名。关闭保存窗口即可继续编辑。也可以点 **复制** 后用 **Ctrl + V** 粘贴，或点 **钉住** 将截图置顶。

在主页可修改全局快捷键。快捷键使用 **Ctrl** 或 **Alt** 加字母，也可以加入 **Shift**。从主页或托盘菜单可打开 **截图历史**。

| 快捷键 | 操作 |
| --- | --- |
| `Ctrl + Alt + A` | 开始截图，可在设置中修改 |
| `Ctrl + C` / `Enter` | 复制截图。输入文字时，`Enter` 会先确认输入 |
| `Ctrl + S` | 打开 PNG 保存窗口 |
| `Ctrl + Z` | 撤销上一次编辑操作，包括换色和旋转 |
| `Delete` | 删除选中的标注，或关闭当前选中的置顶图 |
| `F2` | 编辑选中的文字 |
| `Esc` | 取消文字输入、结束截图，或关闭当前选中的置顶图 |

设置和历史保存在本机 `%LOCALAPPDATA%\LittleCapture`。使用 `--tray` 参数可直接启动到系统托盘。多显示器使用整个虚拟桌面的坐标，混合 DPI 环境仍待实机验证。系统保护画面可能无法捕获。

## 从源码编译

在 Windows PowerShell 中进入仓库根目录，执行：

```powershell
.\build.ps1
.\tests\run.ps1
```

编译使用 Windows 自带的 .NET Framework C# 编译器，在根目录生成 `Little Capture.exe`。测试覆盖原像素裁剪、拖选、标注换色和撤销、旋转时的工具栏位置、PNG 输出、置顶和截图历史。运行 `.\tools\preview.ps1` 可重新生成中文工具栏预览，追加 `-English` 可生成英文预览。

## 反馈

欢迎提交建议或问题。报告截图异常时，可以附上 Windows 版本、显示器缩放比例和复现步骤。[GitHub Issues](https://github.com/JC021231/little-capture/issues)
