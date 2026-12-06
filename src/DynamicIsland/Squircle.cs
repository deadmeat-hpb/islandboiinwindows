using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Windows.Foundation;
using Windows.UI;

namespace DynamicIsland;

/// <summary>
/// Continuous (G2) corners, the "squircle" Apple's Liquid Glass uses: the curvature eases in and out along the edge instead of
/// jumping from zero to 1/r where a circular arc meets a straight side, so there is no visible seam. Each corner is a Bézier
/// ease-in, a short circular arc and a mirrored ease-out (the standard 60% smoothing). The corner takes up 1.6 × r along
/// each side, so a pill (r = height / 2) shrinks its radius until that fits and ends in a smooth capsule, not two half circles.
/// Everything that was a rounded rectangle goes through here: drawn glass, clips, Settings surfaces and the Settings window.
/// </summary>
static class Squircle
{
    const float Smoothing = 0.6f;
    const float MinRadius = 6; // below this the corner is too small to see the difference; a plain arc is cheaper and exact

    public static CanvasGeometry Create(ICanvasResourceCreator rc, Rect rect, float r) => Create(rc, (float)rect.X, (float)rect.Y, (float)rect.Width, (float)rect.Height, r);

    public static CanvasGeometry Create(ICanvasResourceCreator rc, float x, float y, float w, float h, float r)
    {
        w = MathF.Max(w, 0); h = MathF.Max(h, 0);
        float limit = MathF.Min(w, h) / 2;
        r = MathF.Min(r, limit);
        if (r < MinRadius) return CanvasGeometry.CreateRoundedRectangle(rc, x, y, w, h, r, r);

        float p = (1 + Smoothing) * r;
        if (p > limit) { r = limit / (1 + Smoothing); p = limit; } // not enough room for the long ease: shrink the radius so it just fits

        // Figma's corner-smoothing construction, Smoothing = 0.6 (the value Apple uses for app icons).
        float arcMeasure = 90 * (1 - Smoothing);
        float arcChord = MathF.Sin(Rad(arcMeasure / 2)) * r * MathF.Sqrt(2);
        float alpha = (90 - arcMeasure) / 2;
        float p3p4 = r * MathF.Tan(Rad(alpha / 2));
        float beta = 45 * Smoothing;
        float c = p3p4 * MathF.Cos(Rad(beta));
        float d = c * MathF.Tan(Rad(beta));
        float b = (p - arcChord - c - d) / 3;
        float a = 2 * b;

        using var pb = new CanvasPathBuilder(rc);
        Vector2 Pt(Vector2 corner, Vector2 u, Vector2 v, float du, float dv) => corner + u * du + v * dv;

        // corner point, then the unit step back along the incoming edge (u) and out along the next edge (v); clockwise.
        (Vector2 C, Vector2 u, Vector2 v)[] corners =
        [
            (new(x + w, y), new(-1, 0), new(0, 1)),     // top right
            (new(x + w, y + h), new(0, -1), new(-1, 0)), // bottom right
            (new(x, y + h), new(1, 0), new(0, -1)),      // bottom left
            (new(x, y), new(0, 1), new(1, 0)),           // top left
        ];
        pb.BeginFigure(Pt(corners[0].C, corners[0].u, corners[0].v, p, 0));
        foreach (var (C, u, v) in corners)
        {
            pb.AddLine(Pt(C, u, v, p, 0));
            pb.AddCubicBezier(Pt(C, u, v, p - a, 0), Pt(C, u, v, p - a - b, 0), Pt(C, u, v, p - a - b - c, d));
            pb.AddArc(Pt(C, u, v, d, p - a - b - c), r, r, 0, CanvasSweepDirection.Clockwise, CanvasArcSize.Small);
            pb.AddCubicBezier(Pt(C, u, v, 0, p - a - b), Pt(C, u, v, 0, p - a), Pt(C, u, v, 0, p));
        }
        pb.EndFigure(CanvasFigureLoop.Closed);
        return CanvasGeometry.CreatePath(pb);
    }

    static float Rad(float deg) => deg * MathF.PI / 180;

    // Drawing helpers with the same shapes as FillRoundedRectangle / DrawRoundedRectangle (ry is ignored: corners are round).
    public static void FillSmooth(this CanvasDrawingSession ds, Rect rect, float rx, float ry, Color color)
    {
        using var g = Create(ds, rect, rx);
        ds.FillGeometry(g, color);
    }

    public static void FillSmooth(this CanvasDrawingSession ds, float x, float y, float w, float h, float rx, float ry, Color color)
    {
        using var g = Create(ds, x, y, w, h, rx);
        ds.FillGeometry(g, color);
    }

    public static void DrawSmooth(this CanvasDrawingSession ds, Rect rect, float rx, float ry, Color color, float width)
    {
        using var g = Create(ds, rect, rx);
        ds.DrawGeometry(g, color, width);
    }

    /// <summary>Clips a XAML element to the G2 shape (the element's own CornerRadius should be 0; a circular one would show past it).</summary>
    /// <remarks>A negative <paramref name="radius"/> means "a pill": half the element's height, whatever it lays out at.</remarks>
    public static void Clip(FrameworkElement el, double radius)
    {
        void Apply()
        {
            if (el.ActualWidth < 1 || el.ActualHeight < 1) return;
            var visual = ElementCompositionPreview.GetElementVisual(el);
            float r = (float)(radius < 0 ? el.ActualHeight / 2 : radius);
            using var g = Create(CanvasDevice.GetSharedDevice(), 0, 0, (float)el.ActualWidth, (float)el.ActualHeight, r);
            var geo = visual.Compositor.CreatePathGeometry(new CompositionPath(g));
            visual.Clip = visual.Compositor.CreateGeometricClip(geo);
        }
        el.SizeChanged += (_, _) => Apply();
        el.Loaded += (_, _) => Apply();
        if (el.IsLoaded) Apply(); // template parts found after the control opened (dialogs, drop-downs) are already in the tree
    }

    public const double Pill = -1;

    /// <summary>Clips a stock control's template part (a dialog's panel, a drop-down's list) to the G2 shape once it exists.</summary>
    public static void ClipPart(DependencyObject root, string name, double radius)
    {
        if (Find(root, name) is not FrameworkElement part) return;
        if (part is Microsoft.UI.Xaml.Controls.Border b) b.CornerRadius = new CornerRadius(0);
        else if (part is Microsoft.UI.Xaml.Controls.Control c) c.CornerRadius = new CornerRadius(0);
        Clip(part, radius);
    }

    static DependencyObject? Find(DependencyObject root, string name)
    {
        if (root is FrameworkElement fe && fe.Name == name) return root;
        for (int i = 0, n = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root); i < n; i++)
            if (Find(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i), name) is { } hit) return hit;
        return null;
    }

    [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
    [DllImport("user32.dll")] static extern int SetWindowRgn(nint hWnd, nint hRgn, bool redraw);
    [DllImport("gdi32.dll")] static extern nint CreatePolygonRgn(PT[] pts, int count, int fillMode);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint hWnd, out RECT r);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

    /// <summary>
    /// Shapes a top-level window with G2 corners: a polygon region sampled along the curve (about one point per pixel).
    /// DWM's own rounding is a circular arc, so the caller turns that off. Call again when the window is resized.
    /// </summary>
    public static void ShapeWindow(nint hwnd, float radiusPx)
    {
        if (IsZoomed(hwnd)) { SetWindowRgn(hwnd, 0, true); return; } // maximised: square, edge to edge
        if (!GetWindowRect(hwnd, out var wr) || !GetClientRect(hwnd, out var cr)) return;
        // Cut to the client area, not the window rect: the window keeps a few pixels of sizing frame around its content,
        // and once a region is set DWM stops hiding it, so it would show as a light strip down the sides and along the top.
        var origin = new PT();
        ClientToScreen(hwnd, ref origin);
        // The top row of the client area is the window's 1px top sizing border (the title bar is drawn into the client area);
        // with the region set it paints white, so start one pixel lower.
        float x = origin.X - wr.L, y = origin.Y - wr.T + 1, w = cr.R - cr.L, h = cr.B - cr.T - 1;
        if (w < 2 || h < 2) return;
        using var g = Create(CanvasDevice.GetSharedDevice(), x, y, w, h, radiusPx);
        float len = g.ComputePathLength();
        int n = Math.Clamp((int)len, 64, 4096);
        var pts = new PT[n];
        for (int i = 0; i < n; i++)
        {
            var q = g.ComputePointOnPath(len * i / n);
            pts[i] = new PT { X = (int)MathF.Round(q.X), Y = (int)MathF.Round(q.Y) };
        }
        SetWindowRgn(hwnd, CreatePolygonRgn(pts, n, 2), true); // the system owns the region after this call
    }

    [DllImport("user32.dll")] static extern bool GetClientRect(nint hWnd, out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(nint hWnd, ref PT p);
    [DllImport("user32.dll")] static extern bool IsZoomed(nint hWnd);
}
