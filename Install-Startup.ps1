$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$targetExe = Join-Path $scriptDir "LidMonitorOff.exe"
$startupDir = [Environment]::GetFolderPath("Startup")
$shortcutPath = Join-Path $startupDir "LidMonitorOff.lnk"

if (-not (Test-Path $targetExe)) {
    throw "未找到 $targetExe，请先运行 Build.ps1 编译。"
}

$wsh = New-Object -ComObject WScript.Shell
$shortcut = $wsh.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $targetExe
$shortcut.WorkingDirectory = $scriptDir
$shortcut.Description = "合盖后自动关闭外接显示器，开盖自动亮屏"
$shortcut.Save()

Write-Host "已添加开机自启快捷方式: $shortcutPath"
