## DeskPartitions v1.1.2 · Windows 11

### 优化
- 已有分区时，启动程序默认不再弹出设置面板，直接静默显示桌面分区（可通过托盘图标、桌面快捷方式或分区右键「新建分区与设置」打开）。

两个版本任选一个。

- **安装版 [DeskPartitions-v1.1.2-Setup.exe](https://github.com/billowssun/DeskPartitions/releases/download/v1.1.2/DeskPartitions-v1.1.2-Setup.exe)**　适合固定电脑和老用户。支持开始菜单、可选桌面快捷方式、开机启动和系统卸载。数据保留在 `%APPDATA%\桌面分区`。
- **绿色版 [DeskPartitions-v1.1.2-Portable.zip](https://github.com/billowssun/DeskPartitions/releases/download/v1.1.2/DeskPartitions-v1.1.2-Portable.zip)**　完整解压到可写目录，运行 `DeskPartitions-Portable.exe`。设置与文件保存在同级 `Data` 文件夹。绿色版不注册开机启动。

**拖入分区会移动原文件。** 绿色版请连同 Data 一起备份或搬迁，切勿直接删除整个目录。两版数据独立，切换不会自动转移文件。

从 v1.0.0 升级请先取消旧版开机启动，从托盘退出并备份数据，然后安装 Setup。安装向导为英文，应用界面为中文。下载文件未签名，可使用 SHA256SUMS.txt 校验。
