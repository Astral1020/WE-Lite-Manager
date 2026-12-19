# WE Lite Manager

[简体中文](README.md) · English · [Download for Windows x64](https://github.com/Astral1020/WE-Lite-Manager/releases/latest)

Browse Wallpaper Engine's public Steam Workshop, find wallpapers that fit your monitor, and download individual items with SteamCMD. You can build a separate library on each PC without changing your Steam subscriptions.

The app interface is in Simplified Chinese. The instructions below include the Chinese labels you'll see on screen.

## Quick start

1. On [Releases](https://github.com/Astral1020/WE-Lite-Manager/releases/latest), open **Assets** and download the file ending in `-win-x64.zip`. Extract the whole archive to a short path on Windows x64 with .NET Framework 4.8.
2. Run `bin\WE-Lite.exe`. You can browse immediately. To import and apply wallpapers, open **WE 设置** (WE settings) and check or select your existing Wallpaper Engine installation.
3. To download items, extract [Valve's SteamCMD](https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip) into the `SteamCMD` folder next to `bin`. Check that the file is at `SteamCMD\steamcmd.exe`. The release includes neither SteamCMD nor Wallpaper Engine.

The default installation folder is `%LOCALAPPDATA%\Programs\Wallpaper Engine`. Imported wallpapers go into `projects\backup` under the selected installation.

## Download your first wallpaper

1. Open **创意工坊** (Workshop), enter a keyword, select filters and click **应用筛选** (Apply filters). You can also paste a Workshop URL or numeric item ID into the search box.
2. Choose a trusted item, preferably a small scene with no dependencies. Click **下载到本机** (Download) and enter the Steam login name of an account that owns Wallpaper Engine. Confirm the download.
3. SteamCMD updates and signs in through a separate window. Enter your password and Steam Guard code only there. If SteamCMD exits after its first update, start the download again. Signing in may affect other Steam sessions.
4. Check **本机壁纸** (Local wallpapers). With Wallpaper Engine running, select **应用到桌面** (Apply to desktop). Reopen the Wallpaper Engine browser if its list hasn't refreshed.

The manager requests one `workshop_download_item` at a time. It does not call `app_update`, subscribe to items or read your private subscriptions. Favorites are local.

## Screen fit and paging

The gallery shows the physical resolution and aspect ratio of the monitor containing the window. Choose **适合我的屏幕** (Fits my screen) to filter existing results. Start with **所有分辨率** (All resolutions) in the sidebar because both filters apply together.

Fit estimates assume the wallpaper fills the display while preserving its aspect ratio. The details panel shows the size source, cropping on each side and required enlargement.

| Rating | Criteria |
| --- | --- |
| Perfect | At most 0.1% total cropping and no enlargement |
| Recommended | At most 12% total cropping and 15% enlargement, excluding perfect matches |
| Dynamic | The creator tagged the item for dynamic resolution |
| Unknown | The manager couldn't determine dimensions |

The screen filter includes perfect, recommended and dynamic items. For local scenes, the app prefers canvas dimensions, including supported PKGV0025 scene packages. It can also use Workshop tags or a single resolution in the title. Composition depends on the creator's settings and Wallpaper Engine alignment.

Online searches skip duplicate IDs and fetch more Workshop pages until 30 matching items are available or results run out. Size limits, exclusions and hiding imported items all count. Extra matches carry over. Changing displays or fit criteria reuses loaded results. Local, favorite and cached lists are filtered before pagination.

**预加载下一页** (Preload next page) starts off each session. Enable it to prepare up to 30 more matches and their static thumbnails in the background. It never downloads wallpaper files. **已就绪** means the previews are ready. Turning it off stops new requests and keeps loaded results. Changing pages, filters or searches cancels the previous task.

## Local library and cache

Under **本机壁纸**, switch between imported, built-in, user-created, cached and trashed items. Search by title, tag or ID and sort by modified time, size or name. Use **重新扫描** (Rescan) after adding files manually.

- Open an item's folder from the details panel. Check the boxes on cards for bulk actions. Changing pages or filters clears the selection. Built-in, user-created and non-numeric folders are protected.
- Deleting moves items to the manager's trash. Open **查看范围 → 回收站** to restore or permanently delete them. Trash occupies disk space until emptied. Restores never overwrite an existing folder. Change an active wallpaper or screensaver before deleting it. Usage indicators come from configuration files and may lag behind.
- **缓存管理** (Cache manager) shows SteamCMD downloads, verified duplicates, browsing data and trash. Verified duplicates are part of the download total. An ID match alone does not establish identical content. After confirmation, cleanup compares the directory structure and file hashes again before deleting duplicates. Cache-only items can be imported or moved to trash.
- Imports move files directly on the same drive. Across drives, the app copies and verifies every file with SHA-256 before removing the downloaded copy. Existing wallpapers are never overwritten. Older `previous-` folders are excluded from cache totals and cleanup. Each library or data folder keeps its own `.we-lite-trash`.

## Wallpaper Engine settings

**WE 设置** checks program files, version, running processes, the wallpaper folder and known Steam installation records. It remembers a selected folder and can create a missing import directory.

For standalone use, enable or repair the `nosteam.txt` markers. Restoring Steam integration renames empty markers as backups and protects nonempty files. Fully exit and restart Wallpaper Engine after a change. These controls neither install Wallpaper Engine nor change Steam's subscription downloads.

## Accounts, privacy and connectivity

Set or clear your login name at the bottom right. If you haven't set one, the manager asks before downloading. It lasts for the session unless you opt to remember it. Remembered names are stored as plain text in `steam-login.txt`. Clearing the name leaves SteamCMD sessions intact.

Keep `%LOCALAPPDATA%\WE Lite Manager` private. It can contain favorites, preferences, SteamCMD session data, logs and downloaded files. The manager checks the initial SteamCMD executable against the SHA-256 value in `Workshop.cs` before copying it there. Valve supplies later updates.

Public search uses no SteamCMD session. Choose Everyone, Questionable or Mature and apply the filter. Some ratings may return no public results. The manager checks both request tags and returned items.

If Steam Community is unreachable, check your connection and click **重新连接** (Reconnect). Leave the proxy blank for system settings or enter an HTTP proxy address and port for this session only. Do not include credentials.

If the first page fails, the app searches up to 600 recently cached items in `browse-cache.json` by title, description, ID and tags. Previews still require a connection. Clear this file from **缓存管理**. If a later request fails, use **继续** (Resume) to keep searching from the current results.

## Build and test

From the source directory in PowerShell on Windows x64 with .NET Framework 4.8 and WPF, run the following commands.

```powershell
./build.ps1
Start-Process .\bin\WE-Lite.exe -ArgumentList '--check-search' -Wait
Start-Process .\bin\WE-Lite.exe -ArgumentList '--test' -Wait
```

The search check uses three synthetic records in `tests/fixtures/workshop.html` to test parsing, caching and age filters, then attempts a public search. See `bin/search-test.log`. The general test reads public listings and previews, scans local wallpapers and tests imports and overwrite protection in temporary folders. It writes `test.log` and `bin/layout.png`. Use a short checkout path to avoid legacy Windows path limits.

## Limitations

Only download content you trust. Import checks reject some executable files and links but cannot guarantee third-party content is safe. Dependencies, collections, private subscriptions, batch downloads and automatic wallpaper updates are unsupported. Steam page changes can break search. Automated tests do not sign into Steam, download real Workshop items or change your desktop.
