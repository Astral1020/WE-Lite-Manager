# v1.0.0　数据与发布检查 / Data and release review

## 数据流 / Data flows

| 功能 / Feature | 检查范围 / Scope |
| --- | --- |
| 工坊 / Workshop | 搜索词、筛选、作品 ID 和预览请求会发送给 Steam。程序限制远程预览域名，不自动跟随工坊重定向。 / Steam receives queries, filters, item IDs and preview requests. The app limits remote preview hosts and disables automatic Workshop redirects. |
| 更新 / Releases | 自动检查默认关闭。开启后每天至多一次请求项目的 GitHub 发布地址。离线模式跳过。 / Daily startup checks are opt-in and skipped offline. The check uses the project release URL without sending wallpaper IDs. |
| 登录 / Login | 记住的登录名为本机明文。密码和验证码交给 SteamCMD。SteamCMD 可保留会话并在运行时显示登录名。 / Remembered names are plain text. SteamCMD handles passwords and codes, can retain sessions and may expose the account name in process arguments. |
| 恢复 / Recovery | `recovery` 保存最近有效的收藏与分组、筛选预设、屏蔽规则和队列。浏览快照排除最近访问与上次搜索。确认恢复会单独保留损坏原件，原件可能包含私人历史。 / Snapshots cover favorites, groups, presets, blocks and jobs. They omit recent browsing and last search. Original damaged files retained after confirmed recovery may contain private history. |
| 便携与归档 / Portable and archived data | 私人数据通常位于 `%LOCALAPPDATA%\WE Lite Manager`，便携模式位于 `bin/Data`。归档和旧版备份属于用户数据。 / Treat the standard or portable data directory, archives and rollback versions as private. |
| 诊断 / Diagnostics | 只输出预定义字段，不上传。发送前自行核对。 / Fixed fields, no upload. Inspect before sharing. |

## 验证范围 / Validation scope

- 检查了下载确认、公开预览、本地路径边界、设置恢复、队列恢复和发布文件清单。导入和归档限制链接及部分可执行文件。仅使用可信壁纸和语言包。程序不隔离 Wallpaper Engine 播放的内容。
- 离线测试使用合成数据，覆盖中英文、三种主题、四档窗口尺寸、离屏缩放、显示器断开模拟及文件恢复。西班牙语示例额外检查布局。请在目标设备核对混合 DPI、热插拔及睡眠恢复。Windows 10 尚未单独实机验证。
- 发包时检查 ZIP 的文件清单，核对解压文件与构建输出。SHA-256 校验可用于比较下载内容。项目未对程序进行代码签名。本次为项目内部审查，未经过独立安全认证。
- Reviewed confirmation paths, public previews, local path boundaries, settings and queue recovery and the package file list. Import and archival checks restrict links and some executable content. Only use trusted wallpapers and translations. The manager does not sandbox Wallpaper Engine playback.
- Offline tests use synthetic data for Chinese and English, three themes, four window sizes, off-screen scaling, simulated display disconnection and recovery. The partial Spanish pack gets a layout check. Validate mixed DPI, hot-plug and sleep recovery on target devices. Windows 10 hardware remains unverified.
- Packaging verifies extracted files against build outputs. SHA-256 checksums allow download comparison. The executable is unsigned. This is an internal review without independent security certification.

[私下报告问题 / Report privately](../SECURITY.md) · [Microsoft DPI manifest guidance](https://learn.microsoft.com/en-us/windows/win32/hidpi/setting-the-default-dpi-awareness-for-a-process)
