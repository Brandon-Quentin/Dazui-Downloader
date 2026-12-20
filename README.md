<div align="center">
  <img src="logo.png" width="94" height="94" alt="大嘴下载器标志">
  <h1>大嘴下载器</h1>
  <p><strong>遥遥领先</strong>　·　Windows 视频下载与归档工具　·　v1.2.0</p>
  <p>粘贴链接，勾选任务，按日期归档。再次粘贴同一链接时，自动将已有文件归到当天。</p>
  <p>
    <a href="https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-Setup.exe"><strong>获取 Setup 安装程序</strong></a>
    &nbsp; · &nbsp; <a href="https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-win-x64.zip">便携版 ZIP</a>
    &nbsp; · &nbsp; <a href="#quickstart">快速开始</a>
    &nbsp; · &nbsp; <a href="#sites">适用网站</a>
    &nbsp; · &nbsp; <a href="#build">从源码构建</a>
  </p>
</div>

![大嘴下载器主界面，显示样片队列、分片进度、状态侧栏、搜索、单项暂停和继续](main.png)

<p align="center"><sub>界面演示使用虚构样片与示例域名。图中速度、进度和剩余时间均为模拟数据。</sub></p>

## v1.2.0 新界面

左侧按下载状态筛选，右侧直接管理任务。底部速度图每秒采样一次，显示本轮下载最近 60 秒的变化，纵轴随峰值调整。

| 想做什么 | 操作 |
| --- | --- |
| 找到某天的任务 | 按 **Ctrl + F**，输入八位日期，例如 `20260506`。也能按标题、域名或网址搜索 |
| 只处理几条链接 | 勾选任务，点击「开始」「暂停」或「复制链接」。表头复选框可全选当前结果。切换分类或修改搜索词会取消勾选 |
| 操作搜索结果 | 搜索时未勾选任务，工具栏只处理当前分类中的匹配项。「开始」也会继续暂停项、重试失败项 |
| 返回全部任务 | 按 **Esc** 取消勾选，再按一次清空搜索。点击左侧「全部任务」查看所有状态 |
| 恢复误移除的任务 | 点击底栏「撤销」，或在输入框外按 **Ctrl + Z**。仅可恢复本次打开期间最后一批移除的任务，已重新加入的链接会跳过 |

<a id="quickstart"></a>
## 快速开始

适用于 **Windows 10 / 11 x64**，需要 .NET Framework 4.8。请将软件放在当前用户可写的目录中。

1. [下载 Windows 安装程序](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-Setup.exe)，双击运行 **Dazui-Downloader-Setup.exe**，选择独立目录。首次安装从 GitHub 下载约 130 MB 的组件，并在安装前校验 SHA-256。
2. **从旧版升级**时，先退出程序，选中原来存放 `大嘴下载器.exe` 的目录。Setup 保留已有组件、队列、配置、历史和未完成分片，旧程序会存入同目录的 `历史版本`。
3. 启动后按 **Ctrl + V** 粘贴链接。单条链接直接处理，多条链接先预检。按任务右侧「开始」，或选择「全部开始」。

偏好便携版的用户也可以从 [Releases](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest) 获取 `Dazui-Downloader-win-x64.zip`。完整解压后用 PowerShell 7 运行 `./setup.ps1` 补齐缺少的组件，或按下方说明手动准备。

<details>
<summary><strong>手动准备组件</strong>　·　适用于离线迁移或无法运行脚本的环境</summary>

在程序旁新建名为 `工具` 的文件夹。将以下四个可执行文件直接放在里面，避免多套一层解压目录。

| 上游发行版 | 需要的文件 | 用途 |
| --- | --- | --- |
| [yt-dlp 2026.08.19](https://github.com/yt-dlp/yt-dlp/releases/tag/2026.08.19) | `yt-dlp.exe` | 解析链接、选择格式、处理 HLS |
| [aria2 1.37.0](https://github.com/aria2/aria2/releases/tag/release-1.37.0) | `aria2c.exe` | HTTP 和 DASH 下载 |
| [FFmpeg 8.1.1 Essentials](https://github.com/GyanD/codexffmpeg/releases/tag/8.1.1) | `ffmpeg.exe`、`ffprobe.exe` | 合并音视频与读取媒体信息 |

这些组件各自遵循上游的许可条款。主程序不会自动更新它们。升级组件前请退出程序并备份旧文件。

</details>

<a id="sites"></a>
## 适用网站

建议使用**有权下载的单条视频链接**。下表按解析方式区分，列出的是随安装脚本指定的 yt-dlp 版本包含的解析器，未逐站做在线下载测试。

| 类型 | 网站或链接示例 | 适用范围 |
| --- | --- | --- |
| 综合视频 | 哔哩哔哩、YouTube、Vimeo、Dailymotion、优酷、Niconico | 单条公开视频页。清晰度受可访问格式限制 |
| 短视频和社交平台 | 抖音、TikTok、微博、X / Twitter、Instagram、Reddit | 包含视频的公开分享页。平台可能要求登录 |
| 回放 | Twitch VOD | 可访问的录播视频链接 |
| 专门适配 | Pornhub | 优先选择 HLS，按视频标识识别同一视频的不同链接 |
| 直链 | HTTP(S) 媒体文件、HLS、DASH | 服务器允许访问的文件或清单，临时链接需在有效期内 |

[查看 yt-dlp 官方网站列表](https://github.com/yt-dlp/yt-dlp/blob/master/supportedsites.md) · [YouTube 的 JavaScript 运行环境说明](https://github.com/yt-dlp/yt-dlp/wiki/EJS)

网站可能改版，部分链接还受登录状态、地区或权限限制。YouTube 的完整解析可能需要额外的 JavaScript 运行环境，可按上游说明准备 Deno 并将 `deno.exe` 放在 `工具` 目录。此版本没有内置账号登录、Cookie 导入或 DRM 解密功能。

## 下载与文件校验

| 功能 | 处理方式 |
| --- | --- |
| 导入预检 | 批量粘贴、拖入和导入 TXT 时列出新增、更新、重复、已下载、待找回和无效项。确认前不会因导入而移动文件 |
| 完整性校验 | 对新下载的文件用 ffprobe 扫描媒体包，检查视频流、可用时长及已知的音轨和预期时长。校验通过后才写入下载历史和去重记录 |
| 速度统计 | 以最近 10 秒报告的新增下载字节估算，首个样本作为基线，排除续传前的数据。极短的任务可能来不及显示速度 |
| 自适应并发 | 在设置的上限内，遇到连续降速或频繁重试时下调并发，稳定后逐级恢复。调整在调度新任务时生效，已有任务继续运行 |
| 找回文件 | 右键已完成任务，或在导入预检中点击「找回文件」。在下载目录内按大小和 SHA-256 寻找唯一匹配项，多个候选或没有指纹时可手动选择 |

<details>
<summary><strong>导入预检示例</strong>　·　确认前核对新增、重复和移动项</summary>

![导入示意，全部为虚构链接](import.png)

</details>

旧记录会在首次启动后为仍在原位的文件补建指纹。建议等待处理完成再移动旧文件。自动搜索会跳过驱动器根目录和目录链接。文件缺失时不会按相似名称猜测。媒体包检查不能保证每帧都可解码。

## 任务管理

| 操作 | 使用方式 |
| --- | --- |
| 批量加入 | 粘贴多行文本，拖入 TXT，或按 **Ctrl + O** 多选导入。可手动开启剪贴板监听，每次启动默认关闭 |
| 暂停与继续 | 逐项开始、暂停、继续、重试，或集中控制整批任务。保留未完成的分片，续传能力取决于来源 |
| 排查失败 | 按状态筛选，点击任务查看错误和原链接。「重试失败」只处理失败项 |
| 控制并发 | 高速模式提供 1–6 个并行任务和 8–32 个 HLS 分片。直链与 DASH 使用独立的 aria2 参数 |
| 定位文件 | 完成后可定位文件。清除已完成任务会保留视频和历史记录 |

<details>
<summary><strong>下载设置</strong>　·　目录、网络与并发参数</summary>

![下载设置示意，展示按日期建目录、代理开关、并行任务及分片设置](settings.png)

默认直连，启用自适应并发，使用高速模式、3 个并行任务和每项 16 个 HLS 分片。图示为可选的 32 分片设置。需要代理时可填写本机 HTTP 代理地址。建议保留证书校验。

遇到速度波动，先以单任务、8 分片测量持续速度，再逐步增加并发。观察总吞吐和失败次数，单次峰值不能代表持续速度。

</details>

## 按日期归档与去重

例如在 5 月 1 日加入一个链接，即使 5 月 2 日才完成下载，文件仍归到 5 月 1 日。5 月 6 日再次粘贴同一链接，程序会根据历史记录核对文件位置和大小，并把文件移至 5 月 6 日的目录。

> **重复导入会移动原文件。** 剪贴板监听和 TXT 导入也会触发同样的操作。已在目标目录的文件保持原位，遇到其他同名文件会自动加序号。原文件丢失或大小变化时，程序会提示并停止移动。

除专门适配的网站外，归档匹配使用规范化后的完整网址。不同的分享参数可能影响匹配。下载时优先选择可直接获取的 HTTPS 格式，音视频分离时尝试用 FFmpeg 合并为 MP4，直下文件可能保留原格式。

## 便携与隐私

| 相对目录 | 内容 |
| --- | --- |
| `下载/YYYYMMDD/` | 默认按加入日期保存的视频及未完成分片 |
| `数据/` | 本机设置、任务队列、下载历史、去重记录与临时文件 |
| `工具/` | 下载与媒体处理组件 |

退出程序后复制整个文件夹即可迁移。自定义的外部目录需要单独迁移。队列与历史包含原始链接，可能带有访问参数。分享问题时请隐去链接、路径、代理信息及文件名，勿上传运行目录。

<a id="build"></a>
## 从源码构建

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

请遵守来源网站的服务条款，仅下载自己拥有或已获得授权的内容。
