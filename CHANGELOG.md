# 版本记录 · Changelog

## [v1.1.0](https://github.com/Astral1020/WE-Lite-Manager/releases/tag/v1.1.0) · 2026-12-21

- 壁纸卡片和详情新增类型风险提示，工坊支持风险筛选和禁止网页下载。应用网页壁纸前再次确认。
- 安全中心提供兼容、严格和仅文件检查模式。默认兼容模式仅在杀毒扫描无法启动时允许逐张确认跳过。已启动的扫描超时、中断或返回非零会阻止导入。所有模式保留禁止文件和链接检查。
- 支持 Microsoft Defender、已启用且通过签名验证的 ESET 命令行工具和本次运行手选的可信扫描程序。新增本机批量扫描和最近 500 条本地记录。类型评级与扫描不能保证安全，网页后续加载的内容不在扫描范围内。

- Type risk badges, Workshop risk filters, optional web download blocking and a confirmation before applying web wallpapers.
- Security Center offers Compatible, Strict and File checks only. Compatible asks before skipping an unavailable scanner for one item. Timeouts, interruptions and nonzero scan results block import. Prohibited file and link checks stay on in every mode.
- Microsoft Defender, active ESET installations with a verified CLI, and trusted session-only custom scanners. Batch scans and up to 500 local records. Ratings and scans cannot guarantee safety or cover future remote content.

## [v1.0.0](https://github.com/Astral1020/WE-Lite-Manager/releases/tag/v1.0.0) · 2026-12-19

- 窄窗口自动换行，调整了卡片滑块、空列表提示和键盘导航。支持 Ctrl+F、Ctrl+1/2/3、方向键、Enter 和 Ctrl+滚轮。
- 收藏及分组、筛选预设与屏蔽规则、未完成队列有本地恢复快照。发现损坏会先询问，确认后保留受损原件。浏览快照不保存最近访问和上次搜索。
- 新增按显示器 DPI 声明、远程预览来源限制、双语图解和原创演示。Windows 10 与混合 DPI 实机仍需验证。

- Responsive navigation, card slider, empty states and keyboard controls. Use Ctrl+F, Ctrl+1/2/3, arrow keys, Enter and Ctrl+wheel.
- Local recovery snapshots cover favorites and groups, presets, blocks and pending jobs. Recovery asks first and preserves damaged originals. Browse snapshots exclude visits and the last search.
- Added a per-monitor DPI manifest, stricter remote preview checks and illustrated bilingual guides with an original demo. Windows 10 and mixed-DPI hardware remain unverified.

## [v0.9.0](https://github.com/Astral1020/WE-Lite-Manager/releases/tag/v0.9.0) · 2026-12-19

- 在「设置」中可开启每天首次启动检查 GitHub 正式版。默认关闭，离线跳过。新版本提示仅打开项目发布页，不下载或运行程序。
- 「设置 → 诊断报告」支持预览、复制和保存白名单信息。请检查后再分享。详见 [排障指南](TROUBLESHOOTING.md)。
- 退出程序后在 bin 下创建空文件 portable.flag 即可改用 bin/Data。请保管好整个目录，含私人数据与 SteamCMD 会话。删除标志可切回原数据目录。切换不会移动已有数据。「数据与备份」可迁移语言、主题、卡片大小和推荐参数，下次启动生效。账号、收藏、历史、队列、路径和壁纸不在备份内。
- 新增 [语言包接口](languages/README.md) 和部分西班牙语翻译。提供 Windows 离线构建、测试、打包与手动发布工作流，见 [构建说明](BUILD.md)。

- Opt into a daily startup check for GitHub releases in Settings. Disabled by default and skipped offline. A notice links to the release page without installing anything.
- Preview, copy or save an allowlisted report under Settings → Diagnostics. Review before sharing. See [Troubleshooting](TROUBLESHOOTING.md).
- Close the app and create an empty bin/portable.flag to use bin/Data. Keep this directory private, including SteamCMD sessions. Remove the flag to switch back. No files are moved. Data & backups transfers language, theme, card size and ranking preferences on next launch. It excludes accounts, favorites, history, jobs, paths and wallpapers.
- Added [language packs](languages/README.md) with a partial Spanish example. Windows offline build, tests, packaging and manual release automation are documented in [BUILD.md](BUILD.md).

## [v0.8.0](https://github.com/Astral1020/WE-Lite-Manager/releases/tag/v0.8.0) · 2026-12-19

- 下载队列保存未完成和失败的任务，重启后点「继续队列」确认恢复，可能重新下载文件。要中途退出可先暂停并等当前项结束。检测到 SteamCMD 新日志提示网络故障时，4 秒后自动重试一次。登录、权限和未知错误需人工处理。queue.json 保存 ID、标题、大小和任务标记，请勿公开本地数据。
- 在「本机壁纸」选中未使用的已导入项目，点击「备份并更新」重新下载。更新前保留旧版到 projects/.we-lite-versions。回滚交换最近的备份与当前版本。更新中断后请先核对版本，再单独确认。备份占用额外空间，不自动删除。
- 「本机壁纸 → 存储管理」显示占用，按完整目录和 SHA-256 查重，只列出结果。缩略图缓存默认 128 MB，自动清理最早的条目，可关闭或调整。选择本地驱动器目录后可归档到 WE-Lite-Archive，复制校验保留原件。可向 WE 发送直接应用可信存档的请求或恢复到原库，已有 ID 不覆盖。默认下载导入位置不变。

- Pending and failed downloads persist in queue.json. Choose Resume queue after restart. Files may download again. To exit early, pause and wait for the current task to finish. A new SteamCMD log indication of network failure triggers one retry after four seconds. Resolve login, permission and ambiguous errors manually. Keep task IDs, titles, sizes and flags private.
- In Library, select an unused imported item and choose Update to download again. The previous version is saved under projects/.we-lite-versions. Roll back swaps the latest backup with the current version. Review interrupted updates before retrying individually. Backups consume additional space and are retained.
- Library → Storage shows usage and finds exact duplicates by folder structure and SHA-256 without deleting them. The 128 MB thumbnail cache evicts oldest entries first and can be adjusted or disabled. Choose a local folder for verified WE-Lite-Archive copies. Originals remain in place. Request playback from a trusted archive or restore it without overwriting existing IDs. Default imports still use the original library.

- 修复本机库异步扫描后滚动位置未还原的问题。
- Fixed scroll restoration after an asynchronous library scan.

## [v0.7.0](https://github.com/Astral1020/WE-Lite-Manager/releases/tag/v0.7.0) · 2026-12-19

- 双击卡片打开大图，左右键切换本页作品。拖动滑块调整卡片大小。「智能推荐」中可开启悬停播放工坊 GIF，默认关闭。只加载预览，静态、过大或不支持的预览保留缩略图。
- 推荐分由比例、清晰度、画面保留面积、文件大小和社区评分加权计算。悬停分数查看依据，权重可调，可选按分数排列当前页。未知项按 50 分计算，全部未知显示横线。文件大小仅代表存储成本。
- 「浏览工具」可保存筛选预设，屏蔽工坊作品、作者和关键词。作者屏蔽需要作品含作者 ID。默认在本机 browse.json 记录最近 100 项的标题和 ID，可清空或关闭。默认恢复相同启动页的筛选和位置，复杂在线查询会先确认，可关闭恢复。

- Double-click a card to enlarge its preview and use arrow keys within the page. Resize cards with the slider. Opt into animated Workshop GIF previews under Ranking. Static, unsupported or oversized previews may use thumbnails. No wallpaper download is needed.
- Hover over a score for its breakdown. Adjust the weights for aspect ratio, resolution, retained area, file size and community rating. Optionally rank the current page. Unknown factors receive 50 points and fully unknown items are unscored. File size measures storage only.
- Browse tools includes presets and Workshop blocks for items, available creator IDs and keywords. The last 100 visited titles and IDs are stored locally in browse.json by default. Clear or disable history at any time. Same-tab position and filter restoration can be disabled. Complex online restores ask first.

## [v0.6.0](https://github.com/Astral1020/WE-Lite-Manager/releases/tag/v0.6.0) · 2026-12-19

- 「选择目标屏幕」支持跟随窗口、选择已连接的显示器和自定义分辨率。选择保存在 display-target.txt，只影响筛选和预览。目标断开时暂时跟随窗口，Windows 重新编号后可能需要重选。
- 「裁切预览」估算居中铺满时保留的画面。缩略图比例不符时改用示意图，动态分辨率或尺寸未知时不推算裁切。
- 资源筛选支持轻量（非视频且不超过 50 MB）、100 MB 上限、排除视频及最高 1080p 视频。工坊自动跨页补齐。文件大小不能预测实际功耗。
- 在本机管理中可按平均帧率、估算总码率或 H.264 编码筛选视频。只读解析 MP4、M4V 和 MOV 的首个视频轨。无法识别的参数无法匹配对应限制，清除限制后可正常浏览。

- Choose a display to follow the window, target a connected monitor or enter custom dimensions. The setting in display-target.txt affects filtering and previews only. A disconnected target falls back to the window. Reselect if Windows renumbers monitors.
- Crop preview estimates centered fill. A diagram replaces mismatched thumbnails. Dynamic and unknown dimensions do not get a crop estimate.
- Filter by light items (non-video up to 50 MB), size up to 100 MB, non-video or video up to 1080p. Results fill across Workshop pages. File size alone cannot predict power usage.
- Filter local videos by average FPS, estimated overall bitrate or H.264. The app reads the first video track of MP4, M4V and MOV files. Unknown values do not match the corresponding limit. Clear the filter to see all items.

## [v0.5.0](https://github.com/Astral1020/WE-Lite-Manager/releases/tag/v0.5.0) · 2026-12-19

- 在「本地收藏」新建、重命名或删除收藏夹。选中工坊或已导入作品后，点「管理收藏夹」可同时加入多个分组。删除分组会保留收藏和文件。分组保存在本机的 favorite-folders.json。
- 在「本机壁纸」点「检查壁纸更新」。确认后仅提交所有已导入作品的数字 ID 到 Steam，按工坊更新时间和本机 project.json 修改时间估算，复制或编辑文件会影响结果。无法查询的项目标为未知。可打开原作页面核对，不会自动下载或替换。离线模式禁用此查询。

- Create, rename and remove folders in Favorites. Use Manage folders on a Workshop or imported item to file it in multiple folders. Removing a folder keeps favorites and files. Membership stays local in favorite-folders.json.
- Choose Check for updates in the local library. After confirmation, only numeric IDs of all imported items are sent to Steam. The comparison uses the local project.json modification time, so copies and edits can affect results. Unavailable items show as unknown. Review the Workshop page manually. No automatic replacement or downloads. Disabled offline.

## [v0.4.0](https://github.com/Astral1020/WE-Lite-Manager/releases/tag/v0.4.0) · 2026-12-19

- 工坊、收藏及清单支持多选加入串行下载队列。可暂停后续任务、取消、重试并检查磁盘空间。
- 新增基于本地文件增长的进度估算与原创应用图标。
- Queue multiple items from Workshop, Favorites and Lists. Pause after the current item, cancel or retry tasks and check disk space before downloading.
- Added file-based progress estimates and a new application icon.

## [v0.3.0](https://github.com/Astral1020/WE-Lite-Manager/releases/tag/v0.3.0) · 2026-12-19

- 新增首次启动向导与设置中心，可选择打开工坊、本机库或完全离线。支持手动测试工坊连接及检查新版本。
- 可在确认后从 Valve 获取 SteamCMD，首次安装核验 SHA-256 和 Windows 数字签名。
- 壁纸清单支持 JSON 导出、跨设备预览、筛选本机缺少与适配作品，逐项确认下载。
- Added setup, settings, offline mode, manual Workshop connectivity tests and release checks.
- Added optional SteamCMD setup with SHA-256 and Valve signature verification.
- Transfer JSON wallpaper lists between PCs, filter by availability and screen fit, and confirm individual downloads.

## [v0.2.0](https://github.com/Astral1020/WE-Lite-Manager/releases/tag/v0.2.0) · 2026-12-19

- 新增简体中文与英文界面切换，以及深色、浅色和跟随系统三种主题。语言和主题选择会自动保存。
- 采用 [MIT 许可证](LICENSE)，补充 SteamCMD 官方下载指引、签名与哈希核验步骤及平台条款说明。
- Added Simplified Chinese and English interface options, plus Dark, Light and System themes. Preferences persist across sessions.
- Adopted the [MIT License](LICENSE) and documented the official SteamCMD download route, signature and hash checks, and platform terms.

## [v0.1.0](https://github.com/Astral1020/WE-Lite-Manager/releases/tag/v0.1.0) · 2026-12-19

- 首个 Windows x64 版本。支持公开工坊搜索、屏幕适配筛选、自动补页和可选的下一页预加载。
- 支持 SteamCMD 单项下载、本地导入、收藏、重复缓存核验、回收站还原及 Wallpaper Engine 设置。提供中英文使用说明。
- First Windows x64 release with public Workshop search, screen-fit filters, automatic page filling and optional preloading.
- Added individual SteamCMD downloads, local imports, favorites, duplicate cache checks, trash recovery and Wallpaper Engine settings. Included Chinese and English guides.
