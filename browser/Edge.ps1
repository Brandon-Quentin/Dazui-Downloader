param([switch]$Remove)
$ErrorActionPreference='Stop'
$key='HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\com.dazui.preview'
$manifest=Join-Path $PSScriptRoot 'host.json'
$current=if(Test-Path -LiteralPath $key){(Get-Item -LiteralPath $key).GetValue('')}
if($Remove){
    if($current -eq $manifest){
        $handle=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\Microsoft\Edge\NativeMessagingHosts\com.dazui.preview',$true)
        try{if($handle.GetValue('') -eq $manifest){$handle.DeleteValue('',$false)}}finally{$handle.Dispose()}
    }
    return
}
foreach($file in 'host.json','DazuiPreview.exe','extension\manifest.json','..\大嘴下载器.exe'){
    if(!(Test-Path -LiteralPath (Join-Path $PSScriptRoot $file))){throw "Missing: $file"}
}
if(!(Test-Path -LiteralPath $key)){New-Item -Path $key -Force | Out-Null}
Set-Item -LiteralPath $key -Value $manifest
if((Get-Item -LiteralPath $key).GetValue('') -ne $manifest){throw 'Registration failed'}
Write-Output 'Edge native host registered for current user.'
