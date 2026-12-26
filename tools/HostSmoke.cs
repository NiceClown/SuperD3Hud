// Compiled and run only in the disposable directory made by verify-overlay.ps1.
using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using SuperD3Hud.Game;
using SuperD3Hud.Plugins;
using System.Linq;
using System.Reflection;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using SuperD3Hud;
using SuperD3Hud.TurboHud;
using Turbo.Plugins;

static class HostSmoke
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static void Check(bool value, string name)
    {
        if (!value) throw new InvalidOperationException(name);
        Console.WriteLine("PASS  " + name);
    }

    static T Field<T>(object owner, string name)
    {
        return (T)owner.GetType().GetField(name, Private | BindingFlags.Public).GetValue(owner);
    }

    const string Source = @"
using System;
using Turbo.Plugins;
using Turbo.Plugins.Default;
namespace MyTests {
    public class First : BasePlugin, INewAreaHandler, IAfterCollectHandler, IInGameWorldPainter, IDisposable
    {
        public bool Peer;
        public bool Disposed;
        public bool Fail;
        public int Areas, Starts, Map, Ground;
        public override void Load(IController hud)
        {
            base.Load(hud);
            Peer = hud.GetPlugin<Second>() != null;
        }
        public void OnNewArea(bool newGame, ISnoArea area) { Areas++; if (newGame) Starts++; }
        public void AfterCollect() { if (Fail) throw new Exception(""deliberate test exception""); }
        public void PaintWorld(WorldLayer layer) { if (layer == WorldLayer.Map) Map++; else Ground++; }
        public void Dispose() { Disposed = true; }
    }
    public class Second : BasePlugin {}
    public class Third : BasePlugin {}
    public class Custom : BasePlugin, ICustomizer
    {
        public void Customize()
        {
            Hud.TogglePlugin<Third>(false);
            Hud.RunOnPlugin<Second>(p => p.Order = -123);
        }
    }
    public class LoadFault : BasePlugin
    {
        public override void Load(IController hud) { throw new Exception(""load failed by design""); }
    }
}";

    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr bitmap);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);

    static void NativeMapProbe()
    {
        var probe = typeof(MapOverlay).Assembly.GetType("SuperD3Hud.MapBannerProbe");
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        var sample = probe.GetMethod("Sample", flags);
        var detect = probe.GetMethod("Detect", flags);
        int[] pixels = new int[360 * 108];
        // Supply our own memory DC. This exercises the native StretchBlt path
        // without reading a single pixel of the user's desktop.
        foreach (int height in new[] { 720, 1080, 1440, 2160 })
        foreach (int spacing in new[] { 28, 45, 65 })
        foreach (bool withButtons in new[] { false, true })
        using (var source = new Bitmap(height / 2, height * 108 / 720))
        {
            using (var g = Graphics.FromImage(source))
            {
                g.Clear(Color.FromArgb(35, 33, 28));
                g.ScaleTransform(height / 720f, height / 720f);
                g.FillRectangle(Brushes.Goldenrod, 54, 8, 74, 4);
                g.FillRectangle(Brushes.Goldenrod, 232, 8, 74, 4);
                g.FillRectangle(Brushes.DarkOrange, 177, 40, 7, 5);
                if (withButtons)
                {
                    g.FillRectangle(Brushes.WhiteSmoke, 177 - spacing, 42, 6, 1);
                    g.FillRectangle(Brushes.WhiteSmoke, 177 + spacing, 42, 6, 1);
                    g.FillRectangle(Brushes.WhiteSmoke, 180 + spacing, 40, 1, 5);
                }
            }
            IntPtr dc = CreateCompatibleDC(IntPtr.Zero), bitmap = source.GetHbitmap();
            IntPtr old = SelectObject(dc, bitmap);
            try
            {
                if (!(bool)sample.Invoke(null, new object[] { dc, new Rectangle(Point.Empty, source.Size), pixels }))
                    throw new Exception("Failed to read the test bitmap");
                bool match = detect.Invoke(null, new object[] { pixels }).ToString() == "Present";
                if (match != withButtons) throw new Exception("Recognition mismatch at " + height + " / " + spacing);
            }
            finally { SelectObject(dc, old); DeleteObject(bitmap); DeleteDC(dc); }
        }
        Check(true, "native map detection at 720p to 2160p with small, normal and large controls");
    }

    static void SettingsMigration()
    {
        string path = AppPaths.SettingsFile;
        if (File.Exists(path)) throw new InvalidOperationException("Expected fresh settings in the sandbox");
        try
        {
            File.WriteAllText(path, "[map]\r\nLargeAuto=0\r\nScale=NaN\r\nOffsetX=1e50\r\n[overlay]\r\nScale=NaN\r\nLargeMapKey=999");
            var old = AppSettings.Load();
            Check(old.Map.DetectionMode == MapDetectionMode.Manual && old.Map.Scale == 1 &&
                old.Map.OffsetX == 0 && old.Hud.Scale == 1 && old.Hud.LargeMapKey == 9,
                "legacy manual mode survives missing Configured and invalid UI values fall back safely");
            File.WriteAllText(path, "[map]\r\nConfigured=1\r\nLargeAuto=1\r\n");
            Check(AppSettings.Load().Map.DetectionMode == MapDetectionMode.Visual,
                "legacy auto mode migrates to native UI recognition");
            File.AppendAllText(path, "DetectionMode=Hold\r\nShowBossDirection=0\r\n");
            old = AppSettings.Load();
            Check(old.Map.DetectionMode == MapDetectionMode.Hold && !old.Map.ShowBossDirection,
                "explicit map mode and boss arrow preference survive upgrade");
        }
        finally { File.Delete(path); }
    }

    static void PlayerFrames()
    {
        using (var service = new GameService())
        {
            var type = typeof(GameService);
            var current = type.GetMethod("IsCurrentWorld", Private);
            Func<int, bool> valid = id => (bool)current.Invoke(service, new object[] { id });
            var remember = type.GetMethod("RememberPlayer", Private);
            var world = type.GetMethod("ChangeWorld", Private);
            world.Invoke(service, new object[] { 42 });
            remember.Invoke(service, new object[] { 101f, 200f });
            Check(valid(42) && !valid(43), "a frame is bound to the player's current world");
            type.GetField("_lastPlayerSampleMs", Private).SetValue(service, -1000L);
            Check(!valid(42) && !service.PlayerKnown, "stalled reader expires the player's last frame");
            remember.Invoke(service, new object[] { 105f, 205f });
            bool resumed = valid(42);
            world.Invoke(service, new object[] { 43 });
            Check(resumed && !valid(42) && !valid(43), "a new position is required after each area change");
        }
    }

    static void Import()
    {
        var method = typeof(TurboHostRuntime).Assembly.GetType("SuperD3Hud.TurboHud.TurboPluginImport")
            .GetMethod("Copy", BindingFlags.Static | BindingFlags.NonPublic);
        string source = Directory.CreateDirectory("import-source").FullName;
        string target = Directory.CreateDirectory(Path.Combine(source, "target")).FullName;
        foreach (string folder in new string[] { "Default", "obj", "user" })
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(source, folder)).FullName, "test.cs"), folder);
        string path = Path.Combine(target, "user", "test.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, "original");
        var args = new object[] { source, null, target, true };
        method.Invoke(null, args);
        method.Invoke(null, args);
        method.Invoke(null, new object[] { target, null, target, true });
        method.Invoke(null, new object[] { null, new string[] { path }, Path.GetDirectoryName(path), true });
        Check(File.ReadAllText(path) == "user" && File.ReadAllText(path + ".bak") == "original" &&
            Directory.GetFiles(target, "*", SearchOption.AllDirectories).Length == 2,
            "plugin import excludes self, obj and bundled Default, preserves previous sources and is idempotent");
    }

    static void Scenario(string dir)
    {
        string nested = Directory.CreateDirectory(Path.Combine(dir, "Set (1)")).FullName;
        File.WriteAllText(Path.Combine(nested, "Pair.cs"), Source);
        string invalidDir = Directory.CreateDirectory(Path.Combine(dir, "Set (2)")).FullName;
        File.WriteAllText(Path.Combine(invalidDir, "Pair.cs"), "public class Broken { bad syntax !!! }");
        File.WriteAllText(Path.Combine(dir, "Stage1Demo.cs"), "namespace Demo { public class MyCopy {} }");
        using (var runtime = new TurboHostRuntime(dir))
        {
            int flood = 0;
            runtime.Log += delegate(string text) { if (text.Contains("deliberate test exception")) flood++; };
            runtime.Load();
            var entries = runtime.Plugins;
            Check(entries.Any(e => !e.Compiled && e.RelativePath.Contains("Set (2)") &&
                e.Error.Contains("CS")), "compile error from a nested folder is isolated to that file");
            Check(entries.Any(e => !e.Compiled && e.ClassName == "LoadFault" && e.Instance == null) &&
                !runtime.Controller.AllPlugins.Any(e => e.GetType().Name == "LoadFault"), "failed Load unregisters only that plugin");
            var first = entries.Single(e => e.ClassName == "First");
            var second = entries.Single(e => e.ClassName == "Second");
            var third = entries.Single(e => e.ClassName == "Third");
            object instance = first.Instance;
            Check(first.Enabled && second.Enabled && Field<bool>(instance, "Peer"), "Load can resolve a later class in the same source");
            Check(!third.Enabled && entries.IndexOf(second) < entries.IndexOf(first), "customizer switches and ordering reach scheduler and GUI");

            runtime.Context.GameRunning = runtime.Context.PlayerKnown = true;
            runtime.Context.WindowWidth = 1024;
            runtime.Context.WindowHeight = 768;
            Action tick = delegate { typeof(TurboHostRuntime).GetMethod("CollectFrame", Private).Invoke(runtime, new object[] { 768 }); };
            runtime.Context.WorldId = 42;
            tick();
            tick();
            runtime.Context.WorldId = 0;
            runtime.Context.PlayerKnown = false;
            tick();
            runtime.Context.PlayerKnown = true;
            runtime.Context.WorldId = 42;
            tick();
            runtime.Context.WorldId = 43;
            tick();
            Check(Field<int>(instance, "Areas") == 2 && Field<int>(instance, "Starts") == 1, "no duplicate area event during loading or same-world resume");
            runtime.Context.GameRunning = false;
            tick();
            runtime.Context.GameRunning = true;
            tick();
            Check(Field<int>(instance, "Starts") == 2, "new session is announced once");

            instance.GetType().GetField("Fail").SetValue(instance, true);
            for (int i = 0; i < TurboHookState.SuspendAfterFailures + 3; i++) tick();
            Check(first.Suspended && first.HasProblem && first.RuntimeStatus.Contains("AfterCollect") && flood <= 3,
                "repeated exception is throttled and isolated to its hook");
            using (var bmp = new Bitmap(1024, 768))
            using (var g = Graphics.FromImage(bmp))
            {
                runtime.Draw(g, 1024, 768);
                runtime.Context.LargeMapOpen = true;
                runtime.Draw(g, 1024, 768);
                Check(Field<int>(instance, "Map") == 2 && Field<int>(instance, "Ground") == 1,
                    "remaining hooks draw and map mode suppresses the ground layer");
                runtime.Controller.Render.IsRenderEnabled = false;
                runtime.Draw(g, 1024, 768);
                Check(Field<int>(instance, "Map") == 2, "render switch is respected");
            }
            instance.GetType().GetField("Fail").SetValue(instance, false);
            runtime.Context.WorldId = 44;
            tick();
            Check(!first.Suspended && !first.HasProblem, "a new world resumes suspended handlers");
            runtime.SetEnabled(second, false);
            Check(!second.Enabled && !second.Instance.Enabled, "switch reaches the plugin instance");
            runtime.Load();
            Check(Field<bool>(instance, "Disposed"), "reload disposes old plugin instances");
            Check(runtime.Plugins.Single(e => e.ClassName == "First").Enabled &&
                !runtime.Plugins.Single(e => e.ClassName == "Second").Enabled,
                "two classes per file preserve independent switches across reload");
            runtime.SetEnabled(runtime.Plugins.Single(e => e.ClassName == "Custom"), false);
            runtime.Load();
            Check(runtime.Plugins.Single(e => e.ClassName == "Third").Enabled,
                "disabling a customizer restores peers across unrelated switches");
            Transitions(runtime);
        }
    }

    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")]
    static extern int GetGuiResources(IntPtr process, int flags);

    static void Prepare(Form window, int width, int height)
    {
        window.Bounds = new Rectangle(-30000, -30000, width, height);
        window.GetType().GetMethod("PrepareSurface", Private).Invoke(window, null);
        if (!window.Visible && IsWindowVisible(window.Handle)) throw new Exception("Hidden surface became visible.");
    }

    static void Transitions(TurboHostRuntime runtime)
    {
        var settings = new MapSettings { ShowMinimap = true, ShowPanel = true, PanelLocked = true };
        var ctor = typeof(MapOverlay).GetConstructor(Private, null, new Type[] { typeof(MapSettings), typeof(MapOverlayMode) }, null);
        var setWorld = typeof(MapOverlay).GetMethod("SetWorld", Private);
        var floor = new List<MapPolygon>();
        for (int i = -6; i < 6; i++)
            for (int j = -6; j < 6; j++)
            {
                int x = i * 22, y = j * 22;
                floor.Add(new MapPolygon { Points = new MapPoint[] { MapGeometry.Project(x, y),
                    MapGeometry.Project(x + 22, y), MapGeometry.Project(x + 22, y + 22), MapGeometry.Project(x, y + 22) } });
            }
        var markers = new List<MonsterMarker> {
            new MonsterMarker { Id = 1, X = -290, Y = 270, Health = 45, MaxHealth = 100, MaxHealthKnown = true,
                Label = "Test boss", IsElite = true, IsBoss = true }
        };
        var loot = new List<LootMarker>();
        using (var local = new PluginRuntime())
        using (var plugins = new PluginOverlay(local))
        using (var hud = new HudOverlay(new HudSettings()))
        using (var mini = (MapOverlay)ctor.Invoke(new object[] { settings, MapOverlayMode.Minimap }))
        using (var panel = (MapOverlay)ctor.Invoke(new object[] { settings, MapOverlayMode.Panel }))
        using (var large = new MapOverlay(settings, true))
        using (var process = Process.GetCurrentProcess())
        {
            int start = 0;
            plugins.SetTurboRuntime(runtime);
            runtime.Context.GameRunning = runtime.Context.PlayerKnown = true;
            runtime.Controller.Render.IsRenderEnabled = true;
            var windows = new Form[] { mini, panel, large, hud, plugins };
            for (int turn = 0; turn < 20; turn++)
            {
                int height = turn % 3 == 1 ? 900 : 720, width = height * 16 / 9;
                runtime.Context.WindowWidth = width;
                runtime.Context.WindowHeight = height;
                runtime.Context.WorldId = 1 + (turn % 3);
                settings.LargeFit = (turn % 2 == 0);
                for (int part = 0; part < 2; part++)
                {
                    bool big = part != 0;
                    runtime.Context.LargeMapOpen = big;
                    for (int frame = 0; frame < 3; frame++)
                    {
                        foreach (var overlay in big ? new[] { large } : new[] { mini, panel })
                        {
                            Prepare(overlay, big ? width : 350, big ? height : 350);
                            setWorld.Invoke(overlay, new object[] { runtime.Context.WorldId });
                            overlay.SetMarkers(markers, loot);
                            overlay.UpdateContent(floor, new MapPoint(frame * 5, turn), true, "");
                            if (!string.IsNullOrEmpty(overlay.LastError)) throw new Exception(overlay.LastError);
                            if (!overlay.Visible)
                            {
                                if (IsWindowVisible(overlay.Handle)) throw new Exception("A map upload showed a hidden window");
                                overlay.Show();
                            }
                        }
                        Prepare(plugins, width, height);
                        plugins.Redraw();
                        if (!plugins.Visible) plugins.Show();
                        if (!big)
                        {
                            Prepare(hud, width, height);
                            hud.UpdateContent(new BuffSnapshot(), new SkillSnapshot(), new InventorySnapshot(), new ActorSnapshot());
                            if (!hud.Visible) hud.Show();
                        }
                        Application.DoEvents();
                        if (plugins.LastError.Length > 0 || hud.LastError.Length > 0) throw new Exception(plugins.LastError + hud.LastError);
                        if (IsWindowVisible(large.Handle) != big || IsWindowVisible(mini.Handle) == big ||
                            IsWindowVisible(panel.Handle) == big || IsWindowVisible(hud.Handle) == big)
                            throw new Exception("Unexpected visible surface");
                    }
                    if (turn == 0 && !big)
                        using (var img = mini.RenderToBitmap(350, 350)) img.Save("boss-direction.png");
                    foreach (Form window in windows) window.Hide();
                }
                foreach (MapOverlay map in new[] { mini, panel, large }) setWorld.Invoke(map, new object[] { 0 });
                Application.DoEvents();
                if (turn == 4) start = GetGuiResources(process.Handle, 0);
            }
            int end = GetGuiResources(process.Handle, 0);
            Check(start > 0 && end - start < 12, "20 transitions with real layered uploads, GDI handles " + start + " -> " + end);
            Check(windows.All(w => !IsWindowVisible(w.Handle)), "all surfaces stay hidden between worlds");
        }
    }

    static void Gui()
    {
        typeof(Program).GetField("IsRenderMode", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, true);
        using (var form = new MainForm())
        {
            form.Size = form.MinimumSize;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-30000, -30000);
            form.ShowInTaskbar = false;
            form.Show();
            form.ShowPage("plugins");
            Application.DoEvents();
            var page = Field<PluginsPage>(form, "_pluginsPage");
            var filter = Field<ComboBox>(page, "_turboFilter");
            var search = Field<TextBox>(page, "_turboSearch");
            var list = Field<DataGridView>(page, "_turboList");
            Check(list.Visible && list.Height > 80 && list.Width >= 580, "TurboHUD grid is visible at the minimum supported size");
            filter.SelectedIndex = 3;
            Check(list.RowCount == 2, "error filter includes both compile and load failures");
            filter.SelectedIndex = 5;
            search.Text = "First";
            Check(list.RowCount == 1, "source filter and class search work together");
            var first = (TurboPluginEntry)list.Rows[0].Tag;
            typeof(DataGridView).GetMethod("OnCellClick", Private).Invoke(list, new object[] { new DataGridViewCellEventArgs(0, 0) });
            Application.DoEvents();
            Check(!first.Enabled && !(bool)list.Rows[0].Cells[0].Value, "checkbox and stored plugin state agree");
            search.Text = "";
            filter.SelectedIndex = 0;
            var reload = (Task<bool>)typeof(PluginsPage).GetMethod("ReloadTurbo", Private).Invoke(page, null);
            int pumps = 0;
            DateTime until = DateTime.UtcNow.AddSeconds(80);
            while (!reload.IsCompleted && DateTime.UtcNow < until)
            {
                Application.DoEvents();
                Thread.Sleep(10);
                pumps++;
            }
            Check(reload.IsCompleted && reload.Result && pumps > 0 && !form.TurboRuntime.Plugins.Single(e => e.ClassName == "First").Enabled,
                "async compiler yields to UI and reload retains switches");
            using (var shot = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(shot, new Rectangle(0, 0, shot.Width, shot.Height));
                shot.Save("plugins-small.png");
            }
            form.ShowPage("map");
            var map = Field<MapPage>(form, "_mapPage");
            Field<ComboBox>(map, "_detection").SelectedIndex = 2;
            Field<NumericUpDown>(map, "_offsetX").Value = 14;
            map.Reload();
            Check(form.MapSettings.DetectionMode == MapDetectionMode.Hold && Field<ComboBox>(map, "_detection").SelectedIndex == 2,
                "changing unrelated fields does not reset map detection");
            Application.DoEvents();
            using (var shot = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(shot, new Rectangle(0, 0, shot.Width, shot.Height));
                shot.Save("map-small.png");
            }
        }
    }

    [STAThread]
    public static int Main()
    {
        try
        {
            if (!File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".qa-sandbox")))
                throw new InvalidOperationException("Use verify-overlay.ps1 for isolation.");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            AppPaths.Initialize(true);
            string dir = Directory.CreateDirectory(Path.Combine(AppPaths.AppRoot, "plugins-turbohud")).FullName;
            SettingsMigration();
            NativeMapProbe();
            PlayerFrames();
            Import();
            Scenario(dir);
            Gui();
            Console.WriteLine("HOST SMOKE: OK");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL  " + ex); return 2; }
    }
}
