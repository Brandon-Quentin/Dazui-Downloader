<div align="center">
  <img src="docs/images/cover.png" width="100%" alt="大嘴下载器 · 遥遥领先，基于 yt-dlp 的 Windows 在线视频下载器，支持批量下载、断点续传、历史去重和日期归档">
  <p>
    <strong>简体中文</strong>　·　<a href="docs/README.en.md">English</a>　·　<a href="#sites">支持的网站</a>　·　<a href="#install">升级与迁移</a>　·　<a href="https://github.com/Brandon-Quentin/Dazui-Downloader/releases">版本记录</a>
  </p>
  <sub>v1.9.3　·　Windows 10 / 11 x64　·　.NET Framework 4.8　·　<a href="LICENSE">MIT</a></sub>
</div>

**大嘴下载器** 是基于 yt-dlp 的 Windows 在线视频下载器，支持批量任务、画质与音轨选择、断点续传、历史去重及按日期归档。

<p align="center">
  <img src="docs/images/progress.gif" width="100%" alt="悬停查看上海航拍封面，尊界 V800 随进度前进，点击暂停后踏板断开、小车停下">
  <br>
  <sub>v1.9.3 · 悬停预览视频封面，点击刹车踏板暂停下载（模拟任务）</sub>
</p>

## 下载

| Windows x64 | 适用场景 | 首次安装 |
| --- | --- | --- |
| **[完整离线安装包 ↓](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-Offline-Setup.exe)** | 推荐首次使用或安装时无法联网的用户 | 约 135 MiB，内含全部五个组件，无需另行下载 |
| [轻量安装包 ↓](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-Setup.exe) | 网络畅通或已安装旧版 | 约 1.2 MiB，自动下载缺少的基础组件 |
| [便携版 ZIP ↓](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest/download/Dazui-Downloader-win-x64.zip) | 手动部署或复用已有组件 | 解压后运行 `setup.ps1`，或自行准备工具 |

离线包包含 yt-dlp、aria2、FFmpeg、ffprobe 和 Deno，安装时会核对 SHA-256。**离线仅指安装过程**，下载在线视频及检查更新仍需网络。[组件来源与许可](docs/THIRD_PARTY.md)

<a id="quickstart"></a>
## 快速开始

1. **安装**　运行完整离线安装包，选择可写的独立目录，点击「离线安装」。如需升级，请先退出旧版并选择原目录。
2. **导入**　按 **Ctrl + V** 粘贴视频链接，或拖入 TXT 文件。批量导入时每行一个链接，核对列表后选择「确认导入」。
3. **下载**　选择「全部开始」，或勾选指定任务后选择「开始」。
4. **定位**　任务完成后自动移至「已完成」，最近完成的排在最前。选择任务右侧的「定位」查看文件。默认保存至 `下载/YYYYMMDD/`，日期以任务加入时间为准。

> **重复导入时移动原文件**　首页开关默认开启。命中本地历史文件时，原文件移到本次导入日期的目录，原目录不保留副本。关闭后保留原位并跳过重复下载。

![大嘴下载器实际下载中国空间站、上海延时摄影和动画预告等公开视频](docs/images/main.png)

<p align="center"><sub>v1.9.3 实测 · 六条公开视频来自哔哩哔哩、YouTube、微博、Dailymotion 和 Niconico。本次演示设置了单任务限速，图中为实际传输速度。</sub></p>

## 检查更新

每次启动时，大嘴下载器会在后台检查 GitHub 正式版。有新版本时，首页顶部会显示 **更新至 v…**。也可以从右上角打开 **检查更新**。检查不会自动下载安装包或中断下载。

| 更新方式 | 操作 |
| --- | --- |
| **软件内更新** | 下载并核对安装包大小、SHA-256 和版本号。校验通过后，暂停未完成的任务，点击 **重启并安装**。旧程序备份至 `历史版本`，队列、历史、设置和分片保留 |
| **前往 GitHub** | 打开[最新正式版](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/latest)，查看发布说明，选择安装包或便携版 |

首次从 v1.6.x 或更早版本升级，请先使用安装包或便携版。两种更新方式都从本项目的 GitHub Releases 获取文件。网络不可用时可继续使用当前版本，稍后重新检查。

## 代理设置

**先看链接输入框右侧的连接状态。** 新安装默认跟随 Windows，升级保留原有连接方式。

![首页自动识别系统代理，右侧为代理设置与教程入口](docs/images/connection.png)

| 首页显示 | 接下来怎么做 |
| --- | --- |
| **✓ 已识别系统代理** | 无需设置或保存，直接添加下载任务 |
| **当前使用直连** | 能正常下载就保持现状。若网站需要代理，点击右侧的 **代理设置与教程** |
| **已手动设置代理** | 保持代理软件运行。连接异常时，核对端口号 |
| **本机代理端口无响应** | 打开代理软件，返回下载器重新检测。仍无响应时按下方步骤检查端口 |

### 自动配置 · 无需填写端口

1. 打开代理软件，选好可用的节点，开启 **系统代理（System Proxy）**。用浏览器确认目标视频能播放。
2. 回到大嘴下载器。看到绿色对勾即可添加任务。需要从其他连接方式切换时，点击 **代理设置与教程 → 跟随系统 → 重新检测**。若显示「待保存」，点击 **保存代理设置** 后生效。
3. 如果需要代理却仍显示「直连」，或提示「本机代理端口无响应」，保持代理软件运行，按下表查找端口。

### 手动配置 · 查找本机端口

端口号是代理软件在这台电脑上接收连接的数字。只需查看，**无需修改代理软件里的端口**。

| 代理软件 | 在哪里找 | 记下哪个数字 |
| --- | --- | --- |
| Clash Verge Rev | 设置 → Clash 设置 → 端口设置 | 看「混合代理端口」。若同时显示「当前运行端口」，以当前运行的数字为准 |
| Clash Verge 旧版 | 设置 → Clash 设置 | 看「端口设置」或 Mixed Port 旁的数字 |
| Clash for Windows | 左侧常规（General） | 看端口（Port）旁的数字。系统代理开关也在这一页 |
| v2rayN | 设置 → 参数设置 → 基础设置 | 看「本地混合监听端口」 |

回到 **代理设置与教程 → 手动设置**，在「端口或地址」中填入数字，点击 **保存代理设置**。例如，同一台电脑上的代理软件显示 **7890**，就只填 **7890**。如果显示其他数字，请按实际值填写。

不同版本的菜单名称可能略有差异。可选用已启用的 **混合端口（Mixed Port）** 或 **HTTP 端口**。请避开 SOCKS 专用端口、外部控制端口和节点的远程端口。代理软件在另一台设备上时，需要填写完整的 HTTP 代理地址，不含账号和密码。

### 确认下载是否恢复

保存后回到首页，点 **重试失败** 或开始新任务，观察下载进度是否持续增加。正在下载的任务需要先暂停再继续，才会使用新设置。下载期间请保持代理软件运行。

「已识别系统代理」只表示读到了 Windows 设置，本机端口可连接也不保证目标网站能访问。若仍无法下载，先确认浏览器能播放同一视频，再核对端口和所选节点。跟随系统时，每个任务会按目标网站读取 Windows 规则。大嘴下载器不提供代理服务，也不会修改 Windows 设置。

<details open>
<summary><strong>代理设置与教程</strong></summary>

识别成功后，手动配置步骤默认收起。点击连接方式旁的 **查看教程** 可随时展开。

<p align="center"><img src="docs/images/proxy.png" width="558" alt="跟随系统、手动设置、直连和代理配置教程"></p>

</details>

<a id="sites"></a>
## 网站与链接类型

| 来源 | 已实测的下载方式 |
| --- | --- |
| 哔哩哔哩、YouTube、Dailymotion、Niconico、Pornhub | 单个视频播放页，含音轨 |
| TikTok、微博、X（Twitter） | 公开视频帖子，含音轨 |
| Twitch | 视频回放（VOD），含音轨 |
| Instagram | 视频帖子，选择「仅视频」 |
| 媒体直链 | HTTPS 视频文件、HLS（M3U8）和 DASH（MPD） |

以上类型已通过公开样本的下载与解码验证。其他来源可参考 [yt-dlp 站点列表](https://github.com/yt-dlp/yt-dlp/blob/master/supportedsites.md)。实际可用性取决于站点规则、访问权限与链接有效期。仅下载自有或已获授权的内容。

## 浏览器登录状态

在 **设置 → 网络与登录 → 网站登录状态** 中选择已登录的 **Edge、Chrome 或 Firefox**，点击 **保存设置**。下载匹配的 HTTPS 链接时，yt-dlp 直接使用所选浏览器的登录状态，无需手动导出 Cookie。选择 **清除** 并保存即可停用。

<p align="center"><img src="docs/images/network.png" width="510" alt="网络与登录设置"></p>

- **浏览器模式** 使用 yt-dlp 内置下载器。浏览器对本地数据的保护可能影响读取。可尝试完全退出所选浏览器后重试，或切换到 Firefox。
- **文件模式** 支持通过「导入文件」选择本人导出的 Netscape 格式 `cookies.txt`。按站点使用临时副本，任务结束后清理。

> 两种方式均默认关闭，仅本次运行有效。浏览器模式可能读取所选配置中多个网站的 Cookie，建议使用专用浏览器。请勿共享 Cookie 文件和运行中的数据目录。

## 音轨与任务诊断

默认音视频模式先检查可用音轨，下载后再校验媒体。只需画面时，可在「下载参数 → 下载内容」中选择「仅视频」。点击任务可查看状态、诊断信息和处理建议。


<details open>
<summary><strong>查看浏览器登录与音轨设置</strong></summary>

<img src="docs/images/settings.png" width="48%" align="top" alt="保存与下载设置"> <img src="docs/images/options.png" width="48%" align="top" alt="画质、帧率和视频格式设置">

</details>


## 任务管理

尊界 V800 随下载进度前进。鼠标悬停在暂停按钮上时，鞋底贴近悬吊式刹车踏板。点击后立即发送暂停指令，踏板从上端断开，动效持续约 1.6 秒。点击三角形按钮可继续下载。关闭 Windows 动画或启用高对比度时，界面会停用动效。

| 功能 | 操作说明 |
| --- | --- |
| 批量导入 | 按 **Ctrl + O** 选择一个或多个 TXT 文件。导入前可核对新增、重复、已下载和无效链接 |
| 剪贴板监听 | 启用「监听剪贴板」后，新复制的链接自动加入队列，下载需手动开始。每次启动默认关闭 |
| 暂停与续传 | 支持单项或批量暂停、继续下载。断点续传取决于视频来源 |
| 任务分类 | 「全部任务」只显示未完成的任务。下载成功或已跳过的任务在「已完成」中查看 |
| 封面预览 | 鼠标悬停在封面上可按原比例查看大图。预览读取本地缓存，清晰度取决于源图。缺少原站封面时可使用本地视频截帧 |
| 更新封面 | 已完成的 Pornhub 任务支持手动更新。点击「已完成」中的「更新封面」批量获取，或选中任务后右键更新。旧版低分辨率缓存可通过此操作替换，无需重新下载视频 |
| 搜索与筛选 | 按 **Ctrl + F** 搜索标题、域名、网址或八位日期，如 `20260506`。通过列表上方的标签筛选任务状态 |
| 任务重试 | 支持查看任务详情、单项重试和批量重试 |
| 仅移出列表 | 保留视频、分片和下载历史。「撤销」可恢复本次运行中最近一次移出的任务 |
| 删除任务和文件 | 勾选任务后点击「删除」，也可右键操作。确认前列出关联文件及大小。默认移至回收站，永久删除需要再次确认 |
| 清理残留 | 检查当前下载目录及日期子目录中已移出队列的任务分片。保留在队任务的分片和已完成的视频 |

删除文件后保留下载历史，重新导入原链接可再次下载。回收站内的文件仍占用磁盘空间。批量删除需要明确勾选任务。

<details open>
<summary><strong>查看多选工具栏和删除确认界面</strong></summary>

![多选任务与批量操作](docs/images/bulk.png)

<p align="center"><sub>v1.9.3 实测 · 六项下载均已完成，列表按完成时间倒序排列，选中三项后可批量复制链接或删除文件。</sub></p>

<p align="center"><img src="docs/images/delete.png" width="558" alt="删除前核对文件数量、占用空间和回收站选项"></p>

</details>

搜索时，批量操作仅作用于当前分类的匹配项。勾选任务后，操作范围限于所选项。切换分类或修改搜索词会取消勾选。

<details open>
<summary><strong>批量导入预览</strong></summary>

![下载前预检同一批公开播放页](docs/images/import.png)

</details>

## 下载与归档

<details open>
<summary><strong>日期归档与历史文件找回</strong></summary>

默认按任务加入日期归档。5 月 1 日加入的任务，即使次日完成，文件仍保存在 5 月 1 日的目录。5 月 6 日再次导入同一链接并匹配成功后，原文件会移至 5 月 6 日的目录。

粘贴链接、导入 TXT 和剪贴板监听均会查询下载历史。目标目录已有同一文件时保持原位，遇到其他同名文件时自动添加序号。不同的分享参数可能影响匹配。

原文件缺失或大小变化时，软件会暂停移动并提示。右键选择「找回历史文件」，或在导入预检中选择「找回文件」。软件会在下载目录中比对文件大小和 SHA-256，无法确定唯一匹配项时可手动选择。

</details>

<details open>
<summary><strong>下载速度与并发设置</strong></summary>

首页右上角显示最近 60 秒的总下载速度曲线。速度按最近 10 秒新增的下载数据估算，排除续传前已下载的部分。

| 设置 | 默认值 | 上限 |
| --- | --- | --- |
| 并行任务数 | 3 | 6 |
| 单个 HLS 任务的并发分片数 | 16 | 32 |

自适应并发默认开启。持续降速或频繁重试时，软件会减少后续任务的并发量，速度稳定后逐步恢复。调整不会中断正在下载的任务。

暂停下载后可在「设置 → 保存与下载」中调整参数。建议从单任务、8 个分片开始，逐步提高并发量并比较持续下载速度。

</details>

<details open>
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

封面缓存在 `数据/封面`，队列和历史记录包含原始链接，可能带有访问参数。反馈问题时请隐去链接、文件名、个人路径和代理信息，避免上传运行目录。

<details open>
<summary><strong>便携版组件配置</strong></summary>

在主程序所在目录新建 `工具` 文件夹，将以下四个可执行文件直接放入该文件夹。

| 上游发行版 | 需要的文件 | 用途 |
| --- | --- | --- |
| [yt-dlp 2026.08.19](https://github.com/yt-dlp/yt-dlp/releases/tag/2026.08.19) | `yt-dlp.exe` | 解析链接、选择格式、处理 HLS |
| [aria2 1.37.0](https://github.com/aria2/aria2/releases/tag/release-1.37.0) | `aria2c.exe` | HTTP 和 DASH 下载 |
| [FFmpeg 8.1.1 Essentials](https://github.com/GyanD/codexffmpeg/releases/tag/8.1.1) | `ffmpeg.exe`、`ffprobe.exe` | 合并音视频与读取媒体信息 |

各组件遵循上游许可条款。主程序不会自动更新组件，手动升级前请退出程序并备份旧文件。

部分 YouTube 视频还需要 JavaScript 运行环境。**完整离线安装包已包含 Deno**。其他版本可按 [yt-dlp 的说明](https://github.com/yt-dlp/yt-dlp/wiki/EJS) 将 `deno.exe` 放入 `工具` 文件夹。

</details>

<a id="build"></a>
<details open>
<summary><strong>源码构建与目录说明</strong></summary>

准备 64 位 Windows、.NET SDK、.NET Framework 4.8 Developer Pack 和 PowerShell 7。在仓库根目录执行以下命令。

```powershell
./build.ps1
./setup.ps1
```

构建会生成 `大嘴下载器.exe` 和 `Dazui-Downloader-Setup.exe`。安装包内嵌同版本主程序，安装时无需 PowerShell 7。

构建完整离线安装包时，在上述组件就绪后运行 `./build.ps1 -Offline`。脚本会校验固定版本，缺少 Deno 时在构建阶段获取并校验官方压缩包。也可通过 `-Tools` 指定已包含五个组件的目录。输出为 `Dazui-Downloader-Offline-Setup.exe`。

| 源码 | 内容 |
| --- | --- |
| [Main.xaml](src/Main.xaml) 和 [Main.cs](src/Main.cs) | 界面与任务调度 |
| [Covers.cs](src/Covers.cs) | 封面读取、缓存与悬停预览 |
| [Motion.cs](src/Motion.cs) | 进度条与暂停按钮动效 |
| [Import.cs](src/Import.cs) 和 [History.cs](src/History.cs) | 导入预检、去重、文件找回与归档 |
| [Engine.cs](src/Engine.cs) 和 [Transfer.cs](src/Transfer.cs) | 下载进程、流量统计、并发调节与校验 |
| [Access.cs](src/Access.cs) 和 [Preferences.cs](src/Preferences.cs) | 站点 Cookie、错误分类和下载参数 |
| [Proxy.cs](src/Proxy.cs) 和 [Cleanup.cs](src/Cleanup.cs) | 系统代理识别、删除与残留清理 |
| [Updates.cs](src/Updates.cs) | 启动检查、正式版下载与校验 |
| [Setup.cs](src/Setup.cs) 和 [Setup.xaml](src/Setup.xaml) | 安装程序 |
| [Offline.cs](src/Offline.cs) 和 [offline.ps1](offline.ps1) | 离线组件打包、解压与校验 |
| [logo.png](src/logo.png) 和 [Version.cs](src/Version.cs) | 品牌标志与版本信息 |

</details>

## 许可与品牌

自有源代码使用 [MIT 许可证](LICENSE)。名称、Logo、图标及宣传素材不包含在源码授权内。第三方程序和截图中的第三方内容归各自权利人所有。请参阅[对应源码和构建信息](docs/THIRD_PARTY.md)与[许可原文](docs/NOTICES.md)。
