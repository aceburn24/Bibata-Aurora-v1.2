# Builds Bibata Aurora 1.2 Windows cursor sets.
# -Only <variant> builds just one set, e.g.  .\build.ps1 -Only Light-Normal
# -Tilt <deg> overrides the arrow lean (negative = left); -Tag <text> is appended to folder/scheme names,
# e.g.  .\build.ps1 -Only Light-Normal -Tilt -4 -Tag Tilt4   ->  Bibata-Aurora-1.2-Light-Normal-Tilt4
param([string]$Only = '', [double]$Tilt = [double]::NaN, [string]$Tag = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Add-Type -Path (Join-Path $PSScriptRoot 'CursorGen.cs'), (Join-Path $PSScriptRoot 'BibataHands.cs') -ReferencedAssemblies System.Drawing

function New-Theme($name, $fill, $line, $accent, $accent2, $accent3, $onAccent, $danger, $shadow, $inner, $fillTop, $fillBottom, $highlight) {
    $t = New-Object Theme
    $t.Name = $name
    $t.Fill = [System.Drawing.ColorTranslator]::FromHtml($fill)
    $t.Line = [System.Drawing.ColorTranslator]::FromHtml($line)
    $t.Accent = [System.Drawing.ColorTranslator]::FromHtml($accent)
    $t.Accent2 = [System.Drawing.ColorTranslator]::FromHtml($accent2)
    $t.Accent3 = [System.Drawing.ColorTranslator]::FromHtml($accent3)
    $t.OnAccent = [System.Drawing.ColorTranslator]::FromHtml($onAccent)
    $t.Danger = [System.Drawing.ColorTranslator]::FromHtml($danger)
    $t.ShadowOpacity = $shadow
    $t.InnerAccent = $inner
    $t.FillTop = [System.Drawing.ColorTranslator]::FromHtml($fillTop)
    $t.FillBottom = [System.Drawing.ColorTranslator]::FromHtml($fillBottom)
    $t.Highlight = $highlight
    $t
}

$themes = @(
    #           name    fill      outline   accent    accent2   accent3   onAccent  danger   shadow inner  fillTop   fillBottom highlight
    # Accents are Apple system colors: blue -> purple -> pink, red for "unavailable".
    # 'inner'     = width of the accent line just inside each body shape (0 turns it off).
    # 'shadow'    = strength of the two-layer shadow (0 = none).
    # fillTop/fillBottom = 3D shading of the body, lit from above. 'highlight' = top-edge gloss, 0..1.
    (New-Theme 'Light' '#FFFFFF' '#000000' '#007AFF' '#AF52DE' '#FF2D55' '#FFFFFF' '#FF3B30' 0.50   6     '#FFFFFF' '#D5DAE3'  0.0),
    (New-Theme 'Dark'  '#000000' '#FFFFFF' '#0A84FF' '#BF5AF2' '#FF375F' '#FFFFFF' '#FF453A' 0.60   6     '#3A3A40' '#000000'  0.45)
)

# Sizes: the original big sets plus Small sets that match the Windows default arrow (~12x19 px at 32 px).
#   Suffix goes on the folder / scheme name; Scale is the drawing size inside the canvas.
#   Listed small -> big; the preview page follows this order.
$sizes = @(
    @{ Suffix = '-Small';  Scale = 0.73; Label = 'Small' },
    @{ Suffix = '-Normal'; Scale = 0.86; Label = 'Normal' },   # halfway between Small and Big
    @{ Suffix = '';        Scale = 1.0;  Label = 'Big' }
)

# Two editions of every set:
#   animated -> cursors\animated\  every cursor is an .ani (accent flow + small hotspot-safe motions)
#   static   -> cursors\static\    classic .cur files (Busy/Working still spin); scheme names end in -Static
$modes = @(
    @{ Animate = $true;  Folder = 'animated'; Suffix = '' },
    @{ Animate = $false; Folder = 'static';   Suffix = '-Static' }
)
if (-not [double]::IsNaN($Tilt)) { [CursorGen]::SetTilt($Tilt) }
# PNG-compressed images inside the cursor files: about 3-4x smaller, verified to load in Windows.
[CursorGen]::PngImages = $true

# temporary sprite strips for preview.html (embedded, then deleted)
$spriteRoot = Join-Path $env:TEMP "bmm-sprites"
New-Item -ItemType Directory -Force (Join-Path $root 'screenshots') | Out-Null
$infTemplate = Get-Content (Join-Path $PSScriptRoot 'install.inf.template') -Raw
$sections = @()
$builtDirs = @()
foreach ($mode in $modes) {
 [CursorGen]::AnimateAll = $mode.Animate
 $lastSize = ''
 foreach ($sz in $sizes) {
  [CursorGen]::SetContentScale($sz.Scale)
  foreach ($t in $themes) {
    $variant = "$($t.Name)$($sz.Suffix)"                     # e.g. Dark, Dark-Small
    if ($Only -and $variant -ne $Only) { continue }
    if ($Tag) { $variant = "$variant-$Tag" }
    $scheme = "Bibata-Aurora-1.2-$variant$($mode.Suffix)"   # e.g. ...-Dark-Small-Static
    $dir = Join-Path $root "cursors\$($mode.Folder)\$scheme"
    # screenshots come from the animated pass (static frames look the same)
    $shot = if ($mode.Animate) { Join-Path $root "screenshots\preview-$variant.png" } else { Join-Path $env:TEMP 'bmm-static-sheet.png' }
    [CursorGen]::Build($t, $dir, $shot)
    # installer: point each entry at whichever file was generated (.ani when animated, else .cur)
    $inf = $infTemplate.Replace('{{NAME}}', $scheme)
    Get-ChildItem $dir -Filter *.ani | ForEach-Object { $inf = $inf.Replace("$($_.BaseName).cur", $_.Name) }
    $inf | Out-File (Join-Path $dir 'install.inf') -Encoding ascii
    $builtDirs += $dir
    Write-Host "Built $dir"

    # preview page: animated edition only, grouped by size (Small -> Normal -> Big)
    if (-not $mode.Animate) { continue }
    if ($sz.Label -ne $lastSize) { $sections += "<h2 class=""size"">$($sz.Label)</h2>"; $lastSize = $sz.Label }
    $sprites = [CursorGen]::BuildSprites($t, (Join-Path $spriteRoot $variant))
    $cells = foreach ($s in $sprites) {
        $name, $n = $s.Split(':')
        $anim = if ([int]$n -gt 1) { " anim" } else { "" }
        # real loop length: spinners 30 frames x 2 jiffies = 1 s, ambient 24 x 4 = 1.6 s
        $dur = if ([int]$n -ge 30) { '1s' } else { '1.6s' }
        # embed as data URI so the page is self-contained (works opened from anywhere)
        $b64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $spriteRoot "$variant\$name.png")))
        "<figure><div class=""cur$anim"" style=""--n:$n;--d:$dur;background-image:url(data:image/png;base64,$b64)""></div><figcaption>$name</figcaption></figure>"
    }
    $bg = if ($t.Fill.GetBrightness() -gt 0.5) { 'dark' } else { 'light' }
    $sections += "<section class=""$bg""><h3>$($t.Name) &middot; $($sz.Label)</h3><div class=""grid"">$($cells -join '')</div></section>"
  }
 }
}
[CursorGen]::SetContentScale(1.0)
[CursorGen]::AnimateAll = $true

$html = @"
<!doctype html>
<html lang="en"><head><meta charset="utf-8"><title>Bibata Aurora 1.2 - preview</title>
<style>
  body { margin: 0; font: 14px/1.4 system-ui, sans-serif; background: #f4f4f6; color: #1c1c1e; }
  header { padding: 24px 32px 8px; } h1 { margin: 0; font-size: 22px; } p { margin: 4px 0 0; color: #6e6e73; }
  section { margin: 16px 32px; padding: 20px 24px 24px; border-radius: 16px; }
  section.light { background: linear-gradient(135deg, #e9ecf3, #dfe6f2); }
  section.dark  { background: linear-gradient(135deg, #2b2d33, #1d1e22); color: #f2f2f7; }
  h3 { margin: 0 0 12px; font-size: 15px; }
  h2.size { margin: 28px 32px 0; font-size: 18px; }
  .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(112px, 1fr)); gap: 8px; }
  figure { margin: 0; text-align: center; } figcaption { font-size: 12px; opacity: .7; }
  .cur { width: 96px; height: 96px; margin: 0 auto; background-repeat: no-repeat;
         background-size: calc(var(--n) * 96px) 96px; }
  .anim { animation: play var(--d, 1s) steps(var(--n)) infinite; }
  @keyframes play { to { background-position: calc(var(--n) * -96px) 0; } }
  button { margin-top: 10px; padding: 6px 12px; border-radius: 8px; border: 1px solid #c7c7cc; background: #fff; cursor: pointer; }
</style></head><body>
<header><h1>Bibata Aurora 1.2</h1>
<p>Animated edition, grouped Small &rarr; Normal &rarr; Big, looping at real speed. The static edition looks the same, without the ambient motion.</p>
<button onclick="document.querySelectorAll('section').forEach(s=>{s.classList.toggle('light');s.classList.toggle('dark')})">Swap backgrounds</button>
</header>
$($sections -join "`n")
</body></html>
"@
$html | Out-File (Join-Path $root 'preview.html') -Encoding utf8
Write-Host "Preview: $(Join-Path $root 'preview.html')"
Remove-Item $spriteRoot -Recurse -Force -ErrorAction SilentlyContinue

# One downloadable zip per set (dist\<scheme>.zip) - the README's download buttons link to these.
if (-not $Tag) {
    $dist = Join-Path $root 'dist'
    New-Item -ItemType Directory -Force $dist | Out-Null
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    foreach ($d in $builtDirs) {
        $zip = Join-Path $dist ((Split-Path $d -Leaf) + '.zip')
        if (Test-Path $zip) { Remove-Item $zip -Force }
        # entries named "<set>/<file>" with forward slashes (portable); the zip contains the set folder itself
        $leaf = Split-Path $d -Leaf
        $archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
        try {
            Get-ChildItem $d -File | ForEach-Object {
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, "$leaf/$($_.Name)", [IO.Compression.CompressionLevel]::Optimal)
            }
        } finally { $archive.Dispose() }
    }
    Write-Host "Zipped $($builtDirs.Count) sets into $dist"
}

# Verify: ask Windows itself (user32 LoadCursorFromFile, what the Mouse control panel uses) to load
# every generated file. Catches files Windows would reject as "missing or corrupt" at install time.
Add-Type -Namespace CursorCheck -Name User32 -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr LoadCursorFromFile(string path);
[DllImport("user32.dll")] public static extern bool DestroyCursor(IntPtr h);
'@
$bad = @()
foreach ($d in $builtDirs) {
    Get-ChildItem $d -Include *.cur, *.ani -Recurse | ForEach-Object {
        $h = [CursorCheck.User32]::LoadCursorFromFile($_.FullName)
        if ($h -eq [IntPtr]::Zero) { $bad += "$(Split-Path $d -Leaf)\$($_.Name)" } else { [void][CursorCheck.User32]::DestroyCursor($h) }
    }
}
if ($bad.Count) { Write-Warning "Windows could NOT load: $($bad -join ', ')" } else { Write-Host "Verified: Windows loads every cursor file." }
