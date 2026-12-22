# 许可与第三方源码 / Licensing and source downloads

大嘴下载器的自有源代码按 [MIT](https://github.com/Brandon-Quentin/Dazui-Downloader/blob/main/LICENSE) 授权。品牌名称、标志、图标、宣传封面、截图中的素材及第三方组件不在这项授权范围内。各自权利归相应权利人所有。请仅下载自有或已获授权的内容。

MIT covers the original Dazui Downloader source code. The project name, logo, icons, promotional artwork, third-party content visible in screenshots, and third-party software are outside that grant. Their respective owners retain their rights.

## Windows x64 · v1.9.3

离线安装包随附下列未经修改的独立命令行程序。安装后可在 `工具` 下找到 `LICENSE.txt`、`NOTICES.md` 和本文。许可原文及构建信息见 [NOTICES.md](NOTICES.md)。以下源码链接可直接下载，获取源码无需购买。

The full offline installer distributes the following unmodified programs as separate executables. They run as independent processes and retain their respective licenses. The source archives, build instructions and upstream packages are linked below. See [NOTICES.md](NOTICES.md) for the license texts and build information.

| Component | Upstream license | Corresponding source and build information |
| --- | --- | --- |
| [yt-dlp.exe 2026.08.19](https://github.com/yt-dlp/yt-dlp/releases/tag/2026.08.19) | Unlicense for the project source. The [bundled executable](https://github.com/yt-dlp/yt-dlp/blob/2026.08.19/README.md#licensing) is GPL-3.0-or-later | [Source tarball](https://github.com/yt-dlp/yt-dlp/releases/download/2026.08.19/yt-dlp.tar.gz) · [Build workflow](https://github.com/yt-dlp/yt-dlp/blob/2026.08.19/.github/workflows/release.yml) · [Dependencies](https://github.com/yt-dlp/yt-dlp/blob/2026.08.19/pyproject.toml) |
| [aria2c.exe 1.37.0](https://github.com/aria2/aria2/releases/tag/release-1.37.0) | GPL-2.0-or-later, with the upstream OpenSSL exception where applicable | [Source archive](https://github.com/aria2/aria2/archive/refs/tags/release-1.37.0.tar.gz) · [Windows build and library sources](https://github.com/aria2/aria2/blob/release-1.37.0/Dockerfile.mingw) · [Build instructions](https://github.com/aria2/aria2/blob/release-1.37.0/README.mingw) |
| [FFmpeg and ffprobe 8.1.1 Essentials](https://github.com/GyanD/codexffmpeg/releases/tag/8.1.1) | GPL-3.0 as distributed by Gyan | [FFmpeg source archive at 239f2c733d](https://github.com/FFmpeg/FFmpeg/archive/239f2c733de417201d7ad3b3b8b0d9b63285b2b1.tar.gz) · [Build information](https://www.gyan.dev/ffmpeg/builds/) · [Configuration and library versions](NOTICES.md#ffmpeg-build) |
| [Deno 2.9.9](https://github.com/denoland/deno/releases/tag/v2.9.9) | MIT, with separate licenses for dependencies | [Source archive](https://github.com/denoland/deno/archive/refs/tags/v2.9.9.tar.gz) · [Dependency versions](https://github.com/denoland/deno/blob/v2.9.9/Cargo.lock) |

The Windows build of aria2 reports zlib 1.3, Expat 2.5.0, SQLite 3.43.1, GMP 6.3.0, c-ares 1.19.1 and libssh2 1.11.0. Its upstream Windows build recipe lists the dependencies. FFmpeg's upstream build report is included in full with the notices.

The offline package uses the checksums in [offline.ps1](https://github.com/Brandon-Quentin/Dazui-Downloader/blob/main/offline.ps1). Please [report missing source links](https://github.com/Brandon-Quentin/Dazui-Downloader/issues) with the release version and component name.
