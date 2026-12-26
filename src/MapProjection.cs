using System;
using System.Collections.Generic;
using System.Drawing;

namespace SuperD3Hud
{
    // One transform for navmesh, native markers and TurboHUD map painters.
    // Coordinates are client-relative. The minimap window translates them
    // by its own origin, while plugins draw on the entire client surface.
    internal struct MapProjection
    {
        public readonly double X, Y, Scale;
        private MapProjection(double x, double y, double scale)
        {
            X = x; Y = y; Scale = scale;
        }

        public PointF Project(double x, double y)
        {
            MapPoint p = MapGeometry.ToNative(MapGeometry.Project(x, y));
            return new PointF((float)(X + p.X * Scale), (float)(Y + p.Y * Scale));
        }

        internal static Rectangle MinimapBounds(int width, int height)
        {
            double unit = height / 1200.0;
            int side = (int)Math.Round(350 * unit);
            return new Rectangle((int)Math.Round(width - 1 - 377 * unit),
                (int)Math.Round(54 * unit), side, side);
        }

        internal static MapProjection Mini(Rectangle bounds, MapSettings settings, MapPoint player)
        {
            double unit = bounds.Width / 350.0;
            return Follow(bounds, settings.OffsetX, settings.OffsetY, settings.Scale, unit, player);
        }

        // All consumers of the active frame share an immutable floor. Hold a
        // weak key so returning to follow mode cannot keep a previous level alive.
        private sealed class Fit
        {
            public int Width, Height, Count;
            public MapProjection View;
        }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<List<MapPolygon>, Fit> Fits =
            new System.Runtime.CompilerServices.ConditionalWeakTable<List<MapPolygon>, Fit>();

        internal static MapProjection Large(int width, int height, MapSettings settings,
                                           MapPoint player, List<MapPolygon> polygons)
        {
            double unit = height / 1200.0;
            if (settings.LargeFit && polygons != null && polygons.Count != 0)
            {
                Fit fit = Fits.GetOrCreateValue(polygons);
                lock (fit)
                {
                    if (width != fit.Width || height != fit.Height || polygons.Count != fit.Count)
                    {
                        double scale, dx, dy;
                        MapOverlay.FitToScreen(polygons, width, height, 60, out scale, out dx, out dy);
                        fit.Width = width;
                        fit.Height = height;
                        fit.Count = polygons.Count;
                        fit.View = new MapProjection(width / 2.0 + dx, height / 2.0 + dy, scale * unit);
                    }
                    return fit.View;
                }
            }
            return Follow(new Rectangle(0, 0, width, height), settings.LargeOffsetX,
                settings.LargeOffsetY, settings.LargeScale, unit, player);
        }

        private static MapProjection Follow(Rectangle bounds, double dx, double dy, double zoom,
                                            double unit, MapPoint player)
        {
            double scale = unit * zoom;
            MapPoint center = MapGeometry.ToNative(MapGeometry.Project(player.X, player.Y));
            return new MapProjection(bounds.Left + bounds.Width / 2.0 + dx * unit - center.X * scale,
                bounds.Top + bounds.Height / 2.0 + dy * unit - center.Y * scale, scale);
        }
    }
}
