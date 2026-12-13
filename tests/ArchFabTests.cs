using System;
using System.Collections.Generic;
using ArchFabPrep.Core;
using ArchFabPrep.Licensing;

namespace ArchFabPrep.Tests
{
    internal class Program
    {
        private static void Assert(bool cond, string msg)
        {
            if (!cond)
                throw new Exception("TEST FAILED: " + msg);
        }

        public static int Main(string[] args)
        {
            TestPackerMultiSheetAndOversized();
            TestPackerRotationAndNoOverlap();
            TestPolygonContainmentAndArea();
            TestCanonicalDuplicateKeyOrderInvariant();
            TestElevationBucketing();
            TestPolarLicensePayloadAndParser();
            TestCanonicalClosedBoxKey();
            TestSelectBestKerfOffsetArea();
            Console.WriteLine("ALL 8 ArchFabPrep deterministic unit tests PASSED.");
            return 0;
        }

        private static void TestPackerMultiSheetAndOversized()
        {
            List<PackInputItem> items = new List<PackInputItem>();
            for (int i = 0; i < 6; i++)
            {
                items.Add(new PackInputItem
                {
                    Id = i + 1,
                    Label = "P-" + (i + 1),
                    Width = 400.0,
                    Height = 260.0,
                    Area = 400.0 * 260.0,
                    CutLength = 1320.0,
                    AllowRotate90 = true
                });
            }
            items.Add(new PackInputItem
            {
                Id = 99,
                Label = "HUGE",
                Width = 1200.0,
                Height = 700.0,
                Area = 840000.0,
                CutLength = 3800.0,
                AllowRotate90 = true
            });

            PackResult res = FabMath.PackItems(items, 900.0, 600.0, 10.0, 6.0, 50.0);
            Assert(res.Placed.Count == 6, "Expected 6 placed items");
            Assert(res.Oversized.Count == 1, "Expected 1 oversized item");
            Assert(res.Sheets.Count == 2, "Expected 2 sheets (4 parts on sheet 0, 2 on sheet 1)");
            Assert(res.OverallUtilizationPct > 50.0 && res.OverallUtilizationPct < 100.0, "Utilization out of range");
        }

        private static void TestPackerRotationAndNoOverlap()
        {
            List<PackInputItem> items = new List<PackInputItem>
            {
                new PackInputItem { Id = 1, Label = "Long", Width = 500.0, Height = 100.0, Area = 50000.0, CutLength = 1200.0, AllowRotate90 = true },
                new PackInputItem { Id = 2, Label = "Square", Width = 200.0, Height = 200.0, Area = 40000.0, CutLength = 800.0, AllowRotate90 = true },
                new PackInputItem { Id = 3, Label = "Strip", Width = 300.0, Height = 80.0, Area = 24000.0, CutLength = 760.0, AllowRotate90 = true }
            };

            PackResult res = FabMath.PackItems(items, 400.0, 600.0, 10.0, 5.0, 30.0);
            Assert(res.Placed.Count == 3, "Long bar 500x100 must rotate 90deg to fit 380x580 usable sheet");
            Assert(res.Sheets.Count == 1, "All 3 must fit on 1 sheet");

            for (int i = 0; i < res.Placed.Count; i++)
            {
                PlacedPackItem a = res.Placed[i];
                Assert(a.X >= 10.0 - 1e-6 && a.X + a.PlacedWidth <= 390.0 + 1e-6, "A inside X bounds");
                Assert(a.Y >= 10.0 - 1e-6 && a.Y + a.PlacedHeight <= 590.0 + 1e-6, "A inside Y bounds");
                for (int j = i + 1; j < res.Placed.Count; j++)
                {
                    PlacedPackItem b = res.Placed[j];
                    if (a.SheetIndex != b.SheetIndex) continue;
                    bool separated = (a.X + a.PlacedWidth + 5.0 <= b.X + 1e-6) ||
                                     (b.X + b.PlacedWidth + 5.0 <= a.X + 1e-6) ||
                                     (a.Y + a.PlacedHeight + 5.0 <= b.Y + 1e-6) ||
                                     (b.Y + b.PlacedHeight + 5.0 <= a.Y + 1e-6);
                    Assert(separated, "Placed items must never overlap or violate PartGap");
                }
            }
        }

        private static void TestPolygonContainmentAndArea()
        {
            List<Point2D> sq = new List<Point2D>
            {
                new Point2D(0, 0), new Point2D(10, 0), new Point2D(10, 10), new Point2D(0, 10)
            };
            Assert(Math.Abs(FabMath.PolygonSignedArea(sq) - 100.0) < 1e-9, "CCW square area == +100");
            Assert(FabMath.PointInPolygon(new Point2D(5, 5), sq), "Center inside square");
            Assert(!FabMath.PointInPolygon(new Point2D(12, 5), sq), "Outside square");
        }

        private static void TestCanonicalDuplicateKeyOrderInvariant()
        {
            string k1 = FabMath.MakeCanonicalSegmentKey(0.0, 0.0, 0.0, 100.0, 50.0, 0.0, 50.0, 25.0, 0.0, 111.803, 0.01);
            string k2 = FabMath.MakeCanonicalSegmentKey(100.002, 49.999, 0.0, 0.001, 0.001, 0.0, 50.001, 25.001, 0.0, 111.803, 0.01);
            Assert(k1 == k2, "Reversed/near-duplicate segment key must match");
        }

        private static void TestElevationBucketing()
        {
            Assert(Math.Abs(FabMath.BucketElevation(12.49, 0.5) - 12.5) < 1e-6, "Bucket 12.49 -> 12.5");
            Assert(Math.Abs(FabMath.BucketElevation(12.24, 0.5) - 12.0) < 1e-6, "Bucket 12.24 -> 12.0");
        }

        private static void TestPolarLicensePayloadAndParser()
        {
            string payload = PolarLicenseService.BuildValidatePayloadJson("ARCHFAB_1234-ABCD", "org_999");
            Assert(payload == "{\"key\":\"ARCHFAB_1234-ABCD\",\"organization_id\":\"org_999\"}", "Exact Polar JSON");
            Assert(PolarLicenseService.IsPolarGrantedResponse("{\"id\":\"lk_1\",\"status\":\"granted\",\"expires_at\":null}"), "Valid granted key");
            Assert(!PolarLicenseService.IsPolarGrantedResponse("{\"id\":\"lk_1\",\"status\":\"revoked\"}"), "Revoked key rejected");
            Assert(!PolarLicenseService.IsPolarGrantedResponse("{\"id\":\"lk_1\",\"status\":\"granted\",\"expires_at\":\"2020-01-01T00:00:00Z\"}"), "Expired key rejected");
            Assert(PolarLicenseService.MaskKey("ARCHFAB_12345678") == "ARCH...5678", "Key masking");
        }

        private static void TestCanonicalClosedBoxKey()
        {
            string c1 = FabMath.MakeCanonicalClosedBoxKey(10.0, 20.0, 110.0, 70.0, 300.0, 5000.0, 0.01);
            string c2 = FabMath.MakeCanonicalClosedBoxKey(10.002, 19.999, 110.001, 70.002, 300.001, 5000.05, 0.01);
            string c3 = FabMath.MakeCanonicalClosedBoxKey(10.0, 20.0, 120.0, 70.0, 320.0, 5500.0, 0.01);
            Assert(c1 == c2, "Closed curves with matching box/length/area must deduplicate regardless of seam start");
            Assert(c1 != c3, "Distinct closed curves must not collide");
        }

        private static void TestSelectBestKerfOffsetArea()
        {
            double orig = 1000.0;
            int idxOut;
            double outArea = FabMath.SelectBestKerfOffsetArea(new double[] { 940.0, 1065.0, 1020.0 }, orig, true, out idxOut);
            Assert(idxOut == 1 && Math.Abs(outArea - 1065.0) < 1e-6, "Outward offset must choose largest area > origArea");

            int idxIn;
            double inArea = FabMath.SelectBestKerfOffsetArea(new double[] { 1065.0, 12.0, 942.0 }, orig, false, out idxIn);
            Assert(idxIn == 2 && Math.Abs(inArea - 942.0) < 1e-6, "Inward hole offset must choose largest valid loop < origArea, never corner sliver 12.0");
        }
    }
}
