# Packaging step for build.ps1 -Offline. The installed application never runs this script.
param([Parameter(Mandatory)][string]$Tools,[Parameter(Mandatory)][string]$Stage)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$pinned=[ordered]@{
    'yt-dlp.exe'='66674953FE251B89F4D08C5F0E35E0728679BD67AB3D7D05C0562AF101DD3E7A'
    'aria2c.exe'='BE2099C214F63A3CB4954B09A0BECD6E2E34660B886D4C898D260FEBFE9D70C2'
    'ffmpeg.exe'='228D7A8556258DE907FDB55F36850078EBC7680B84EC30D84EA02E99BEC1D1EB'
    'ffprobe.exe'='0FDE260F5ABD35C9CAFD96F594CC76365A780C1B73A90E35B6A3409EA1DB1BF0'
    'deno.exe'='0C4AF03C7512CD49FB3133539A75D4DF13359EA4DC60FBF0029C8303EC061B88'
}
$entries=[ordered]@{}
foreach($name in $pinned.Keys){
    $path=Join-Path $Tools $name
    if ($name -eq 'deno.exe' -and !(Test-Path -LiteralPath $path)) {
        $archive=Join-Path $Stage 'deno.zip'
        Invoke-WebRequest 'https://github.com/denoland/deno/releases/download/v2.9.9/deno-x86_64-pc-windows-msvc.zip' -OutFile $archive -TimeoutSec 600
        if((Get-FileHash -LiteralPath $archive).Hash -ne 'EFDEB5D780FABA02B4AF2DDDAAAE6B360C188F97F0E43774DF56E0240B7AEADE'){throw 'Incorrect Deno archive'}
        $path=Join-Path $Stage $name
        $zip=[IO.Compression.ZipFile]::OpenRead($archive)
        try{[IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($name),$path)}finally{$zip.Dispose()}
    }
    $entries[$name]=$path
}
$entries['LICENSE.txt']=Join-Path $PSScriptRoot 'LICENSE'
$entries['THIRD_PARTY.md']=Join-Path $PSScriptRoot 'docs/THIRD_PARTY.md'
$entries['NOTICES.md']=Join-Path $PSScriptRoot 'docs/NOTICES.md'
$zip=[IO.Compression.ZipFile]::Open((Join-Path $Stage 'Components.zip'),'Create')
try {
    $hashes=foreach($name in $entries.Keys) {
        $path=$entries[$name]
        $stream=[IO.File]::OpenRead($path)
        try {
            $hash=(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
            if ($pinned.Contains($name) -and $pinned[$name] -ne $hash){throw "Unexpected component: $name"}
            $stream.Position=0
            $output=$zip.CreateEntry($name,[IO.Compression.CompressionLevel]::Optimal).Open()
            try{$stream.CopyTo($output)}finally{$output.Dispose()}
            "$hash  $name"
        }finally{$stream.Dispose()}
    }
    [IO.File]::WriteAllLines((Join-Path $Stage 'Components.sha256'),[string[]]$hashes,[Text.UTF8Encoding]::new($false))
}finally{$zip.Dispose()}
