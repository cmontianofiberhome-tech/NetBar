param([switch]$Test)
$ErrorActionPreference='Stop'
$out=Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src=@(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | ForEach-Object FullName)
$flags=@('/nologo','/platform:x64','/optimize+','/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.Web.Extensions.dll','/reference:Accessibility.dll')
$wpf=Join-Path (Split-Path $csc) 'WPF'
$flags+=@("/reference:$wpf\UIAutomationClient.dll","/reference:$wpf\UIAutomationTypes.dll","/reference:$wpf\WindowsBase.dll")
& $csc @flags /target:winexe "/win32manifest:$PSScriptRoot\NetBar.manifest" "/out:$out\NetBar.exe" $src
if($LASTEXITCODE){throw 'NetBar build failed'}
if($Test){
    & $csc @flags /target:exe /main:NetBar.Tests "/out:$out\Checks.exe" $src "$PSScriptRoot\tests\Checks.cs" "$PSScriptRoot\tests\PositionChecks.cs"
    if($LASTEXITCODE){throw 'Test build failed'}
    & "$out\Checks.exe"
    if($LASTEXITCODE){throw 'NetBar checks failed'}
}
