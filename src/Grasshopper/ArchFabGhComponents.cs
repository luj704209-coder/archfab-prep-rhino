using System;
using System.Collections.Generic;
using System.Drawing;
using ArchFabPrep.Core;
using ArchFabPrep.Licensing;
using Grasshopper.Kernel;
using Rhino.Geometry;

[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.0.0")]

namespace ArchFabPrep.Grasshopper
{
    public class ArchFabAssemblyInfo : GH_AssemblyInfo
    {
        public override string Name { get { return "ArchFabPrep"; } }
        public override Bitmap Icon { get { return null; } }
        public override string Description { get { return "CAD cleanup, kerf-compensated laser/CNC nesting, and survey contour preparation for Rhino 8 & 7."; } }
        public override Guid Id { get { return new Guid("31415926-5358-9793-2384-626433832795"); } }
        public override string AuthorName { get { return "ArchFabPrep"; } }
        public override string AuthorContact { get { return "luj704209@gmail.com"; } }
    }

    public class GH_ArchFabClean : GH_Component
    {
        public GH_ArchFabClean()
            : base("ArchFab Clean", "FabClean", "Flatten, deduplicate, join & classify 2D/3D CAD curves into Outer/Hole/Open.", "ArchFab", "CAD Prep")
        {
        }

        public override Guid ComponentGuid { get { return new Guid("a1111111-2222-3333-4444-555555555501"); } }

        protected override void RegisterInputParams(GH_InputParamManager pManager)
        {
            pManager.AddCurveParameter("Curves", "C", "Input CAD/DXF curves", GH_ParamAccess.list);
            pManager.AddNumberParameter("MinLength", "MinL", "Minimum segment length to keep", GH_ParamAccess.item, 0.25);
            pManager.AddNumberParameter("JoinTol", "Tol", "Endpoint join & duplicate tolerance", GH_ParamAccess.item, 0.05);
            pManager.AddBooleanParameter("FlattenXY", "Flat", "Project curves to WorldXY", GH_ParamAccess.item, true);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddCurveParameter("OuterCuts", "Out", "Closed outer boundary cuts", GH_ParamAccess.list);
            pManager.AddCurveParameter("InnerHoles", "In", "Closed interior cutouts", GH_ParamAccess.list);
            pManager.AddCurveParameter("OpenCurves", "Open", "Unclosed curves requiring inspection", GH_ParamAccess.list);
            pManager.AddIntegerParameter("DuplicatesRemoved", "Dups", "Count of duplicate overlapping curves removed", GH_ParamAccess.item);
        }

        protected override void SolveInstance(IGH_DataAccess DA)
        {
            List<Curve> curves = new List<Curve>();
            double minL = 0.25;
            double joinTol = 0.05;
            bool flatten = true;

            if (!DA.GetDataList(0, curves)) return;
            DA.GetData(1, ref minL);
            DA.GetData(2, ref joinTol);
            DA.GetData(3, ref flatten);

            CleanCurvesResult res = RhinoGeometryBridge.CleanCurves(curves, minL, Math.Max(0.005, joinTol * 0.1), joinTol, flatten);
            DA.SetDataList(0, res.OuterCurves);
            DA.SetDataList(1, res.InnerHoles);
            DA.SetDataList(2, res.OpenCurves);
            DA.SetData(3, res.RemovedDuplicateCount);
        }
    }

    public class GH_ArchFabNest : GH_Component
    {
        public GH_ArchFabNest()
            : base("ArchFab Nest", "FabNest", "Pack closed parts with holes & kerf offset onto laser/CNC sheets.", "ArchFab", "Fabrication")
        {
        }

        public override Guid ComponentGuid { get { return new Guid("a1111111-2222-3333-4444-555555555502"); } }

        protected override void RegisterInputParams(GH_InputParamManager pManager)
        {
            pManager.AddCurveParameter("ClosedCurves", "C", "Closed outer & hole cut curves", GH_ParamAccess.list);
            pManager.AddNumberParameter("SheetWidth", "W", "Sheet width", GH_ParamAccess.item, 900.0);
            pManager.AddNumberParameter("SheetHeight", "H", "Sheet height", GH_ParamAccess.item, 600.0);
            pManager.AddNumberParameter("PartGap", "Gap", "Clearance gap between parts", GH_ParamAccess.item, 6.0);
            pManager.AddNumberParameter("KerfWidth", "Kerf", "Total kerf width (0 = disabled)", GH_ParamAccess.item, 0.0);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddCurveParameter("PackedCurves", "Out", "Nested outer & hole curves", GH_ParamAccess.list);
            pManager.AddRectangleParameter("SheetFrames", "Sheets", "Sheet boundary rectangles", GH_ParamAccess.list);
            pManager.AddPointParameter("LabelPoints", "Pts", "Part label locations", GH_ParamAccess.list);
            pManager.AddTextParameter("Labels", "Lbl", "Part ID tags", GH_ParamAccess.list);
            pManager.AddNumberParameter("UtilizationPct", "Util%", "Overall material utilization %", GH_ParamAccess.item);
        }

        protected override void SolveInstance(IGH_DataAccess DA)
        {
            List<Curve> curves = new List<Curve>();
            double sw = 900.0;
            double sh = 600.0;
            double gap = 6.0;
            double kerf = 0.0;

            if (!DA.GetDataList(0, curves)) return;
            DA.GetData(1, ref sw);
            DA.GetData(2, ref sh);
            DA.GetData(3, ref gap);
            DA.GetData(4, ref kerf);

            LicenseStatus lic = PolarLicenseService.GetCurrentStatus();
            if (!lic.IsProActive && curves.Count > PolarLicenseService.FreeBatchPartLimit)
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Free tier caps batch to " + PolarLicenseService.FreeBatchPartLimit + " curves; run ArchFabLicense in Rhino for Pro.");
                curves = curves.GetRange(0, PolarLicenseService.FreeBatchPartLimit);
            }

            NestBundle bundle = RhinoGeometryBridge.PackClosedCurves(curves, sw, sh, 10.0, gap, kerf, 0.01);
            List<Curve> flatPacked = new List<Curve>();
            for (int i = 0; i < bundle.PlacedOuterCurves.Count; i++)
            {
                flatPacked.Add(bundle.PlacedOuterCurves[i]);
                flatPacked.AddRange(bundle.PlacedHoleCurves[i]);
            }

            DA.SetDataList(0, flatPacked);
            DA.SetDataList(1, bundle.SheetBorders);
            DA.SetDataList(2, bundle.LabelLocations);
            DA.SetDataList(3, bundle.Labels);
            DA.SetData(4, bundle.Summary.OverallUtilizationPct);
        }
    }

    public class GH_ArchFabTopo : GH_Component
    {
        public GH_ArchFabTopo()
            : base("ArchFab Topo", "FabTopo", "Bucket survey contour curves by Z-step, join fragments, and simplify.", "ArchFab", "CAD Prep")
        {
        }

        public override Guid ComponentGuid { get { return new Guid("a1111111-2222-3333-4444-555555555503"); } }

        protected override void RegisterInputParams(GH_InputParamManager pManager)
        {
            pManager.AddCurveParameter("Contours", "C", "Messy survey contour curves", GH_ParamAccess.list);
            pManager.AddNumberParameter("ContourStep", "Step", "Vertical elevation bucket step", GH_ParamAccess.item, 0.5);
            pManager.AddNumberParameter("JoinTol", "Tol", "Endpoint join tolerance", GH_ParamAccess.item, 0.25);
            pManager.AddNumberParameter("SimplifyTol", "Simp", "Simplification tolerance (0 = off)", GH_ParamAccess.item, 0.05);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddCurveParameter("CleanedContours", "Out", "Elevation-leveled joined contours", GH_ParamAccess.list);
            pManager.AddNumberParameter("Elevations", "Z", "Unique Z elevation levels", GH_ParamAccess.list);
            pManager.AddIntegerParameter("OpenCount", "Open", "Number of unclosed contours", GH_ParamAccess.item);
        }

        protected override void SolveInstance(IGH_DataAccess DA)
        {
            List<Curve> curves = new List<Curve>();
            double step = 0.5;
            double joinTol = 0.25;
            double simpTol = 0.05;

            if (!DA.GetDataList(0, curves)) return;
            DA.GetData(1, ref step);
            DA.GetData(2, ref joinTol);
            DA.GetData(3, ref simpTol);

            TopoCleanResult res = RhinoGeometryBridge.CleanTopoContours(curves, step, joinTol, simpTol);
            DA.SetDataList(0, res.CleanedContours);
            DA.SetDataList(1, res.Elevations);
            DA.SetData(2, res.OpenContours);
        }
    }
}
