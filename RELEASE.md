## DeskPartitions v1.2.1 · Windows 11

### 新增在线更新

- 设置面板底部新增当前版本号与「检查更新」入口，直接同步 GitHub Releases 最新版本。
- 发现新版本后弹窗显示更新说明，确认后自动下载对应版本（安装版下载 `Setup.exe`，绿色版下载 `Portable.zip`），使用 `SHA256SUMS.txt` 校验完整性，退出并更新后自动重启。
- 仅在用户主动点击时检查和下载，不在后台轮询或弹窗打扰。

两个版本任选一个。

- **安装版 [DeskPartitions-v1.2.1-Setup.exe](https://github.com/billowssun/DeskPartitions/releases/download/v1.2.1/DeskPartitions-v1.2.1-Setup.exe)**　适合固定电脑和老用户。设置保存在 `%APPDATA%\桌面分区`。
- **绿色版 [DeskPartitions-v1.2.1-Portable.zip](https://github.com/billowssun/DeskPartitions/releases/download/v1.2.1/DeskPartitions-v1.2.1-Portable.zip)**　用新的 `DeskPartitions-Portable.exe` 覆盖旧文件，保留 `Data` 文件夹。

安装向导为英文，应用界面为中文。下载文件未签名，可使用 SHA256SUMS.txt 校验。
