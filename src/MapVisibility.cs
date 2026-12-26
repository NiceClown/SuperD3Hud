using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace SuperD3Hud
{
    public enum MapDetectionMode { Visual, Toggle, Hold, Manual }
    internal enum BannerReading { Unknown, Absent, Present }

    /// <summary>Map decisions run on the UI thread and use monotonic time.</summary>
    internal sealed class MapVisibility
    {
        public bool Visible { get; private set; }
        public bool Override { get; private set; }
        public MapDetectionMode Mode { get; private set; }
        public BannerReading LastReading { get; private set; }
        private int _hits, _misses;
        private long _lastPositive, _ignoreUntil, _overrideUntil, _boostUntil;
        public bool Fast(long now) { return Visible || _hits > 0 || now < _boostUntil; }

        public void Reset(MapDetectionMode mode)
        {
            Mode = mode;
            Visible = Override = false;
            LastReading = BannerReading.Unknown;
            _hits = _misses = 0;
            _lastPositive = _ignoreUntil = _overrideUntil = _boostUntil = 0;
        }

        public void MapKey(bool down, long now)
        {
            if (Mode == MapDetectionMode.Manual) return;
            if (Mode == MapDetectionMode.Hold)
            {
                Override = false;
                Visible = down;
                return;
            }
            if (!down) return;
            Override = false;
            if (Mode == MapDetectionMode.Toggle) Visible = !Visible;
            else
            {
                // Input speeds up recognition but cannot display the overlay
                // over gameplay. A missed key or a mouse click is harmless.
                if (Visible) Dismiss(now);
                _boostUntil = now + 550;
            }
        }

        public void Dismiss(long now)
        {
            Visible = Override = false;
            _hits = _misses = 0;
            _ignoreUntil = now + 140;
        }

        public void ManualKey(long now)
        {
            Visible = !Visible;
            Override = true;
            _overrideUntil = now + 30 * 60 * 1000;
            _hits = _misses = 0;
        }

        public void Observe(BannerReading reading, long sampledAt)
        {
            LastReading = reading;
            if (Mode != MapDetectionMode.Visual || Override || sampledAt < _ignoreUntil) return;
            if (reading == BannerReading.Present)
            {
                if (sampledAt - _lastPositive > 350) _hits = 0;
                _lastPositive = sampledAt;
                _misses = 0;
                if (++_hits >= 2) Visible = true;
            }
            else
            {
                _hits = 0;
                if (++_misses >= 2) Visible = false;
            }
        }

        public void Expire(long now)
        {
            if (Override && now >= _overrideUntil) Dismiss(now);
            if (Mode == MapDetectionMode.Visual && !Override && now - _lastPositive > 400)
            {
                _hits = 0;
                Visible = false;
            }
        }
    }

    /// <summary>
    /// Detect the native map zoom control independently of language and key bindings.
    /// Only sample the top centre of the foreground game client. No images are saved.
    /// A single worker owns the sampling buffer. Each sample is consumed just once.
    /// </summary>
    internal sealed class MapBannerProbe
    {
        internal const int Width = 360, Height = 108;
        private readonly int[] _pixels = new int[Width * Height];
        private readonly object _gate = new object();
        private int _generation;
        private Rectangle _client;
        private bool _busy, _ready;
        private long _next, _at;
        private BannerReading _reading;

        internal static Rectangle Region(Rectangle client)
        {
            int w = client.Height / 2;
            return new Rectangle(client.Left + (client.Width - w) / 2, client.Top,
                w, client.Height * Height / 720);
        }

        public void Reset()
        {
            lock (_gate)
            {
                _generation++;
                _next = 0;
                _ready = false;
                _client = Rectangle.Empty;
            }
        }

        public void Poll(Rectangle client, MapVisibility state, long now)
        {
            if (client.Width < 320 || client.Height < 240 || client.Width < client.Height / 2) return;
            lock (_gate)
            {
                if (_client != client)
                {
                    _generation++;
                    _client = client;
                    _next = 0;
                    _ready = false;
                }
                if (_ready)
                {
                    if (now - _at < 300)
                    {
                        state.Observe(_reading, _at);
                        if (state.Fast(now)) _next = Math.Min(_next, _at + 48);
                    }
                    _ready = false;
                }
                if (_busy || now < _next) return;
                _next = now + (state.Fast(now) ? 48 : 150);
                _busy = true;
                int generation = _generation;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    BannerReading sample = BannerReading.Unknown;
                    try { sample = Capture(client); }
                    catch (Exception) { /* Desktop locked, device lost or access denied. */ }
                    finally
                    {
                        lock (_gate)
                        {
                            _busy = false;
                            if (generation == _generation)
                            {
                                _reading = sample;
                                _at = now;
                                _ready = true;
                            }
                        }
                    }
                });
            }
        }

        public void RequestNow() { lock (_gate) _next = 0; }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool StretchBlt(IntPtr target, int x, int y,
            int width, int height, IntPtr source, int sx, int sy, int sw, int sh, int operation);

        [DllImport("gdi32.dll")] private static extern int SetStretchBltMode(IntPtr dc, int mode);
        [DllImport("gdi32.dll")] private static extern bool SetBrushOrgEx(IntPtr dc, int x, int y, IntPtr oldOrigin);

        private BannerReading Capture(Rectangle client)
        {
            IntPtr hwnd;
            Rectangle actual;
            if (!InputSender.TryGetGameWindow(out hwnd) || hwnd != GetForegroundWindow() ||
                !InputSender.TryGetGameClientRect(out actual) || client != actual) return BannerReading.Unknown;

            IntPtr screen = GetDC(IntPtr.Zero);
            if (screen == IntPtr.Zero) return BannerReading.Unknown;
            try
            {
                if (!Sample(screen, Region(client), _pixels) || hwnd != GetForegroundWindow())
                    return BannerReading.Unknown;
            }
            finally { ReleaseDC(IntPtr.Zero, screen); }
            return Detect(_pixels);
        }

        internal static bool Sample(IntPtr source, Rectangle region, int[] pixels)
        {
            using (Bitmap image = new Bitmap(Width, Height, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(image))
                {
                    IntPtr dest = g.GetHdc();
                    try
                    {
                        // The default monochrome AND mode can erase the thin +/-
                        // strokes at non-integer display and game UI scales.
                        const int Halftone = 4, ColorOnColor = 3;
                        if (SetStretchBltMode(dest, Halftone) != 0)
                            SetBrushOrgEx(dest, 0, 0, IntPtr.Zero);
                        else SetStretchBltMode(dest, ColorOnColor);
                        if (!StretchBlt(dest, 0, 0, Width, Height, source, region.Left,
                            region.Top, region.Width, region.Height, 0x00CC0020)) return false;
                    }
                    finally { g.ReleaseHdc(dest); }
                }
                BitmapData data = image.LockBits(new Rectangle(0, 0, Width, Height),
                    ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                try { Marshal.Copy(data.Scan0, pixels, 0, Width * Height); }
                finally { image.UnlockBits(data); }
            }
            return true;
        }

        // At a normalized height of 720, the scroll is about 290 px wide.
        // Look for both gold wings above the orange zoom dot, the dark rail,
        // and both light +/- symbols. A dark scene alone is never a match.
        internal static BannerReading Detect(int[] pixels)
        {
            int lit = 0;
            for (int y = 0; y < Height - 14; y += 2)
            {
                int left = 0, right = 0;
                for (int x = 50; x < 310; x += 2)
                {
                    int c = pixels[y * Width + x];
                    int r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
                    if (r + g + b > 55) lit++;
                    if (r < 105 || r < g + 12 || g < b + 23 || g * 2 < r) continue;
                    if (x < 160) left++;
                    if (x >= 200) right++;
                }
                if (left < 24 || right < 24) continue;
                for (int row = y + 12; row <= Math.Min(Height - 3, y + 53); row++)
                {
                    int dots = 0, dark = 0;
                    for (int x = 143; x <= 217; x++)
                    {
                        int c = pixels[row * Width + x];
                        int r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
                        if (r < 75 && g < 75 && b < 75) dark++;
                        if (r > 158 && g > 61 && g < 196 && b < 80 && r > g + 55) dots++;
                    }
                    if (dark < 45 || dots < 3 || dots > 15) continue;
                    for (int half = 26; half <= 72; half += 2)
                    {
                        // A downsampled minus sign can be only two pixels wide
                        // on a small UI. Keep the bilateral and rail checks.
                        int required = half <= 32 ? 2 : 4;
                        if (BrightButton(pixels, Width / 2 - half, row, required) &&
                            BrightButton(pixels, Width / 2 + half, row, required)) return BannerReading.Present;
                    }
                }
                // Adjacent gold scanlines view the same scroll.
                y += 6;
            }
            return lit < 12 ? BannerReading.Unknown : BannerReading.Absent;
        }

        private static bool BrightButton(int[] pixels, int x, int y, int required)
        {
            int light = 0;
            for (int j = y - 2; j <= y + 2; j++)
                for (int i = x - 5; i <= x + 5; i++)
                {
                    int c = pixels[j * Width + i];
                    if (((c >> 16) & 255) > 130 && ((c >> 8) & 255) > 115 && (c & 255) > 78)
                        if (++light >= required) return true;
                }
            return false;
        }
    }
}
