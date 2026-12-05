$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$csFile = Join-Path $scriptDir "LidMonitorOff.cs"
$exeFile = Join-Path $scriptDir "LidMonitorOff.exe"
$icoFile = Join-Path $scriptDir "app.ico"

if (-not (Test-Path $icoFile)) {
    & (Join-Path $scriptDir "Generate-Icon.ps1")
}

$csc = Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) "csc.exe"
& $csc /nologo /utf8output /target:winexe /optimize+ /win32icon:$icoFile /out:$exeFile /reference:System.Windows.Forms.dll /reference:System.Drawing.dll $csFile
if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码: $LASTEXITCODE"
}
Write-Host "编译成功: $exeFile"
