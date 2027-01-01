$ErrorActionPreference = 'Stop'

$rootDir = Split-Path -Parent $PSScriptRoot
$srcDir  = $PSScriptRoot
$stage   = Join-Path $srcDir '_obj'

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpf = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'

if (-not (Test-Path $csc)) {
    throw "未找到 Windows 内置 C# 编译器: $csc"
}

if (Test-Path $stage) {
    Remove-Item $stage -Recurse -Force
}
New-Item -ItemType Directory -Path $stage -Force | Out-Null

$assetsDir = Join-Path $srcDir 'Assets'
New-Item -ItemType Directory -Path $assetsDir -Force | Out-Null

Write-Host '[1/4] 生成高清软件图标...'
& $csc /nologo /target:exe /optimize+ `
    /out:"$stage\IconGen.exe" `
    /r:System.Drawing.dll `
    "$srcDir\Tools\IconGen.cs"
if ($LASTEXITCODE -ne 0) { throw 'IconGen 编译失败' }
& "$stage\IconGen.exe" $assetsDir

Write-Host '[2/4] 编译主程序 米白便签.exe ...'
& $csc /nologo /target:winexe /optimize+ `
    /out:"$stage\米白便签.exe" `
    /win32icon:"$assetsDir\app.ico" `
    /win32manifest:"$assetsDir\app.manifest" `
    /resource:"$assetsDir\app.ico,MeiBaiNotes.app.ico" `
    /r:"$wpf\PresentationFramework.dll" `
    /r:"$wpf\PresentationCore.dll" `
    /r:"$wpf\WindowsBase.dll" `
    /r:System.Xaml.dll `
    /r:System.Runtime.Serialization.dll `
    /r:System.Xml.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    "$srcDir\App\Models.cs" `
    "$srcDir\App\StorageService.cs" `
    "$srcDir\App\UiHelpers.cs" `
    "$srcDir\App\CreamDialog.cs" `
    "$srcDir\App\GlobalHotkeyManager.cs" `
    "$srcDir\App\RgbColorDialog.cs" `
    "$srcDir\App\SettingsWindow.cs" `
    "$srcDir\App\StickyNoteWindow.cs" `
    "$srcDir\App\ManagerWindow.cs" `
    "$srcDir\App\AppController.cs" `
    "$srcDir\App\Program.cs"
if ($LASTEXITCODE -ne 0) { throw '米白便签.exe 编译失败' }

Write-Host '[3/4] 编译纯净卸载程序 Uninstall.exe ...'
& $csc /nologo /target:winexe /optimize+ `
    /out:"$stage\Uninstall.exe" `
    /win32icon:"$assetsDir\app.ico" `
    /win32manifest:"$assetsDir\app.manifest" `
    /resource:"$assetsDir\app.ico,MeiBaiNotes.app.ico" `
    /r:"$wpf\PresentationFramework.dll" `
    /r:"$wpf\PresentationCore.dll" `
    /r:"$wpf\WindowsBase.dll" `
    /r:System.Xaml.dll `
    "$srcDir\Installer\Uninstaller.cs"
if ($LASTEXITCODE -ne 0) { throw 'Uninstall.exe 编译失败' }

function Compress-GZipFile([string]$inFile, [string]$outFile) {
    $bytes = [System.IO.File]::ReadAllBytes($inFile)
    $fs = [System.IO.File]::Create($outFile)
    $gz = New-Object System.IO.Compression.GZipStream($fs, [System.IO.Compression.CompressionMode]::Compress)
    $gz.Write($bytes, 0, $bytes.Length)
    $gz.Close()
    $fs.Close()
}

Compress-GZipFile "$stage\米白便签.exe" "$stage\AppExe.gz"
Compress-GZipFile "$stage\Uninstall.exe" "$stage\UninstallExe.gz"

Write-Host '[4/4] 打包生成 Windows 安装包 米白便签_安装包_Setup.exe ...'
$setupOut = Join-Path $rootDir '米白便签_安装包_Setup.exe'
& $csc /nologo /target:winexe /optimize+ `
    /out:$setupOut `
    /win32icon:"$assetsDir\setup.ico" `
    /win32manifest:"$assetsDir\app.manifest" `
    /resource:"$assetsDir\setup.ico,MeiBaiInstaller.setup.ico" `
    /resource:"$assetsDir\app.ico,MeiBaiInstaller.app.ico" `
    /resource:"$stage\AppExe.gz,Payload.AppExe.gz" `
    /resource:"$stage\UninstallExe.gz,Payload.UninstallExe.gz" `
    /r:"$wpf\PresentationFramework.dll" `
    /r:"$wpf\PresentationCore.dll" `
    /r:"$wpf\WindowsBase.dll" `
    /r:System.Xaml.dll `
    /r:System.Windows.Forms.dll `
    "$srcDir\Installer\Installer.cs"
if ($LASTEXITCODE -ne 0) { throw '安装包 Setup.exe 编译失败' }

# Output Portable Edition
$portableDir = Join-Path $rootDir '绿色免安装版'
New-Item -ItemType Directory -Path $portableDir -Force | Out-Null
Copy-Item "$stage\米白便签.exe" (Join-Path $portableDir '米白便签.exe') -Force
Set-Content -Path (Join-Path $portableDir 'portable.flag') -Value 'portable=1' -Encoding UTF8

# Cleanup staging
Remove-Item $stage -Recurse -Force

Write-Host ''
Write-Host '============================================'
Write-Host '构建成功！输出文件：'
Write-Host "  安装包: $setupOut"
Write-Host "  绿色版: $(Join-Path $portableDir '米白便签.exe')"
Write-Host '============================================'
