<div align="center">
  <img src="images/cover.png" width="100%" alt="Dazui Downloader v2.0.0 for Windows">
  <p><a href="../README.md">简体中文</a>　·　<strong>English</strong>　·　<a href="#sites">Supported sites</a>　·　<a href="#edge">Edge extension</a>　·　<a href="#install">Upgrade and migration</a></p>
</div>

**Dazui Downloader** is a Windows desktop video downloader built on [yt-dlp](https://github.com/yt-dlp/yt-dlp). It supports batch downloads, format selection, resumable transfers, history matching and date-based folders. The desktop interface is in Simplified Chinese.

## Download v2.0.0

Windows 10 or 11 x64 with .NET Framework 4.8.

| File | Recommended use |
| --- | --- |
| **[Full offline installer](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/download/v2.0.0/Dazui-Downloader-Offline-Setup.exe)** | First installation. Includes yt-dlp, aria2, FFmpeg, ffprobe and Deno. Setup works offline. |
| [Lightweight installer](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/download/v2.0.0/Dazui-Downloader-Setup.exe) | Upgrades and online setup. Downloads missing core tools. |
| [Portable ZIP](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/download/v2.0.0/Dazui-Downloader-win-x64.zip) | Extract into a writable folder. Run `./setup.ps1` in PowerShell or supply your existing tools. |
| [Edge preview extension](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/download/v2.0.0/Dazui-Downloader-Edge.zip) | Optional companion for the desktop application. Includes the native messaging host and registration script. |

[Release notes and file digests](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/tag/v2.0.0) · [All releases](https://github.com/Brandon-Quentin/Dazui-Downloader/releases) · [Component sources and licensing](THIRD_PARTY.md)

![Dazui 2.0 home screen showing a featured video and the task carousel](images/main.png)

<p align="center"><sub>Actual v2.0.0 interface with public video thumbnails and simulated tasks and transfer rates.</sub></p>

## Download workflow

1. Choose **粘贴链接** or press `Ctrl + V`. Review duplicates and history matches before importing a batch. Use **＋** for manual input or TXT files.
2. Select formats under **下载参数**. Choose **全部开始** to start waiting and paused tasks. Each card also has a separate control.
3. Scroll horizontally over the cards. Hover over a thumbnail to preview it or click to enlarge. Switch to **列表** to select multiple items.
4. **队列** contains unfinished tasks. Completed and skipped tasks appear in **已完成**, newest first.

> [!IMPORTANT]
> **Move original file on reimport** (重复导入时移动原文件) is enabled by default. When a history entry matches a local file, the original moves to the new import date's folder. No copy remains in its previous location. Turn this off on the home screen to keep files in place.

<p align="center"><img src="images/progress.gif" width="624" alt="The car follows progress and the brake pedal breaks on pause"><br><sub>Click the pedal to pause. Resuming depends on the source.</sub></p>

The car's position tracks real progress. Wheel speed, passing road markings and light trails follow the featured task's transfer rate. The car stops when paused or queued. The bottom graph shows total throughput.

![Simulated speeds of 0.5, 10 and 40 MiB/s at the same 42 percent progress](images/speed.gif)

### Batch actions

![List view with a sample selection and bulk controls](images/bulk.png)

- Search by title, host, URL or eight-digit date with `Ctrl + F`. Retry an individual item, all failures, or only failures from the latest run.
- Removing a task from the list retains its files and history. The most recent removal can be undone during the same session.
- To delete local files, select the tasks and choose **删除**. Active tasks must pause for review and remain paused if you cancel. The Recycle Bin is the default. Permanent deletion requires additional confirmation.
- To locate a moved file, use the task menu or import review. The app checks file size and SHA-256.

<p align="center"><img src="images/import.png" width="500" alt="Reviewing new links and existing queue entries"></p>

<a id="sites"></a>
## Supported sites and links

| Source | Previously tested examples |
| --- | --- |
| Bilibili, YouTube, Dailymotion, Niconico, Pornhub | Single video pages with audio |
| TikTok, Weibo, X (Twitter) | Public video posts with audio |
| Twitch | Recorded broadcasts with audio |
| Instagram | Video posts in video-only mode |
| Media URLs | HTTPS files, HLS (M3U8) and DASH (MPD) |

These examples come from earlier project tests. Availability depends on the site, region, permissions and URL validity. See the [yt-dlp site list](https://github.com/yt-dlp/yt-dlp/blob/master/supportedsites.md) for other sources. Only download material you own or have permission to download.

<a id="edge"></a>
## Optional Edge extension

The extension currently supports **Pornhub** video pages and listing cards. It matches copied links to open pages and reuses their titles and thumbnails. If the browser has a small thumbnail, the app can display it while requesting a larger image. Desktop preview remains available without the extension.

1. Extract the [extension ZIP](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/download/v2.0.0/Dazui-Downloader-Edge.zip). Put the entire `浏览器扩展` folder beside `大嘴下载器.exe`.
2. In PowerShell, open the `浏览器扩展` directory and run `powershell -NoProfile -File .\Edge.ps1` to register the native host for your Windows account.
3. Open `edge://extensions/`, enable **Developer mode**, choose **Load unpacked** and select `浏览器扩展\extension`. See [Microsoft's installation guide](https://learn.microsoft.com/en-us/microsoft-edge/extensions/getting-started/extension-sideloading).
4. In the app, enable **复制单条 Pornhub 链接时预取标题和封面** under **设置 → 保存与下载**. Refresh the video page and open the extension popup to check for **已连接**.

Prefetch is off by default. Once enabled, copying a matching link can contact the video page or image server even if you never paste it. The extension does not read clipboard contents or cookies. Unpasted previews remain in memory for up to 90 seconds. The app saves copied previews after successful downloads and clears unfinished previews on exit. Automatic queue insertion is a separate setting.

After moving the software, register the host again and reload the extension. To uninstall, remove the extension in Edge and run `powershell -NoProfile -File .\Edge.ps1 -Remove` in the same folder.

## Formats, covers and concurrency

<p align="center"><img src="images/options.png" width="48%" align="top" alt="Format selection"><img src="images/settings.png" width="48%" align="top" alt="Storage and performance settings"></p>

- Select resolution, frame rate, audio quality, subtitles and container. Resumed tasks keep their original parameters.
- Under **下载参数 → 文件与传输**, enable **嵌入网页封面** for compatible new downloads. Player support varies. Refreshing thumbnails in the completed list only updates the app preview.
- Default video-plus-audio mode checks the audio track. The app uses ffprobe to inspect streams and compare duration and audio information when available.
- Default limits are three tasks and 16 HLS fragments per task. Maximums are six and 32. Adaptive concurrency adjusts subsequent tasks based on speed and retries. Rates reflect newly transferred data over a rolling ten-second window.

## Proxy and login

![Detected Windows proxy](images/connection.png)

New installations follow Windows proxy settings. If **已识别系统代理** appears, no manual setup is needed. Otherwise enable your proxy client's system proxy option, then choose **代理设置与教程 → 跟随系统 → 重新检测**.

For manual setup, use the HTTP or mixed port shown in Clash Verge's port settings, Clash for Windows' General panel, or v2rayN's local mixed listening port settings. Enter the actual number under **手动设置**, save, then pause and resume active tasks. The app does not provide a proxy service.

<p align="center"><img src="images/proxy.png" width="48%" align="top" alt="Proxy guide"><img src="images/network.png" width="48%" align="top" alt="Login settings"></p>

For videos requiring login, use **设置 → 网络与登录** to select Edge, Chrome or Firefox, or import your own Netscape cookie file. Login settings last for the current session. Browser protections may restrict access.

<a id="install"></a>
## Upgrades and migration

Exit the old version and install into its existing folder. Setup backs up the previous executable and preserves the queue, history, settings, tools and partial downloads. The app also checks for updates at startup. In-app updates use the lightweight installer. Install the Edge extension separately.

To migrate, close the app and copy the entire application directory, plus any external download folders. Keep the `数据` directory private. It contains URLs, history and settings.

## Build from source

Use Windows x64, the .NET SDK, .NET Framework 4.8 Developer Pack and PowerShell 7. Run in the repository root.

```powershell
./build.ps1
./setup.ps1
```

The build produces the main executable, lightweight installer and browser extension folder. Run `./build.ps1 -Offline` with the pinned tools available to produce the full offline installer. See [third-party sources](THIRD_PARTY.md) for version details.

[Desktop source](../src/) · [Extension source](../browser/) · [Build script](../build.ps1) · [Offline packaging](../offline.ps1)

## License

Original source code is available under [MIT](../LICENSE). Branding, promotional assets and third-party components have separate terms. See [licensing information](THIRD_PARTY.md) and [third-party notices](NOTICES.md).
