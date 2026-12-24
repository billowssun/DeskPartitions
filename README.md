# DeskPartitions · 桌面分区

把不同项目的文件放在桌面上的独立分区里。可以拖动标题调整位置，拖动边角改变大小，按 Win+D 查看桌面上的分区。

[下载 Windows 版](https://github.com/billowssun/DeskPartitions/releases/latest) · [反馈问题](https://github.com/billowssun/DeskPartitions/issues) · [MIT License](LICENSE)

## 开始使用

适用于 Windows 11 和 .NET Framework 4.8。中文界面，免安装，无需管理员权限。

1. 下载 `DeskPartitions.exe`，或解压 Windows ZIP 后运行其中的同名程序。启用开机启动前，请先将程序放到固定目录。
2. 输入项目名，按 Enter 建立分区。将文件或文件夹拖入分区，双击打开。
3. 右键空白处可重命名、选择九宫格对齐或切换自动尺寸。支持深浅背景、不透明度和置顶设置。
4. 关闭设置面板后程序留在托盘。双击托盘图标重新打开，右键可退出。

## 文件放在哪里

**拖入分区会移动原文件。** 原路径会改变，依赖原路径的快捷方式、同步和文档链接可能受影响。首次使用建议用副本试一下。

- 文件保存在 `%APPDATA%\桌面分区\frames`，每个分区有独立目录。右键分区，选择「打开文件夹」即可访问。
- 右键文件选择「移回桌面」，或解散分区批量移回。遇到同名文件会保留两份。原图标位置被占用、开启了自动排列或显示器布局改变时，可能无法复位。
- 设置保存在 `%APPDATA%\桌面分区\config.json`，备份只包含配置。**不要直接清空数据目录**。停用前先移回文件，关闭开机启动，退出程序后再删除 EXE。
- 升级前先从托盘退出正在运行的版本，备份整个数据目录，再替换程序。请勿同时运行多个版本。

## 从源码构建

在 Windows PowerShell 中进入仓库根目录，运行 `.\build.ps1`。脚本调用 .NET Framework 自带的 C# 编译器，从 `src/icon.b64` 还原图标，在 `dist` 生成 EXE、ZIP 和 SHA-256 校验清单。无需下载第三方依赖。

发布文件未进行代码签名。可用 `Get-FileHash .\DeskPartitions.exe -Algorithm SHA256` 与发布页的 `SHA256SUMS.txt` 比对。
