## DeskPartitions v1.1.1 · Windows 11

### 修复
- 修复在部分环境下双击 `.xmind` 等 Electron 应用关联文件无法打开的问题（启动及打开文件前清除 `ELECTRON_RUN_AS_NODE` 环境变量）。
- 修复桌面分区框会作为独立窗口出现在 `Alt+Tab` 切换列表中的问题。

两个版本任选一个。

- **安装版 [DeskPartitions-v1.1.1-Setup.exe](https://github.com/billowssun/DeskPartitions/releases/download/v1.1.1/DeskPartitions-v1.1.1-Setup.exe)**　适合固定电脑和老用户。支持开始菜单、可选桌面快捷方式、开机启动和系统卸载。数据保留在 `%APPDATA%\桌面分区`。
- **绿色版 [DeskPartitions-v1.1.1-Portable.zip](https://github.com/billowssun/DeskPartitions/releases/download/v1.1.1/DeskPartitions-v1.1.1-Portable.zip)**　完整解压到可写目录，运行 `DeskPartitions-Portable.exe`。设置与文件保存在同级 `Data` 文件夹。绿色版不注册开机启动。

**拖入分区会移动原文件。** 绿色版请连同 Data 一起备份或搬迁，切勿直接删除整个目录。两版数据独立，切换不会自动转移文件。

从 v1.0.0 升级请先取消旧版开机启动，从托盘退出并备份数据，然后安装 Setup。安装向导为英文，应用界面为中文。下载文件未签名，可使用 SHA256SUMS.txt 校验。
