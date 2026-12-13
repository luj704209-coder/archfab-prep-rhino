# ArchFabPrep Demo Kit (`ArchFabPrep_Demo.3dm`)

Open `ArchFabPrep_Demo.3dm` in **Rhino 8 or Rhino 7** (units: millimeters) and run each command on its corresponding input layer:

1. **Layer `01_INPUT_MESSY_CAD`** -> Select all objects on layer -> Run `ArchFabClean`:
   - Flattens Z-drift (`8mm..19mm`) to `Z=0`, purges `3` overlapping/reversed duplicate segments and `1` `0.11mm` micro-sliver, joins open lines, and outputs `FAB_CUT_OUTER` + `FAB_CUT_INNER`.
2. **Layer `02_INPUT_FOLDED_BREPS`** -> Select the `2` folded canopy Breps -> Run `ArchFabUnroll`:
   - Unrolls both multi-face Breps flat onto XY with `U-01`, `U-02` part labels and extracts all `4` interior fold lines onto `FAB_UNROLL_FOLDS`.
3. **Layer `03_INPUT_LASER_PARTS_14`** -> Select all `21` curves (`14` outer parts + `7` inner circular holes) -> Run `ArchFabNest`:
   - Free Tier packs the first `12` curves (`8` parts + `4` holes) onto `Sheet 1` with `90°` rotation and clearance gap.
   - Activate a `$29` Pro key via `ArchFabLicense` to pack all `14` parts + kerf compensation (`KerfWidth=0.2`) + Desktop CSV cut report.
4. **Layer `04_INPUT_SURVEY_CONTOURS`** -> Select the `16` Z-jittered arcs -> Run `ArchFabTopo`:
   - Buckets and flattens by Z elevation step (`0.5`), joins into `4` clean closed contours across `4` levels (`0` open).
