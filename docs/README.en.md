<div align="center">
  <img src="images/cover.png" width="100%" alt="Dazui Downloader, a Windows desktop app for yt-dlp, with a live batch download queue">
  <p><a href="../README.md">简体中文</a> · <strong>English</strong> · <a href="#supported-sites">Supported sites</a> · <a href="#upgrades-and-migration">Upgrades</a> · <a href="https://github.com/Brandon-Quentin/Dazui-Downloader/releases">Releases</a></p>
  <sub>v1.9.3 · Windows 10 / 11 x64 · .NET Framework 4.8 · <a href="../LICENSE">MIT</a></sub>
</div>

# Dazui Downloader

**Dazui Downloader** is a Windows desktop video downloader built on [yt-dlp](https://github.com/yt-dlp/yt-dlp). It manages batch downloads, checks audio tracks, resumes interrupted transfers and organizes files by date. The current interface is in Simplified Chinese. The instructions below include the labels you will see.

<p align="center">
  <img src="images/progress.gif" width="100%" alt="A Maextro V800 moves with the download. Clicking Pause breaks the brake pedal at its upper mount and stops the car.">
  <br>
  <sub>v1.9.3 · Hover to preview the cover and click the brake pedal to pause (simulated tasks).</sub>
</p>

## Download

| Windows x64 | Best for | What to expect |
| --- | --- | --- |
| **[Full offline installer](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-Offline-Setup.exe)** | First-time users and offline installation | About 135 MiB. Includes yt-dlp, aria2, FFmpeg, ffprobe and Deno |
| [Lightweight installer](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-Setup.exe) | A reliable internet connection or an existing installation | About 1.2 MiB. Fetches missing core tools during setup |
| [Portable ZIP](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-win-x64.zip) | Manual deployment or reusing existing tools | Extract to a writable directory and run `./setup.ps1` in PowerShell, or supply the tools yourself |

The full installer checks the bundled files against SHA-256 hashes without going online. Downloading videos and checking for updates require internet access. See [component versions and sources](THIRD_PARTY.md).

## First download

1. Run the full installer, choose a writable folder and select **离线安装** (Install offline).
2. Paste video URLs with **Ctrl + V** or import a text file with **Ctrl + O**. Use one URL per line. Review the list and select **确认导入** (Confirm import).
3. Choose **下载参数** (Download options) to set resolution, frame rate, audio quality, subtitles and format. The highest available setting is **最高**.
4. Use **全部开始** (Start all) or select tasks and click **开始** (Start). Open **已完成** (Completed) and choose **定位** (Locate) to find the file.

> **Duplicate imports move the original file by default.** When the history and local file match, the file moves to the new import date's folder. The previous folder retains no copy. Disable **重复导入时移动原文件** on the home screen to leave the original in place and skip the duplicate download.

![Public videos from Bilibili, YouTube, Weibo, Dailymotion and Niconico downloading in Dazui](images/main.png)

<p align="center"><sub>v1.9.3 · Six public videos from Bilibili, YouTube, Weibo, Dailymotion and Niconico. The screenshot shows measured speeds with a per-task limit.</sub></p>

## Supported sites

| Source | Tested link type |
| --- | --- |
| Bilibili, YouTube, Dailymotion, Niconico, Pornhub | Individual video pages with audio |
| TikTok, Weibo, X (Twitter) | Public video posts with audio |
| Twitch | Video on demand (VOD) with audio |
| Instagram | Video posts in video-only mode |
| Direct media | HTTPS video files, HLS (M3U8) and DASH (MPD) |

These examples were tested with public samples. Availability can change with site rules, permissions and expired links. See [yt-dlp's site list](https://github.com/yt-dlp/yt-dlp/blob/master/supportedsites.md) for other sources. Download only content you own or have permission to save.

## Network and sign-in

The area to the right of the link field shows the current connection mode. A green check beside **已识别系统代理** means Windows proxy settings were detected. No further configuration is needed. Detection does not guarantee that a particular site is accessible.

![Connection status showing the system proxy and the setup guide](images/connection.png)

If the site works directly, keep the current settings. If you need a proxy, turn on System Proxy in your proxy client. Open **代理设置与教程** (Proxy guide), choose **跟随系统** (Follow Windows) and click **重新检测** (Detect again). If the status says **待保存**, save the change.

| Client | Where to find the local port |
| --- | --- |
| Clash Verge Rev | Settings → Clash settings → Port settings → Mixed port. Prefer the current running port when shown |
| Clash Verge | Settings → Clash settings → Mixed Port |
| Clash for Windows | General → Port |
| v2rayN | Settings → Parameter settings → Basic settings → Local mixed listening port |

For a local client, choose **手动设置** (Manual) and enter only the actual mixed or HTTP port. Avoid SOCKS-only, controller and remote server ports. Keep the client running. Save and retry, or pause and resume active tasks. Dazui does not provide a proxy service or change Windows settings.

<details open>
<summary><strong>Connection guide</strong></summary>

<p align="center"><img src="images/proxy.png" width="558" alt="Proxy setup and port locations in the desktop app"></p>

</details>

Under **设置 → 网络与登录 → 网站登录状态**, select Edge, Chrome or Firefox to use your own signed-in session for matching HTTPS requests. Browser protection can restrict access. You can also import a Netscape-format cookies file. Both options are off by default and apply only to the current session. Never share cookies, private links or your running data directory.

<p align="center"><img src="images/network.png" width="510" alt="Network and sign-in settings"></p>

## Queue and storage

**全部任务** (All tasks) lists unfinished work. **已完成** (Completed) lists finished and skipped tasks, newest first.

Hover over a thumbnail for a larger preview from the local cache. When site artwork is unavailable, the app can use a video frame. For completed Pornhub tasks, use **更新封面** (Refresh covers) or right-click selected items to replace older low-resolution covers without downloading the videos again.

The Maextro V800 follows download progress. Hover over Pause to bring the shoe to the brake pedal. A click sends the pause request immediately and plays a 1.6-second animation of the pedal breaking away from its upper mount. Select Play to resume. Animations are disabled when Windows animations are off or high contrast is on.

- **Import and filter.** Preview duplicates and invalid links before adding tasks. Search by title, domain, URL or date with **Ctrl + F**. Batch actions respect the selected tasks and current filter.
- **Pause and resume.** Control tasks individually or in groups. Resume support depends on the source. The default is three simultaneous tasks and up to 16 HLS fragments per task. The limits are six tasks and 32 fragments. Adaptive mode can reduce concurrency when transfers slow down.
- **Verify media.** FFmpeg can merge separate streams into MP4. Direct files may keep their original format. ffprobe checks video streams, expected audio and duration before the task is added to history.
- **Find files.** New downloads are stored under `下载/YYYYMMDD/` using the import date. If a previous file is missing or changed, use **找回历史文件** to search by file size and SHA-256.
- **Remove or delete.** Removing a task from the list preserves files and history. File deletion previews affected files and defaults to the Recycle Bin. Permanent deletion requires separate confirmation.

<details open>
<summary><strong>Download settings, queue and file controls</strong></summary>

<img src="images/settings.png" width="48%" alt="Download settings" align="top"> <img src="images/options.png" width="48%" alt="Resolution, frame rate and format options" align="top">

![Import preview with public video links](images/import.png)

![Multiple tasks selected](images/bulk.png)

<p align="center"><sub>v1.9.3 · All six downloads completed. The newest appears first, with three items selected for bulk actions.</sub></p>

<p align="center"><img src="images/delete.png" width="558" alt="Review file count, total size and Recycle Bin selection before deleting"></p>

</details>

## Upgrades and migration

Dazui checks GitHub for a newer stable release at startup. It waits for confirmation before downloading or installing an update. Open **检查更新** at the top right to check again.

- **软件内更新** downloads the installer and checks its size, SHA-256 and version. Pause active tasks before choosing **重启并安装** (Restart and install).
- **前往 GitHub** opens the [latest release](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest). When upgrading from v1.6.x or earlier, exit the old version and run the installer in the existing directory.
- Upgrades retain the queue, history, settings, existing tools and partial downloads. The previous executable is backed up in `历史版本`. To migrate, exit the app and copy the whole directory. Move external download folders separately.

## Build

Use Windows x64, the .NET SDK, the .NET Framework 4.8 Developer Pack and PowerShell 7. From the repository root, run the following commands.

```powershell
./build.ps1
./setup.ps1
./build.ps1 -Offline
```

The first command builds the desktop app and lightweight installer. The second prepares the four core tools. The optional third command builds `Dazui-Downloader-Offline-Setup.exe` using pinned versions. It fetches and verifies Deno if absent. To build without network access, supply all five verified binaries via `-Tools`.

## License

Original source code is available under the [MIT License](../LICENSE). Brand names, logo, icons, promotional artwork and third-party materials are outside the source code grant. See [third-party sources](THIRD_PARTY.md) and [license notices](NOTICES.md).
