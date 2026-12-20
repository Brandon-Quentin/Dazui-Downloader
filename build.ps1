$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$sdk = (dotnet --list-sdks | Select-Object -Last 1)
if ($sdk -notmatch '^(\S+) \[(.+)\]') {throw 'Install the .NET SDK'}
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$lib = "$([Environment]::GetFolderPath('ProgramFilesX86'))\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
$references = ('mscorlib','System','System.Core','System.Xml','System.Xaml','System.Drawing','System.Web.Extensions','WindowsBase','PresentationFramework','PresentationCore','System.Windows.Forms') | ForEach-Object {"/reference:$lib\$_.dll"}
$flags = @('/nologo','/noconfig','/nostdlib+','/platform:x64','/codepage:65001','/optimize+','/deterministic+','/langversion:latest') + $references
& dotnet $csc @flags '/target:winexe' '/out:大嘴下载器.exe' '/win32manifest:app.manifest' '/win32icon:app.ico' '/resource:Main.xaml,Main.xaml' 'Engine.cs' 'History.cs' 'Main.cs'
if ($LASTEXITCODE -ne 0) {throw 'Compilation failed'}
} finally { Pop-Location }
