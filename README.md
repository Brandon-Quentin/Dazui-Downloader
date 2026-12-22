<div align="center">
  <img src="docs/images/cover.png" width="100%" alt="大嘴下载器 v2.0.0 · 遥遥领先">
  <p><strong>简体中文</strong>　·　<a href="docs/README.en.md">English</a>　·　<a href="#sites">支持网站</a>　·　<a href="#edge">Edge 扩展</a>　·　<a href="#proxy">代理设置</a>　·　<a href="#install">升级与迁移</a></p>
</div>

**大嘴下载器**是基于 [yt-dlp](https://github.com/yt-dlp/yt-dlp) 的 Windows 在线视频下载器。支持批量下载、音画格式选择、断点续传、历史去重和按日期归档。

## 下载 v2.0.0

适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8。已有旧版可在首页点击 **检查更新**。

| 下载文件 | 适用场景 | 包含内容 |
| --- | --- | --- |
| **[完整离线安装包 ↓](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/download/v2.0.0/Dazui-Downloader-Offline-Setup.exe)** | 首次安装推荐 | 主程序和五个下载组件，安装过程无需联网 |
| [轻量安装包 ↓](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/download/v2.0.0/Dazui-Downloader-Setup.exe) | 升级或在线安装 | 主程序，按需下载缺少的基础组件 |
| [便携版 ZIP ↓](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/download/v2.0.0/Dazui-Downloader-win-x64.zip) | 自定义部署、复用现有工具 | 主程序、组件配置脚本和文档 |
| [Edge 页面预览扩展 ↓](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/download/v2.0.0/Dazui-Downloader-Edge.zip) | 可选，需配合桌面程序 | 扩展、本地通信组件和注册脚本 |

[版本说明与文件校验值](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/tag/v2.0.0)　·　[全部版本](https://github.com/Brandon-Quentin/Dazui-Downloader/releases)　·　[第三方组件与许可](docs/THIRD_PARTY.md)

![大嘴下载器 2.0 首页，当前视频、任务卡片、下载速度及代理状态](docs/images/main.png)

<p align="center"><sub>v2.0.0 实际界面 · 公开视频封面，模拟队列及传输数据</sub></p>

## 下载与任务管理

1. 点击右上角 **粘贴链接** 或按 `Ctrl + V`。多条链接会先显示导入预检，标明新增、重复及历史匹配情况。点击 **＋** 可输入网址或导入 TXT。
2. 在 **下载参数** 中选择视频、音频、字幕和封装格式。首页 **全部开始** 会启动待下载和已暂停的任务，也可在卡片上单独操作。
3. 鼠标移至卡片区域，滚轮横向浏览任务。悬停封面可预览大图，点击卡片封面可放大。切换到 **列表** 可多选、复制链接、暂停或删除任务。
4. **队列** 只显示未完成任务。下载成功或已跳过的任务归入 **已完成**，最近完成的排在最前。

> [!IMPORTANT]
> **重复导入时移动原文件** 默认开启。若历史记录和本地文件匹配，原文件会移至本次导入日期的目录，原目录不留副本。若希望保留原位置，请在首页关闭该选项。

<p align="center"><img src="docs/images/progress.gif" width="624" alt="下载时车辆前进，点击暂停后刹车踏板断开，车辆停在当前进度"><br><sub>点击刹车踏板即可暂停。进度保留在原位，支持续传的来源可继续下载。</sub></p>

### 进度与实时速度

首页小车的位置对应下载进度。车轮转速、路面移动和尾灯拖影随**当前任务**的下载速度平滑变化。低速时保留行驶动效，排队和暂停时停车。底部曲线展示所有活动任务的总速度。

![进度均为 42% 时，模拟 0.5、10、40 MiB/s 的三档车速对比](docs/images/speed.gif)

<p align="center"><sub>同一进度下的三档模拟速度。关闭 Windows 动画或开启高对比度后，界面停用相关动效。</sub></p>

### 批量操作与恢复

![列表多选和批量操作，示例任务使用公开内容和模拟进度](docs/images/bulk.png)

| 操作 | 行为 |
| --- | --- |
| 搜索 | `Ctrl + F` 按标题、域名、网址或八位日期筛选 |
| 重试 | 在失败分类中重试单项或全部失败任务。下载结束时，也可只重试本轮失败项 |
| 仅移出列表 | 保留视频、分片和下载历史。可撤销本次运行中最近一次移出操作 |
| 删除本地文件 | 先勾选任务，再点 **删除**。活动任务需先暂停，取消删除后仍保持暂停。默认移至回收站，永久删除需再次确认 |
| 历史文件找回 | 文件移动后，可通过右键菜单或导入预检找回。程序按大小和 SHA-256 核对，匹配不唯一时可手动选择 |
| 清理残留 | 检查下载目录及日期子目录中已移出队列的任务分片，保留在队任务的分片 |

<p align="center"><img src="docs/images/import.png" width="500" alt="导入预检标示已在队列和新增链接"></p>

<a id="sites"></a>
## 网站与链接类型

| 来源 | 项目已验证的样本类型 |
| --- | --- |
| 哔哩哔哩、YouTube、Dailymotion、Niconico、Pornhub | 单个视频播放页，含音轨 |
| TikTok、微博、X（Twitter） | 公开视频帖子，含音轨 |
| Twitch | 视频回放（VOD），含音轨 |
| Instagram | 视频帖子，选择「仅视频」 |
| 媒体直链 | HTTPS 视频文件、HLS（M3U8）和 DASH（MPD） |

上表基于项目历次公开样本测试。实际可用性取决于站点规则、地区、登录权限和链接有效期。其他来源可参考 [yt-dlp 站点列表](https://github.com/yt-dlp/yt-dlp/blob/master/supportedsites.md)。请仅下载自有或已获授权的内容。

<a id="edge"></a>
## Edge 页面预览扩展

**可选，当前适配 Pornhub。** 从视频详情页复制地址，或在列表页右键复制视频链接。扩展优先复用浏览器已加载的标题和图片。只有小缩略图时先显示预览，再尝试获取高清封面。没有匹配页面时由桌面端获取。

1. [下载 Edge 扩展](https://github.com/Brandon-Quentin/Dazui-Downloader/releases/download/v2.0.0/Dazui-Downloader-Edge.zip)，将解压出的整个 `浏览器扩展` 文件夹放到 `大嘴下载器.exe` 旁边。
2. 在 `浏览器扩展` 文件夹中打开 PowerShell，运行 `powershell -NoProfile -File .\Edge.ps1`，为当前 Windows 用户注册本地通信组件。
3. 在 Edge 打开 `edge://extensions/`，开启 **开发人员模式**，点击 **加载解压缩的扩展**，选择 `浏览器扩展\extension`。[微软安装说明](https://learn.microsoft.com/zh-cn/microsoft-edge/extensions/getting-started/extension-sideloading)
4. 打开下载器，在 **设置 → 保存与下载** 中开启 **复制单条 Pornhub 链接时预取标题和封面**。刷新目标页面，点击扩展图标确认显示 **已连接**。

**隐私与缓存**　复制预取默认关闭。开启后，即使没有粘贴也可能访问视频页或图片服务器。扩展不读取剪贴板或 Cookie。未粘贴的预览仅在内存保留，最长 90 秒。已入队的复制预览在下载成功后才保存，退出时清理未完成任务的临时预览。预取本身不会自动入队或下载视频，首页的「监听剪贴板」是独立的自动入队开关。

移动软件目录后需重新注册扩展。卸载说明见 [Edge 扩展指南](browser/README.md)。

## 画质、音轨与封面

<p align="center"><img src="docs/images/options.png" width="48%" align="top" alt="默认下载参数"><img src="docs/images/settings.png" width="48%" align="top" alt="保存与下载设置"></p>

- **画质与格式**　分辨率、帧率、音质可选「最高」。修改默认值仅影响尚未开始的任务，断点续传沿用原参数。更换封装容器不会提升源视频画质。
- **封面**　在「下载参数 → 文件与传输」中开启「嵌入网页封面」，用于新下载的兼容视频。显示效果取决于文件格式与播放器。「已完成 → 更新封面」只刷新软件内的预览。
- **校验**　默认音视频模式会检查可用音轨。下载后使用 ffprobe 检查媒体流，并按来源提供的信息核对时长和音轨。
- **并发**　默认上限为 3 个并行任务、每个 HLS 任务 16 个并发分片，最高可设为 6 和 32。自适应并发根据速度与重试情况调整后续任务。每项速度按最近 10 秒新增的数据估算。

<a id="proxy"></a>
## 代理与网站登录

![已识别系统代理和教程入口](docs/images/connection.png)

新安装默认跟随 Windows 系统代理。若底部已显示 **已识别系统代理**，可直接添加任务。若网站需要代理且软件仍显示直连，请先在代理软件中开启系统代理，回到 **代理设置与教程 → 跟随系统 → 重新检测**。

| 软件 | 常见端口位置 |
| --- | --- |
| Clash Verge / Rev | 设置 → Clash 设置 → 端口设置 → 混合代理端口 |
| Clash for Windows | 常规（General）→ 端口（Port） |
| v2rayN | 设置 → 参数设置 → 本地混合监听端口 |

手动配置时，在 **代理设置与教程 → 手动设置** 中填写实际的 HTTP 或 Mixed 端口。例如软件显示 `7890` 时只填 `7890`。保存后暂停再继续已有任务。代理状态仅表明检测结果，目标网站仍需可访问。下载器不提供代理服务。

<p align="center"><img src="docs/images/proxy.png" width="48%" align="top" alt="代理教程"><img src="docs/images/network.png" width="48%" align="top" alt="网络与登录设置"></p>

需要登录时，在 **设置 → 网络与登录** 选择本机已登录的 Edge、Chrome 或 Firefox，或导入本人导出的 Netscape 格式 Cookie 文件。登录配置仅本次运行有效。浏览器保护机制可能限制读取，可先退出浏览器再试。

<a id="install"></a>
## 升级与迁移

- **安装包升级**　退出旧版，选择原程序目录。安装程序备份旧版主程序，保留队列、历史、设置、工具和未完成的下载。
- **软件内升级**　启动时自动检查更新，也可点击「检查更新」。应用内更新会下载并校验轻量安装包。可选扩展单独安装。
- **便携部署**　将 ZIP 解压至可写目录。使用 PowerShell 运行 `./setup.ps1` 获取基础组件，或复用已有的 `工具` 目录。部分 YouTube 链接还需要 Deno，完整离线包已包含。
- **迁移**　退出后复制整个软件文件夹。自定义的外部下载目录需另行迁移。`数据` 中含链接、历史及设置，请勿公开上传。

## 从源码构建

在 64 位 Windows 上安装 .NET SDK、.NET Framework 4.8 Developer Pack 和 PowerShell 7。在仓库根目录运行以下命令。

```powershell
./build.ps1
./setup.ps1
```

构建输出含主程序、轻量安装包和浏览器扩展目录。五个组件准备就绪后，可运行 `./build.ps1 -Offline` 生成完整离线安装包。组件版本、来源与许可见 [第三方组件](docs/THIRD_PARTY.md)。

[桌面源码](src/)　·　[扩展源码](browser/)　·　[构建脚本](build.ps1)　·　[离线打包](offline.ps1)

## 许可

自有源码采用 [MIT](LICENSE) 许可。品牌、标志、宣传素材及第三方组件另行授权，详见 [许可说明](docs/THIRD_PARTY.md) 和 [第三方声明](docs/NOTICES.md)。
