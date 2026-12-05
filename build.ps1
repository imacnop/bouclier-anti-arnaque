# Compile BouclierAntiArnaque.exe avec le csc intégré à Windows (aucune installation nécessaire).
$ErrorActionPreference = 'Stop'
$ici = $PSScriptRoot
Add-Type -AssemblyName System.Drawing

# --- Icône : panneau STOP rouge, plusieurs tailles en PNG dans un .ico ---
function New-StopPng([int]$t) {
    $bmp = New-Object System.Drawing.Bitmap $t, $t
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'
    $c = $t / 2.0; $r = $t * 0.48
    $pts = for ($i = 0; $i -lt 8; $i++) {
        $a = [Math]::PI / 8 + $i * [Math]::PI / 4
        New-Object System.Drawing.PointF ([float]($c + $r * [Math]::Cos($a))), ([float]($c + $r * [Math]::Sin($a)))
    }
    $g.FillPolygon((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)), $pts)
    $r2 = $r * 0.9
    $pts2 = for ($i = 0; $i -lt 8; $i++) {
        $a = [Math]::PI / 8 + $i * [Math]::PI / 4
        New-Object System.Drawing.PointF ([float]($c + $r2 * [Math]::Cos($a))), ([float]($c + $r2 * [Math]::Sin($a)))
    }
    $g.FillPolygon((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(204, 20, 30))), $pts2)
    if ($t -ge 32) {
        $f = New-Object System.Drawing.Font 'Arial Black', ([float]($t * 0.2)), ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
        $sf = New-Object System.Drawing.StringFormat; $sf.Alignment = 'Center'; $sf.LineAlignment = 'Center'
        $g.DrawString('STOP', $f, [System.Drawing.Brushes]::White, (New-Object System.Drawing.RectangleF 0, 0, $t, $t), $sf)
    }
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    , $ms.ToArray()
}
$tailles = 256, 48, 32, 16
$pngs = foreach ($t in $tailles) { , (New-StopPng $t) }
$ico = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $ico
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$tailles.Count)
$offset = 6 + 16 * $tailles.Count
for ($i = 0; $i -lt $tailles.Count; $i++) {
    $t = $tailles[$i]; $b = if ($t -ge 256) { 0 } else { $t }
    $w.Write([byte]$b); $w.Write([byte]$b); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32)
    $w.Write([UInt32]$pngs[$i].Length); $w.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $ici 'icone.ico'), $ico.ToArray())

# --- Compilation ---
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:winexe /optimize+ /codepage:65001 `
    "/win32icon:$ici\icone.ico" /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "/out:$ici\BouclierAntiArnaque.exe" "$ici\Program.cs" "$ici\Veille.cs" "$ici\Installation.cs"
if ($LASTEXITCODE -ne 0) { throw "Échec de la compilation" }
Write-Host "OK : $ici\BouclierAntiArnaque.exe"
