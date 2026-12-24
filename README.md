# DeskPartitions · 桌面分区

一个项目，一个分区。把文件拖进对应的框，按 Win+D 回到桌面就能找到。支持自由缩放、九宫格对齐和背景透明度调节。

[下载最新版本](https://github.com/billowssun/DeskPartitions/releases/latest) · [反馈问题](https://github.com/billowssun/DeskPartitions/issues) · [MIT License](LICENSE)

## 桌面分区 · Windows 11

两个版本任选一个。

- **安装版 [DeskPartitions-v1.1.0-Setup.exe](https://github.com/billowssun/DeskPartitions/releases/download/v1.1.0/DeskPartitions-v1.1.0-Setup.exe)**　适合固定电脑和 v1.0.0 老用户。支持开始菜单、可选桌面快捷方式、开机启动和系统卸载。数据保留在 `%APPDATA%\桌面分区`。
- **绿色版 [DeskPartitions-v1.1.0-Portable.zip](https://github.com/billowssun/DeskPartitions/releases/download/v1.1.0/DeskPartitions-v1.1.0-Portable.zip)**　完整解压到可写目录，运行 `DeskPartitions-Portable.exe`。设置与文件保存在同级 `Data` 文件夹。绿色版不注册开机启动。

**拖入分区会移动原文件。** 绿色版请连同 Data 一起备份或搬迁，切勿直接删除整个目录。两版数据独立，切换不会自动转移文件。

从 v1.0.0 升级请先取消旧版开机启动，从托盘退出并备份数据，然后安装 Setup。安装向导为英文，应用界面为中文。下载文件未签名，可使用 SHA256SUMS.txt 校验。

## 使用与卸载

1. 输入项目名，回车建立分区。双击文件打开，右键文件可移回桌面。解散分区时会移回框内文件，同名文件保留两份。开启自动排列或原位置被占用时，图标可能无法复位。
2. 拖动标题移动分区，拖动边角改变大小。右键空白处切换自动尺寸、设置对齐或打开实际文件夹。
3. 设置面板关闭后程序留在托盘。双击托盘图标重新打开，右键退出。切换版本前请先退出。
4. 安装版在 Windows「设置 → 应用 → 安装的应用」中卸载，用户数据不会被卸载程序删除。绿色版请先把文件移回桌面，备份并确认 Data 中没有需要的内容后再删除程序。不要从压缩包内直接运行。

## 构建

安装 .NET Framework 4.8 和 Inno Setup 6，在 Windows PowerShell 中运行 `.\build.ps1`。非默认路径可设置环境变量 ISCC 指向 ISCC.exe。产物在 dist 中，使用 `Get-FileHash 文件名 -Algorithm SHA256` 对照校验清单。
