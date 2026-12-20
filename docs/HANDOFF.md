# Handoff — Bibata Aurora 1.2

This file explains what was built, how it works, and where to edit each part.
Build and install steps are in `README.md`.

## Direction

The shapes follow **Bibata** and the accents follow **Apple**. The arrow is **Bibata Original's
own arrow**, the sharp-edge `left_ptr.svg` copied from the source. The look is thin, modern and HD:
a slim outline, a thin accent line inside every shape, and supersampled rendering with high-DPI sizes.

- Shapes are solid and sharp, in the Bibata style. There are no decorative extras: no divider
  bar on the resize arrows and no center dot on the move cursor.
- The arrow and the hand **shapes** are exactly Bibata's, with their paths copied verbatim from the
  Bibata source (see *Credits*). Every cursor, the hands included, uses the same outline weight.
- **Inside accent:** every body shape has a thin blue → purple → pink gradient line just inside its
  outline. Line glyphs (the I-beam and crosshair) get a thin gradient core instead.
- Both loading cursors share one look: a ring with a spinning arc that runs **blue → purple → pink**.
  Busy is the large ring. Work is the arrow with a mini ring at its lower-right.
- The Apple touches are the contrasting outline, the soft shadow, the system accent colors and the thin curved I-beam.

## Credits / license

The hand shapes come from **Bibata Cursor** by Abdulkaiz Khatri (ful1e5), which is licensed
under **GPL-3.0**: https://github.com/ful1e5/Bibata_Cursor. The source is in
`E:\Downloads\cursor\Bibata_Cursor-main`: `svg/groups/hand/*.svg` for the hands and
`svg/groups/original/left_ptr.svg` for the arrow. The hotspots come from
`configs/normal/win_rg.build.toml`. If you share or publish this theme, release it under GPL-3.0
and keep this credit.

## Status

- ✅ The Light and Dark sets are generated: 21 cursors each, with 2 animated (`Work.ani`, `Busy.ani`).
- ✅ Each `.cur` file holds 32, 48, 64, 96 and 128 px images (100% up to 400% scaling), all drawn at 4× and downscaled.
- ✅ Each `.ani` file holds 32 to **96** px images. **Don't add 128 px to animated cursors:** Windows' `.ani` loader
  rejects the whole file ("missing or corrupt" at install) if any frame contains a 128 px image. This was
  confirmed with `LoadCursorFromFile`, and 96 px works. This lives in `AniSizes` in `CursorGen.cs`.
- ✅ `build.ps1` ends by asking Windows to load every generated file. It prints
  "Verified: Windows loads every cursor file." or a warning that lists any file that fails.
- ✅ The real 32 px rendering has been checked for faint lines. The outline and accent still read clearly.
- ℹ️ The HD sizes make files bigger: about 130 KB per `.cur` and about 2 MB per `.ani`. To shrink them, drop
  the largest entry from `Sizes` / `AniSizes`.
- ⚠️ The sets have **not** yet been installed and tested in Windows. Check hotspot accuracy
  (does a click land on the very tip?), the spinner speed, and how they look at 125%/150% scaling.
- ⚠️ Only the regular size is built. For Large or Extra-Large sizes, see *Sizes* below.

## Design spec

| Element | Decision |
|---|---|
| Arrow | Bibata Original `left_ptr.svg`, verbatim: a classic arrow with a sharp tail at the back. Hotspot `(56, 19)`, the mitered tip at this outline weight |
| Outline | `OW = 7` units on each side (14 in total), slightly thinner than Bibata's 17, with miter joins on sharp shapes |
| Inside accent | 6-unit gradient line (blue → purple → pink, at 45°) clipped inside each body shape. I-beam and crosshair get a gradient core at 42% of the stroke width |
| Rendering | Drawn at 4× (`SS`) with GDI+ anti-aliasing, then downscaled with high-quality bicubic. Sizes 32 / 48 / 64 / 96 / 128 |
| Colors (Light) | white body, black outline, blue `#007AFF` → purple `#AF52DE` → pink `#FF2D55`, red `#FF3B30` |
| Colors (Dark) | black body, white outline, blue `#0A84FF` → purple `#BF5AF2` → pink `#FF375F`, red `#FF453A` |
| Shadow | Two layers, Apple-style elevation: a wide, soft **ambient** shadow pushed down (offset size/13, blur size/11), plus a tight, dark **contact** shadow under the edges (offset and blur about size/40). Strength 0.50 (Light) and 0.60 (Dark) |
| 3D body | Body shapes are shaded top to bottom, as if lit from above (Light `#FFFFFF` → `#D5DAE3`, Dark `#3A3A40` → `#000000`). Dark also gets a soft white **highlight** inside the top edges, fading out by mid-height (strength 0.45) |
| Arrow tilt | A slight **3° counter-clockwise** lean around the tip (`ArrowTilt = -3`), picked by feel from 3°, 4° and 5° test schemes (0° felt too upward, 7° too far left). Use `ArrowTilt = 0` for Bibata's original angle |
| Animation (all cursors) | Every cursor is an `.ani`. Busy and Work spin (30 frames, about 1 s). All others use a 24-frame, 1.6 s ambient loop: the accent gradient flows around the cursor (`FlowAngle`), resize arrows stretch along their axis, Move breathes, the Help/Person badges pulse, Pin bounces, the crosshair dot pulses, the I-beam core blinks like a caret, and the zoom +/− pulse. Every motion is centered on the hotspot, so nothing moves under your click |
| File format | PNG-compressed images inside the cursor files (`PngImages`), about 3–4× smaller, verified to load in Windows. About 7–10 MB per set |
| Click point | Arrow cursors (Pointer, Help, Work, Pin, Person) snap their hotspot to the arrow's real tip pixel in every rendered size (`TipPixel`). Verified on all 80 images |
| Busy (animated) | Material arc that rotates while growing and shrinking, over a ring track. Colors run blue → purple → pink along the arc |
| Work (animated) | 85%-size arrow + the same ring spinner in mini (r = 30, ring width 22) at `(186, 200)` |
| Badges | Help / Person (r = 40 at `(184, 194)`) and Pin sit at the lower right of an 85%-size arrow |
| I-beam | Thin stem with curved Bézier serifs (the Apple accent) |
| Resize / Move / Alternate | Solid Bibata double arrows and arrows, sharp heads, no bars |
| Hands | Bibata's exact body paths: `hand2` (Link), `hand1` (Pan), `grabbing`. They're outlined with the shared `OW` stroke. Bibata's own outer silhouettes for Link and Pan are deliberately not used: they're 17 units per side, twice as heavy as everything else |

## How it works

1. `build.ps1` compiles `CursorGen.cs` and `BibataHands.cs` in memory with `Add-Type`. It then defines the themes
   and calls `CursorGen.Build(theme, outDir, preview)` for each one.
2. Every cursor is drawn with GDI+ in a **256 × 256 design space**, at 4× the output size. It's then
   downscaled with high-quality bicubic sampling for clean, HD edges. A margin of 0.92× plus a small
   offset keeps the outline and shadow inside the canvas.
3. `AddShadow` takes the alpha of the drawn shape, moves it down, applies 3× box blur, and composites it underneath.
4. `CurFile` writes a multi-image `.cur`: 32-bit BGRA images with a hotspot for each size. `AniFile`
   wraps `.cur` frames into a RIFF `ACON` `.ani` file (30 frames, 2 jiffies each ≈ 1 s per loop).

## Code map (`src/CursorGen.cs`)

| Want to change… | Edit |
|---|---|
| Outline thickness (all cursors) | `const float BaseOW` (half-width, in design units). `OW` derives from it, compensated for `Content` scale |
| Overall cursor size (Big / Small) | `$sizes` in `build.ps1` (see *Sizes*). Uses `Content` / `SetContentScale` in `CursorGen.cs` |
| Sizes in each file | `static int[] Sizes` (32, 48, 64, 96, 128) for `.cur`, and `AniSizes` (32–96) for `.ani`. Never 128 in `AniSizes` |
| Edge quality / build speed | `const int SS` (supersampling factor, 4). Use 2 for faster builds |
| Inside accent on/off and width | `inner` column of each theme in `build.ps1` (`0` = off). Drawn by `Body` (shapes) and `Stroke` (line glyphs) |
| Arrow shape | Path data `BibataArrow.LeftPtr` in `BibataHands.cs` (from the Bibata SVG). To use Bibata Modern's rounded arrow instead, paste the `d` from `svg/groups/modern/left_ptr.svg` |
| Arrow hotspot | `TipX`, `TipY` (56, 19). All arrow-based cursors use these. Re-check them if you change `OW` |
| Arrow under badges | `SmallArrow` (scale `0.85f`, scaled about the path's tip `PathTipX/Y`) |
| Corner sharpness | `Shape`: `pen.MiterLimit`. Use `LineJoin.MiterClipped` for slightly blunter tips |
| Badge circle (help/person) | `Badge(g, t, cx, cy, r)` calls in `Catalogue` (currently `184, 194, 40`) |
| Gradient direction | `Grad` (angle `45f`) |
| Spinner motion and look | `Spinner`: `sweep`/`start` formulas, `n` segments, pen width `width * 0.62f` |
| Work mini spinner size / position | `Spinner(g, t, 186, 200, 30, 22, x, true)` in the `"Work"` entry (cx, cy, radius, ring width) |
| Spinner colors | `accent` → `accent2` → `accent3` of each theme in `build.ps1` |
| Spinner frame count | `Frames = 30` on `Work`/`Busy` in `Catalogue` |
| Spinner speed | `AniFile(frames, 2)` in `Build`. Speed is in jiffies (1/60 s) per frame, so a higher number is slower |
| Shadow offset / blur | `AddShadow`: the ambient layer (`size / 13.0` offset, `size / 11.0` blur) and the contact layer (`size / 40.0`, `size / 42.0`) |
| Shadow strength | `shadow` column of each theme in `build.ps1` (`0` = no shadow) |
| 3D shading / highlight | `fillTop`, `fillBottom` and `highlight` columns in `build.ps1`. Drawn in `Body`. Set fillTop = fillBottom = fill and highlight = 0 for flat |
| Animated vs static editions | `$modes` in `build.ps1`. Animated builds go to `cursors/animated/`. Static builds go to `cursors/static/` (`.cur` files, Busy/Work still spin, scheme names end in `-Static`). Remove an entry to build only one edition. The installer picks `.ani`/`.cur` automatically |
| Preview page order | the order of `$sizes` in `build.ps1` (currently Small → Normal → Big). The preview shows the animated edition |
| Animation speed / smoothness | `AnimFrames` (24) and `AnimRate` (4 jiffies per frame, so 1.6 s per loop) in `CursorGen.cs`. Spinners keep `Frames = 30` at rate 2 |
| Animation of one cursor | its `Catalogue` entry. Use `Pulse01` (0→1→0) or `Wave` (−1→1) for motion and `Around(g, cx, cy, k, …)` to scale around a fixed point. The gradient flow is automatic |
| Arrow tilt | `ArrowTilt` (−3 = the current setting, 0 = Bibata's original angle, negative = counter-clockwise) |
| Try a tilt without changing the main sets | `.\build.ps1 -Only Light-Normal -Tilt -4 -Tag Tilt4` builds a separate `…-Light-Normal-Tilt4` scheme |
| Build one set only | `.\build.ps1 -Only Light-Normal` (any folder suffix: Dark, Light-Small, …). Note that preview.html then shows only that set |
| PNG vs raw images | `PngImages` in `build.ps1` (`$true` = small files) |
| Arrow click point | `TipPixel` + `IsArrow` (automatic snapping, in every frame). `TipX/TipY` only decide which cursors count as arrow cursors |
| Canvas fit / margin | `Render`: `0.92f`, `0.03f` and `TopPad` (−0.015, which moves drawings up to make room for the shadow). Kept in sync with `CurFile`'s hotspot math |
| I-beam | `"Text"` entry: Bézier points + `Stroke(... 13 ...)` width |
| Crosshair | `"Cross"` entry |
| Resize arrows | `Resize` (one polygon). Rotation angle per cursor in `Catalogue` |
| Move / Alternate | their `Catalogue` entries (Move is scaled with `Scale(..., 0.94f)`) |
| Hands | Path data is in `src/BibataHands.cs` (generated from the Bibata SVGs, so don't hand-edit it). Drawing is in `DrawHand`, which uses only the body path and the shared outline. `Svg()` reads SVG path data, so any Bibata SVG path can be dropped in |
| Any single cursor | its `L.Add(new Def { File = ..., Hx, Hy, Paint = ... })` entry in `Catalogue` |

**Hotspots:** `Hx`/`Hy` are set in design units (0–256) for each cursor. `CurFile` converts them for
each size. If you move or scale a shape, move its hotspot by the same amount.

**Drawing helpers:**
- `Body(g, t, sharp, parts…)` is the standard for cursor bodies: it calls `Shape`, then adds the inside accent line.
- `Shape(g, fill, line, sharp, parts…)` outlines all the parts first and then fills them, so overlapping parts merge into one silhouette. Badges and other accent-filled shapes use it directly.
- `Stroke(g, t, width, lines…)` draws thin glyphs as lines: the outline pen, then the body pen, then the gradient core.
- `Poly`, `RRect`, `Circle`, `Rot` and `Scale` build and transform the paths.

**Margin rule:** with `OW = 7`, sharp tips have miters that stick out about 18 units beyond the shape.
Keep tips at least 20 units away from the canvas edge, or the outline gets clipped.

**Regenerating `BibataHands.cs`** (for example to use another Bibata SVG): copy the `d="…"`
attributes from `Bibata_Cursor-main/svg/groups/hand/*.svg`. In each two-path file, the first
path is the outer silhouette and the second is the body. If you script it in PowerShell, wrap
the regex results in `@()`. Otherwise a file with a single path (`grabbing.svg`) returns a
string, and `[0]` gives you its first character.

## Themes (`src/build.ps1`)

```powershell
#           name    fill      outline   accent    accent2   accent3   onAccent  danger   shadow inner  fillTop   fillBottom highlight
(New-Theme 'Light' '#FFFFFF' '#000000' '#007AFF' '#AF52DE' '#FF2D55' '#FFFFFF' '#FF3B30' 0.50   6     '#FFFFFF' '#D5DAE3'  0.0),
(New-Theme 'Dark'  '#000000' '#FFFFFF' '#0A84FF' '#BF5AF2' '#FF375F' '#FFFFFF' '#FF453A' 0.60   6     '#3A3A40' '#000000'  0.45)
```

## Animated preview

`build.ps1` also writes `preview.html`, a single self-contained page with the sprites embedded,
so it works from anywhere. It shows every cursor for both variants, and Work and Busy loop exactly
as they will in Windows. The sprite strips come from `CursorGen.BuildSprites`. They're written to a
temp folder, embedded, and then deleted.

To add a variant, add another `New-Theme` line. It builds into
`Bibata-Aurora-<Name>` and gets its own `install.inf`. For a single flat Apple blue
instead of the gradient, set `accent2` and `accent3` to the same value as `accent`.

## Comparing against the reference

`CursorGen.RenderOne(name, theme, size)` returns a single rendered cursor as a bitmap, which is handy for
side-by-side comparisons. Run such scripts in a **new** PowerShell window, because `Add-Type` can't
redefine the classes in a session that has already loaded them.

## Sizes (Big and Small sets)

`build.ps1` builds every theme at each entry of `$sizes`:

```powershell
$sizes = @(
    @{ Suffix = '';        Scale = 1.0;  Label = 'Big' },     # arrow about 20x26 px at 32 px
    @{ Suffix = '-Normal'; Scale = 0.86; Label = 'Normal' },  # arrow about 17x22 px, in between
    @{ Suffix = '-Small';  Scale = 0.73; Label = 'Small' }    # arrow about 15x20 px, about the Windows default height (12x19)
)
```

- `Scale` is the drawing size inside the canvas, set through `CursorGen.SetContentScale`. Drawings
  scale from the top-left, so hotspots stay near the corner. Hotspots are converted automatically.
- The outline (`OW`) and the inside accent are divided by `Scale`, so the Small sets keep the same pixel weight.
- To add another size, add a line, for example `@{ Suffix = '-Huge'; Scale = 1.1; Label = 'Huge' }`.
  It builds `Bibata-Aurora-<Theme>-Huge` with its own scheme name. Run the edge check if you go above 1.0.
- Measured at 32 px, counting pixels above 50% opacity: Windows `aero_arrow.cur` is 12 × 19, Big is 20 × 26,
  Normal is 17 × 22 and Small is 15 × 20. The arrows are wider than Windows' only because the Bibata arrow is a wider shape.

Each file still holds several pixel sizes (`Sizes` / `AniSizes`). Windows picks the one closest to
your display scaling, so both Big and Small stay sharp on high-DPI screens.

## Cursor → Windows role

| File | Windows role | | File | Windows role |
|---|---|---|---|---|
| Pointer.cur | Normal select | | Vert.cur | Vertical resize |
| Help.cur | Help select | | Horz.cur | Horizontal resize |
| Work.ani | Working in background | | Dng1.cur | Diagonal resize 1 (NW-SE) |
| Busy.ani | Busy | | Dng2.cur | Diagonal resize 2 (NE-SW) |
| Cross.cur | Precision select | | Move.cur | Move |
| Text.cur | Text select | | Alternate.cur | Alternate select |
| Handwriting.cur | Handwriting | | Link.cur | Link select |
| Unavailiable.cur | Unavailable | | Pin.cur / Person.cur | Location / Person select |

`Pan.cur`, `Grabbing.cur`, `Zoom-in.cur` and `Zoom-out.cur` are copied to the install folder
but have no standard Windows role. Assign them by hand if an app supports them.
`Unavailiable` is misspelled on purpose. It matches the clickgen-style filenames used by
the other sets you have installed.

## Change log

- **Aurora 1.2 (this repo):** New loaders. **Busy** is an original Aurora swirl (`Swirl`: six curled blades, palette
  blue → purple → pink and back, gloss). **Working** is a small arrow nested on a big spinning quartered disc
  (`QuarterDisc`). Help, Pin and Person use the same layout: `BadgeArrowScale` 0.43, and the disc `BX/BY/BR` = 126/172/56,
  measured from the reference (disc radius about 0.69 × arrow height, left edges aligned, center under the wing tip).
  **Unavailable** is 3D (shaded red, gloss, accent rim) with a ±7° wobble (`Unavailable`). The hands are 4% smaller
  so their shadows fit the Small sets, and the scheme names are `Bibata-Aurora-1.2-…`. Verified: Windows loads all
  252 files, nothing is cut off, and the click point is on the tip in all 3,024 arrow images.- **v11 (Aurora 1.0):** Project cleaned up for GitHub. Sets now live in `cursors/animated/` and a new `cursors/static/`
  edition (12 sets total). Screenshots are in `screenshots/` and docs in `docs/`. Added LICENSE (GPL-3.0) and .gitignore.
  The preview is grouped Small → Normal → Big and loops at real speed. The arrow tilt is 3° counter-clockwise.
- **v10:** Everything is animated: every cursor is an `.ani` with accent flow and small,
  hotspot-safe motions. PNG-compressed frames keep each set at about 7–10 MB. The arrow is tilted 10° counter-clockwise.
  The I-beam is slightly shorter so it fits the Small sets. Verified: Windows loads all 126 files, nothing is cut off, and
  the click point is on the tip in all 3,024 arrow images (every frame, size and set).
- **v9:** Added Normal sets (`-Normal`, 0.86 scale) between Small and Big. These are six schemes in total, all
  verified: Windows loads every file, nothing is cut off, and the click point is on the tip.
- **v8:** The click point now snaps to the arrow's real tip pixel in every size. Before, it could be
  1 px right or low in the Small and HD sizes. Added a stronger two-layer shadow, 3D top-to-bottom body
  shading and a top highlight on Dark. The Busy ring was made slightly smaller and drawings were moved up
  a little, so the deeper shadow is never cut off. That was checked on every sprite.
- **v7:** Added Small sets (`-Small`, 0.73 scale) at the Windows default arrow height. The big sets
  are unchanged. The outline and accent keep the same pixel weight at any scale. The preview page shows all four sets.
- **v6.1:** Fixed "Work.ani / Busy.ani is either missing or corrupt" at install. Windows rejects
  `.ani` frames that contain 128 px images, so animated cursors now stop at 96 px. `build.ps1` now checks
  every file with Windows' own cursor loader.
- **v6:** Link and Pan now use the same outline weight as everything else. Bibata's
  heavy outer silhouettes were dropped, and only its body shapes are kept. A thin blue → purple → pink
  accent line was added inside every shape, with a gradient core on the I-beam and crosshair. The outline is
  thinner (8.5 → 7). Rendering is now supersampled at 4× and adds 96 and 128 px sizes for high-DPI screens.
  The shadow is softer, the arrow hotspot was re-measured to 56,19, and the preview sprites are rendered at 128 px.
- **v5:** The arrow was replaced with Bibata Original's `left_ptr.svg` from source, with hotspot 55,17.
  Work now uses a mini version of the Busy ring spinner instead of the four-color dot. The accent
  gradient moved to blue → purple → pink. Badges were nudged to fit the new arrow. An animated
  `preview.html` was added.
- **v4:** The outline was halved (17 → 8.5) to match Bibata's line weight, and the arrow is
  slightly bigger (H 150 → 172). The hands were replaced with Bibata's exact paths and hotspots
  (new `BibataHands.cs` and an SVG path reader). The Work cursor is now a full arrow with a small
  spinning four-color dot. The Move cursor was enlarged again (0.86 → 0.94).
- **v3:** The arrow was retraced from the reference (Bibata dart with a vertical left edge).
  The outline is thicker (12 → 17) and the accents use Apple system colors. The resize divider bar
  and the move center dot were removed. Hotspots were fixed for the handwriting and hand cursors,
  and shapes were shrunk where the thicker outline would have been clipped.
- **v2:** macOS-inspired pass: gradient accent, thin curved I-beam, resize bars, finger lines.
- **v1:** First Bibata + Material set.

## Ideas / next steps

- Test in Windows and adjust hotspots and spinner speed.
- Add Large and Extra-Large builds.
- Try a version without the shadow (`shadow = 0`) for people who prefer it fully flat, as in the reference.
- Add an `uninstall.bat` that removes the scheme registry entry and the cursor folder.
