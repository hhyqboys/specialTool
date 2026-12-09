param(
    [Parameter(Mandatory = $true)][string]$SourceUrl,
    [Parameter(Mandatory = $true)][string]$IcoPath,
    [string]$PngOut = ""
)

$ErrorActionPreference = 'Stop'
if (-not ("System.Drawing.Bitmap" -as [type])) {
    Add-Type -AssemblyName System.Drawing.Common
    if (-not ("System.Drawing.Bitmap" -as [type])) { Add-Type -AssemblyName System.Drawing }
}

# 1. 下载源图
$tmpPng = Join-Path $env:TEMP ("icon_src_{0}.png" -f [guid]::NewGuid().ToString('N'))
Invoke-WebRequest -Uri $SourceUrl -OutFile $tmpPng -UseBasicParsing

$src = [System.Drawing.Bitmap]::FromFile($tmpPng)
$srcW = $src.Width; $srcH = $src.Height

# 2. 找非白色内容包围盒（去掉四周白边）
$rect = New-Object System.Drawing.Rectangle 0, 0, $src.Width, $src.Height
$data = $src.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$bytes = New-Object byte[] ($data.Stride * $data.Height)
[System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $bytes, 0, $bytes.Length)
$src.UnlockBits($data)

$minX = $src.Width; $minY = $src.Height; $maxX = -1; $maxY = -1
for ($y = 0; $y -lt $src.Height; $y++) {
    $row = $y * $data.Stride
    for ($x = 0; $x -lt $src.Width; $x++) {
        $i = $row + $x * 4
        $a = $bytes[$i + 3]
        if ($a -lt 16) { continue }
        $b = $bytes[$i]; $g = $bytes[$i + 1]; $r = $bytes[$i + 2]
        if ($r -gt 246 -and $g -gt 246 -and $b -gt 246) { continue }
        if ($x -lt $minX) { $minX = $x }
        if ($x -gt $maxX) { $maxX = $x }
        if ($y -lt $minY) { $minY = $y }
        if ($y -gt $maxY) { $maxY = $y }
    }
}

if ($maxX -lt 0) { $minX = 0; $minY = 0; $maxX = $src.Width - 1; $maxY = $src.Height - 1 }

$cropW = $maxX - $minX + 1
$cropH = $maxY - $minY + 1
$cropRect = New-Object System.Drawing.Rectangle $minX, $minY, $cropW, $cropH
$cropped = $src.Clone($cropRect, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$src.Dispose()

# 3. 生成各尺寸：先高质量缩放，再把圆角外的像素置透明
$sizes = @(256, 128, 64, 48, 32, 16)
$images = @{}
foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.DrawImage($cropped, (New-Object System.Drawing.Rectangle 0, 0, $s, $s))
    $g.Dispose()

    # 圆角透明蒙版（半径 18%）
    $radius = [Math]::Max(2.0, $s * 0.18)
    $r2 = $radius * $radius
    $rr = New-Object System.Drawing.Rectangle 0, 0, $s, $s
    $bd = $bmp.LockBits($rr, [System.Drawing.Imaging.ImageLockMode]::ReadWrite, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $buf = New-Object byte[] ($bd.Stride * $bd.Height)
    [System.Runtime.InteropServices.Marshal]::Copy($bd.Scan0, $buf, 0, $buf.Length)
    for ($y = 0; $y -lt $s; $y++) {
        for ($x = 0; $x -lt $s; $x++) {
            $inside = $true
            if ($x -lt $radius -and $y -lt $radius) {
                $dx = $radius - $x; $dy = $radius - $y
                if (($dx * $dx + $dy * $dy) -gt $r2) { $inside = $false }
            }
            elseif (($x -ge ($s - $radius)) -and $y -lt $radius) {
                $dx = $x - ($s - $radius); $dy = $radius - $y
                if (($dx * $dx + $dy * $dy) -gt $r2) { $inside = $false }
            }
            elseif ($x -lt $radius -and ($y -ge ($s - $radius))) {
                $dx = $radius - $x; $dy = $y - ($s - $radius)
                if (($dx * $dx + $dy * $dy) -gt $r2) { $inside = $false }
            }
            elseif (($x -ge ($s - $radius)) -and ($y -ge ($s - $radius))) {
                $dx = $x - ($s - $radius); $dy = $y - ($s - $radius)
                if (($dx * $dx + $dy * $dy) -gt $r2) { $inside = $false }
            }
            if (-not $inside) {
                $i = $y * $bd.Stride + $x * 4
                $buf[$i + 3] = 0
            }
            else {
                # 把残留的近白像素也置透明，避免圆角处出现白边
                $i = $y * $bd.Stride + $x * 4
                if ($buf[$i] -ge 235 -and $buf[$i + 1] -ge 235 -and $buf[$i + 2] -ge 235) {
                    $buf[$i + 3] = 0
                }
            }
        }
    }
    [System.Runtime.InteropServices.Marshal]::Copy($buf, 0, $bd.Scan0, $buf.Length)
    $bmp.UnlockBits($bd)
    $images[$s] = $bmp
}

if ($PngOut) {
    $images[256].Save($PngOut, [System.Drawing.Imaging.ImageFormat]::Png)
}

# 4. 组装 ICO（<=64 用 32bpp DIB，256 用 PNG）
function Get-DibBytes([System.Drawing.Bitmap]$bmp) {
    $w = $bmp.Width; $h = $bmp.Height
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter $ms
    # BITMAPINFOHEADER
    $bw.Write([UInt32]40); $bw.Write([Int32]$w); $bw.Write([Int32]($h * 2))
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]0)
    $bw.Write([UInt32]($w * $h * 4)); $bw.Write([Int32]0); $bw.Write([Int32]0)
    $bw.Write([UInt32]0); $bw.Write([UInt32]0)
    # 像素：自下而上
    for ($y = $h - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $w; $x++) {
            $c = $bmp.GetPixel($x, $y)
            $bw.Write([byte]$c.B); $bw.Write([byte]$c.G); $bw.Write([byte]$c.R); $bw.Write([byte]$c.A)
        }
    }
    # AND 掩码（全 0，行按 4 字节对齐）
    $maskRow = [Math]::Ceiling($w / 32.0) * 4
    $mask = New-Object byte[] ($maskRow * $h)
    $bw.Write($mask)
    $bw.Flush()
    $result = [byte[]]$ms.ToArray()
    $bw.Dispose(); $ms.Dispose()
    return ,$result
}

$blobs = @{}
foreach ($s in $sizes) {
    if ($s -eq 256) {
        $ms = New-Object System.IO.MemoryStream
        $images[$s].Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $blobs[$s] = $ms.ToArray()
        $ms.Dispose()
    }
    else {
        $blobs[$s] = Get-DibBytes $images[$s]
    }
}

$all = New-Object System.IO.MemoryStream
$bwIco = New-Object System.IO.BinaryWriter $all
$bwIco.Write([UInt16]0); $bwIco.Write([UInt16]1); $bwIco.Write([UInt16]$sizes.Count)

$offset = 6 + 16 * $sizes.Count
foreach ($s in $sizes) {
    $wh = if ($s -eq 256) { 0 } else { $s }
    $bwIco.Write([byte]$wh); $bwIco.Write([byte]$wh)
    $bwIco.Write([byte]0); $bwIco.Write([byte]0)
    $bwIco.Write([UInt16]1); $bwIco.Write([UInt16]32)
    $bwIco.Write([UInt32]$blobs[$s].Length)
    $bwIco.Write([UInt32]$offset)
    $offset += $blobs[$s].Length
}
foreach ($s in $sizes) { $bwIco.Write([byte[]]$blobs[$s]) }
$bwIco.Flush()
[System.IO.File]::WriteAllBytes($IcoPath, $all.ToArray())
$bwIco.Dispose(); $all.Dispose()

foreach ($s in $sizes) { $images[$s].Dispose() }
$cropped.Dispose()
Remove-Item $tmpPng -Force -ErrorAction SilentlyContinue

"ICO: {0} ({1} bytes), crop {2}x{3} from {4}x{5}" -f $IcoPath, (Get-Item $IcoPath).Length, $cropW, $cropH, $srcW, $srcH
