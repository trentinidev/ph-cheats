# Gera packaging\workshop\preview.png (512x512) a partir do ícone assets\cheats-icon-64.png.
# Só precisa rodar de novo se o ícone ou o texto mudarem.
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot
$icon = [Drawing.Image]::FromFile((Join-Path $root 'assets\cheats-icon-64.png'))
$bmp = New-Object Drawing.Bitmap 512, 512
$g = [Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$g.TextRenderingHint = 'AntiAliasGridFit'
$g.InterpolationMode = 'HighQualityBicubic'
$g.Clear([Drawing.Color]::FromArgb(242, 242, 242))
# Faixa cinza-escura como o cabeçalho das janelas do jogo.
$g.FillRectangle((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(77, 77, 77))), 0, 330, 512, 182)
$g.DrawImage($icon, (New-Object Drawing.Rectangle 136, 50, 240, 240))
$fmt = New-Object Drawing.StringFormat
$fmt.Alignment = 'Center'
$white = [Drawing.Brushes]::White
$g.DrawString('CHEATS', (New-Object Drawing.Font 'Arial', 54, ([Drawing.FontStyle]::Bold)), $white, (New-Object Drawing.RectangleF 0, 345, 512, 80), $fmt)
$g.DrawString('Project Hospital', (New-Object Drawing.Font 'Arial', 24), (New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(220, 220, 220))), (New-Object Drawing.RectangleF 0, 430, 512, 40), $fmt)
$out = Join-Path $PSScriptRoot 'workshop\preview.png'
$bmp.Save($out, [Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose(); $icon.Dispose()
Write-Host "Gerado: $out"
