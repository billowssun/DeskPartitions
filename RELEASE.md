## DeskPartitions v1.2.0 · Windows 11

### 文件不再离开桌面文件夹

- 拖进分区的文件一直留在桌面文件夹，收进框的只是图标。其他软件打开、上传、另存为时选「桌面」，照样能找到。
- 从旧版升级时，以前收进去的文件会自动移回桌面文件夹，分组保持不变。
- 框里的文件改名后，仍然留在原来的框里。

### 其他变化

- 移回桌面、解散分区或退出程序后，图标由 Windows 安排位置，不再恢复到拖入前的坐标。
- 右键「打开文件夹」会打开桌面文件夹，并选中这一组文件。

### 升级前

关闭正在编辑的框内文件，从托盘退出旧版，再安装。

两个版本任选一个。

- **安装版 [DeskPartitions-v1.2.0-Setup.exe](https://github.com/billowssun/DeskPartitions/releases/download/v1.2.0/DeskPartitions-v1.2.0-Setup.exe)**　适合固定电脑和老用户。设置保存在 `%APPDATA%\桌面分区`。
- **绿色版 [DeskPartitions-v1.2.0-Portable.zip](https://github.com/billowssun/DeskPartitions/releases/download/v1.2.0/DeskPartitions-v1.2.0-Portable.zip)**　用新的 `DeskPartitions-Portable.exe` 覆盖旧文件，保留 `Data` 文件夹。

安装向导为英文，应用界面为中文。下载文件未签名，可使用 SHA256SUMS.txt 校验。
