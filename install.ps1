param([switch]$Remove)
$ErrorActionPreference='Stop'
$dir=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\NetBar'
$exe=Join-Path $dir 'NetBar.exe'
$source=Join-Path $PSScriptRoot 'build\NetBar.exe'
$startup=Join-Path ([Environment]::GetFolderPath('Startup')) 'NetBar.lnk'
$program=Join-Path ([Environment]::GetFolderPath('Programs')) 'NetBar.lnk'
$shell=New-Object -ComObject WScript.Shell
foreach($path in $startup,$program){
    if((Test-Path -LiteralPath $path) -and $shell.CreateShortcut($path).TargetPath -ne $exe){throw "Shortcut already belongs to another program: $path"}
}
if($Remove){
    $current=Get-Process -Name NetBar -ErrorAction SilentlyContinue | Where-Object Path -eq $exe
    if($current){
        $stop=[Threading.EventWaitHandle]::OpenExisting('Local\NetBar.SpeedMonitor.Close')
        try{[void]$stop.Set()}finally{$stop.Dispose()}
        if(!$current.WaitForExit(6000)){throw 'Exit NetBar before removing it.'}
    }
    foreach($path in $startup,$program,$exe){
        if(Test-Path -LiteralPath $path -PathType Leaf){Remove-Item -LiteralPath $path}
    }
    'NetBar removed. The local settings and usage data were kept.'
    return
}
if(!(Test-Path -LiteralPath $source -PathType Leaf)){throw 'Build the app first.'}
if(Get-Process -Name NetBar -ErrorAction SilentlyContinue){throw 'Close the existing NetBar before installation.'}
if(Test-Path -LiteralPath $exe){throw 'The destination already contains NetBar. Remove the existing installation first.'}
New-Item -Path $dir -ItemType Directory -Force | Out-Null
Copy-Item -LiteralPath $source -Destination $exe
if((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $exe).Hash){throw 'The installed file does not match the tested build.'}
foreach($path in $program,$startup){
    $link=$shell.CreateShortcut($path)
    $link.TargetPath=$exe
    $link.WorkingDirectory=$dir
    $link.Description='NetBar network monitor'
    $link.Arguments=if($path -eq $startup){'--startup'}else{''}
    $link.Save()
    $saved=$shell.CreateShortcut($path)
    if($saved.TargetPath -ne $exe -or $saved.Arguments -ne $link.Arguments){throw "Shortcut did not save: $path"}
}
Start-Process -FilePath $startup -WindowStyle Hidden
Start-Sleep -Seconds 3
$running=@(Get-Process -Name NetBar -ErrorAction SilentlyContinue | Where-Object Path -eq $exe)
if($running.Count -ne 1){throw 'NetBar startup check failed.'}
[pscustomobject]@{Installed=$exe;Startup=$startup;Program=$program;PID=$running[0].Id;Responsive=$running[0].Responding}
