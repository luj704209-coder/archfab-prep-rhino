# ArchFabPrep — Copy-Paste Food4Rhino, Yak & McNeel Discourse Launch Pack

## 1. McNeel Yak Package Push (`Rhino 8 + Rhino 7`)
Download both `.yak` artifacts from GitHub Actions (`https://github.com/luj704209-coder/archfab-prep-rhino/actions`, job `ArchFabPrep-yak-package`):
- `archfabprep-1.0.0-rh8_0-any.yak` (Multi-target Rhino 8: `net7.0` + `net48`)
- `archfabprep-1.0.0-rh7_0-any.yak` (Rhino 7: `net48` compiled against `RhinoCommon 7.0`)

Push both to McNeel's official package server from Windows Command Prompt:
```cmd
"C:\Program Files\Rhino 8\System\Yak.exe" login
"C:\Program Files\Rhino 8\System\Yak.exe" push archfabprep-1.0.0-rh8_0-any.yak
"C:\Program Files\Rhino 8\System\Yak.exe" push archfabprep-1.0.0-rh7_0-any.yak
```

---

## 2. Food4Rhino Listing Copy (`food4rhino.com/node/add/app`)
- **App Name**: `ArchFabPrep — Laser, CNC & CAD Fab Prep`
- **Category / Tags**: `Architecture`, `CAD`, `CAM`, `Digital Fabrication`, `Nesting`, `Laser Cutting`, `Topography`, `Rhino 8`, `Rhino 7`, `Grasshopper`
- **License / Price**: `Freemium ($0 Free Studio Tier · $29 Perpetual Pro)`
- **Website / Support URL**: `https://luj704209-coder.github.io/archfab-prep-rhino/`
- **Download / Yak Package Name**: `ArchFabPrep` (link Yak package after `yak push` under Food4Rhino `My Content -> YAK`)
- **Screenshots to Upload**:
  1. `assets/rhino8_top_showcase.jpg` (Top viewport: cleaned CAD, unrolled folded panels with green fold seams, 8-part nested sheet, leveled topo contours)
  2. `assets/rhino8_perspective_showcase.jpg` (Perspective viewport: 3D folded Breps vs flattened XY fabrication sheets)

### Short Summary (for Food4Rhino excerpt)
> One-click CAD cleanup, batch Brep unrolling with fold tags, kerf-compensated laser/CNC sheet nesting, and survey contour prep for Rhino 8 & Rhino 7 + Grasshopper.

### Long Description (Markdown/HTML)
**Stop spending studio hours manually flattening Z-drift curves, hunting double-cut overlapping lines, and hand-arranging laser/CNC sheets.**

**ArchFabPrep** bundles four deterministic Rhino commands and native Grasshopper components (`ArchFab` tab) into a fast, zero-telemetry Rhino 8 (`.NET 7+`) & Rhino 7 (`.NET 4.8`) plugin:

- **`ArchFabClean` (100% Free Unlimited)**: Flattens drifting 3D/DXF curves to `Z=0`, removes exact & reversed duplicate segments (preventing double laser passes), purges micro-slivers, joins open curves within tolerance, and auto-layers into `FAB_CUT_OUTER`, `FAB_CUT_INNER`, and `FAB_OPEN_CHECK`.
- **`ArchFabUnroll` (Free up to 12 parts/batch · Pro Unlimited)**: Batch-unrolls developable Breps onto XY with clean spacing, extracts outer/hole cuts + interior fold seams onto `FAB_UNROLL_FOLDS`, and stamps `U-01..` part dots.
- **`ArchFabNest` (Free up to 12 curves/batch · Pro Unlimited)**: Automatically pairs nested holes inside outer parts, applies outward/inward laser/CNC kerf compensation, packs multi-sheet beds with `90°` rotation and guaranteed clearance, outputs sheet utilization %, and exports Desktop CSV cut reports.
- **`ArchFabTopo` (100% Free Unlimited)**: Buckets erratic survey contours by Z-elevation step, joins broken contour arcs per elevation level, and simplifies dense vertices ready for `MeshPatch`.
- **Native Grasshopper (`ArchFabPrepGH.gha`)**: `ArchFab Clean`, `ArchFab Nest`, and `ArchFab Topo` components work natively in both Rhino 8 and Rhino 7 without `SetDotNetRuntime`.

**Try in 60 seconds**: Download [`samples/ArchFabPrep_Demo.3dm`](https://github.com/luj704209-coder/archfab-prep-rhino/tree/main/samples) and follow the 4-layer walkthrough.

---

## 3. McNeel Discourse Announcement (`discourse.mcneel.com/c/plug-ins`)
**Title**: `[Release] ArchFabPrep — Free CAD Cleanup & Topo + $29 Laser/CNC Nesting & Batch Unroll (Rhino 8 & 7 + GH)`

**Body**:
Hi everyone — I built **ArchFabPrep** (`Rhino 8` `.NET 7` + `Rhino 7` `.NET 4.8` + Grasshopper) to eliminate the repetitive prep work before sending studio/architecture models to laser cutters and CNC routers:

1. `ArchFabClean` *(Free)*: Flattens Z-drift, purges exact/reversed duplicate cuts & micro-slivers, joins open curves, and splits outer/hole cuts into color-coded layers.
2. `ArchFabTopo` *(Free)*: Z-buckets, joins, and simplifies messy survey contours ready for `MeshPatch`.
3. `ArchFabUnroll` & `ArchFabNest` *(Free up to 12/batch · $29 perpetual Pro)*: Batch-unrolls Breps with interior fold seams + `U-01` tags, then packs kerf-compensated sheets with `90°` rotation and CSV cut reports.

Install via `PackageManager` (`ArchFabPrep`) or grab the sample `.3dm` test file here: https://luj704209-coder.github.io/archfab-prep-rhino/

Feedback from studio/fab-lab workflows is very welcome!
