# Render the existing wizard artwork at the native WixUI bitmap sizes.
param([Parameter(Mandatory)][string]$Root, [Parameter(Mandatory)][string]$Stage)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-WizardBitmap([string]$Name, [int]$Height, [scriptblock]$Draw) {
    $image = [System.Drawing.Bitmap]::new(493, $Height, [System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $canvas = [System.Drawing.Graphics]::FromImage($image)
    try {
        $canvas.Clear([System.Drawing.Color]::White)
        $canvas.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $canvas.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        & $Draw $canvas
        $image.Save((Join-Path $Stage $Name), [System.Drawing.Imaging.ImageFormat]::Bmp)
    } finally {
        $canvas.Dispose()
        $image.Dispose()
    }
}

function Add-WizardArtwork($Canvas, [string]$File, [int]$X, [int]$Y, [int]$Width, [int]$Height) {
    $asset = [System.Drawing.Image]::FromFile((Join-Path $Root $File))
    try { $Canvas.DrawImage($asset, $X, $Y, $Width, $Height) } finally { $asset.Dispose() }
}

New-WizardBitmap 'welcome.bmp' 312 {
    param($g)
    $g.SetClip([System.Drawing.Rectangle]::new(0, 0, 156, 312))
    Add-WizardArtwork $g 'dist/bay.png' -15 0 186 312
    Add-WizardArtwork $g 'data/banner.png' 10 27 136 36
    $g.ResetClip()
    $stripe = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(246, 31, 111))
    try { $g.FillRectangle($stripe, 156, 0, 2, 312) } finally { $stripe.Dispose() }
}
New-WizardBitmap 'banner.bmp' 58 {
    param($g)
    Add-WizardArtwork $g 'dist/icon.png' 441 9 39 39
    $line = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        [System.Drawing.Rectangle]::new(0, 0, 493, 3),
        [System.Drawing.Color]::FromArgb(255, 109, 36),
        [System.Drawing.Color]::FromArgb(239, 0, 135), 0.0)
    try { $g.FillRectangle($line, 0, 55, 493, 3) } finally { $line.Dispose() }
}

# Keep the full original notices readable in the Windows Installer licence control.
function ConvertTo-WizardRtf([string]$Text) {
    $escaped = $Text.Replace('\','\\').Replace('{','\{').Replace('}','\}')
    $escaped = $escaped -replace '\r?\n', '\par '
    [regex]::Replace($escaped, '[^\x00-\x7F]', {
        param($m)
        $code = [int][char]$m.Value
        if ($code -gt 32767) { $code -= 65536 }
        '\u' + $code + '?'
    })
}

$rtf = '{\rtf1\ansi\deff0{\fonttbl{\f0 Segoe UI;}}\uc1\f0\fs18 '
$rtf += '\b Kerosene Setup for Windows\b0\par '
$rtf += 'This community installer adds the wizard to your Start menu. Open it to choose your game folders and addons. '
$rtf += 'Removing the wizard leaves your mods and backups in place.\par\par '
foreach ($entry in @(
    @('Kerosene', 'LICENSE'),
    @('ViceHook', 'sdk/vicehook/LICENSE'),
    @('Third-party notices', 'release/THIRD-PARTY.txt')
)) {
    $rtf += '\b ' + $entry[0] + '\b0\par '
    $rtf += ConvertTo-WizardRtf ([IO.File]::ReadAllText((Join-Path $Root $entry[1])))
    $rtf += '\par '
}
$rtf += '\b Bouncy Castle\b0\par '
$rtf += ConvertTo-WizardRtf ([IO.File]::ReadAllText((Join-Path $Stage 'BouncyCastle-LICENSE.md')))
$rtf += '\par\b WiX Toolset (Windows Installer host)\b0\par '
$rtf += ConvertTo-WizardRtf ([IO.File]::ReadAllText((Join-Path $Stage 'tools\wix\bin\LICENSE.TXT')))
[IO.File]::WriteAllText((Join-Path $Stage 'terms.rtf'), $rtf + '}', [Text.Encoding]::ASCII)
