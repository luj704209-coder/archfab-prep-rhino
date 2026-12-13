using System;
using System.Collections.Generic;
using Rhino.Geometry;

namespace ArchFabPrep.Core
{
    public class CleanCurvesResult
    {
        public List<Curve> OuterCurves;
        public List<Curve> InnerHoles;
        public List<Curve> OpenCurves;
        public int InputCount;
        public int RemovedMicroCount;
        public int RemovedDuplicateCount;

        public CleanCurvesResult()
        {
            OuterCurves = new List<Curve>();
            InnerHoles = new List<Curve>();
            OpenCurves = new List<Curve>();
        }
    }

    public class NestBundle
    {
        public PackResult Summary;
        public List<Curve> PlacedOuterCurves;
        public List<List<Curve>> PlacedHoleCurves;
        public List<Point3d> LabelLocations;
        public List<string> Labels;
        public List<Rectangle3d> SheetBorders;

        public NestBundle()
        {
            PlacedOuterCurves = new List<Curve>();
            PlacedHoleCurves = new List<List<Curve>>();
            LabelLocations = new List<Point3d>();
            Labels = new List<string>();
            SheetBorders = new List<Rectangle3d>();
        }
    }

    public class UnrollBundle
    {
        public List<Curve> OuterBorders;
        public List<Curve> HoleBorders;
        public List<Curve> InteriorCurves;
        public List<Point3d> LabelPoints;
        public List<string> Labels;
        public int FailedBreps;

        public UnrollBundle()
        {
            OuterBorders = new List<Curve>();
            HoleBorders = new List<Curve>();
            InteriorCurves = new List<Curve>();
            LabelPoints = new List<Point3d>();
            Labels = new List<string>();
        }
    }

    public class TopoCleanResult
    {
        public List<Curve> CleanedContours;
        public List<double> Elevations;
        public int OpenContours;

        public TopoCleanResult()
        {
            CleanedContours = new List<Curve>();
            Elevations = new List<double>();
        }
    }

    internal class PartGroup
    {
        public int Id;
        public string Label;
        public Curve Outer;
        public List<Curve> Holes;
        public double Area;
        public double CutLength;
        public BoundingBox BBox;

        public PartGroup()
        {
            Holes = new List<Curve>();
        }
    }

    public static class RhinoGeometryBridge
    {
        public static CleanCurvesResult CleanCurves(
            IEnumerable<Curve> inputCurves,
            double minLengthTol,
            double dupTol,
            double joinTol,
            bool flattenToXY)
        {
            CleanCurvesResult res = new CleanCurvesResult();
            if (inputCurves == null) return res;

            List<Curve> working = new List<Curve>();
            HashSet<string> seen = new HashSet<string>();

            foreach (Curve raw in inputCurves)
            {
                if (raw == null || !raw.IsValid) continue;
                res.InputCount++;

                Curve c = flattenToXY ? Curve.ProjectToPlane(raw, Plane.WorldXY) : raw.DuplicateCurve();
                if (c == null) continue;

                double len = c.GetLength();
                if (len < minLengthTol)
                {
                    res.RemovedMicroCount++;
                    continue;
                }

                string key;
                if (c.IsClosed)
                {
                    BoundingBox bb = c.GetBoundingBox(true);
                    AreaMassProperties amp = AreaMassProperties.Compute(c);
                    double area = amp != null ? Math.Abs(amp.Area) : 0.0;
                    key = FabMath.MakeCanonicalClosedBoxKey(bb.Min.X, bb.Min.Y, bb.Max.X, bb.Max.Y, len, area, dupTol);
                }
                else
                {
                    Point3d p0 = c.PointAtStart;
                    Point3d p1 = c.PointAtEnd;
                    Point3d pm = c.PointAtNormalizedLength(0.5);
                    key = FabMath.MakeCanonicalSegmentKey(p0.X, p0.Y, p0.Z, p1.X, p1.Y, p1.Z, pm.X, pm.Y, pm.Z, len, dupTol);
                }
                if (!seen.Add(key))
                {
                    res.RemovedDuplicateCount++;
                    continue;
                }
                working.Add(c);
            }

            Curve[] joined = Curve.JoinCurves(working, joinTol, true);
            List<Curve> closedList = new List<Curve>();
            if (joined != null)
            {
                for (int i = 0; i < joined.Length; i++)
                {
                    Curve jc = joined[i];
                    if (jc == null) continue;
                    if (jc.IsClosed)
                        closedList.Add(jc);
                    else
                        res.OpenCurves.Add(jc);
                }
            }

            List<PartGroup> grouped = GroupOuterAndHoles(closedList, joinTol);
            for (int i = 0; i < grouped.Count; i++)
            {
                res.OuterCurves.Add(grouped[i].Outer);
                for (int h = 0; h < grouped[i].Holes.Count; h++)
                    res.InnerHoles.Add(grouped[i].Holes[h]);
            }
            return res;
        }

        private static List<PartGroup> GroupOuterAndHoles(List<Curve> closedCurves, double tol)
        {
            List<Curve> valid = new List<Curve>();
            List<double> areas = new List<double>();
            for (int i = 0; i < closedCurves.Count; i++)
            {
                Curve c = closedCurves[i];
                if (c == null || !c.IsClosed) continue;
                AreaMassProperties amp = AreaMassProperties.Compute(c);
                double a = amp != null ? Math.Abs(amp.Area) : 0.0;
                valid.Add(c);
                areas.Add(a);
            }

            int n = valid.Count;
            int[] parent = new int[n];
            int[] depth = new int[n];
            for (int i = 0; i < n; i++) parent[i] = -1;

            for (int i = 0; i < n; i++)
            {
                double bestParentArea = double.MaxValue;
                for (int j = 0; j < n; j++)
                {
                    if (i == j) continue;
                    if (areas[j] <= areas[i] + 1e-6) continue;

                    RegionContainment rel = Curve.PlanarClosedCurveRelationship(valid[i], valid[j], Plane.WorldXY, Math.Max(1e-4, tol));
                    if (rel == RegionContainment.AInsideB)
                    {
                        if (areas[j] < bestParentArea)
                        {
                            bestParentArea = areas[j];
                            parent[i] = j;
                        }
                    }
                }
            }

            for (int i = 0; i < n; i++)
            {
                int d = 0;
                int cur = parent[i];
                int guard = 0;
                while (cur >= 0 && guard++ < n)
                {
                    d++;
                    cur = parent[cur];
                }
                depth[i] = d;
            }

            Dictionary<int, PartGroup> groupMap = new Dictionary<int, PartGroup>();
            List<PartGroup> groups = new List<PartGroup>();

            for (int i = 0; i < n; i++)
            {
                if (depth[i] % 2 == 0)
                {
                    PartGroup pg = new PartGroup();
                    pg.Id = groups.Count + 1;
                    pg.Label = string.Format("P-{0:00}", pg.Id);
                    pg.Outer = valid[i];
                    pg.Area = areas[i];
                    pg.CutLength = valid[i].GetLength();
                    pg.BBox = valid[i].GetBoundingBox(true);
                    groupMap[i] = pg;
                    groups.Add(pg);
                }
            }

            for (int i = 0; i < n; i++)
            {
                if (depth[i] % 2 == 1 && parent[i] >= 0 && groupMap.ContainsKey(parent[i]))
                {
                    PartGroup host = groupMap[parent[i]];
                    host.Holes.Add(valid[i]);
                    host.Area = Math.Max(0.0, host.Area - areas[i]);
                    host.CutLength += valid[i].GetLength();
                }
            }

            return groups;
        }

        public static NestBundle PackClosedCurves(
            IEnumerable<Curve> closedCurves,
            double sheetWidth,
            double sheetHeight,
            double margin,
            double partGap,
            double kerfWidth,
            double tol)
        {
            NestBundle bundle = new NestBundle();
            List<Curve> closed = new List<Curve>();
            foreach (Curve c in closedCurves)
            {
                if (c == null || !c.IsValid) continue;
                Curve flat = Curve.ProjectToPlane(c, Plane.WorldXY);
                if (flat != null && flat.IsClosed)
                    closed.Add(flat);
            }

            List<PartGroup> groups = GroupOuterAndHoles(closed, tol);
            List<PackInputItem> inputs = new List<PackInputItem>();
            Dictionary<int, PartGroup> byId = new Dictionary<int, PartGroup>();

            for (int i = 0; i < groups.Count; i++)
            {
                PartGroup g = groups[i];
                if (Math.Abs(kerfWidth) > 1e-6)
                {
                    Curve offOuter = OffsetClosed(g.Outer, Math.Abs(kerfWidth) * 0.5, true, tol);
                    if (offOuter != null) g.Outer = offOuter;
                    for (int h = 0; h < g.Holes.Count; h++)
                    {
                        Curve offHole = OffsetClosed(g.Holes[h], Math.Abs(kerfWidth) * 0.5, false, tol);
                        if (offHole != null) g.Holes[h] = offHole;
                    }
                    g.BBox = g.Outer.GetBoundingBox(true);
                    AreaMassProperties outerAmp = AreaMassProperties.Compute(g.Outer);
                    double outerA = outerAmp != null ? Math.Abs(outerAmp.Area) : g.Area;
                    double holesA = 0.0;
                    double totalCut = g.Outer.GetLength();
                    for (int h = 0; h < g.Holes.Count; h++)
                    {
                        totalCut += g.Holes[h].GetLength();
                        AreaMassProperties hAmp = AreaMassProperties.Compute(g.Holes[h]);
                        if (hAmp != null) holesA += Math.Abs(hAmp.Area);
                    }
                    g.Area = Math.Max(0.0, outerA - holesA);
                    g.CutLength = totalCut;
                }

                double w = Math.Max(1e-4, g.BBox.Max.X - g.BBox.Min.X);
                double hVal = Math.Max(1e-4, g.BBox.Max.Y - g.BBox.Min.Y);

                byId[g.Id] = g;
                inputs.Add(new PackInputItem
                {
                    Id = g.Id,
                    Label = g.Label,
                    Width = w,
                    Height = hVal,
                    Area = g.Area,
                    CutLength = g.CutLength,
                    AllowRotate90 = true
                });
            }

            double pitchGap = Math.Max(sheetWidth * 0.08, 25.0);
            PackResult res = FabMath.PackItems(inputs, sheetWidth, sheetHeight, margin, partGap, pitchGap);
            bundle.Summary = res;

            for (int i = 0; i < res.Sheets.Count; i++)
            {
                SheetSummary ss = res.Sheets[i];
                Plane sheetPlane = new Plane(new Point3d(ss.OriginX, ss.OriginY, 0.0), Vector3d.ZAxis);
                bundle.SheetBorders.Add(new Rectangle3d(sheetPlane, ss.SheetWidth, ss.SheetHeight));
            }

            for (int i = 0; i < res.Placed.Count; i++)
            {
                PlacedPackItem p = res.Placed[i];
                PartGroup src = byId[p.Id];
                Transform xform = BuildPlacementTransform(src.BBox, p.X, p.Y, p.Rotated90);

                Curve placedOuter = src.Outer.DuplicateCurve();
                placedOuter.Transform(xform);
                bundle.PlacedOuterCurves.Add(placedOuter);

                List<Curve> placedHoles = new List<Curve>();
                for (int h = 0; h < src.Holes.Count; h++)
                {
                    Curve hc = src.Holes[h].DuplicateCurve();
                    hc.Transform(xform);
                    placedHoles.Add(hc);
                }
                bundle.PlacedHoleCurves.Add(placedHoles);

                AreaMassProperties amp = AreaMassProperties.Compute(placedOuter);
                Point3d labelPt = amp != null
                    ? new Point3d(amp.Centroid.X, amp.Centroid.Y, 0.0)
                    : new Point3d(p.X + p.PlacedWidth * 0.5, p.Y + p.PlacedHeight * 0.5, 0.0);
                bundle.LabelLocations.Add(labelPt);
                bundle.Labels.Add(p.Label);
            }

            return bundle;
        }

        private static Transform BuildPlacementTransform(BoundingBox srcBox, double targetMinX, double targetMinY, bool rotate90)
        {
            Transform moveOrigin = Transform.Translation(-srcBox.Min.X, -srcBox.Min.Y, -srcBox.Min.Z);
            if (!rotate90)
            {
                Transform moveTarget = Transform.Translation(targetMinX, targetMinY, 0.0);
                return moveTarget * moveOrigin;
            }
            double srcHeight = srcBox.Max.Y - srcBox.Min.Y;
            Transform rot = Transform.Rotation(Math.PI * 0.5, Point3d.Origin);
            Transform shiftPos = Transform.Translation(srcHeight, 0.0, 0.0);
            Transform toTarget = Transform.Translation(targetMinX, targetMinY, 0.0);
            return toTarget * shiftPos * rot * moveOrigin;
        }

        private static Curve OffsetClosed(Curve c, double dist, bool outward, double tol)
        {
            if (c == null || !c.IsClosed || dist <= 1e-6) return c;
            Curve[] pos = c.Offset(Plane.WorldXY, dist, tol, CurveOffsetCornerStyle.Sharp);
            Curve[] neg = c.Offset(Plane.WorldXY, -dist, tol, CurveOffsetCornerStyle.Sharp);

            AreaMassProperties origAmp = AreaMassProperties.Compute(c);
            double origArea = origAmp != null ? Math.Abs(origAmp.Area) : 0.0;

            List<Curve> validCurves = new List<Curve>();
            List<double> validAreas = new List<double>();
            Curve[][] candidates = new Curve[][] { pos, neg };
            for (int g = 0; g < candidates.Length; g++)
            {
                if (candidates[g] == null) continue;
                for (int k = 0; k < candidates[g].Length; k++)
                {
                    Curve cand = candidates[g][k];
                    if (cand == null || !cand.IsClosed) continue;
                    AreaMassProperties camp = AreaMassProperties.Compute(cand);
                    if (camp == null) continue;
                    validCurves.Add(cand);
                    validAreas.Add(Math.Abs(camp.Area));
                }
            }

            int bestIdx;
            FabMath.SelectBestKerfOffsetArea(validAreas, origArea, outward, out bestIdx);
            return bestIdx >= 0 ? validCurves[bestIdx] : c;
        }

        public static UnrollBundle BatchUnrollBreps(IEnumerable<Brep> breps, double spacing)
        {
            UnrollBundle bundle = new UnrollBundle();
            double cursorX = 0.0;
            int idx = 1;

            foreach (Brep b in breps)
            {
                if (b == null || !b.IsValid)
                {
                    bundle.FailedBreps++;
                    continue;
                }

                Unroller unroller = new Unroller(b);
                unroller.ExplodeOutput = false;
                Curve[] outCurves;
                Point3d[] outPts;
                TextDot[] outDots;
                Brep[] unrolled = unroller.PerformUnroll(out outCurves, out outPts, out outDots);

                if (unrolled == null || unrolled.Length == 0)
                {
                    bundle.FailedBreps++;
                    continue;
                }

                BoundingBox combined = BoundingBox.Empty;
                for (int u = 0; u < unrolled.Length; u++)
                {
                    if (unrolled[u] != null)
                        combined.Union(unrolled[u].GetBoundingBox(true));
                }

                double dx = cursorX - combined.Min.X;
                double dy = 0.0 - combined.Min.Y;
                Transform move = Transform.Translation(dx, dy, -combined.Min.Z);

                for (int u = 0; u < unrolled.Length; u++)
                {
                    Brep ub = unrolled[u];
                    if (ub == null) continue;
                    ub.Transform(move);

                    Curve[] naked = ub.DuplicateNakedEdgeCurves(true, false);
                    Curve[] joined = Curve.JoinCurves(naked, 0.01, true);
                    List<Curve> closedBorders = new List<Curve>();
                    if (joined != null)
                    {
                        for (int j = 0; j < joined.Length; j++)
                        {
                            if (joined[j] != null && joined[j].IsClosed)
                                closedBorders.Add(joined[j]);
                        }
                    }

                    List<PartGroup> groups = GroupOuterAndHoles(closedBorders, 0.01);
                    for (int g = 0; g < groups.Count; g++)
                    {
                        bundle.OuterBorders.Add(groups[g].Outer);
                        for (int h = 0; h < groups[g].Holes.Count; h++)
                            bundle.HoleBorders.Add(groups[g].Holes[h]);

                        AreaMassProperties amp = AreaMassProperties.Compute(groups[g].Outer);
                        Point3d lp = amp != null ? amp.Centroid : groups[g].BBox.Center;
                        bundle.LabelPoints.Add(new Point3d(lp.X, lp.Y, 0.0));
                        bundle.Labels.Add(string.Format("U-{0:00}", idx++));
                    }

                    for (int k = 0; k < ub.Edges.Count; k++)
                    {
                        BrepEdge edge = ub.Edges[k];
                        if (edge != null && edge.Valence == EdgeAdjacency.Interior)
                        {
                            Curve fold = edge.DuplicateCurve();
                            if (fold != null) bundle.InteriorCurves.Add(fold);
                        }
                    }
                }

                if (outCurves != null)
                {
                    for (int k = 0; k < outCurves.Length; k++)
                    {
                        if (outCurves[k] != null)
                        {
                            Curve movedFollowing = outCurves[k].DuplicateCurve();
                            movedFollowing.Transform(move);
                            bundle.InteriorCurves.Add(movedFollowing);
                        }
                    }
                }

                cursorX += (combined.Max.X - combined.Min.X) + spacing;
            }

            return bundle;
        }

        public static TopoCleanResult CleanTopoContours(
            IEnumerable<Curve> rawContours,
            double contourStep,
            double joinTol,
            double simplifyTol)
        {
            TopoCleanResult res = new TopoCleanResult();
            if (rawContours == null) return res;

            SortedDictionary<double, List<Curve>> buckets = new SortedDictionary<double, List<Curve>>();
            foreach (Curve raw in rawContours)
            {
                if (raw == null || !raw.IsValid || raw.GetLength() < 1e-4) continue;
                BoundingBox bb = raw.GetBoundingBox(true);
                double zAvg = 0.5 * (bb.Min.Z + bb.Max.Z);
                double zBucket = FabMath.BucketElevation(zAvg, contourStep);

                Plane zPlane = new Plane(new Point3d(0.0, 0.0, zBucket), Vector3d.ZAxis);
                Curve flatZ = Curve.ProjectToPlane(raw, zPlane);
                if (flatZ == null) continue;

                if (!buckets.ContainsKey(zBucket))
                    buckets[zBucket] = new List<Curve>();
                buckets[zBucket].Add(flatZ);
            }

            foreach (KeyValuePair<double, List<Curve>> kv in buckets)
            {
                res.Elevations.Add(kv.Key);
                Curve[] joined = Curve.JoinCurves(kv.Value, joinTol, true);
                if (joined == null) continue;
                for (int i = 0; i < joined.Length; i++)
                {
                    Curve jc = joined[i];
                    if (jc == null) continue;
                    Curve simp = simplifyTol > 1e-6
                        ? jc.Simplify(CurveSimplifyOptions.All, simplifyTol, 0.01)
                        : null;
                    Curve finalC = simp ?? jc;
                    res.CleanedContours.Add(finalC);
                    if (!finalC.IsClosed) res.OpenContours++;
                }
            }
            return res;
        }
    }
}
