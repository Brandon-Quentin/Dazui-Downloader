# Windows PowerShell 5.1 / PowerShell 7
# Installs only missing files in the application's own tools directory.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$tools = Join-Path $PSScriptRoot '工具'
[void][IO.Directory]::CreateDirectory($tools)
if ((Get-Item -LiteralPath $tools).Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw '请使用本地普通文件夹作为工具目录。'
}

function Install-DazuiComponent($url, $sha256, $files) {
    $missing = @($files.Keys | Where-Object { !(Test-Path -LiteralPath (Join-Path $tools $_) -PathType Leaf) })
    if (!$missing.Count) { return }
    $temp = Join-Path $tools ([Guid]::NewGuid().ToString('N')+'.tmp')
    $package = $null
    try {
        Write-Host ('正在获取 ' + ($missing -join ' / '))
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $temp -TimeoutSec 300
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $temp).Hash -ne $sha256) {
            throw ('下载校验失败，已停止安装。请核对官方发布文件 ' + $url)
        }
        if ($url.EndsWith('.zip')) { $package = [IO.Compression.ZipFile]::OpenRead($temp) }
        foreach ($name in $missing) {
            $target = Join-Path $tools $name
            if (!$package) { [IO.File]::Move($temp, $target); continue }
            $entry = $package.GetEntry($files[$name])
            if (!$entry) { throw ('压缩包内缺少 ' + $name) }
            $part = $temp + '.part'
            try {
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $part, $false)
                [IO.File]::Move($part, $target)
            } finally { if ([IO.File]::Exists($part)) { [IO.File]::Delete($part) } }
        }
    } finally {
        if ($package) { $package.Dispose() }
        if ([IO.File]::Exists($temp)) { [IO.File]::Delete($temp) }
    }
}

Install-DazuiComponent 'https://github.com/yt-dlp/yt-dlp/releases/download/2026.08.19/yt-dlp.exe' '66674953FE251B89F4D08C5F0E35E0728679BD67AB3D7D05C0562AF101DD3E7A' @{
    'yt-dlp.exe' = ''
}
Install-DazuiComponent 'https://github.com/aria2/aria2/releases/download/release-1.37.0/aria2-1.37.0-win-64bit-build1.zip' '67D015301EEF0B612191212D564C5BB0A14B5B9C4796B76454276A4D28D9B288' @{
    'aria2c.exe' = 'aria2-1.37.0-win-64bit-build1/aria2c.exe'
}
Install-DazuiComponent 'https://github.com/GyanD/codexffmpeg/releases/download/8.1.1/ffmpeg-8.1.1-essentials_build.zip' '6F58CE889F59C311410F7D2B18895B33C03456463486F3B1EBC93D97A0F54541' @{
    'ffmpeg.exe' = 'ffmpeg-8.1.1-essentials_build/bin/ffmpeg.exe'
    'ffprobe.exe' = 'ffmpeg-8.1.1-essentials_build/bin/ffprobe.exe'
}
Write-Host '组件已就绪。现有文件已保留。请启动「大嘴下载器.exe」。'
