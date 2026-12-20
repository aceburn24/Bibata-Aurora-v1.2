# Prompt: build a "Bibata + Apple accents" Windows cursor theme

Copy everything below the line and give it to another agent.

---

Build me a complete **Windows cursor theme** that is mostly **Bibata** in style, with
**modern Apple (macOS) accents** and a touch of **Material**. Produce working `.cur` and
`.ani` files plus an `install.inf`. Don't just describe it.

## Environment

- Windows 11, Windows PowerShell 5.1. **Python is not installed.** Use only tools that come with
  Windows, such as PowerShell with inline C# via `Add-Type` and `System.Drawing`/GDI+, or ask me
  before installing anything.
- Working folder: `E:\Downloads\cursor\`. Put your output in a **new** folder of your own
  (for example `E:\Downloads\cursor\<your-name>-cursors\`). **Don't touch**
  `E:\Downloads\cursor\Bibata-Aurora\`, which is another version I'm comparing against.

## References (look at these first)

- **Original Bibata source:** `E:\Downloads\cursor\Bibata_Cursor-main\Bibata_Cursor-main\`
  (GPL-3.0, by Abdulkaiz Khatri / ful1e5).
  - Arrow: `svg\groups\original\left_ptr.svg` (Bibata Original, sharp edges).
  - Hand SVGs: `svg\groups\hand\hand2.svg` (pointing), `hand1.svg` (open), `grabbing.svg`.
  - Windows hotspots: `configs\normal\win_rg.build.toml`.

## Design requirements

1. **Arrow (Normal select):** use **Bibata Original's actual arrow**, the path data from
   `svg\groups\original\left_ptr.svg`, drawn with the shared mitered outline stroke. It has sharp corners
   and a sharp tail at the back. Put the hotspot on the visible tip (Bibata uses 55,17 at its own stroke
   weight). Don't redraw or trace it.
2. **Outline:** a thin contrasting outline, about a 14-unit stroke in Bibata's 256 × 256 SVG space
   (slightly thinner than Bibata's 17). It must be **the same weight on every cursor**. Thin and modern, not chunky.
3. **Hands (Link, Pan, Grabbing): Bibata's exact shapes.** Use the real SVG path data from the hand
   files above, not a lookalike. Use only the **body** path (the second path in `hand1`/`hand2`, the only
   path in `grabbing`) and outline it with the shared stroke. Bibata's own outer silhouettes for
   `hand1`/`hand2` are twice as heavy as its other cursors, so don't use them. Use Bibata's hotspots:
   Link 114,18; Pan 144,79; Grabbing 128,66.
3b. **Inside accent:** every body shape gets a thin (about 6 units) blue → purple → pink gradient line just
   inside its outline. Line glyphs like the I-beam and crosshair get a thin gradient core instead.
3c. **HD quality:** supersample (draw at about 4× and downscale with high-quality filtering), and put
   32, 48, 64, 96 and 128 px images in every `.cur`. Check the real 32 px result for faint lines.
   **Caution:** Windows rejects an `.ani` whose frames contain 128 px images, so cap animated cursors at 96 px.
   Verify every file with user32 `LoadCursorFromFile` before calling it done.
4. **Busy (animated `.ani`):** a Material-style indeterminate arc spinner over a ring track (body color
   with an outline). The arc rotates while growing and shrinking and has a gradient along its length
   through Apple **blue → purple → pink**. About one loop per second, smooth (around 30 frames).
5. **Working in background (Work, animated `.ani`):** a slightly smaller arrow plus a **mini version of
   the same ring spinner** at its lower-right, with the same colors and animation as Busy.
6. **Apple accents:**
   - a **slightly 3D** look, like macOS icons: a clearly visible two-layer shadow (a wide soft ambient shadow
     plus a tight contact shadow), body shapes shaded lighter at the top and darker at the bottom, and a
     soft highlight inside the top edge on the dark variant. Make sure no shadow is cut off at the canvas edge;
   - the arrow's click point exactly on the visible tip pixel at every size;
   - Apple system colors for accents (light: blue `#007AFF`, purple `#AF52DE`, pink `#FF2D55`, red `#FF3B30`;
     dark: blue `#0A84FF`, purple `#BF5AF2`, pink `#FF375F`, red `#FF453A`);
   - a **thin I-beam with curved (arched) serifs** for Text select.
7. **Everything else in solid Bibata style, with no decorative extras.** That means no bars across the
   resize arrows and no dots in the move cursor:
   - Help: arrow + accent circle badge with "?";
   - Precision: thin crosshair;
   - Handwriting: pencil with its hotspot at the tip;
   - Unavailable: red circle-slash;
   - Vertical / Horizontal / both diagonal resize: solid double arrows;
   - Move: four-way arrow;
   - Alternate: up arrow;
   - Location: arrow + pin;
   - Person: arrow + person badge;
   - Zoom in / out: magnifier with + / −.
8. **Two variants:**
   - **Dark:** black body, white outline. This is the macOS look.
   - **Light:** white body, black outline.
9. **Three sizes of each variant:** **Big** (arrow about 20 × 26 px visible at 32 px), **Normal** (about 17 × 22),
   and **Small**, which matches the Windows default arrow height (about 19–20 px tall; Windows' `aero_arrow.cur` is 12 × 19).
   Keep the same outline pixel weight in both. Each set gets its own folder and scheme name.
   Requirement 3c covers high-DPI sharpness.

10. **Arrow angle:** Bibata's original angle with a slight 3° counter-clockwise lean around the tip.
11. **Animate every cursor** (`.ani` for all 21). The accent gradient slowly flows around each cursor, and each one
    gets a small motion of its own: resize arrows stretch along their axis, Move breathes, the Help/Person badges pulse,
    Pin bounces, the crosshair dot pulses, the I-beam accent blinks like a caret, and the zoom +/− pulse. Use a loop of
    about 1.6 s. **No motion may move the hotspot.** Use PNG-compressed frames to keep files small, and verify that
    Windows loads them.

## Deliverables

- One folder per variant with all cursor files and an `install.inf`. Right-clicking the `.inf` and
  choosing Install must register a named scheme under `HKCU\Control Panel\Cursors\Schemes` and set every
  role: Arrow, Help, AppStarting, Wait, Crosshair, IBeam, NWPen, No, SizeNS, SizeWE,
  SizeNWSE, SizeNESW, SizeAll, UpArrow, Hand, Pin, Person.
- A **re-runnable build script** that regenerates everything from source, so I can tweak and rebuild.
- A **preview PNG** for each variant showing every cursor.
- An **animated preview page** (`preview.html`, self-contained) showing both variants, with Work and
  Busy looping as they will in Windows.
- A **README.md** covering install, rebuild, folder layout and GPL-3.0 credit to Bibata.
- A **HANDOFF.md**: the design spec, plus a "want to change X → edit Y" map for colors, outline,
  arrow shape, shadow, spinner speed, hotspots and sizes.

## Process

- Check your work by **looking at the preview images** and the animated page. Fix clipping: sharp
  miter tips stick out well past the shape, so leave margin inside the canvas.
- Tell me honestly what you verified and what you didn't. For example, say so if you didn't
  install the theme and try it live in Windows.
