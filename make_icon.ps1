# Erzeugt app.ico (32x32, PNG-basiertes ICO) für die EXE
Add-Type -AssemblyName System.Drawing

$bmp = New-Object System.Drawing.Bitmap 32,32
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)
$brush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(0,92,158))
$g.FillEllipse($brush, 0, 0, 31, 31)
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), 2
$g.DrawRectangle($pen, 7, 11, 18, 11)
$g.DrawLine($pen, 7, 11, 16, 19)
$g.DrawLine($pen, 25, 11, 16, 19)
$g.Dispose()

$ms = New-Object System.IO.MemoryStream
$bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
$png = $ms.ToArray()
$ms.Dispose()
$bmp.Dispose()

# ICO-Container: ICONDIR (6 Bytes) + ICONDIRENTRY (16 Bytes) + PNG-Daten
$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $out
$bw.Write([UInt16]0)      # reserviert
$bw.Write([UInt16]1)      # Typ: Icon
$bw.Write([UInt16]1)      # Anzahl Bilder
$bw.Write([Byte]32)       # Breite
$bw.Write([Byte]32)       # Höhe
$bw.Write([Byte]0)        # Farbpalette
$bw.Write([Byte]0)        # reserviert
$bw.Write([UInt16]1)      # Farbebenen
$bw.Write([UInt16]32)     # Bits pro Pixel
$bw.Write([UInt32]$png.Length)
$bw.Write([UInt32]22)     # Offset der Bilddaten
$bw.Write($png)
$bw.Flush()
[System.IO.File]::WriteAllBytes("$PSScriptRoot\app.ico", $out.ToArray())
$bw.Dispose()
Write-Host "app.ico erstellt."
