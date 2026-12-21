<img src="assets/logo.png" width="88" height="88" alt="WE Lite Manager">

# WE Lite Manager

[简体中文](README.md) · English · [Download for Windows x64](https://github.com/Astral1020/WE-Lite-Manager/releases/latest)

Browse Wallpaper Engine's public Steam Workshop, find wallpapers that fit your monitor, and download individual items with SteamCMD. You can build a separate library on each PC without changing your Steam subscriptions.

Choose **English** in the bottom-right language menu. The Chinese UI labels are included below for reference.

> Online browsing contacts the Workshop. Review the [license and platform terms](#license-and-platform-terms) before running it.

[Illustrated guide](docs/en/guide.md) · [Watch demo](docs/en/demo.gif) · [Data and release review](docs/review.md) · [Troubleshooting](TROUBLESHOOTING.md)

![WE Lite Manager · 1.1](docs/en/main.png)

## v1.1.0 · Wallpaper safety

Type estimates are low for video, moderate for scenes, high for web and unknown for missing metadata. Applications remain unsupported. Workshop tags can be inaccurate. A rating is independent of scan results.

- Choose **Low risk only** or **Hide high risk** in Workshop. **Settings → Security** can block web downloads and imports. With this option on, Steam receives the item ID for a type check. Unverified downloads stop. The local project type is checked again before import.
- **Compatible** (default) asks per item only if antivirus cannot start. The default answer is No. **Strict** requires a successful scan. **File checks only** requires confirmation and disables automatic antivirus for future imports.
- Auto tries an active ESET command-line scanner or Microsoft Defender. Windows Security registration alone does not imply scanner support. For other products, select a trusted EXE for this session. Use a separate `{folder}` argument. The program must wait for completion and return 0 only when clean. See the [ESET](https://help.eset.com/ees/11/en-US/advanced_cmd.html) and [Microsoft](https://learn.microsoft.com/en-us/defender-endpoint/command-line-arguments-microsoft-defender-antivirus) references.
- Downloads, updates, cache imports, archive restores and rollbacks check for prohibited extensions, links and changes in file contents during inspection. Once started, a timeout, interruption or nonzero exit code blocks the import. Files may remain in cache. Real-time protection may act independently.
- Rescan from Details or use **Library → Batch scan** for selected or all items. Manual scans always require antivirus. The latest 500 records are local and can be cleared. Results cannot cover later changes or remote content loaded by a web wallpaper. Only apply trusted items.

## v1.0.0

- Responsive navigation, card slider, empty states and keyboard controls. Use Ctrl+F, Ctrl+1/2/3, arrow keys, Enter and Ctrl+wheel.
- Local recovery snapshots cover favorites and groups, presets, blocks and pending jobs. Recovery asks first and preserves damaged originals. Browse snapshots exclude visits and the last search.
- Added a per-monitor DPI manifest, stricter remote preview checks and illustrated bilingual guides with an original demo. Windows 10 and mixed-DPI hardware remain unverified.

<details>
<summary>Earlier features</summary>

## v0.9.0

- Opt into a daily startup check for GitHub releases in Settings. Disabled by default and skipped offline. A notice links to the release page without installing anything.
- Preview, copy or save an allowlisted report under Settings → Diagnostics. Review before sharing. See [Troubleshooting](TROUBLESHOOTING.md).
- Close the app and create an empty bin/portable.flag to use bin/Data. Keep this directory private, including SteamCMD sessions. Remove the flag to switch back. No files are moved. Data & backups transfers language, theme, card size and ranking preferences on next launch. It excludes accounts, favorites, history, jobs, paths and wallpapers.
- Added [language packs](languages/README.md) with a partial Spanish example. Windows offline build, tests, packaging and manual release automation are documented in [BUILD.md](BUILD.md).

## v0.8.0

- Pending and failed downloads persist in queue.json. Choose Resume queue after restart. Files may download again. To exit early, pause and wait for the current task to finish. A new SteamCMD log indication of network failure triggers one retry after four seconds. Resolve login, permission and ambiguous errors manually. Keep task IDs, titles, sizes and flags private.
- In Library, select an unused imported item and choose Update to download again. The previous version is saved under projects/.we-lite-versions. Roll back swaps the latest backup with the current version. Review interrupted updates before retrying individually. Backups consume additional space and are retained.
- Library → Storage shows usage and finds exact duplicates by folder structure and SHA-256 without deleting them. The 128 MB thumbnail cache evicts oldest entries first and can be adjusted or disabled. Choose a local folder for verified WE-Lite-Archive copies. Originals remain in place. Request playback from a trusted archive or restore it without overwriting existing IDs. Default imports still use the original library.

## v0.7.0

- Double-click a card to enlarge its preview and use arrow keys within the page. Resize cards with the slider. Opt into animated Workshop GIF previews under Ranking. Static, unsupported or oversized previews may use thumbnails. No wallpaper download is needed.
- Hover over a score for its breakdown. Adjust the weights for aspect ratio, resolution, retained area, file size and community rating. Optionally rank the current page. Unknown factors receive 50 points and fully unknown items are unscored. File size measures storage only.
- Browse tools includes presets and Workshop blocks for items, available creator IDs and keywords. The last 100 visited titles and IDs are stored locally in browse.json by default. Clear or disable history at any time. Same-tab position and filter restoration can be disabled. Complex online restores ask first.

## v0.6.0

- Choose a display to follow the window, target a connected monitor or enter custom dimensions. The setting in display-target.txt affects filtering and previews only. A disconnected target falls back to the window. Reselect if Windows renumbers monitors.
- Crop preview estimates centered fill. A diagram replaces mismatched thumbnails. Dynamic and unknown dimensions do not get a crop estimate.
- Filter by light items (non-video up to 50 MB), size up to 100 MB, non-video or video up to 1080p. Results fill across Workshop pages. File size alone cannot predict power usage.
- Filter local videos by average FPS, estimated overall bitrate or H.264. The app reads the first video track of MP4, M4V and MOV files. Unknown values do not match the corresponding limit. Clear the filter to see all items.

## v0.5.0

- Create, rename and remove folders in Favorites. Use Manage folders on a Workshop or imported item to file it in multiple folders. Removing a folder keeps favorites and files. Membership stays local in favorite-folders.json.
- Choose Check for updates in the local library. After confirmation, only numeric IDs of all imported items are sent to Steam. The comparison uses the local project.json modification time, so copies and edits can affect results. Unavailable items show as unknown. Review the Workshop page manually. No automatic replacement or downloads. Disabled offline.

</details>

## Quick start

1. On [Releases](https://github.com/Astral1020/WE-Lite-Manager/releases/latest), open **Assets** and download the file ending in `-win-x64.zip`. Extract the whole archive to a short path on Windows x64 with .NET Framework 4.8.
2. Run `bin\WE-Lite.exe`. Choose your startup mode. To import and apply wallpapers, open **WE 设置** (WE settings) and check or select your existing Wallpaper Engine installation.
3. For downloads, choose **Settings → Set up SteamCMD** or follow the manual steps below. Neither SteamCMD nor Wallpaper Engine is bundled.

## First launch and settings

On first launch, choose **Start in Workshop** for online browsing, **Start in Library** to open local items first, or **Offline only** to disable online search, remote thumbnails, downloads and update checks. **Offline for now** lasts for this session only. To reconnect, select either of the first two options in Settings and save.

- In **Settings** you can check your WE installation, manage the login name, configure the Workshop proxy, test connectivity and check the latest GitHub release on demand. Updates are never installed automatically. The startup choice is stored in `startup.txt` in the app data folder.
- **Set up SteamCMD** checks for `SteamCMD\steamcmd.exe` alongside `bin` first. If absent, it uses the Valve download URL below. **Verify and install** checks the original hash and Valve signature before installation. A failed check stops installation. Existing copies are left alone. Setup does not sign you in.

## Downloads

Check the top-right corner of cards in Workshop or Favorites and choose **Queue selected** at the bottom left. Changing pages or filters clears the current selection but keeps queued jobs. Single items, Workshop links, IDs and lists share this queue.

- **Confirm and import.** Review the items, count and known size before confirming the batch. SteamCMD processes one item at a time. The manager skips duplicates and imported items and checks free space on both the download and library drives before each task. Unknown sizes limit these checks.
- **Track progress.** Open **Downloads** at the bottom left. Percentages, file growth rates and remaining times are estimates based on local files. Preallocation, stalled writes and missing sizes can make estimates unavailable. Success requires SteamCMD to exit successfully, file checks to pass and the item to import.
- **Pause or cancel.** Pause after the current task or cancel waiting items. Canceling an active task stops its SteamCMD process and may leave partial files. The next task continues. Import and verification cannot be interrupted.
- **Recover.** Three consecutive failures pause pending tasks. Check your account, storage and connectivity, then resume or retry failed items. Retries may download the files again. Closing the panel keeps jobs running. Clearing history does not delete files. Pending and failed tasks are saved in queue.json. Completed and canceled entries are session-only.

## Transfer wallpaper lists between PCs

1. Open **Lists** and choose **Imported**, **Favorites** or **Combine both**. Check individual items or click **Select matches**, then **Export selected**.
2. Copy the JSON file to the other PC and choose **Open JSON**. Filter by **Missing only** or **Fits my screen** and review estimated storage. Changing filters clears the selection.
3. Check the IDs and original pages. Download an individual item or check several and choose **Queue missing**. Opening a list previews it without changing favorites, downloading files or subscribing.

Version 1 lists allow up to 1,000 items and 2 MiB. They include IDs, titles, tags and sizes, without wallpaper assets, account or local folder fields. Review titles and tags for private information before sharing. Unknown sizes or dimensions can affect estimates.

## Language and theme

Use the two menus at the bottom right to select **简体中文** or **English**, and **Dark**, **Light** or **System**. The first launch uses Simplified Chinese and Dark. System follows the Windows app color mode without changing Windows settings.

Switching languages retains your search and filter choices and reloads the first page. Wallpaper titles, descriptions and external programs keep their original language. Preferences are saved in `%LOCALAPPDATA%\WE Lite Manager\appearance.txt`.

## Get SteamCMD from Valve

SteamCMD is Valve's command-line Steam client. You only need it to download items. Use an account that owns Wallpaper Engine and has permission to access the item.

1. **Start with Valve's documentation.** Open the [SteamCMD page on Valve Developer Community](https://developer.valvesoftware.com/wiki/SteamCMD) and find the Windows ZIP in the download section. You can also follow **SteamCMD page** under **Running** in the [Steamworks documentation](https://partner.steamgames.com/doc/sdk/uploading/distributing_gs?l=english). No server setup is required.
2. **Check the address.** The [direct Windows ZIP link](https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip) uses `steamcdn-a.akamaihd.net/client/installer/steamcmd.zip`. This file delivery URL may start a download immediately. You don't need a Steam password or Steam Guard code to get the ZIP. If anything looks unfamiliar, check the link through Valve's documentation.
3. **Extract and verify.** Place the original `steamcmd.exe` in the `SteamCMD` folder alongside `bin`. Before running or updating it, open PowerShell in the folder containing `bin` and run these read-only checks.

~~~powershell
$file = '.\SteamCMD\steamcmd.exe'
Get-AuthenticodeSignature -LiteralPath $file |
    Select-Object Status, @{Name='Signer'; Expression={$_.SignerCertificate.Subject}}
Get-FileHash -LiteralPath $file -Algorithm SHA256
~~~

Look for `Valid` under Status and Valve as the signer. You can also right-click the executable and open **Properties → Digital Signatures → Details**. The SHA-256 below is pinned in [SteamBootstrap.cs](https://github.com/Astral1020/WE-Lite-Manager/blob/v1.0.0/SteamBootstrap.cs) for v1.0.0. It applies to the extracted **steamcmd.exe** before its first update, not the ZIP.

```text
FC103A323D70CAAAC475AE1CFCACFD8EEC4C6B1E130005C4793F2013B4B019F8
```

If the signature is invalid, the publisher differs or the hash doesn't match, stop and check the source and version. Valve may update the installer. Don't bypass the check. The manager checks the original hash and Valve signature before copying it to `%LOCALAPPDATA%\WE Lite Manager\SteamCMD`. It reuses an existing copy, which SteamCMD updates itself. Use the PowerShell steps above for independent verification.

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

Keep `%LOCALAPPDATA%\WE Lite Manager` private. It can contain favorites, preferences, SteamCMD session data, logs and downloaded files. The manager checks the initial SteamCMD executable against the SHA-256 value in `SteamBootstrap.cs` before copying it there. Valve supplies later updates.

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

Only download content you trust. Import checks reject some executable files and links but cannot guarantee third-party content is safe. Dependencies, collections, private subscriptions and automatic wallpaper updates are unsupported. Steam page changes can break search. Automated tests do not sign into Steam, download real Workshop items or change your desktop.

## License and platform terms

WE Lite Manager is an independent community project unaffiliated with Valve or the developers of Wallpaper Engine. The [MIT License](LICENSE) covers this project's original code, documentation and synthetic fixtures. Keep the copyright and permission notices with copies or substantial portions. Steam, SteamCMD, Wallpaper Engine, trademarks and Workshop items belong to their respective owners. The license grants no rights to third-party content.

- **Automation.** [Section 4 of the Steam Subscriber Agreement](https://store.steampowered.com/subscriber_agreement/?l=english) restricts automated interactions. Violations may result in account or subscription restrictions or termination. Starting in Workshop queries the public Workshop and fetches additional result pages even when preloading is off. It invokes SteamCMD after download confirmation. The project has no specific authorization for these workflows. If you cannot confirm your use is permitted, avoid these features.
- **Content and backups.** Follow sections 2 and 6 of the agreement and the [Wallpaper Engine Workshop Addendum](https://store.steampowered.com/eula/431960_eula_0). Download and back up only content you have permission to use. Obtain permission before republishing wallpapers, previews or caches. The official guides cover [disabling Steam integration](https://help.wallpaperengine.io/en/steam/ingame.html) and [personal backups](https://help.wallpaperengine.io/en/steam/backup.html). These settings grant no additional rights.
- **Privacy.** The Steam login name is passed to SteamCMD as a command-line argument and may be visible in local process viewers. Redact account names, personal paths and other private details from logs and screenshots before reporting issues.
