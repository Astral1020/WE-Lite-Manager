# Pick a wallpaper for a laptop

[中文](../zh/guide.md) · [Home](../../README.en.md) · [Watch the demo](demo.gif)

Extract the complete [Windows x64 release](https://github.com/Astral1020/WE-Lite-Manager/releases/latest) into a writable directory. Start `bin/WE-Lite.exe`. Choose **Offline only** to browse installed items. Before using online features, review the Steam platform terms in the README.

## 1　Choose a display

Press **Ctrl+F** in Workshop to search or paste a Workshop link. Choose a connected display, follow the window or enter custom dimensions. This example uses a 2880×1800 laptop.

![Workshop with twelve original sample cards](main.png)

## 2　Narrow the results

Choose the fit filter for your screen. To save disk space, select **Light ≤ 50 MB**. The screenshot shows the resource filter alone, matching eight of twelve samples. Hover over a score to inspect its factors. Use **Ranking** to adjust weights and sort the current page. File size cannot predict power consumption.

![Eight items matching the size and type limits](filtered.png)

## 3　Check the crop

Select a wallpaper and open **Crop preview**. Centering a 3840×2160 image on this screen trims about 5% from each side. Actual framing depends on the wallpaper settings.

![Centered fill on a 16 to 10 monitor](crop.png)

## 4　Download and recover

Select your own Wallpaper Engine folder and set up SteamCMD in Settings. Confirm the download and enter passwords or Steam Guard codes only in the SteamCMD window. Open Library to apply, archive or remove items. Switch away from an active wallpaper or screen saver before updating or rolling back. Resume interrupted jobs in Downloads. Confirm updates individually.

| Action | Shortcut |
| --- | --- |
| Workshop, Library, Favorites | Ctrl+1, Ctrl+2, Ctrl+3 |
| Move from search to the selected card | ↓ |
| Move between cards, open preview | Arrow keys, Enter |
| Previous, next, close preview | ←, →, Esc |
| Resize cards over the results grid | Ctrl + mouse wheel |

To upgrade, exit the old app and extract the new archive to a fresh folder. Standard mode reuses local data. Portable users should back up the entire old `bin/Data` directory, then copy it and `portable.flag` into the new `bin` directory. Keep that directory private. [Data review](../review.md) · [Troubleshooting](../../TROUBLESHOOTING.md)

The actual UI is shown with synthetic titles, artwork and IDs. These are illustrative samples.
