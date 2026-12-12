Add-Type -AssemblyName System.Drawing
$dst = Join-Path (Get-Location) 'Personal_Accounting\Resources\Raw\appearance'
New-Item -ItemType Directory -Force -Path $dst | Out-Null
$enc = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
foreach ($n in 'mint','dusk','ocean','bloom') {
    $src = Join-Path (Get-Location) ".build_tmp\appearance_$n.jpg"
    $img = [System.Drawing.Image]::FromFile($src)
    $w = 720
    $h = [int](720 * $img.Height / $img.Width)
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.DrawImage($img, 0, 0, $w, $h)
    $img.Dispose(); $g.Dispose()
    $ep = New-Object System.Drawing.Imaging.EncoderParameters(1)
    $ep.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter([System.Drawing.Imaging.Encoder]::Quality, [long]78)
    $bmp.Save((Join-Path $dst "appearance_$n.jpg"), $enc, $ep)
    $bmp.Dispose()
    "OK appearance_$n.jpg"
}
Get-ChildItem $dst | ForEach-Object { "{0}  {1:N0} bytes" -f $_.Name, $_.Length }
