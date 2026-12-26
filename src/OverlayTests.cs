using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using SuperD3Hud.Game;
using SuperD3Hud.TurboHost;
using Turbo.Plugins;

namespace SuperD3Hud
{
    /// <summary>Deterministic offline coverage for map transitions and the plugin view of a frame.</summary>
    internal static class OverlayTests
    {
        public static void Run(Action<string, bool> check)
        {
            Recognition(check);
            MapState(check);
            FloorCache(check);
            BossesAndPlugins(check);
        }

        private static void Block(int[] pixels, int x, int y, int w, int h, int color)
        {
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++) pixels[(y + j) * MapBannerProbe.Width + x + i] = color;
        }

        private static void Recognition(Action<string, bool> check)
        {
            check("map sample is relative to the game client on another monitor",
                MapBannerProbe.Region(new Rectangle(-2560, 42, 2560, 1440)) == new Rectangle(-1640, 42, 720, 216));
            int[] pixels = new int[MapBannerProbe.Width * MapBannerProbe.Height];
            check("unavailable desktop is not a map", MapBannerProbe.Detect(pixels) == BannerReading.Unknown);
            Block(pixels, 0, 0, 360, 108, 0x292020);
            Block(pixels, 54, 12, 74, 5, 0xD6A254);
            Block(pixels, 232, 12, 74, 5, 0xD6A254);
            Block(pixels, 131, 41, 9, 3, 0xDDDCD7);
            Block(pixels, 220, 41, 9, 3, 0xDDDCD7);
            check("gold title and bright decorations alone do not open map",
                MapBannerProbe.Detect(pixels) == BannerReading.Absent);
            foreach (int x in new int[] { 156, 180, 204 })
            {
                Block(pixels, x - 3, 40, 7, 5, 0xFF8A00);
                check("native map control with zoom dot " + x, MapBannerProbe.Detect(pixels) == BannerReading.Present);
                Block(pixels, x - 3, 40, 7, 5, 0x292020);
            }
            Block(pixels, 177, 40, 7, 5, 0xFF8A00);
            Block(pixels, 220, 41, 9, 3, 0x292020);
            check("one lone bright button cannot trigger map", MapBannerProbe.Detect(pixels) == BannerReading.Absent);
        }

        private static void MapState(Action<string, bool> check)
        {
            var map = new MapVisibility();
            map.Reset(MapDetectionMode.Visual);
            map.MapKey(true, 1000);
            check("a map key alone only accelerates detection", !map.Visible && map.Fast(1001));
            map.Observe(BannerReading.Present, 1010);
            map.Observe(BannerReading.Absent, 1080);
            map.Observe(BannerReading.Present, 1140);
            check("a single bright gameplay frame is rejected", !map.Visible);
            map.Observe(BannerReading.Present, 1210);
            check("map opens after two confirmations", map.Visible);
            map.Observe(BannerReading.Unknown, 1280);
            check("a single failed capture does not flicker", map.Visible);
            map.Observe(BannerReading.Absent, 1350);
            check("mouse close hides the map without another key", !map.Visible);
            map.Observe(BannerReading.Present, 1800);
            map.Observe(BannerReading.Present, 1870);
            map.Expire(2300);
            check("a stalled capture cannot leave the overlay on screen", !map.Visible);
            map.ManualKey(2400);
            map.Observe(BannerReading.Absent, 2500);
            map.Expire(3000);
            check("F9 override survives a blocked capture", map.Visible && map.Override);
            map.Dismiss(3020);
            map.Observe(BannerReading.Present, 3010);
            map.Observe(BannerReading.Present, 3030);
            check("late samples cannot resurrect dismissed map", !map.Visible && !map.Override);
            map.Reset(MapDetectionMode.Hold);
            map.MapKey(true, 0);
            bool shown = map.Visible;
            map.MapKey(false, 10);
            check("hold mode handles release", shown && !map.Visible);
            map.Reset(MapDetectionMode.Toggle);
            map.MapKey(true, 0);
            map.MapKey(false, 10);
            shown = map.Visible;
            map.MapKey(true, 50);
            check("toggle mode counts presses only", shown && !map.Visible);
            map.Reset(MapDetectionMode.Manual);
            map.MapKey(true, 100);
            bool manualOnly = !map.Visible;
            map.ManualKey(120);
            shown = map.Visible;
            map.Reset(MapDetectionMode.Manual);
            check("manual mode ignores map key and clears across worlds", manualOnly && shown && !map.Visible);

            var settings = new MapSettings { DetectionMode = MapDetectionMode.Hold };
            check("map clone keeps hold mode", settings.Clone().DetectionMode == MapDetectionMode.Hold);
            settings.LargeAuto = false;
            check("legacy manual preference survives migration", settings.DetectionMode == MapDetectionMode.Manual);
        }

        private static List<MapPolygon> Floor(double right)
        {
            return new List<MapPolygon> { new MapPolygon { Points = new MapPoint[] {
                new MapPoint(-12, -8), new MapPoint(right, -8), new MapPoint(right, 12), new MapPoint(-12, 12)
            } } };
        }

        private static void FloorCache(Action<string, bool> check)
        {
            PointF edge;
            float direction;
            check("off-screen boss arrow respects hero offset and points to the nearest edge",
                MapOverlay.TryBossDirection(new PointF(140, 170), new PointF(550, 170), 350, 350, out edge, out direction)
                && Math.Abs(edge.X - 333) < .01 && Math.Abs(edge.Y - 170) < .01 && Math.Abs(direction) < .01);
            check("no duplicate arrow for a visible boss",
                !MapOverlay.TryBossDirection(new PointF(140, 170), new PointF(10, 10), 350, 350, out edge, out direction));
            var first = Floor(12);
            var latest = Floor(24);
            check("equivalent floor keeps raster, changed coordinates invalidate it",
                MapGeometry.SameFloor(first, Floor(12)) && !MapGeometry.SameFloor(first, latest));
            var slot = new MapOverlay.RasterSlot();
            try
            {
                slot.Get(first, 1d, 85, true, false, true);
                slot.Get(latest, 2d, 120, true, false, true);
                bool done = SpinWait.SpinUntil(delegate { return slot.Ready; }, 5000);
                var raster = slot.Get(latest, 2d, 120, true, false, true);
                check("latest background floor wins", done && raster != null && raster.Bitmap != null &&
                    raster.Matches(latest, 2d, 120, true, false));
                check("unchanged floor reuses the same raster",
                    raster != null && ReferenceEquals(raster, slot.Get(latest, 2d, 120, true, false, true)));
                slot.Get(first, 1d, 85, true, false, true);
                slot.Invalidate();
                var pending = slot.Get(latest, 2d, 120, true, false, true);
                check("world change clears visible and in-flight raster", pending == null && raster != null && raster.Bitmap == null);
                check("raster worker accepts new world after invalidation",
                    SpinWait.SpinUntil(delegate { return slot.Ready; }, 5000) &&
                    slot.Get(latest, 2d, 120, true, false, true) != null);
            }
            finally { slot.Invalidate(); }

            int attempts = 0;
            slot = new MapOverlay.RasterSlot(delegate(MapOverlay.SilhouetteCache work)
            {
                if (Interlocked.Increment(ref attempts) == 1) throw new InvalidOperationException("simulated failure");
                work.Bitmap = new Bitmap(2, 2);
            });
            try
            {
                slot.Get(first, 1d, 85, true, false, true);
                bool failed = false;
                if (SpinWait.SpinUntil(delegate { return slot.Ready; }, 5000))
                    try { slot.Get(first, 1d, 85, true, false, true); }
                    catch (InvalidOperationException ex) { failed = ex.InnerException != null; }
                for (int i = 0; i < 60; i++) slot.Get(first, 1d, 85, true, false, true);
                check("failed terrain build is reported once and cannot spin", failed && attempts == 1);
                slot.Get(latest, 2d, 120, true, false, true);
                check("a new floor recovers without waiting for the failed build",
                    SpinWait.SpinUntil(delegate { return slot.Ready; }, 5000) &&
                    slot.Get(latest, 2d, 120, true, false, true) != null && attempts == 2);
            }
            finally { slot.Invalidate(); }
        }

        private static void BossesAndPlugins(Action<string, bool> check)
        {
            ActorRecord r = new ActorRecord { Id = 20, WorldId = 42, BalanceType = -1, Sno = 114917, X = 5, Y = 1 };
            MonsterMarker boss = BossCatalog.MakeMarker(r, 42, 10, 50, 100, null);
            check("story boss is named even if the rarity bit is missing", boss != null && boss.IsBoss &&
                boss.IsElite && !boss.IsGuardian && boss.BossCaption.Contains("50%"));
            var snapshot = new ActorSnapshot { HasPlayer = true, WorldId = 42 };
            snapshot.Monsters.Add(boss);
            var damaged = BossCatalog.MakeMarker(r, 42, 10, 30, null, snapshot);
            check("maximum HP survives one missing attribute", damaged.MaxHealthKnown && damaged.MaxHealth == 100);
            check("another world, dead actors and allies never become bosses",
                BossCatalog.MakeMarker(r, 43, 10, 50, null, snapshot) == null &&
                BossCatalog.MakeMarker(r, 42, 10, 0, null, snapshot) == null &&
                BossCatalog.MakeMarker(r, 42, 2, 50, null, snapshot) == null &&
                BossCatalog.MakeMarker(r, 42, 1, 50, null, snapshot) == null &&
                BossCatalog.MakeMarker(r, 42, 10, float.NaN, null, snapshot) == null);
            r.Deleted = true;
            check("deleted boss disappears on the next poll", BossCatalog.MakeMarker(r, 42, 10, 50, 90, null) == null);
            r.Deleted = false;
            r.Sno = 62975;
            var phase = BossCatalog.MakeMarker(r, 42, 10, 30, null, snapshot);
            check("reused actor id cannot inherit another phase's health", phase.IsBoss && phase.MaxHealth == 30 && !phase.MaxHealthKnown);
            r.Sno = 343743;
            check("rift guardian classification uses live monster identity",
                BossCatalog.MakeMarker(r, 42, 10, 100, null, null).IsGuardian);
            r.Sno = 487291;
            var seasonal = BossCatalog.MakeMarker(r, 42, 10, 100, null, null);
            check("seasonal boss does not imply a Greater Rift", seasonal.IsBoss && !seasonal.IsGuardian);
            r.Sno = 367771;
            check("uber boss has a combat identity", BossCatalog.MakeMarker(r, 42, 10, 100, null, null).IsBoss);
            r.Sno = 7654321;
            r.Rarity = (int)Game.MonsterRarity.RareElite;
            check("HP and rarity alone do not promote a rare elite", !BossCatalog.MakeMarker(r, 42, 10, 1e12f, null, null).IsBoss);
            r.Rarity = (int)Game.MonsterRarity.Boss;
            r.Id = 21;
            r.X = 55;
            var unknown = BossCatalog.MakeMarker(r, 42, 10, 25, 50, null);
            check("new boss ids still work via the explicit boss flag", unknown.IsBoss);
            r.Sno = 360327;
            check("minion cannot inherit boss marker", BossCatalog.MakeMarker(r, 42, 10, 80, 80, null) == null);
            r.Sno = (int)ActorSnoEnum._x1_malthael_boss_entrance_copies;
            check("entrance copies cannot inherit the live boss flag", BossCatalog.MakeMarker(r, 42, 10, 80, 80, null) == null);
            r.Sno = (int)ActorSnoEnum._x1_adria_boss_scriptedsequenceonly;
            check("cutscene boss cannot replace the live actor", BossCatalog.MakeMarker(r, 42, 10, 80, 80, null) == null);
            r.Sno = 343743;
            r.BalanceType = 2;
            check("item with matching SNO cannot become a guardian", BossCatalog.MakeMarker(r, 42, 10, 80, 80, null) == null);

            snapshot.Monsters.Add(unknown);
            var game = new HostContext { GameRunning = true, MapAvailable = true, WindowWidth = 1920, WindowHeight = 1080,
                WorldId = 42, PlayerKnown = true, Actors = snapshot };
            HostCanvas canvas = new HostCanvas();
            try
            {
                var controller = new HostController(game, canvas);
                var nearest = controller.ActorQuery.NearestBoss;
                check("TurboHUD nearest boss, identity, rarity and maximum health", nearest != null &&
                    nearest.AcdId == 20 && nearest.Rarity == ActorRarity.Boss && nearest.MaxHealth == 100 && nearest.CurHealth == 50);
                game.PlayerX = 54;
                check("plugin query follows the smoothed player in the same actor snapshot",
                    controller.Game.Me.FloorCoordinate.X == 54 && controller.ActorQuery.NearestBoss.AcdId == 21);
                var settings = new MapSettings { OffsetX = 8, OffsetY = -9, Scale = 1.3, LargeFit = true };
                settings.Opacity = 100;
                using (var overlay = new MapOverlay(settings, MapOverlayMode.Minimap))
                {
                    controller.SceneReveal.MinimapOpacity = 0.5f;
                    overlay.SetReveal(controller.SceneReveal);
                    check("plugin opacity composes without changing user settings", overlay.EffectiveOpacity == 50 && settings.Opacity == 100);
                    controller.SceneReveal.MinimapEnabled = false;
                    overlay.SetReveal(controller.SceneReveal);
                    check("plugin can hide minimap terrain independently", overlay.EffectiveOpacity < 0 && controller.SceneReveal.MapEnabled);
                }
                var player = new MapPoint(54, 0);
                var mini = MapProjection.MinimapBounds(1920, 1080);
                game.Projection = MapProjection.Mini(mini, settings, player);
                var local = MapProjection.Mini(new Rectangle(0, 0, mini.Width, mini.Height), settings, player);
                var p = local.Project(73, 17);
                float x, y;
                controller.Render.GetMinimapCoordinates(73, 17, out x, out y);
                check("TurboHUD mini markers include native offsets and scale",
                    Math.Abs(x - p.X - mini.Left) < 0.001 && Math.Abs(y - p.Y - mini.Top) < 0.001 &&
                    controller.Render.MinimapUiElement.Visible && !controller.Render.WorldMapUiElement.Visible);
                game.LargeMapOpen = true;
                var floor = Floor(42);
                game.Projection = MapProjection.Large(1920, 1080, settings, player, floor);
                controller.Render.GetMinimapCoordinates(73, 17, out x, out y);
                p = MapProjection.Large(1920, 1080, settings, new MapPoint(0, 0), floor).Project(73, 17);
                check("fit mode does not move with player or show two maps", Math.Abs(x - p.X) < .001 &&
                    Math.Abs(y - p.Y) < .001 && !controller.Render.MinimapUiElement.Visible &&
                    controller.Render.WorldMapUiElement.Visible && !controller.Render.ActMapUiElement.Visible);
                game.PlayerKnown = false;
                check("loading hides plugin map and old boss", controller.Render.UiHidden &&
                    !controller.Game.IsInGame && !controller.Render.WorldMapUiElement.Visible && controller.ActorQuery.NearestBoss == null);
            }
            finally { canvas.Dispose(); }
        }
    }
}
