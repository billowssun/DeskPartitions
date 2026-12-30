# DeskPartitions · 桌面分区

一个项目，一个分区。把文件拖进对应的框，按 Win+D 回到桌面就能找到。支持自由缩放、九宫格对齐和背景透明度调节。

**只归类，不搬家。** 文件一直在桌面文件夹里，收进框的只是图标。其他软件打开、上传、另存为时选「桌面」，照样能找到。

[下载最新版本](https://github.com/billowssun/DeskPartitions/releases/latest) · [反馈问题](https://github.com/billowssun/DeskPartitions/issues) · [MIT License](LICENSE)

## 桌面分区 · Windows 11

两个版本任选一个。

- **安装版 [DeskPartitions-v1.3.0-Setup.exe](https://github.com/billowssun/DeskPartitions/releases/download/v1.3.0/DeskPartitions-v1.3.0-Setup.exe)**　适合固定电脑和老用户。支持开始菜单、可选桌面快捷方式、开机启动和系统卸载。设置保存在 `%APPDATA%\桌面分区`。
- **绿色版 [DeskPartitions-v1.3.0-Portable.zip](https://github.com/billowssun/DeskPartitions/releases/download/v1.3.0/DeskPartitions-v1.3.0-Portable.zip)**　完整解压到可写目录，运行 `DeskPartitions-Portable.exe`。设置保存在同级 `Data` 文件夹。绿色版不注册开机启动。

两版的分区设置各自独立，不要同时运行。安装向导为英文，应用界面为中文。下载文件未签名，可使用 SHA256SUMS.txt 校验。

## 从旧版升级

v1.1.2 及更早的版本会把文件移进程序自己的目录。新版第一次启动时，会把它们移回桌面文件夹，分组保持不变，同名文件保留两份。

1. 关闭正在编辑的框内文件，从托盘退出旧版。
2. 安装版直接运行新的 Setup。绿色版用新的 `DeskPartitions-Portable.exe` 覆盖旧文件，保留 `Data` 文件夹。

绿色版如果和桌面不在同一个磁盘，旧文件会继续留在 `Data\frames`，在框里照常使用。

## 使用与卸载

1. 输入项目名，回车建立分区。把桌面上的文件或文件夹拖进框，桌面上就不再显示它的图标。双击打开，右键可移回桌面。
2. 从其他文件夹拖进来的文件，会先移到桌面文件夹，再归进这个框。
3. 拖动标题移动分区，拖动边角改变大小。右键空白处切换自动尺寸、设置对齐、调整图标大小（默认跟随桌面，可选小/中/大/特大），或在桌面文件夹里选中这一组文件。分区内文件支持 Windows 原生右键菜单、缩略图预览、拖拽图标预览及拖入文件夹。
4. 设置面板关闭后程序留在托盘。双击托盘图标重新打开，右键退出。面板底部可手动点击「检查更新」，发现新版本后会校验 SHA-256 并一键下载安装。
5. 移回桌面、解散分区或退出程序后，图标回到桌面，由 Windows 安排位置。程序再次启动时重新收好。
6. 卸载前先从托盘退出。安装版在 Windows「设置 → 应用 → 安装的应用」中卸载。绿色版先确认 `Data\frames` 里没有旧文件，再删除文件夹。桌面上的文件不受影响。

刚开机时图标会先出现几秒，程序启动后自动收好。如果程序被强制结束，在桌面按 F5，图标就会回来。

## 构建

安装 .NET Framework 4.8 和 Inno Setup 6，在 Windows PowerShell 中运行 `.\build.ps1`。非默认路径可设置环境变量 ISCC 指向 ISCC.exe。产物在 dist 中，使用 `Get-FileHash 文件名 -Algorithm SHA256` 对照校验清单。
