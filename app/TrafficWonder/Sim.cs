namespace TrafficWonder;

public struct Pt
{
    public double X, Y;
    public Pt(double x, double y) { X = x; Y = y; }

    public static Pt operator +(Pt a, Pt b) => new(a.X + b.X, a.Y + b.Y);
    public static Pt operator -(Pt a, Pt b) => new(a.X - b.X, a.Y - b.Y);
    public static Pt operator *(Pt a, double k) => new(a.X * k, a.Y * k);

    public double Length => Math.Sqrt(X * X + Y * Y);
    public double DistanceTo(Pt o) => Math.Sqrt((X - o.X) * (X - o.X) + (Y - o.Y) * (Y - o.Y));
    public static double Dist(Pt a, Pt b) => a.DistanceTo(b);
    public static Pt Lerp(Pt a, Pt b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
}

public static class Geo
{
    public const double NumSteps = 10;
    public const double MinFingerDistance = 32;
    public const double MinFingerDistance2 = 64;

    /// <summary>Utils.getCardinalSplinePoint — one coordinate of a cardinal spline interpolation.</summary>
    public static double Cardinal(double p1, double p2, double p3, double p4, double t, double tension)
    {
        double a1 = (p3 - p1) * tension;
        double b1 = (p4 - p2) * tension;
        double c1 = t * t;
        double c2 = c1 * t;
        double a2 = 2 * c2 - 3 * c1 + 1;
        double b2 = -2 * c2 + 3 * c1;
        double xx = c2 - 2 * c1 + t;
        double yy = c2 - c1;
        return a2 * p2 + b2 * p3 + xx * a1 + yy * b1;
    }

    public static Pt ClosestPointOnLine(Pt a, Pt b, Pt p)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        double len2 = dx * dx + dy * dy;
        if (len2 < 1e-9) return a;
        double t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len2;
        t = Math.Max(0, Math.Min(1, t));
        return new Pt(a.X + dx * t, a.Y + dy * t);
    }

    /// <summary>Angle difference normalised to [-PI, PI] (Utils.angleDifference).</summary>
    public static double AngleDiff(double a, double b)
    {
        // Exact translation of Utils.angleDifference (AS3 % keeps the sign of the dividend).
        double twoPi = Math.PI * 2;
        double d = (b - a) % twoPi;
        if (a > b) d += twoPi;
        if (d >= Math.PI) d -= twoPi;
        return d;
    }

    public static double SignedArea(Pt[] poly)
    {
        double a = 0;
        for (int i = 0; i < poly.Length; i++)
        {
            var p = poly[i];
            var q = poly[(i + 1) % poly.Length];
            a += p.X * q.Y - q.X * p.Y;
        }
        return a * 0.5;
    }

    // ------------------------------------------------------------------------
    // Collision (original Utils.checkLineIntersection + YoCar.checkLinesIntersections)
    //
    // The original does not use a solid box: each vehicle carries 5 probe points
    // (hit0..hit4 MovieClips placed in the Car / TruckHead symbols). Every frame
    // updateHits() rotates them around the vehicle origin, and a crash is any
    // segment of one pentagon intersecting a segment of the other. Trucks add a
    // second pentagon for the cab (TruckHead) at the front axle.
    // Coordinates below are the hit0..hit4 x/y values exported from the SWF
    // (frame-local registration values, matching init_hits_points in YoCar).
    // ------------------------------------------------------------------------

    /// <summary>Car hit probe points: hit0..hit4 for vehicle slots 0..5
    /// (Small, Van, Sports, Fast, Truck trailer, Large).</summary>
    public static readonly Pt[][] CarHits =
    {
        new[] { new Pt(-5.05, -8.65), new Pt(-5.3, 8.25), new Pt(29.15, 7.95), new Pt(32.5, 0.0), new Pt(28.9, -8.3) },
        new[] { new Pt(-11.05, -9.75), new Pt(-11.3, 9.35), new Pt(34.0, 9.45), new Pt(35.5, 0.2), new Pt(34.0, -9.1) },
        new[] { new Pt(-7.15, -7.75), new Pt(-7.15, 8.15), new Pt(29.0, 8.45), new Pt(31.9, 0.0), new Pt(29.0, -8.65) },
        new[] { new Pt(-6.35, -7.95), new Pt(-6.6, 7.95), new Pt(28.0, 7.85), new Pt(30.3, 0.0), new Pt(27.9, -8.1) },
        new[] { new Pt(-12.3, -10.1), new Pt(-13.3, 0.0), new Pt(-12.55, 9.0), new Pt(81.4, 9.5), new Pt(81.25, -10.35) },
        new[] { new Pt(-13.35, -9.25), new Pt(-13.35, 10.1), new Pt(33.3, 10.0), new Pt(36.5, 0.0), new Pt(33.3, -9.15) },
    };

    /// <summary>Special frames 49 / 50 (level 40): same probes as the small car.</summary>
    public static readonly Pt[] SpecialCarHits =
        { new Pt(-5.05, -8.65), new Pt(-5.3, 8.25), new Pt(29.15, 7.95), new Pt(32.5, 0.0), new Pt(28.9, -8.3) };

    /// <summary>TruckHead hit0..hit4 (relative to the cab origin = front axle A).</summary>
    public static readonly Pt[] TruckHeadHits =
        { new Pt(11.95, -10.25), new Pt(11.7, 9.25), new Pt(44.65, 9.05), new Pt(47.9, 0.0), new Pt(44.4, -9.3) };

    /// <summary>Utils.checkLineIntersection — exact port (line intersection + per-axis extent tests).</summary>
    public static bool SegmentsIntersect(Pt a1, Pt a2, Pt b1, Pt b2)
    {
        double A1 = a2.Y - a1.Y;
        double B1 = a1.X - a2.X;
        double C1 = A1 * a1.X + B1 * a1.Y;
        double A2 = b2.Y - b1.Y;
        double B2 = b1.X - b2.X;
        double C2 = A2 * b1.X + B2 * b1.Y;
        double det = A1 * B2 - A2 * B1;
        if (det != 0)
        {
            double xx = (B2 * C1 - B1 * C2) / det;
            double yy = (A1 * C2 - A2 * C1) / det;
            A1 = Math.Abs(A1); B1 = Math.Abs(B1); A2 = Math.Abs(A2); B2 = Math.Abs(B2);
            return Math.Abs(a1.X - xx) <= B1 && Math.Abs(a2.X - xx) <= B1
                && Math.Abs(a1.Y - yy) <= A1 && Math.Abs(a2.Y - yy) <= A1
                && Math.Abs(b1.X - xx) <= B2 && Math.Abs(b2.X - xx) <= B2
                && Math.Abs(b1.Y - yy) <= A2 && Math.Abs(b2.Y - yy) <= A2;
        }
        return false;
    }

    /// <summary>YoCar.checkLinesIntersections — every edge of the first pentagon against every edge of the second.</summary>
    public static bool PentagonsIntersect(Pt[] a, Pt[] b)
    {
        const int polySides = 5;
        int n = polySides - 1;
        for (int k = 0; k < polySides; k++)
        {
            int j = polySides - 1;
            for (int i = 0; i < polySides; i++)
            {
                if (SegmentsIntersect(a[n], a[k], b[j], b[i])) return true;
                j = i;
            }
            n = k;
        }
        return false;
    }

    /// <summary>YoCar.setGlobalCoors — rotate a symbol-local probe point around (ox, oy) by heading in degrees.</summary>
    public static Pt RotateLocal(double ox, double oy, double dx, double dy, Pt p)
        => new(ox + dx * p.X - dy * p.Y, oy + dy * p.X + dx * p.Y);

    /// <summary>Separating-axis test for two convex polygons (kept for general use).</summary>
    public static bool PolygonsIntersect(Pt[] a, Pt[] b)
    {
        return !HasSeparatingAxis(a, b) && !HasSeparatingAxis(b, a);
    }

    private static bool HasSeparatingAxis(Pt[] a, Pt[] b)
    {
        for (int i = 0; i < a.Length; i++)
        {
            var p1 = a[i];
            var p2 = a[(i + 1) % a.Length];
            double nx = -(p2.Y - p1.Y), ny = p2.X - p1.X;
            double minA = double.MaxValue, maxA = double.MinValue, minB = double.MaxValue, maxB = double.MinValue;
            for (int k = 0; k < a.Length; k++)
            {
                double d = a[k].X * nx + a[k].Y * ny;
                if (d < minA) minA = d; if (d > maxA) maxA = d;
            }
            for (int k = 0; k < b.Length; k++)
            {
                double d = b[k].X * nx + b[k].Y * ny;
                if (d < minB) minB = d; if (d > maxB) maxB = d;
            }
            if (maxA < minB || maxB < minA) return true;
        }
        return false;
    }
}

/// <summary>
/// The sampled spline of a route. Point layout mirrors YoPathMaker.generateCarCurves exactly:
///   index 0            = start point (spawn rear axle / first path knot for AI)
///   index 1 + 10*i     = route knot i
///   the 9 points after it are the cardinal-spline subdivision towards the next knot (or head).
/// </summary>
public sealed class Polyline
{
    public Pt[] Pts;
    public double[] Cum;
    public double Total;

    public static Polyline Build(IReadOnlyList<Pt> route, Pt spawn, Pt head, double tension)
    {
        int n = route.Count;
        var pts = new List<Pt>(1 + 10 * n + 2) { spawn };
        var prev = spawn;
        for (int i = 0; i < n; i++)
        {
            Pt start = route[i];
            Pt end = (i + 1 < n) ? route[i + 1] : head;
            Pt next = (i + 2 < n) ? route[i + 2] : head;
            pts.Add(start);
            bool flat = i == n - 1 && end.X == start.X && end.Y == start.Y;
            for (int j = 1; j < 10; j++)
            {
                if (flat) { pts.Add(start); continue; }
                double t = j / 10.0;
                pts.Add(new Pt(
                    Geo.Cardinal(prev.X, start.X, end.X, next.X, t, tension),
                    Geo.Cardinal(prev.Y, start.Y, end.Y, next.Y, t, tension)));
            }
            prev = start;
        }
        var poly = new Polyline { Pts = pts.ToArray(), Cum = new double[pts.Count] };
        double acc = 0;
        for (int i = 1; i < pts.Count; i++)
        {
            acc += pts[i].DistanceTo(pts[i - 1]);
            poly.Cum[i] = acc;
        }
        poly.Total = acc;
        return poly;
    }

    public double KnotDistance(int routeIndex)
    {
        int idx = 1 + 10 * routeIndex;
        if (idx < 0) idx = 0;
        if (idx >= Cum.Length) idx = Cum.Length - 1;
        return Cum[idx];
    }

    /// <summary>Point and unit tangent at arc-distance s (clamped to the polyline).</summary>
    public void Sample(double s, out Pt p, out Pt tangent)
    {
        int n = Pts.Length;
        if (n == 0) { p = new Pt(0, 0); tangent = new Pt(1, 0); return; }
        if (n == 1) { p = Pts[0]; tangent = new Pt(1, 0); return; }
        if (s <= 0) { p = Pts[0]; tangent = Dir(0); return; }
        if (s >= Total)
        {
            // find last non-zero segment for a sensible heading
            int k = n - 1;
            while (k > 0 && Cum[k] - Cum[k - 1] <= 1e-9) k--;
            p = Pts[n - 1];
            tangent = k > 0 ? Dir(k - 1) : new Pt(1, 0);
            return;
        }
        // binary search for the segment containing s
        int lo = 0, hi = n - 1;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) >> 1;
            if (Cum[mid] <= s) lo = mid; else hi = mid;
        }
        int seg = lo;
        double segLen = Cum[seg + 1] - Cum[seg];
        double t = segLen > 1e-9 ? (s - Cum[seg]) / segLen : 0;
        p = Pt.Lerp(Pts[seg], Pts[seg + 1], t);
        tangent = segLen > 1e-9 ? Dir(seg) : new Pt(1, 0);
    }

    private Pt Dir(int seg)
    {
        var d = Pts[seg + 1] - Pts[seg];
        double l = d.Length;
        return l > 1e-9 ? new Pt(d.X / l, d.Y / l) : new Pt(1, 0);
    }
}

/// <summary>Runtime vehicle state (player or AI).</summary>
public sealed class CarRuntime
{
    public int Index;
    public CarSpec Spec;
    public CarInfo Info;
    public int Color;
    public bool IsAI;

    // Spawn data (fixed per level)
    public int SpawnKnot;          // player: 'from' knot; AI: first path knot
    public int StartKnot;          // player: knot the route must begin with ('link'); AI: same as SpawnKnot
    public Pt SpawnPos;            // rear axle position at spawn
    public double SpawnHeadingDeg;
    public double StartS;          // AI: initial arc offset along its path
    public double StartHeadingDeg;

    // The player's route (knot ids, starting with StartKnot) or the AI's fixed path.
    public List<int> Route = new();

    // AI cars: the fixed path sampled once and the initial offset along it (pos × first link).
    public Polyline BasePoly;
    public double BaseStartS;

    // Current run state
    public List<int> SimRoute;
    public Polyline Poly;
    public double[] EdgeCurve;
    public double S, Speed, Dea, PathProgress, BioRunning;
    /// <summary>Planning-side biodiesel base (YoCar.bioDiesel): the cost of the route up to the first
    /// garage knot, when the planned route passes one. 0 = no garage on the route.</summary>
    public double PlanBioBase;
    public int LoopsLeft;
    public bool Ready, Finished, Hidden, Crashed;
    public int StopHandCounter, StopHandUsed;
    public int RedLight = -1;
    public int CrashLayer;
    public int NextTrigger;
    public int PlayerBoxes;
    public int PlayerArrived;

    // Pose
    public Pt B, A, A1, Head;
    public double HeadingDeg;

    // World-space collision probes (original mc.hits_points / head.hits_points, filled per tick).
    public readonly Pt[] Hits = new Pt[5];
    public readonly Pt[] HeadHits = new Pt[5];

    public int CarCcRounded => (int)Math.Round(Info.CarCc);

    public double GetFuel(bool planning)
    {
        double temp;
        double penalty = 100.0 * StopHandUsed * Info.CarCc;
        if (planning)
        {
            temp = Math.Max((Poly?.Total ?? 0) - Info.Length, 0) * Info.CarCc;
            // AS3: if(bioDieselCounter > 0) return round(bioDiesel + (temp - bioDiesel) * 0.1 + penalty);
            // — everything after the first garage on the route is estimated at 10%.
            if (PlanBioBase > 0)
                return Math.Round(PlanBioBase + (temp - PlanBioBase) * 0.1 + penalty, MidpointRounding.AwayFromZero);
            return Math.Round(temp + penalty, MidpointRounding.AwayFromZero);
        }
        temp = PathProgress * Info.CarCc;
        if (BioRunning > 0)
            return Math.Round(BioRunning + (temp - BioRunning) * 0.1 + penalty, MidpointRounding.AwayFromZero);
        return Math.Round(temp + penalty, MidpointRounding.AwayFromZero);
    }

    public void UpdatePose()
    {
        if (Poly == null || Poly.Pts.Length == 0)
        {
            B = A = A1 = Head = SpawnPos;
            HeadingDeg = SpawnHeadingDeg;
            return;
        }
        double s = Math.Max(0, Math.Min(S, Poly.Total));
        Poly.Sample(s, out var b, out var tb);
        Poly.Sample(s + Info.Length, out var a, out var ta);
        Poly.Sample(s + Info.Length + (Info.IsTruck ? Info.Length2 : 0), out var a1, out _);
        B = b; A = a; A1 = a1; Head = A;
        HeadingDeg = Math.Atan2(ta.Y, ta.X) * 180.0 / Math.PI;
    }

    public string DisplayName
    {
        get
        {
            if (IsAI) return "Traffic (" + Palette.ColorNames[Color] + ")";
            return Palette.ColorNames[Color] + " " + Info.ClassName;
        }
    }
}
