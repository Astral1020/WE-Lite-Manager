# 故障排查 · Troubleshooting

## 简体中文

在「设置」中打开诊断报告，先核对预览，再选择复制或保存文本。应用不会主动上传报告。公开报告会透露系统版本、显示参数和组件状态，分享前可删去不相关的行。**不要公开原始日志、安装路径、代理地址、账号、登录凭据、浏览记录、作品 ID 或数据目录。** 安全问题请遵循 [SECURITY.md](SECURITY.md)。

### 读懂报告

- `WindowsBuild` 和 `FrameworkRelease` 是系统构建号和 .NET Framework 发布编号。`Scale` 是窗口的缩放百分比。`TargetPixels` 是筛选目标，可能与当前物理屏幕不同。
- `Browsing` 显示在线、仅缓存或离线模式。`WorkshopProxy` 只区分跟随系统和自定义，不表示代理可用。报告不发起联网测试。
- `present` 表示找到了文件或目录，不能证明内容完整或登录有效。`not-detected` 也可能表示无权访问。`unknown` 表示无法判断，包括跳过网络目录等情形。
- `NoSteamMarker` 只检查主程序目录下的 `bin/nosteam.txt`。请在 WE 设置中核对完整配置。

### 从症状开始

| 症状 | 先做什么 | 仍然失败时 |
| --- | --- | --- |
| 程序未启动 | 确认使用 Windows x64 和 .NET Framework 4.8，完整解压后启动 `bin/WE-Lite.exe` | 在可写的新目录重新解压发行包，保留旧目录和用户数据 |
| 搜索无结果或连接中断 | 检查启动模式、仅缓存选项和网络，清除相互冲突的筛选条件 | 在浏览器检查 Steam 社区是否可达，确认代理可用后重新连接。不要关闭证书验证 |
| 找不到 WE 或无法导入 | 在 WE 设置中选择包含主程序、`bin` 和 `projects` 的安装根目录 | 检查 `Library` 指示的备份目录是否存在且可写，检查两边磁盘余量 |
| 下载一直等待 | 切到 SteamCMD 窗口查看 Steam Guard 请求，只在那里登录 | 查看下载队列是否暂停。区分授权、网络与空间问题后再试，参考 [SteamCMD 安装说明](README.md) |
| 更新或回滚被拒绝 | 先切换正在用作桌面或屏保的作品，再刷新本机库 | 保留现有版本与备份，等待 WE 保存完成。不要手动覆盖目录 |
| 预览不可用 | 查看当前模式，确认预览存在。悬停动画需要开启选项且来源支持 GIF | 静态或过大的文件可能仅有缩略图。请勿为测试而重新下载整套壁纸 |

仍无法解决时，搜索现有 Issue。报告最少复现步骤、预期和实际行为，附上可选的已检查诊断字段。无法启动时，手动填写程序版本和 Windows 版本即可。

## English

Open diagnostics in Settings. Review the preview before copying it or saving a text file. The app does not upload the report. It reveals software versions, display details and component status, so remove irrelevant lines before sharing. **Keep raw logs, paths, proxy addresses, account details, credentials, history, item IDs and data directories private.** Follow [SECURITY.md](SECURITY.md) for security concerns.

### Read the report

- `WindowsBuild` and `FrameworkRelease` identify the Windows build and .NET Framework release. `Scale` is the window scale percentage. `TargetPixels` describes the selected filter target, which can differ from the physical screen.
- `Browsing` distinguishes online, cache-only and offline modes. `WorkshopProxy` indicates system or custom configuration. The report does not test connectivity.
- `present` indicates a detected file or directory. It does not verify file integrity or sign-in. `not-detected` can include inaccessible locations. `unknown` indicates an unavailable check, including skipped network paths.
- `NoSteamMarker` checks only `bin/nosteam.txt` under the engine root. Review the full configuration in WE settings.

### Start with a symptom

| Symptom | First check | Next step |
| --- | --- | --- |
| App will not start | Check Windows x64 and .NET Framework 4.8. Fully extract the package and launch `bin/WE-Lite.exe` | Extract a fresh release into a writable folder. Keep existing files and user data |
| Empty search or interrupted connection | Check startup mode, cache-only mode and your connection. Clear conflicting filters | Check Steam Community in a browser. Reconnect after checking proxy availability. Keep certificate verification on |
| Engine missing or import failed | Select the installation root containing the executable, `bin` and `projects` in WE settings | Check the backup directory indicated by `Library`, write access and free space on both drives |
| Download waiting | Check the SteamCMD window for Steam Guard prompts. Sign in only there | Check whether the queue is paused. Address license, network or disk issues before retrying. See the [SteamCMD guide](README.en.md) |
| Update or rollback refused | Switch away from the item on the desktop and screen saver. Refresh Library | Keep both the active copy and backups. Wait for WE to finish saving. Avoid manual overwrites |
| Preview missing | Check the current mode and preview availability. Hover animation requires the option and a supported GIF | Static or oversized media may only show a thumbnail. There is no need to download the entire wallpaper to test this |

If the problem persists, search existing issues. Provide minimal steps, expected and actual results, and optionally reviewed diagnostic fields. If startup fails, give the app and Windows versions manually.
