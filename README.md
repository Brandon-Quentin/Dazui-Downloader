<div align="center">
  <img src="logo.png" width="76" height="76" alt="大嘴下载器标志">
  <h1>大嘴下载器</h1>
  <p><strong>基于 yt-dlp 的 Windows 在线视频下载器</strong></p>
  <p>批量下载　·　音轨检查　·　断点续传　·　历史去重　·　按日期归档</p>
  <p>
    <a href="https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-Setup.exe"><strong>Windows 安装包</strong></a>　·　<a href="https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-win-x64.zip">便携版 ZIP</a>　·　<a href="#sites">网站实测</a>　·　<a href="#install">升级与迁移</a>
  </p>
  <sub>遥遥领先　·　v1.4.0　·　Windows 10 / 11 x64　·　.NET Framework 4.8</sub>
</div>

<a id="quickstart"></a>
## 快速开始

1. **安装**　运行 [Windows 安装包](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-Setup.exe)，选择可写的独立目录。首次安装需联网下载并校验约 130 MB 的组件。
2. **导入**　按 **Ctrl + V** 粘贴视频链接，或拖入 TXT 文件。批量导入时每行一个链接，核对列表后选择「确认导入」。
3. **下载**　选择「全部开始」，或勾选指定任务后选择「开始」。
4. **定位**　下载完成后，选择任务右侧的「定位」查看文件。默认保存至 `下载/YYYYMMDD/`，日期以任务加入时间为准。

> **重复导入时移动原文件**　首页开关默认开启。命中本地历史文件时，原文件移到本次导入日期的目录，原目录不保留副本。关闭后保留原位并跳过重复下载。

![大嘴下载器主界面，包含任务筛选、批量操作、下载进度与速度曲线](main.png)

<p align="center"><sub>界面预览使用虚构任务、示例域名及模拟下载数据。</sub></p>

<a id="sites"></a>
## 网站实测与支持范围

**v1.4.0 · 2026-12-21**　用默认音视频模式测试 35 条公开链接，其中 15 条通过，3 条因无音轨提前停止，未登录网站。通过表示样本已下载到本地，音视频流和时长通过校验，且 FFmpeg 可完整解码。每个结果只代表本次测试的链接与网络环境。

| 实测状态 | 网站或链接类型 | 结果 |
| --- | --- | --- |
| 通过 | 哔哩哔哩、YouTube | 各 2 条成功，另有 1 条 YouTube 视频不可用 |
| 通过 | TikTok、微博、X（Twitter）、Twitch 回放、Pornhub | 各 1 条成功 |
| 部分通过 | Dailymotion、Niconico | 各 1 条成功，另各有 1 条链接失效或受地区限制 |
| 通过 | HTTPS 视频文件、HLS、DASH | 4 条成功，其中 DASH 重试后完成 |
| 音轨受限 | Instagram | 3 条缺少音轨，下载前停止。切换「仅视频」复测其中 1 条成功，另有 1 条未返回媒体 |
| 未通过 | 抖音、Reddit | 各 2 条分别提示需要有效 Cookie 或账号验证 |
| 未通过 | 优酷、Vimeo | 优酷 3 条限制播放。Vimeo 6 条涉及登录、授权、格式或 DRM 限制 |

**理论支持，尚未实测**　其他来源可查阅 [yt-dlp 站点列表](https://github.com/yt-dlp/yt-dlp/blob/master/supportedsites.md)。上游提供解析器不代表本软件已验证。当前版本面向单个视频页面，播放列表、实时直播和付费内容不在本次测试范围内。仅下载自有或已获授权的内容。

## 登录状态与音轨检查

| 功能 | 使用方式 |
| --- | --- |
| 导入 Cookie | 在「设置 → 网站登录状态」选择本人导出的 Netscape 格式 `cookies.txt`，保存设置。选择「清除」并保存可停用 |
| 音轨检查 | 「视频和音频」模式在选流时排除明确无声的格式。音轨信息未知时，下载完成后再核验。仅需画面可在「下载参数 → 下载内容」选择「仅视频」，再重试未开始传输的任务 |
| 失败诊断 | 任务列表显示中文原因。点击视频信息查看建议，区分登录验证、地区限制、链接失效、网络故障、格式及权限问题 |

> Cookie 默认关闭，仅在本次运行中生效。仅对上表中匹配域名的站点启用，使用 HTTPS 并保持证书校验开启。原文件不改写，登录信息不写入配置和队列。任务期间会在数据目录生成站点临时文件，任务结束时清理。请勿共享 Cookie 文件或运行中的数据目录。
>
> 本次使用模拟 Cookie 验证导入、隔离和清除，未验证真实登录后的站点可用性。导入 Cookie 不保证解除访问限制。软件不提供 DRM 解密功能。

<details>
<summary><strong>查看下载设置与音轨选项</strong></summary>

<img src="settings.png" width="48%" align="top" alt="下载设置和登录状态"> <img src="options.png" width="48%" align="top" alt="音轨检查与字幕参数">

</details>


## 任务管理

| 功能 | 操作说明 |
| --- | --- |
| 批量导入 | 按 **Ctrl + O** 选择一个或多个 TXT 文件。导入前可核对新增、重复、已下载和无效链接 |
| 剪贴板监听 | 启用「监听剪贴板」后，新复制的链接自动加入队列，下载需手动开始。每次启动默认关闭 |
| 暂停与续传 | 支持单项或批量暂停、继续下载。断点续传取决于视频来源 |
| 搜索与筛选 | 按 **Ctrl + F** 搜索标题、域名、网址或八位日期，如 `20260506`。侧栏可按任务状态筛选 |
| 失败重试 | 在「失败」分类中选择任务查看错误详情，支持单项重试或批量重试 |
| 清理与撤销 | 「清除已完成」保留视频文件和下载历史。「撤销」可恢复本次运行中最近一次移除的任务 |

搜索时，批量操作仅作用于当前分类的匹配项。勾选任务后，操作范围限于所选项。切换分类或修改搜索词会取消勾选。

<details>
<summary><strong>批量导入预览</strong></summary>

![导入预检，按处理方式标记各条链接](import.png)

</details>

## 下载与归档

<details>
<summary><strong>日期归档与历史文件找回</strong></summary>

默认按任务加入日期归档。5 月 1 日加入的任务，即使次日完成，文件仍保存在 5 月 1 日的目录。5 月 6 日再次导入同一链接并匹配成功后，原文件会移至 5 月 6 日的目录。

粘贴链接、导入 TXT 和剪贴板监听均会查询下载历史。目标目录已有同一文件时保持原位，遇到其他同名文件时自动添加序号。不同的分享参数可能影响匹配。

原文件缺失或大小变化时，软件会暂停移动并提示。右键选择「找回历史文件」，或在导入预检中选择「找回文件」。软件会在下载目录中比对文件大小和 SHA-256，无法确定唯一匹配项时可手动选择。

</details>

<details>
<summary><strong>下载速度与并发设置</strong></summary>

侧栏显示最近 60 秒的总下载速度曲线。速度按最近 10 秒新增的下载数据估算，排除续传前已下载的部分。

| 设置 | 默认值 | 上限 |
| --- | --- | --- |
| 并行任务数 | 3 | 6 |
| 单个 HLS 任务的并发分片数 | 16 | 32 |

自适应并发默认开启。持续降速或频繁重试时，软件会减少后续任务的并发量，速度稳定后逐步恢复。调整不会中断正在下载的任务。

暂停下载后可在「设置」中调整参数。建议从单任务、8 个分片开始，逐步提高并发量并比较持续下载速度。软件默认直连，支持 HTTP 代理。

</details>

<details>
<summary><strong>音视频合并与文件校验</strong></summary>

可选择分辨率、帧率和源音轨音质，三者均提供「最高」选项。暂停续传的任务沿用原参数。

音视频分离时，软件调用 FFmpeg 尝试合并为 MP4。直接下载的文件可能保留原格式。

下载完成后，软件使用 ffprobe 检查视频流，并根据来源提供的信息核对时长和音轨。校验通过后才写入下载历史。该检查不能保证每一帧均可解码。

</details>

<a id="install"></a>
## 升级与迁移

| 场景 | 操作说明 |
| --- | --- |
| 原目录升级 | 退出旧版，运行安装包并选择原程序目录。保留队列、历史、设置、工具和未完成的下载，旧程序备份至 `历史版本` |
| 便携版部署 | 解压 [便携版 ZIP](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-win-x64.zip)。压缩包不含下载组件，首次使用需在解压目录中通过 Windows PowerShell 5.1 或 PowerShell 7 运行 `./setup.ps1`，或手动配置组件 |
| 跨设备迁移 | 退出程序后复制整个软件目录，包括 `数据`、`工具` 和 `下载`。自定义的外部下载目录需单独迁移 |

队列和历史记录包含原始链接，可能带有访问参数。反馈问题时请隐去链接、文件名、个人路径和代理信息，避免上传运行目录。

<details>
<summary><strong>便携版组件配置</strong></summary>

在主程序所在目录新建 `工具` 文件夹，将以下四个可执行文件直接放入该文件夹。

| 上游发行版 | 需要的文件 | 用途 |
| --- | --- | --- |
| [yt-dlp 2026.08.19](https://github.com/yt-dlp/yt-dlp/releases/tag/2026.08.19) | `yt-dlp.exe` | 解析链接、选择格式、处理 HLS |
| [aria2 1.37.0](https://github.com/aria2/aria2/releases/tag/release-1.37.0) | `aria2c.exe` | HTTP 和 DASH 下载 |
| [FFmpeg 8.1.1 Essentials](https://github.com/GyanD/codexffmpeg/releases/tag/8.1.1) | `ffmpeg.exe`、`ffprobe.exe` | 合并音视频与读取媒体信息 |

各组件遵循上游许可条款。主程序不会自动更新组件，手动升级前请退出程序并备份旧文件。

部分 YouTube 视频还需要 JavaScript 运行环境。可按 [yt-dlp 的说明](https://github.com/yt-dlp/yt-dlp/wiki/EJS) 准备 Deno，将 `deno.exe` 放入 `工具` 文件夹。

</details>

<a id="build"></a>
<details>
<summary><strong>源码构建与目录说明</strong></summary>

准备 64 位 Windows、.NET SDK、.NET Framework 4.8 Developer Pack 和 PowerShell 7。在仓库根目录执行以下命令。

```powershell
./build.ps1
./setup.ps1
```

构建会生成 `大嘴下载器.exe` 和 `Dazui-Downloader-Setup.exe`。安装包内嵌同版本主程序，安装时无需 PowerShell 7。

| 源码 | 内容 |
| --- | --- |
| [Main.xaml](Main.xaml) 和 [Main.cs](Main.cs) | 界面与任务调度 |
| [Import.cs](Import.cs) 和 [History.cs](History.cs) | 导入预检、去重、文件找回与归档 |
| [Engine.cs](Engine.cs) 和 [Transfer.cs](Transfer.cs) | 下载进程、流量统计、并发调节与校验 |
| [Access.cs](Access.cs) 和 [Preferences.cs](Preferences.cs) | 站点 Cookie、错误分类和下载参数 |
| [Setup.cs](Setup.cs) 和 [Setup.xaml](Setup.xaml) | 安装程序 |
| [logo.png](logo.png) 和 [Version.cs](Version.cs) | 品牌标志与版本信息 |

</details>
