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
& dotnet $csc @flags '/target:winexe' '/out:大嘴下载器.exe' '/win32manifest:app.manifest' '/win32icon:app.ico' '/resource:Main.xaml,Main.xaml' '/resource:logo.png,logo.png' 'Version.cs' 'Engine.cs' 'History.cs' 'Transfer.cs' 'Import.cs' 'Preferences.cs' 'Access.cs' 'Proxy.cs' 'Cleanup.cs' 'Updates.cs' 'Motion.cs' 'Main.cs'
if ($LASTEXITCODE -ne 0) {throw 'Compilation failed'}
& dotnet $csc @flags '/target:winexe' '/out:Dazui-Downloader-Setup.exe' '/win32manifest:app.manifest' '/win32icon:app.ico' '/resource:大嘴下载器.exe,Downloader.exe' '/resource:logo.png,logo.png' '/resource:Setup.xaml,Setup.xaml' 'Setup.cs' 'Version.cs'
if ($LASTEXITCODE -ne 0) {throw 'Setup compilation failed'}
if ($Offline) {
    $temp=Join-Path $PSScriptRoot ('.offline-'+[guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($temp)
    try {
        & .\offline.ps1 -Tools $Tools -Stage $temp
        & dotnet $csc @flags '/define:OFFLINE' '/target:winexe' "/out:$temp\Dazui-Downloader-Offline-Setup.exe" '/win32manifest:app.manifest' '/win32icon:app.ico' '/resource:大嘴下载器.exe,Downloader.exe' '/resource:logo.png,logo.png' '/resource:Setup.xaml,Setup.xaml' "/resource:$temp\Components.zip,Components.zip" "/resource:$temp\Components.sha256,Components.sha256" 'Setup.cs' 'Offline.cs' 'Version.cs'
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
