using System;
using System.Collections.Generic;
using System.Globalization;

namespace ArchFabPrep.Core
{
    public struct Point2D
    {
        public double X;
        public double Y;

        public Point2D(double x, double y)
        {
            X = x;
            Y = y;
        }
    }

    public class PackInputItem
    {
        public int Id;
        public string Label;
        public double Width;
        public double Height;
        public double Area;
        public double CutLength;
        public bool AllowRotate90;

        public PackInputItem()
        {
            Label = "";
            AllowRotate90 = true;
        }
    }

    public class PlacedPackItem
    {
        public int Id;
        public string Label;
        public int SheetIndex;
        public double X;
        public double Y;
        public double PlacedWidth;
        public double PlacedHeight;
        public bool Rotated90;
        public double Area;
        public double CutLength;
    }

    public class SheetSummary
    {
        public int SheetIndex;
        public double OriginX;
        public double OriginY;
        public double SheetWidth;
        public double SheetHeight;
        public int PartCount;
        public double UsedArea;
        public double UtilizationPct;
    }

    public class PackResult
    {
        public List<PlacedPackItem> Placed;
        public List<PackInputItem> Oversized;
        public List<SheetSummary> Sheets;
        public double TotalCutLength;
        public double TotalPartArea;
        public double OverallUtilizationPct;

        public PackResult()
        {
            Placed = new List<PlacedPackItem>();
            Oversized = new List<PackInputItem>();
            Sheets = new List<SheetSummary>();
        }
    }

    internal struct SkylineNode
    {
        public double X;
        public double Y;
        public double Width;

        public SkylineNode(double x, double y, double width)
        {
            X = x;
            Y = y;
            Width = width;
        }
    }

    internal class SkylineBin
    {
        public int SheetIndex;
        public double OriginX;
        public double OriginY;
        public double SheetW;
        public double SheetH;
        public double Margin;
        public double Gap;
        public double UsableW;
        public double UsableH;
        public List<SkylineNode> Nodes;
        public double UsedArea;
        public int PartCount;

        public SkylineBin(int sheetIndex, double originX, double originY, double sheetW, double sheetH, double margin, double gap)
        {
            SheetIndex = sheetIndex;
            OriginX = originX;
            OriginY = originY;
            SheetW = sheetW;
            SheetH = sheetH;
            Margin = margin;
            Gap = gap;
            UsableW = Math.Max(0.0, sheetW - 2.0 * margin + gap);
            UsableH = Math.Max(0.0, sheetH - 2.0 * margin + gap);
            Nodes = new List<SkylineNode>();
            Nodes.Add(new SkylineNode(0.0, 0.0, UsableW));
            UsedArea = 0.0;
            PartCount = 0;
        }

        public bool TryPlace(double w, double h, bool allowRotate90, out double placedX, out double placedY, out double outW, out double outH, out bool rotated)
        {
            placedX = 0.0;
            placedY = 0.0;
            outW = w;
            outH = h;
            rotated = false;

            double bestY = double.MaxValue;
            double bestX = double.MaxValue;
            int bestIndex = -1;
            bool bestRot = false;
            double bestW = 0.0;
            double bestH = 0.0;

            int orientCount = allowRotate90 && Math.Abs(w - h) > 1e-6 ? 2 : 1;
            for (int o = 0; o < orientCount; o++)
            {
                bool isRot = (o == 1);
                double pw = isRot ? h : w;
                double ph = isRot ? w : h;
                double padW = pw + Gap;
                double padH = ph + Gap;

                if (padW > UsableW + 1e-6 || padH > UsableH + 1e-6)
                    continue;

                for (int i = 0; i < Nodes.Count; i++)
                {
                    double y;
                    if (!CanFitAt(i, padW, padH, out y))
                        continue;

                    if (y + padH < bestY - 1e-6 || (Math.Abs((y + padH) - bestY) <= 1e-6 && Nodes[i].X < bestX))
                    {
                        bestY = y + padH;
                        bestX = Nodes[i].X;
                        bestIndex = i;
                        bestRot = isRot;
                        bestW = pw;
                        bestH = ph;
                    }
                }
            }

            if (bestIndex < 0)
                return false;

            double padBestW = bestW + Gap;
            double padBestH = bestH + Gap;
            double startY = bestY - padBestH;
            double startX = Nodes[bestIndex].X;
            double addW = Math.Min(padBestW, UsableW - startX);
            double newTop = Math.Min(startY + padBestH, UsableH);

            InsertSkylineLevel(bestIndex, startX, newTop, addW);

            placedX = OriginX + Margin + startX;
            placedY = OriginY + Margin + startY;
            outW = bestW;
            outH = bestH;
            rotated = bestRot;
            return true;
        }

        private bool CanFitAt(int index, double pw, double ph, out double y)
        {
            double x = Nodes[index].X;
            y = 0.0;
            if (x + pw > UsableW + 1e-6)
                return false;

            double widthLeft = pw;
            int i = index;
            while (widthLeft > 1e-6)
            {
                if (i >= Nodes.Count)
                    return false;
                if (Nodes[i].Y > y)
                    y = Nodes[i].Y;
                if (y + ph > UsableH + 1e-6)
                    return false;
                widthLeft -= Nodes[i].Width;
                i++;
            }
            return true;
        }

        private void InsertSkylineLevel(int index, double x, double newY, double width)
        {
            SkylineNode newNode = new SkylineNode(x, newY, width);
            Nodes.Insert(index, newNode);

            for (int i = index + 1; i < Nodes.Count; i++)
            {
                SkylineNode prev = Nodes[i - 1];
                SkylineNode cur = Nodes[i];
                double prevRight = prev.X + prev.Width;
                if (cur.X < prevRight - 1e-9)
                {
                    double shrink = prevRight - cur.X;
                    if (cur.Width <= shrink + 1e-9)
                    {
                        Nodes.RemoveAt(i);
                        i--;
                    }
                    else
                    {
                        cur.X += shrink;
                        cur.Width -= shrink;
                        Nodes[i] = cur;
                        break;
                    }
                }
                else
                {
                    break;
                }
            }

            for (int i = 0; i < Nodes.Count - 1; i++)
            {
                if (Math.Abs(Nodes[i].Y - Nodes[i + 1].Y) < 1e-6)
                {
                    SkylineNode merged = Nodes[i];
                    merged.Width += Nodes[i + 1].Width;
                    Nodes[i] = merged;
                    Nodes.RemoveAt(i + 1);
                    i--;
                }
            }
        }
    }

    public static class FabMath
    {
        public static PackResult PackItems(
            IList<PackInputItem> items,
            double sheetWidth,
            double sheetHeight,
            double margin,
            double partGap,
            double sheetPitchGap)
        {
            PackResult result = new PackResult();
            if (items == null || items.Count == 0 || sheetWidth <= 0.0 || sheetHeight <= 0.0)
                return result;

            List<PackInputItem> sorted = new List<PackInputItem>(items);
            sorted.Sort(delegate (PackInputItem a, PackInputItem b)
            {
                double maxA = Math.Max(a.Width, a.Height);
                double maxB = Math.Max(b.Width, b.Height);
                int cmp = maxB.CompareTo(maxA);
                if (cmp != 0) return cmp;
                return b.Area.CompareTo(a.Area);
            });

            List<SkylineBin> bins = new List<SkylineBin>();
            double usableW = Math.Max(0.0, sheetWidth - 2.0 * margin);
            double usableH = Math.Max(0.0, sheetHeight - 2.0 * margin);

            for (int idx = 0; idx < sorted.Count; idx++)
            {
                PackInputItem item = sorted[idx];
                bool fitsNormal = item.Width <= usableW + 1e-6 && item.Height <= usableH + 1e-6;
                bool fitsRot = item.AllowRotate90 && item.Height <= usableW + 1e-6 && item.Width <= usableH + 1e-6;
                if (!fitsNormal && !fitsRot)
                {
                    result.Oversized.Add(item);
                    continue;
                }

                bool placedOk = false;
                for (int b = 0; b < bins.Count; b++)
                {
                    double px, py, pw, ph;
                    bool rot;
                    if (bins[b].TryPlace(item.Width, item.Height, item.AllowRotate90, out px, out py, out pw, out ph, out rot))
                    {
                        bins[b].PartCount++;
                        bins[b].UsedArea += item.Area > 0.0 ? item.Area : (pw * ph);
                        result.Placed.Add(new PlacedPackItem
                        {
                            Id = item.Id,
                            Label = item.Label,
                            SheetIndex = bins[b].SheetIndex,
                            X = px,
                            Y = py,
                            PlacedWidth = pw,
                            PlacedHeight = ph,
                            Rotated90 = rot,
                            Area = item.Area > 0.0 ? item.Area : (pw * ph),
                            CutLength = item.CutLength
                        });
                        placedOk = true;
                        break;
                    }
                }

                if (!placedOk)
                {
                    int newIdx = bins.Count;
                    double ox = newIdx * (sheetWidth + sheetPitchGap);
                    SkylineBin newBin = new SkylineBin(newIdx, ox, 0.0, sheetWidth, sheetHeight, margin, partGap);
                    double px, py, pw, ph;
                    bool rot;
                    if (newBin.TryPlace(item.Width, item.Height, item.AllowRotate90, out px, out py, out pw, out ph, out rot))
                    {
                        newBin.PartCount++;
                        newBin.UsedArea += item.Area > 0.0 ? item.Area : (pw * ph);
                        bins.Add(newBin);
                        result.Placed.Add(new PlacedPackItem
                        {
                            Id = item.Id,
                            Label = item.Label,
                            SheetIndex = newBin.SheetIndex,
                            X = px,
                            Y = py,
                            PlacedWidth = pw,
                            PlacedHeight = ph,
                            Rotated90 = rot,
                            Area = item.Area > 0.0 ? item.Area : (pw * ph),
                            CutLength = item.CutLength
                        });
                    }
                    else
                    {
                        result.Oversized.Add(item);
                    }
                }
            }

            double sheetArea = sheetWidth * sheetHeight;
            double totalPartArea = 0.0;
            double totalCut = 0.0;
            for (int b = 0; b < bins.Count; b++)
            {
                double util = sheetArea > 1e-9 ? Math.Min(100.0, (bins[b].UsedArea / sheetArea) * 100.0) : 0.0;
                result.Sheets.Add(new SheetSummary
                {
                    SheetIndex = bins[b].SheetIndex,
                    OriginX = bins[b].OriginX,
                    OriginY = bins[b].OriginY,
                    SheetWidth = sheetWidth,
                    SheetHeight = sheetHeight,
                    PartCount = bins[b].PartCount,
                    UsedArea = bins[b].UsedArea,
                    UtilizationPct = Math.Round(util, 2)
                });
                totalPartArea += bins[b].UsedArea;
            }
            for (int i = 0; i < result.Placed.Count; i++)
                totalCut += result.Placed[i].CutLength;

            result.TotalPartArea = totalPartArea;
            result.TotalCutLength = totalCut;
            double totalSheetArea = bins.Count * sheetArea;
            result.OverallUtilizationPct = totalSheetArea > 1e-9
                ? Math.Round(Math.Min(100.0, (totalPartArea / totalSheetArea) * 100.0), 2)
                : 0.0;

            return result;
        }

        public static double PolygonSignedArea(IList<Point2D> pts)
        {
            if (pts == null || pts.Count < 3) return 0.0;
            double sum = 0.0;
            for (int i = 0; i < pts.Count; i++)
            {
                Point2D a = pts[i];
                Point2D b = pts[(i + 1) % pts.Count];
                sum += (a.X * b.Y - b.X * a.Y);
            }
            return 0.5 * sum;
        }

        public static bool PointInPolygon(Point2D test, IList<Point2D> poly)
        {
            if (poly == null || poly.Count < 3) return false;
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Point2D pi = poly[i];
                Point2D pj = poly[j];
                bool intersect = ((pi.Y > test.Y) != (pj.Y > test.Y)) &&
                    (test.X < (pj.X - pi.X) * (test.Y - pi.Y) / ((pj.Y - pi.Y) + 1e-18) + pi.X);
                if (intersect) inside = !inside;
            }
            return inside;
        }

        public static string MakeCanonicalSegmentKey(double x0, double y0, double z0, double x1, double y1, double z1, double xm, double ym, double zm, double length, double tol)
        {
            double inv = tol > 1e-9 ? 1.0 / tol : 1000.0;
            string a = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", Math.Round(x0 * inv), Math.Round(y0 * inv), Math.Round(z0 * inv));
            string b = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", Math.Round(x1 * inv), Math.Round(y1 * inv), Math.Round(z1 * inv));
            string ends = string.CompareOrdinal(a, b) <= 0 ? (a + "|" + b) : (b + "|" + a);
            string mid = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}|{3}", Math.Round(xm * inv), Math.Round(ym * inv), Math.Round(zm * inv), Math.Round(length * inv));
            return ends + "|" + mid;
        }

        public static string MakeCanonicalClosedBoxKey(double minX, double minY, double maxX, double maxY, double length, double area, double tol)
        {
            double inv = tol > 1e-9 ? 1.0 / tol : 1000.0;
            double areaInv = tol > 1e-9 ? 1.0 / Math.Max(tol, tol * Math.Sqrt(Math.Max(area, 1.0))) : 100.0;
            return string.Format(
                CultureInfo.InvariantCulture,
                "C|{0},{1},{2},{3}|{4}|{5}",
                Math.Round(minX * inv),
                Math.Round(minY * inv),
                Math.Round(maxX * inv),
                Math.Round(maxY * inv),
                Math.Round(length * inv),
                Math.Round(area * areaInv));
        }

        public static double SelectBestKerfOffsetArea(IEnumerable<double> candidateAreas, double origArea, bool outward, out int bestIndex)
        {
            bestIndex = -1;
            double bestArea = outward ? origArea : 0.0;
            int idx = 0;
            foreach (double rawA in candidateAreas)
            {
                double a = Math.Abs(rawA);
                if (outward)
                {
                    if (a > bestArea + 1e-6)
                    {
                        bestArea = a;
                        bestIndex = idx;
                    }
                }
                else
                {
                    if (a < origArea - 1e-6 && a > bestArea)
                    {
                        bestArea = a;
                        bestIndex = idx;
                    }
                }
                idx++;
            }
            return bestIndex >= 0 ? bestArea : origArea;
        }

        public static double BucketElevation(double z, double contourStep)
        {
            if (contourStep <= 1e-9) return Math.Round(z, 3);
            return Math.Round(Math.Round(z / contourStep) * contourStep, 6);
        }
    }
}
