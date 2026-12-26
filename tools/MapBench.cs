// Compile this against either release to compare the same off-screen workload.
// No game, hook, layered-window upload or game data required.
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using SuperD3Hud;
using SuperD3Hud.Game;

static class MapBench
{
    [STAThread]
    static void Main()
    {
        Bench(false, 420, 420);
        Bench(true, 2560, 1440);
    }

    static void Bench(bool large, int w, int h)
    {
        List<MapPolygon> cells = new List<MapPolygon>();
        for (int x = -20; x < 20; x++)
        for (int y = -20; y < 20; y++)
        {
            if ((x * x + y * y) % 7 == 1) continue;
            int a = x * 24, b = y * 24;
            cells.Add(new MapPolygon { Points = new MapPoint[] {
                MapGeometry.Project(a, b), MapGeometry.Project(a+24, b),
                MapGeometry.Project(a+24,b+24), MapGeometry.Project(a,b+24) } });
        }
        var mobs = new List<MonsterMarker>();
        for (int i=0; i<180; i++)
            mobs.Add(new MonsterMarker { Id = i + 1, X = (i%18-9)*32, Y = (i/18-5)*32, IsElite = i%12 == 0 });
        using (var map = new MapOverlay(new MapSettings(), large))
        using (var bitmap = new Bitmap(w,h,PixelFormat.Format32bppPArgb))
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var render = (Action<Graphics,int,int>)Delegate.CreateDelegate(typeof(Action<Graphics,int,int>), map,
                typeof(MapOverlay).GetMethod("Render", BindingFlags.Instance|BindingFlags.NonPublic));
            map.SetMarkers(mobs, new List<LootMarker>());
            double[] elapsed = new double[160];
            var watch = new Stopwatch();
            int gen = GC.CollectionCount(2);
            for (int i=0;i<elapsed.Length;i++)
            {
                watch.Restart();
                if (i % 40 == 0) cells = new List<MapPolygon>(cells);
                map.UpdateContent(cells, new MapPoint(i * 0.7, i * 0.37), true, "");
                g.Clear(Color.Transparent);
                render(g,w,h);
                g.Flush(FlushIntention.Sync);
                elapsed[i] = watch.Elapsed.TotalMilliseconds;
            }
            double first = elapsed[0];
            Array.Sort(elapsed, 1, elapsed.Length-1);
            Console.WriteLine("{0}x{1} {2} cells, first {3:F2} ms; warm median {4:F2}, p95 {5:F2}, max {6:F2} ms; Gen2 {7}",
                w,h,cells.Count,first,elapsed[80],elapsed[152],elapsed[159],GC.CollectionCount(2)-gen);
        }
    }
}
