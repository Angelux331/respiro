# Generates src/Respiro/Assets/Respiro.ico (the ring mark) and the browser-extension icons with the drawing
# code in IconPainter.cs. The tray icon is not generated here: the app draws it live (the thread).
# Run with Windows PowerShell 5.1:  powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root 'src\Respiro\Core\IconPainter.cs'
$out = Join-Path $root 'src\Respiro\Assets\Respiro.ico'
New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
Add-Type -Path $src -ReferencedAssemblies System.Drawing
[Respiro.Core.IconPainter]::WriteIco($out)
$png = Join-Path $root 'docs\icon-256.png'
New-Item -ItemType Directory -Force (Split-Path $png) | Out-Null
$bmp = [Respiro.Core.IconPainter]::RenderMark(256)
$bmp.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
# The browser extension uses the same ring mark.
foreach ($sz in 16, 32, 48, 128) {
  $b = [Respiro.Core.IconPainter]::RenderMark($sz)
  $b.Save((Join-Path $root "src\Respiro\Block\Extension\icon$sz.png"), [System.Drawing.Imaging.ImageFormat]::Png)
  $b.Dispose()
}
Write-Output "OK $out"
