using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using ArchFabPrep.Core;
using ArchFabPrep.Licensing;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.PlugIns;

[assembly: PlugInDescription(DescriptionType.Organization, "ArchFabPrep")]
[assembly: PlugInDescription(DescriptionType.WebSite, "https://luj704209-coder.github.io/archfab-prep-rhino/")]
[assembly: PlugInDescription(DescriptionType.Email, "luj704209@gmail.com")]
[assembly: Guid("f48b2d10-91a3-4a20-8e4c-710202612121")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.0.0")]

namespace ArchFabPrep.Commands
{
    public class ArchFabPrepPlugin : PlugIn
    {
        public ArchFabPrepPlugin()
        {
            Instance = this;
        }

        public static ArchFabPrepPlugin Instance { get; private set; }
    }

    internal static class LayerHelper
    {
        public static int EnsureLayer(RhinoDoc doc, string name, Color color)
        {
            for (int i = 0; i < doc.Layers.Count; i++)
            {
                Layer l = doc.Layers[i];
                if (l != null && !l.IsDeleted && string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase))
                    return l.Index;
            }
            Layer created = new Layer();
            created.Name = name;
            created.Color = color;
            return doc.Layers.Add(created);
        }

        public static ObjectAttributes AttrForLayer(RhinoDoc doc, string name, Color color)
        {
            int idx = EnsureLayer(doc, name, color);
            ObjectAttributes attr = new ObjectAttributes();
            attr.LayerIndex = idx;
            return attr;
        }
    }

    public class ArchFabCleanCommand : Command
    {
        public override string EnglishName { get { return "ArchFabClean"; } }

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            GetObject go = new GetObject();
            go.SetCommandPrompt("Select 2D/3D curves to flatten, deduplicate, join & layer for fabrication");
            go.GeometryFilter = ObjectType.Curve;
            go.SubObjectSelect = false;

            OptionDouble optMinLen = new OptionDouble(0.25, 0.0001, 1000.0);
            OptionDouble optJoinTol = new OptionDouble(Math.Max(doc.ModelAbsoluteTolerance * 2.0, 0.05), 0.0001, 100.0);
            OptionToggle optFlatten = new OptionToggle(true, "KeepZ", "FlattenXY");
            OptionToggle optDeleteInput = new OptionToggle(false, "Keep", "Delete");

            go.AddOptionDouble("MinLength", ref optMinLen);
            go.AddOptionDouble("JoinTol", ref optJoinTol);
            go.AddOptionToggle("ZMode", ref optFlatten);
            go.AddOptionToggle("Input", ref optDeleteInput);

            while (true)
            {
                GetResult res = go.GetMultiple(1, 0);
                if (res == GetResult.Option) continue;
                if (res != GetResult.Object) return Result.Cancel;
                break;
            }

            List<Curve> curves = new List<Curve>();
            for (int i = 0; i < go.ObjectCount; i++)
            {
                Curve c = go.Object(i).Curve();
                if (c != null) curves.Add(c);
            }

            double dupTol = Math.Max(doc.ModelAbsoluteTolerance, 0.005);
            CleanCurvesResult clean = RhinoGeometryBridge.CleanCurves(
                curves, optMinLen.CurrentValue, dupTol, optJoinTol.CurrentValue, optFlatten.CurrentValue);

            ObjectAttributes outerAttr = LayerHelper.AttrForLayer(doc, "FAB_CUT_OUTER", Color.Red);
            ObjectAttributes innerAttr = LayerHelper.AttrForLayer(doc, "FAB_CUT_INNER", Color.Blue);
            ObjectAttributes openAttr = LayerHelper.AttrForLayer(doc, "FAB_OPEN_CHECK", Color.DarkOrange);

            for (int i = 0; i < clean.OuterCurves.Count; i++)
                doc.Objects.AddCurve(clean.OuterCurves[i], outerAttr);
            for (int i = 0; i < clean.InnerHoles.Count; i++)
                doc.Objects.AddCurve(clean.InnerHoles[i], innerAttr);
            for (int i = 0; i < clean.OpenCurves.Count; i++)
                doc.Objects.AddCurve(clean.OpenCurves[i], openAttr);

            if (optDeleteInput.CurrentValue)
            {
                for (int i = 0; i < go.ObjectCount; i++)
                    doc.Objects.Delete(go.Object(i), true);
            }

            doc.Views.Redraw();
            RhinoApp.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "ArchFabClean: {0} input -> {1} outer cuts, {2} inner holes, {3} open curves ({4} duplicates + {5} micro-slivers purged).",
                clean.InputCount, clean.OuterCurves.Count, clean.InnerHoles.Count, clean.OpenCurves.Count,
                clean.RemovedDuplicateCount, clean.RemovedMicroCount));
            return Result.Success;
        }
    }

    public class ArchFabUnrollCommand : Command
    {
        public override string EnglishName { get { return "ArchFabUnroll"; } }

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            GetObject go = new GetObject();
            go.SetCommandPrompt("Select developable Breps / surfaces to batch unroll onto XY with part tags");
            go.GeometryFilter = ObjectType.Brep | ObjectType.Surface | ObjectType.Extrusion;
            go.SubObjectSelect = false;

            OptionDouble optSpacing = new OptionDouble(20.0, 0.0, 10000.0);
            go.AddOptionDouble("Spacing", ref optSpacing);

            while (true)
            {
                GetResult res = go.GetMultiple(1, 0);
                if (res == GetResult.Option) continue;
                if (res != GetResult.Object) return Result.Cancel;
                break;
            }

            ArchFabPrep.Licensing.LicenseStatus lic = PolarLicenseService.GetCurrentStatus();
            int count = go.ObjectCount;
            if (!lic.IsProActive && count > PolarLicenseService.FreeBatchPartLimit)
            {
                RhinoApp.WriteLine(string.Format(
                    "ArchFabUnroll Free Tier limit: selected {0} parts (free up to {1}). Processing first {1} parts. Unlock unlimited batching with ArchFabLicense ({2}).",
                    count, PolarLicenseService.FreeBatchPartLimit, PolarLicenseService.DefaultCheckoutUrl));
                count = PolarLicenseService.FreeBatchPartLimit;
            }

            List<Brep> breps = new List<Brep>();
            for (int i = 0; i < count; i++)
            {
                Brep b = go.Object(i).Brep();
                if (b != null) breps.Add(b);
            }

            UnrollBundle unrolled = RhinoGeometryBridge.BatchUnrollBreps(breps, optSpacing.CurrentValue);

            ObjectAttributes outerAttr = LayerHelper.AttrForLayer(doc, "FAB_UNROLL_OUTER", Color.Red);
            ObjectAttributes holeAttr = LayerHelper.AttrForLayer(doc, "FAB_UNROLL_INNER", Color.Blue);
            ObjectAttributes foldAttr = LayerHelper.AttrForLayer(doc, "FAB_UNROLL_FOLDS", Color.ForestGreen);
            ObjectAttributes labelAttr = LayerHelper.AttrForLayer(doc, "FAB_LABELS", Color.Black);

            for (int i = 0; i < unrolled.OuterBorders.Count; i++)
                doc.Objects.AddCurve(unrolled.OuterBorders[i], outerAttr);
            for (int i = 0; i < unrolled.HoleBorders.Count; i++)
                doc.Objects.AddCurve(unrolled.HoleBorders[i], holeAttr);
            for (int i = 0; i < unrolled.InteriorCurves.Count; i++)
                doc.Objects.AddCurve(unrolled.InteriorCurves[i], foldAttr);
            for (int i = 0; i < unrolled.LabelPoints.Count; i++)
                doc.Objects.AddTextDot(unrolled.Labels[i], unrolled.LabelPoints[i], labelAttr);

            doc.Views.Redraw();
            RhinoApp.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "ArchFabUnroll: unrolled {0} outer parts, {1} holes, {2} fold/interior lines ({3} failed).",
                unrolled.OuterBorders.Count, unrolled.HoleBorders.Count, unrolled.InteriorCurves.Count, unrolled.FailedBreps));
            return Result.Success;
        }
    }

    public class ArchFabNestCommand : Command
    {
        public override string EnglishName { get { return "ArchFabNest"; } }

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            GetObject go = new GetObject();
            go.SetCommandPrompt("Select closed cut curves to pack onto laser/CNC sheets with kerf compensation");
            go.GeometryFilter = ObjectType.Curve;
            go.SubObjectSelect = false;

            OptionDouble optW = new OptionDouble(900.0, 10.0, 50000.0);
            OptionDouble optH = new OptionDouble(600.0, 10.0, 50000.0);
            OptionDouble optMargin = new OptionDouble(10.0, 0.0, 1000.0);
            OptionDouble optGap = new OptionDouble(6.0, 0.0, 1000.0);
            OptionDouble optKerf = new OptionDouble(0.0, 0.0, 20.0);
            OptionToggle optExportCsv = new OptionToggle(false, "No", "Yes");

            go.AddOptionDouble("SheetWidth", ref optW);
            go.AddOptionDouble("SheetHeight", ref optH);
            go.AddOptionDouble("Margin", ref optMargin);
            go.AddOptionDouble("PartGap", ref optGap);
            go.AddOptionDouble("KerfWidth", ref optKerf);
            go.AddOptionToggle("ExportCSV", ref optExportCsv);

            while (true)
            {
                GetResult res = go.GetMultiple(1, 0);
                if (res == GetResult.Option) continue;
                if (res != GetResult.Object) return Result.Cancel;
                break;
            }

            List<Curve> curves = new List<Curve>();
            for (int i = 0; i < go.ObjectCount; i++)
            {
                Curve c = go.Object(i).Curve();
                if (c != null) curves.Add(c);
            }

            ArchFabPrep.Licensing.LicenseStatus lic = PolarLicenseService.GetCurrentStatus();
            if (!lic.IsProActive && curves.Count > PolarLicenseService.FreeBatchPartLimit)
            {
                RhinoApp.WriteLine(string.Format(
                    "ArchFabNest Free Tier limit: {0} curves selected (free up to {1}). Packing first {1} curves; run ArchFabLicense to unlock unlimited sheets ({2}).",
                    curves.Count, PolarLicenseService.FreeBatchPartLimit, PolarLicenseService.DefaultCheckoutUrl));
                curves = curves.GetRange(0, PolarLicenseService.FreeBatchPartLimit);
            }

            NestBundle bundle = RhinoGeometryBridge.PackClosedCurves(
                curves,
                optW.CurrentValue,
                optH.CurrentValue,
                optMargin.CurrentValue,
                optGap.CurrentValue,
                optKerf.CurrentValue,
                Math.Max(doc.ModelAbsoluteTolerance, 0.01));

            ObjectAttributes outerAttr = LayerHelper.AttrForLayer(doc, "FAB_NEST_OUTER", Color.Red);
            ObjectAttributes holeAttr = LayerHelper.AttrForLayer(doc, "FAB_NEST_INNER", Color.Blue);
            ObjectAttributes sheetAttr = LayerHelper.AttrForLayer(doc, "FAB_SHEET_FRAMES", Color.Gray);
            ObjectAttributes labelAttr = LayerHelper.AttrForLayer(doc, "FAB_LABELS", Color.Black);

            for (int i = 0; i < bundle.SheetBorders.Count; i++)
            {
                Rectangle3d rect = bundle.SheetBorders[i];
                doc.Objects.AddPolyline(rect.ToPolyline(), sheetAttr);
                SheetSummary ss = bundle.Summary.Sheets[i];
                doc.Objects.AddTextDot(
                    string.Format(CultureInfo.InvariantCulture, "Sheet {0} ({1} parts, {2:0.0}%)", i + 1, ss.PartCount, ss.UtilizationPct),
                    new Point3d(ss.OriginX, ss.OriginY - Math.Max(15.0, optH.CurrentValue * 0.04), 0.0),
                    sheetAttr);
            }

            for (int i = 0; i < bundle.PlacedOuterCurves.Count; i++)
            {
                doc.Objects.AddCurve(bundle.PlacedOuterCurves[i], outerAttr);
                List<Curve> holes = bundle.PlacedHoleCurves[i];
                for (int h = 0; h < holes.Count; h++)
                    doc.Objects.AddCurve(holes[h], holeAttr);
                doc.Objects.AddTextDot(bundle.Labels[i], bundle.LabelLocations[i], labelAttr);
            }

            if (optExportCsv.CurrentValue && bundle.Summary.Placed.Count > 0)
            {
                string desktop = System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory);
                string csvPath = Path.Combine(desktop, "ArchFabNest_CutReport_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("PartLabel,SheetIndex,X,Y,Width,Height,Rotated90,Area,CutLength");
                for (int i = 0; i < bundle.Summary.Placed.Count; i++)
                {
                    PlacedPackItem p = bundle.Summary.Placed[i];
                    sb.AppendLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0},{1},{2:0.###},{3:0.###},{4:0.###},{5:0.###},{6},{7:0.###},{8:0.###}",
                        p.Label, p.SheetIndex + 1, p.X, p.Y, p.PlacedWidth, p.PlacedHeight, p.Rotated90, p.Area, p.CutLength));
                }
                File.WriteAllText(csvPath, sb.ToString(), Encoding.UTF8);
                RhinoApp.WriteLine("ArchFabNest CSV saved: " + csvPath);
            }

            doc.Views.Redraw();
            RhinoApp.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "ArchFabNest: packed {0} parts across {1} sheet(s) | Utilization={2:0.0}% | TotalCutLength={3:0.0} | Oversized={4}.",
                bundle.Summary.Placed.Count,
                bundle.Summary.Sheets.Count,
                bundle.Summary.OverallUtilizationPct,
                bundle.Summary.TotalCutLength,
                bundle.Summary.Oversized.Count));
            return Result.Success;
        }
    }

    public class ArchFabTopoCommand : Command
    {
        public override string EnglishName { get { return "ArchFabTopo"; } }

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            GetObject go = new GetObject();
            go.SetCommandPrompt("Select survey contour curves to level-bucket, join, and simplify for MeshPatch");
            go.GeometryFilter = ObjectType.Curve;
            go.SubObjectSelect = false;

            OptionDouble optStep = new OptionDouble(0.5, 0.001, 1000.0);
            OptionDouble optJoin = new OptionDouble(0.25, 0.0001, 100.0);
            OptionDouble optSimplify = new OptionDouble(0.05, 0.0, 50.0);

            go.AddOptionDouble("ContourStep", ref optStep);
            go.AddOptionDouble("JoinTol", ref optJoin);
            go.AddOptionDouble("SimplifyTol", ref optSimplify);

            while (true)
            {
                GetResult res = go.GetMultiple(1, 0);
                if (res == GetResult.Option) continue;
                if (res != GetResult.Object) return Result.Cancel;
                break;
            }

            List<Curve> raw = new List<Curve>();
            for (int i = 0; i < go.ObjectCount; i++)
            {
                Curve c = go.Object(i).Curve();
                if (c != null) raw.Add(c);
            }

            TopoCleanResult resTopo = RhinoGeometryBridge.CleanTopoContours(
                raw, optStep.CurrentValue, optJoin.CurrentValue, optSimplify.CurrentValue);

            ObjectAttributes closedAttr = LayerHelper.AttrForLayer(doc, "TOPO_CLEAN_CONTOURS", Color.Teal);
            ObjectAttributes openAttr = LayerHelper.AttrForLayer(doc, "TOPO_OPEN_CHECK", Color.OrangeRed);

            for (int i = 0; i < resTopo.CleanedContours.Count; i++)
            {
                Curve c = resTopo.CleanedContours[i];
                doc.Objects.AddCurve(c, c.IsClosed ? closedAttr : openAttr);
            }

            doc.Views.Redraw();
            RhinoApp.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "ArchFabTopo: produced {0} clean contours across {1} Z-levels ({2} open).",
                resTopo.CleanedContours.Count, resTopo.Elevations.Count, resTopo.OpenContours));
            return Result.Success;
        }
    }

    public class ArchFabLicenseCommand : Command
    {
        public override string EnglishName { get { return "ArchFabLicense"; } }

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            ArchFabPrep.Licensing.LicenseStatus current = PolarLicenseService.GetCurrentStatus();
            RhinoApp.WriteLine("ArchFabPrep License Status: " + current.Mode);
            RhinoApp.WriteLine(current.Message);

            GetString gs = new GetString();
            gs.SetCommandPrompt("Paste Polar Pro license key (or press Enter to keep current status)");
            gs.AcceptNothing(true);
            GetResult res = gs.Get();
            if (res == GetResult.Nothing)
                return Result.Success;
            if (res != GetResult.String)
                return Result.Cancel;

            string input = gs.StringResult();
            if (string.IsNullOrEmpty(input) || input.Trim().Length == 0)
                return Result.Success;

            ArchFabPrep.Licensing.LicenseStatus activated = PolarLicenseService.ActivateKey(input);
            RhinoApp.WriteLine(activated.Message);
            return Result.Success;
        }
    }
}
