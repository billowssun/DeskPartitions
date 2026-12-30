## DeskPartitions v1.3.0 · Windows 11

### 文件管理与预览

- 恢复分区内文件的 **Windows 原生右键菜单**（打开方式、剪切、复制、删除、压缩与第三方扩展、发送到、属性等全部可用，按住 `Shift` 右键显示扩展项），底部保留「移回桌面」并支持文件重命名。
- 分区内文件夹图标支持直接**拖放移入**（拖拽悬停高亮，自动阻止拖入自身或子文件夹，重名保留两份）。
- 拖动分区内图标时显示**半透明图标/缩略图预览**（`IDragSourceHelper` / `IDropTargetHelper`）。
- 图标与缩略图改用 Windows Shell 图像接口（`IShellItemImageFactory`），预览效果与系统「始终显示图标，从不显示缩略图」设置同步，文件内容保存后自动刷新。

### 图标大小与窗口稳定性

- 每个分区右键「图标大小」默认**跟随 Windows 桌面图标大小**，也可独立切换 `小 (32)`、`中 (48)`、`大 (64)`、`特大 (80)`；切换时自动恢复自适应窗口大小。
- 分区窗口直接绑定桌面宿主（`Progman` / `WorkerW`）为 Win32 Owner，彻底解决点击其他窗口再点回桌面时的闪烁问题。
- 去掉右上角「•••」菜单按钮点击后出现的方框焦点轮廓，悬停显示柔和圆角浅底。
- 优化「图标大小」「跟随桌面」菜单图标、悬停刷新以及设置面板底部状态文字防溢出省略。

两个版本任选一个。

- **安装版 [DeskPartitions-v1.3.0-Setup.exe](https://github.com/billowssun/DeskPartitions/releases/download/v1.3.0/DeskPartitions-v1.3.0-Setup.exe)**　适合固定电脑和老用户。设置保存在 `%APPDATA%\桌面分区`。
- **绿色版 [DeskPartitions-v1.3.0-Portable.zip](https://github.com/billowssun/DeskPartitions/releases/download/v1.3.0/DeskPartitions-v1.3.0-Portable.zip)**　用新的 `DeskPartitions-Portable.exe` 覆盖旧文件，保留 `Data` 文件夹。

安装向导为英文，应用界面为中文。下载文件未签名，可使用 SHA256SUMS.txt 校验。
