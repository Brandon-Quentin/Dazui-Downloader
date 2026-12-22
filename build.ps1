param([switch]$Offline,[string]$Tools=(Join-Path $PSScriptRoot '工具'))
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$sdk = (dotnet --list-sdks | Select-Object -Last 1)
if ($sdk -notmatch '^(\S+) \[(.+)\]') {throw 'Install the .NET SDK'}
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$lib = "$([Environment]::GetFolderPath('ProgramFilesX86'))\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
$references = ('mscorlib','System','System.Core','System.Xml','System.Xaml','System.Drawing','System.Web.Extensions','WindowsBase','PresentationFramework','PresentationCore','System.Windows.Forms','System.IO.Compression') | ForEach-Object {"/reference:$lib\$_.dll"}
$flags = @('/nologo','/noconfig','/nostdlib+','/platform:x64','/codepage:65001','/optimize+','/deterministic+','/langversion:latest') + $references
$browser=Join-Path $PSScriptRoot '浏览器扩展'
[void][IO.Directory]::CreateDirectory($browser)
Copy-Item -LiteralPath 'browser/extension' -Destination $browser -Recurse -Force
Copy-Item -LiteralPath 'browser/Edge.ps1','browser/README.md','browser/host.json' -Destination $browser -Force
& dotnet $csc @flags '/define:BRIDGE' '/target:exe' '/out:浏览器扩展/DazuiPreview.exe' '/win32icon:src/app.ico' 'src/BrowserPreview.cs' 'src/Version.cs'
if ($LASTEXITCODE -ne 0) {throw 'Browser helper compilation failed'}
& dotnet $csc @flags '/target:winexe' '/out:大嘴下载器.exe' '/win32manifest:src/app.manifest' '/win32icon:src/app.ico' '/resource:src/Main.xaml,Main.xaml' '/resource:src/logo.png,logo.png' 'src/Version.cs' 'src/Engine.cs' 'src/History.cs' 'src/Transfer.cs' 'src/Import.cs' 'src/Preferences.cs' 'src/Access.cs' 'src/Proxy.cs' 'src/Cleanup.cs' 'src/Updates.cs' 'src/BrowserPreview.cs' 'src/Covers.cs' 'src/Motion.cs' 'src/Main.cs'
if ($LASTEXITCODE -ne 0) {throw 'Compilation failed'}
& dotnet $csc @flags '/target:winexe' '/out:Dazui-Downloader-Setup.exe' '/win32manifest:src/app.manifest' '/win32icon:src/app.ico' '/resource:大嘴下载器.exe,Downloader.exe' '/resource:src/logo.png,logo.png' '/resource:src/Setup.xaml,Setup.xaml' 'src/Setup.cs' 'src/Version.cs'
if ($LASTEXITCODE -ne 0) {throw 'Setup compilation failed'}
if ($Offline) {
    $temp=Join-Path $PSScriptRoot ('.offline-'+[guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($temp)
    try {
        & .\offline.ps1 -Tools $Tools -Stage $temp
        & dotnet $csc @flags '/define:OFFLINE' '/target:winexe' "/out:$temp\Dazui-Downloader-Offline-Setup.exe" '/win32manifest:src/app.manifest' '/win32icon:src/app.ico' '/resource:大嘴下载器.exe,Downloader.exe' '/resource:src/logo.png,logo.png' '/resource:src/Setup.xaml,Setup.xaml' "/resource:$temp\Components.zip,Components.zip" "/resource:$temp\Components.sha256,Components.sha256" 'src/Setup.cs' 'src/Offline.cs' 'src/Version.cs'
        if ($LASTEXITCODE -ne 0) {throw 'Offline setup compilation failed'}
        [IO.File]::Move("$temp\Dazui-Downloader-Offline-Setup.exe","$PSScriptRoot\Dazui-Downloader-Offline-Setup.exe",$true)
    } finally {
        foreach($n in 'Components.zip','Components.sha256','deno.zip','deno.exe','Dazui-Downloader-Offline-Setup.exe'){
            [IO.File]::Delete((Join-Path $temp $n))
        }
        [IO.Directory]::Delete($temp,$false)
    }
}
} finally { Pop-Location }
