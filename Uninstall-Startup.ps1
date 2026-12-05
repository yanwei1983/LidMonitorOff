$startupDir = [Environment]::GetFolderPath("Startup")
$shortcutPath = Join-Path $startupDir "LidMonitorOff.lnk"

if (Test-Path $shortcutPath) {
    Remove-Item $shortcutPath -Force
    Write-Host "已移除开机自启快捷方式: $shortcutPath"
} else {
    Write-Host "未找到开机自启快捷方式，无需移除。"
}
