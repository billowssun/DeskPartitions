## DeskPartitions v1.2.2 · Windows 11

### 图标大小可调与缩略图预览

- 每个分区右键菜单新增「图标大小」，可独立切换 `小 (32)`、`中 (48)`、`大 (64)`、`特大 (80)`，默认保持原来的 `32`。
- 分区内文件图标与缩略图改用 Windows Shell 图像接口（`IShellItemImageFactory`）渲染，图片、PDF、文档等预览效果及「始终显示图标，从不显示缩略图」开关均与 Windows 桌面保持同步。
- 文件内容保存更新后，分区内缩略图会自动刷新。

两个版本任选一个。

- **安装版 [DeskPartitions-v1.2.2-Setup.exe](https://github.com/billowssun/DeskPartitions/releases/download/v1.2.2/DeskPartitions-v1.2.2-Setup.exe)**　适合固定电脑和老用户。设置保存在 `%APPDATA%\桌面分区`。
- **绿色版 [DeskPartitions-v1.2.2-Portable.zip](https://github.com/billowssun/DeskPartitions/releases/download/v1.2.2/DeskPartitions-v1.2.2-Portable.zip)**　用新的 `DeskPartitions-Portable.exe` 覆盖旧文件，保留 `Data` 文件夹。

安装向导为英文，应用界面为中文。下载文件未签名，可使用 SHA256SUMS.txt 校验。
