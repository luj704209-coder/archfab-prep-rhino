# ArchFabPrep — One-Click CAD Clean, Unroll, Kerf Offset & Laser/CNC Sheet Prep for Rhino 8 & 7

**Website**: [https://luj704209-coder.github.io/archfab-prep-rhino/](https://luj704209-coder.github.io/archfab-prep-rhino/)

ArchFabPrep eliminates the five repetitive manual cleanups architects, model-makers, and CNC/laser shops run on every Rhino or DXF import:

1. **`ArchFabClean`** *(100% Free)*: Projects messy 3D/Z-drift CAD curves to `Z=0`, purges exact & overlapping duplicate segments (prevents double laser cuts), removes micro-slivers, joins open endpoints within tolerance, and auto-layers into `FAB_CUT_OUTER`, `FAB_CUT_INNER`, and `FAB_OPEN_CHECK`.
2. **`ArchFabUnroll`** *(Free up to 12 parts/batch · Pro Unlimited)*: Batch-unrolls selected developable Breps/surfaces flat onto XY, extracts outer/hole borders + fold lines, adds centered `U-01`.. part tags, and arranges neatly with spacing.
3. **`ArchFabNest`** *(Free up to 12 curves/batch · Pro Unlimited)*: Groups outer borders with nested interior holes, applies outward/inward laser/CNC **kerf width compensation**, packs across unlimited standard/custom sheets via 90°-aware Skyline packing, outputs sheet utilization %, total cut length, and optional desktop CSV cut reports.
4. **`ArchFabTopo`** *(100% Free)*: Buckets erratic survey contour lines by Z elevation step, joins fragmented segments per level, simplifies excess control points, and highlights unclosed contours ready for `MeshPatch`.
5. **Native Grasshopper Components (`ArchFabPrepGH.gha`)**: `ArchFab Clean`, `ArchFab Nest`, and `ArchFab Topo` under the `ArchFab` tab — runs natively on Rhino 8 `.NET 7+` AND Rhino 7 / `.NET Framework 4.8` without requiring `SetDotNetRuntime`.

## Installation & Demo Kit
- **Rhino PackageManager (`Yak`)**: Run `PackageManager` in Rhino 8 or 7, search `ArchFabPrep`, and install (or download `rh8_0-any.yak` / `rh7_0-any.yak` from GitHub Actions / Releases and drag-and-drop onto Rhino).
- **Try in 60 Seconds**: Open [`samples/ArchFabPrep_Demo.3dm`](samples/ArchFabPrep_Demo.3dm) and follow [`samples/README.md`](samples/README.md).
- **Pro License (`$29` Perpetual)**: Unlocks unlimited parts & sheets in `ArchFabUnroll` and `ArchFabNest` (`ArchFabLicense` validates via Polar Customer Portal).

![ArchFabPrep live Rhino 8 showcase](assets/rhino8_top_showcase.jpg)

## Build & Test
```powershell
dotnet build ArchFabPrep.csproj -c Release
dotnet build ArchFabPrepGH.csproj -c Release
```
