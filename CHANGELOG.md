# 版本记录 · Changelog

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
