<div align="center">
  <img src="logo.png" width="76" height="76" alt="大嘴下载器标志">
  <h1>大嘴下载器</h1>
  <p><strong>Windows 批量视频下载工具</strong>　·　遥遥领先　·　v1.2.0</p>
  <p>把哔哩哔哩、YouTube 等网站的视频保存到电脑。一次可以粘贴多个网址，不用写命令。</p>
  <p><a href="https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-Setup.exe"><strong>下载 Windows 安装包（推荐）</strong></a>　·　<a href="https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-win-x64.zip">下载便携版 ZIP</a>　·　<a href="#sites">能下载哪些网站的视频？</a></p>
</div>

<a id="quickstart"></a>
## 第一次用，怎么下载视频？

1. **安装软件。** 下载上面的安装包，双击运行，选择安装文件夹。首次安装会联网下载约 130 MB 的组件。
2. **粘贴网址。** 打开视频播放页，复制浏览器地址栏里的网址。回到大嘴下载器，点「粘贴」或按 **Ctrl + V**。一次粘贴多条时，核对列表后点「确认导入」。
3. **开始下载。** 点「全部开始」下载整批视频。只想下载其中几条，勾选后点「开始」。
4. **找到视频。** 下载完成后点「定位」，就能在文件夹里看到这个视频。软件默认按日期保存，例如 `下载/20260506/`。

> **重复粘贴会移动原文件。** 比如 5 月 1 日下载了一个视频，5 月 6 日又粘贴同一网址。默认设置下，软件找到原文件后，会把它从 5 月 1 日的文件夹移到 5 月 6 日的文件夹。旧文件夹里不留副本，也不用重新下载。

适用于 **Windows 10 / 11 64 位**，需要 .NET Framework 4.8。[从旧版升级、使用便携版或换电脑](#install)

![大嘴下载器主界面，左侧可按状态查看任务，右侧可粘贴网址、开始下载或定位文件](main.png)

<p align="center"><sub>图中使用虚构任务和示例网址，速度与进度仅作演示。</sub></p>

<a id="sites"></a>
## 能下载哪些网站的视频？

可以先试试下面这些网站的**单个视频播放页**。想一次下载多个视频，请粘贴多个视频网址，每行一个。

| 视频来源 | 可以粘贴的链接 |
| --- | --- |
| 哔哩哔哩、YouTube、优酷、Vimeo、Dailymotion、Niconico | 单个公开视频的播放页网址 |
| 抖音、TikTok、微博、X（Twitter）、Instagram、Reddit | 含视频的公开帖子或分享链接 |
| Twitch | 已保存的直播回放链接 |
| Pornhub | 单个视频的播放页网址 |
| 视频文件或视频流 | 可直接访问的 HTTP / HTTPS 视频地址、HLS 或 DASH 链接 |

以上网站来自下载组件 yt-dlp 的支持列表，未逐站实测。网站改版、登录要求、地区限制或链接过期，都可能导致下载失败。软件没有内置账号登录、Cookie 导入或 DRM 解密功能。请只下载自己拥有或已获授权的视频。

[查看更多网站](https://github.com/yt-dlp/yt-dlp/blob/master/supportedsites.md) · [YouTube 下载可能需要的额外组件](https://github.com/yt-dlp/yt-dlp/wiki/EJS)

## 常用操作

| 我想…… | 怎么做 |
| --- | --- |
| 复制一个网址就自动加入列表 | 打开「监听剪贴板」，然后复制网址。新任务加入后仍需点「开始」。每次打开软件时，监听默认关闭 |
| 导入已有的网址清单 | 将 TXT 文件拖进窗口，或按 **Ctrl + O** 选择文件。核对新任务、重复网址和要移动的文件，再点「确认导入」 |
| 暂停几条，其他的继续下 | 勾选这几条，点「暂停」。之后点「继续」。能否接着上次的进度下载，取决于视频来源 |
| 找到某天加入的任务 | 按 **Ctrl + F**，输入八位日期，如 `20260506`。也可以搜标题、网站域名或网址 |
| 查看失败原因 | 点击左侧「失败」，再点视频名称查看详情。可以单独点「重试」，也可以点「重试失败」 |
| 清理列表，保留视频 | 点「清除已完成」。下载文件和下载历史都会保留。误操作可点底栏「撤销」，恢复本次运行中最后一次移除的任务 |

**搜索时，工具栏只处理当前分类中的匹配结果。** 勾选后只处理勾选项。切换分类或修改搜索词会取消勾选。按 **Esc** 可取消勾选或清空搜索。

<details>
<summary><strong>查看批量导入时的确认界面</strong></summary>

![批量导入示例，显示哪些网址会新增、哪些已下载、哪些会跳过](import.png)

</details>

## 常见问题

<details>
<summary><strong>视频存在哪？改了文件名还能找回来吗？</strong></summary>

默认按加入任务的日期建文件夹。例如 2026 年 5 月 1 日加入，第二天下载完成，文件仍保存在 `下载/20260501/`。点「更改」可以修改保存位置。

再次粘贴、导入 TXT 或监听剪贴板时，软件都会先查下载历史。已在当天文件夹里的文件保持原位。移动时遇到同名文件会自动加序号。不同分享参数可能让同一视频被识别为不同网址。

原文件不在原处或大小变了，软件会先提示。右键点击已完成的任务，选「找回历史文件」，或在导入时点「找回文件」。软件会在下载目录内比对文件大小和 SHA-256。没有唯一匹配项时，可以手动选择文件。

</details>

<details>
<summary><strong>速度忽高忽低，怎么调整？</strong></summary>

左下角的曲线显示最近 60 秒的总下载速度。速度按最近 10 秒新下载的数据估算，不计入续传前已下载的部分。很短的任务可能来不及显示速度。

默认同时下载 3 个视频，每个 HLS 视频最多使用 16 个分片。遇到持续降速或频繁重试，软件会自动减少后续任务的并发量，稳定后再逐步增加。正在下载的任务不会因此中断。

可以先暂停下载，进入「设置」，试试 1 个任务、8 个分片，再逐步调高，比较一段时间内的平均速度。上限为 6 个任务、每个 HLS 视频 32 个分片。实际速度也受来源网站和网络影响。

![下载设置，包含保存位置、按日期建文件夹、代理和下载速度选项](settings.png)

软件默认直连。需要代理时可填写 HTTP 代理地址，建议保留证书校验。

</details>

<details>
<summary><strong>下载到 100% 后为什么还在处理？</strong></summary>

有些网站将画面和声音分开提供，下载完还需要合并。软件会尽量合并成 MP4，直接下载的文件可能保留原格式。

软件还会检查视频能否读取，并在来源提供相关信息时核对时长和音轨。检查通过后才写入下载历史。文件检查无法保证每一帧都能正常播放。

</details>

<a id="install"></a>
## 如何升级或换电脑？

| 使用场景 | 操作 |
| --- | --- |
| 第一次安装 | 选择 [安装包 EXE](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-Setup.exe)。选择你有写入权限的独立文件夹，安装程序会自动下载并校验组件，无需手动运行脚本 |
| 从旧版升级 | 退出旧版，运行安装包，选择原来放 `大嘴下载器.exe` 的文件夹。队列、历史、设置、工具和未完成的下载都会保留，旧程序会备份到 `历史版本` |
| 使用便携版 | 下载 [便携版 ZIP](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-win-x64.zip) 并完整解压。压缩包不含下载组件。首次使用时，在解压目录中用 PowerShell 7 运行 `./setup.ps1`，也可以按下方说明手动准备组件 |
| 换一台电脑 | 先退出软件，复制整个软件文件夹，包括 `数据`、`工具` 和 `下载`。如果另选了外部下载目录，也要单独复制它 |

队列和历史中保存了原始网址，可能包含访问参数。反馈问题时，请隐去网址、文件名、个人路径和代理信息，避免上传整个软件文件夹。

<details>
<summary><strong>手动准备便携版需要的组件</strong></summary>

在程序旁新建名为 `工具` 的文件夹。将以下四个可执行文件直接放在里面，避免多套一层解压目录。

| 上游发行版 | 需要的文件 | 用途 |
| --- | --- | --- |
| [yt-dlp 2026.08.19](https://github.com/yt-dlp/yt-dlp/releases/tag/2026.08.19) | `yt-dlp.exe` | 解析链接、选择格式、处理 HLS |
| [aria2 1.37.0](https://github.com/aria2/aria2/releases/tag/release-1.37.0) | `aria2c.exe` | HTTP 和 DASH 下载 |
| [FFmpeg 8.1.1 Essentials](https://github.com/GyanD/codexffmpeg/releases/tag/8.1.1) | `ffmpeg.exe`、`ffprobe.exe` | 合并音视频与读取媒体信息 |

这些组件各自遵循上游的许可条款。主程序不会自动更新它们。升级组件前请退出程序并备份旧文件。

部分 YouTube 视频还需要 JavaScript 运行环境。可按 [yt-dlp 的说明](https://github.com/yt-dlp/yt-dlp/wiki/EJS) 准备 Deno，将 `deno.exe` 放到 `工具` 文件夹。

</details>

<a id="build"></a>
<details>
<summary><strong>开发者如何从源码构建？</strong></summary>

准备 64 位 Windows、.NET SDK、.NET Framework 4.8 Developer Pack 和 PowerShell 7。在仓库根目录执行以下命令。

```powershell
./build.ps1
./setup.ps1
```

构建会生成 `大嘴下载器.exe` 和 `Dazui-Downloader-Setup.exe`。Setup 内嵌同一版本的主程序，直接运行即可安装，无需另装 PowerShell 7。

| 源码 | 内容 |
| --- | --- |
| [Main.xaml](Main.xaml) 和 [Main.cs](Main.cs) | 界面与任务调度 |
| [Import.cs](Import.cs) 和 [History.cs](History.cs) | 导入预检、去重、文件找回与归档 |
| [Engine.cs](Engine.cs) 和 [Transfer.cs](Transfer.cs) | 下载进程、流量统计、并发调节与校验 |
| [Setup.cs](Setup.cs) 和 [Setup.xaml](Setup.xaml) | 安装程序 |
| [Brand.xaml](Brand.xaml) 和 [Version.cs](Version.cs) | 图标线稿与版本信息 |

</details>
