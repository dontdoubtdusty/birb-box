# Makes the wiki's pictures (resources/wiki-images/*.jpg): runs the game with --wiki-shots (the scenes are in
# WikiShots.cs), then shrinks each PNG to a JPEG so the wiki page stays small. A game window opens for a minute or
# two; leave the mouse alone while it runs. Never touches your save or settings.
# Run after the game's look changes, then run Build Birb Cube.bat so the wiki page picks the pictures up:
#   powershell -ExecutionPolicy Bypass -File tools\make-wiki-images.ps1
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$out = Join-Path $repo 'resources\wiki-images'
$tmp = Join-Path ([IO.Path]::GetTempPath()) 'birbcube-wiki-shots'
$maxWidth = 1280     # wider pictures are scaled down to this
$quality = 82        # JPEG quality, 0 to 100

# A fresh Release build of the game, run from its build folder.
Push-Location $repo
try { dotnet build -c Release --nologo -v q | Out-Host; if ($LASTEXITCODE -ne 0) { throw "The build failed." } }
finally { Pop-Location }
$exe = Join-Path $repo 'bin\Release\net10.0\BirbCube.exe'
if (-not (Test-Path $exe)) { throw "No game at $exe" }

if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
New-Item -ItemType Directory -Force $tmp | Out-Null
New-Item -ItemType Directory -Force $out | Out-Null
Start-Process -FilePath $exe -ArgumentList "--wiki-shots `"$tmp`"" -WorkingDirectory (Split-Path $exe) -Wait
$log = Join-Path $tmp 'last.txt'    # the tool run's report: a line per scene, the verdict last
if (Test-Path $log) { Get-Content $log } else { "The game wrote no report (did it crash? see crash.txt next to the exe)." }

# Each PNG, scaled down if needed, saved as a JPEG of the same name.
Add-Type -AssemblyName System.Drawing
$codec = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
$params = New-Object Drawing.Imaging.EncoderParameters 1
$params.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]$quality)
foreach ($png in Get-ChildItem $tmp -Filter *.png) {
    $src = [Drawing.Image]::FromFile($png.FullName)
    try {
        $scale = [Math]::Min(1.0, $maxWidth / $src.Width)
        $w = [int]($src.Width * $scale); $h = [int]($src.Height * $scale)
        $bmp = New-Object Drawing.Bitmap $w, $h
        $g = [Drawing.Graphics]::FromImage($bmp)
        $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.DrawImage($src, 0, 0, $w, $h)
        $g.Dispose()
        $target = Join-Path $out ($png.BaseName + '.jpg')
        $bmp.Save($target, $codec, $params)
        $bmp.Dispose()
        "saved $($png.BaseName).jpg ($w x $h)"
    }
    finally { $src.Dispose() }
}
