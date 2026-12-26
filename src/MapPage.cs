using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SuperD3Hud
{
    /// <summary>
    /// Settings of the map overlay: whether it is drawn, where it is drawn and
    /// how it looks. The page also shows the live state of the reader, so a
    /// user can tell at a glance whether the game build is supported.
    /// </summary>
    public class MapPage : UserControl
    {
        private readonly MainForm _main;

        private CheckBox _enabled;
        private CheckBox _showMinimap;
        private CheckBox _bossDirection;
        private CheckBox _showPanel;
        private CheckBox _panelLocked;
        private NumericUpDown _scale;
        private NumericUpDown _offsetX;
        private NumericUpDown _offsetY;
        private NumericUpDown _opacity;
        private NumericUpDown _panelSize;

        private CheckBox _showLargeMap;
        private ComboBox _detection;
        private Label _detectionHint;
        private Label _signal;
        private Label _boss;
        private Button _probe;
        private CheckBox _largeFit;
        private NumericUpDown _largeScale;
        private NumericUpDown _largeOffsetX;
        private NumericUpDown _largeOffsetY;

        private Label _stateGame;
        private Label _stateBuild;
        private Label _stateReader;
        private Label _gamePath;
        private Label _details;

        private TableLayoutPanel _body;
        private bool _loading;
        private Timer _timer;

        public MapPage(MainForm main)
        {
            _main = main;
            Dock = DockStyle.Fill;
            BackColor = Ui.Bg;
            Padding = new Padding(24, 18, 24, 18);
            Build();
            Reload();

            _timer = new Timer();
            _timer.Interval = 1000;
            _timer.Tick += delegate { if (Visible) RefreshStatus(); };
            _timer.Start();
        }

        // ------------------------------------------------------------------
        // Layout
        // ------------------------------------------------------------------

        private void Build()
        {
            Controls.Add(Ui.Header("Карта",
                "Настройте большую карту, миникарту и отдельную панель. Изменения применяются сразу."));

            Panel host;
            _body = Ui.PageBody(out host);
            Controls.Add(host);
            host.BringToFront();
            host.SizeChanged += delegate { FitHints(); };

            Ui.CardRow(_body, BuildStatusCard());
            Ui.CardRow(_body, BuildLargeMapCard());
            Ui.CardRow(_body, BuildModeCard());
            Ui.CardRow(_body, BuildTuningCard());
            Ui.CardRow(_body, BuildNotesCard());
        }

        private void FitHints()
        {
            if (_body == null) return;
            int width = _body.ClientSize.Width - 40;
            if (width < 200) return;
            Ui.FitHints(_body, width);
        }

        /// <summary>Card with the live state of the game and the reader.</summary>
        private TableLayoutPanel BuildStatusCard()
        {
            TableLayoutPanel stack;
            TableLayoutPanel card = Ui.Card("Наложение", out stack);
            _enabled = Ui.DarkCheck("Показывать карту поверх игры");
            _enabled.Font = Ui.FontBold;
            _enabled.CheckedChanged += delegate { Apply(); };
            Ui.Row(stack, _enabled);

            _stateReader = Ui.State("Ожидание игры", Ui.MutedColor);
            _signal = Ui.State("", Ui.Accent);
            _boss = Ui.State("", Ui.Text);
            Ui.Row(stack, _stateReader);
            Ui.Row(stack, _signal);
            Ui.Row(stack, _boss);
            return card;
        }

        /// <summary>Card that selects where the map is drawn.</summary>
        private TableLayoutPanel BuildModeCard()
        {
            TableLayoutPanel stack;
            TableLayoutPanel card = Ui.Card("Во время игры", out stack);
            _showMinimap = Ui.DarkCheck("Миникарта в правом верхнем углу");
            _showMinimap.CheckedChanged += delegate { Apply(); };
            Ui.Row(stack, _showMinimap);
            _bossDirection = Ui.DarkCheck("Указывать направление на босса за краем миникарты");
            _bossDirection.CheckedChanged += delegate { Apply(); };
            Ui.Tip(_bossDirection, "Показывает ближайшего живого босса в загруженной части мира. Включите «Элита и боссы» в разделе HUD.");
            Ui.Row(stack, _bossDirection);

            _showPanel = Ui.DarkCheck("Отдельная панель с картой");
            _showPanel.CheckedChanged += delegate { Apply(); };
            Ui.Row(stack, _showPanel);

            _panelLocked = Ui.DarkCheck("Закрепить панель и пропускать клики в игру");
            _panelLocked.CheckedChanged += delegate { Apply(); };
            Ui.Row(stack, _panelLocked);

            Ui.Row(stack, Ui.Hint(
                "Миникарта и панель могут работать одновременно. Снимите закрепление, чтобы передвинуть панель мышью."));

            return card;
        }

        /// <summary>Card for the full-screen map that opens with Tab.</summary>
        private TableLayoutPanel BuildLargeMapCard()
        {
            TableLayoutPanel stack;
            TableLayoutPanel card = Ui.Card("Большая карта", out stack);

            _showLargeMap = Ui.DarkCheck("Показывать геометрию этажа на карте игры");
            _showLargeMap.CheckedChanged += delegate { Apply(); };
            Ui.Row(stack, _showLargeMap);

            _detection = Ui.Combo();
            _detection.Width = 350;
            _detection.Items.AddRange(new string[] {
                "Автоматически по интерфейсу игры",
                "Клавиша карты · переключение",
                "Клавиша карты · удержание",
                "Вручную по F9"
            });
            _detection.SelectedIndexChanged += delegate { Apply(); };
            Ui.Row(stack, _detection);
            _detectionHint = Ui.Hint("");
            Ui.Row(stack, _detectionHint);
            _largeFit = Ui.DarkCheck("Вписать весь этаж в окно");
            _largeFit.CheckedChanged += delegate { Apply(); };
            Ui.Row(stack, _largeFit);

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.ColumnCount = 4;
            grid.RowCount = 2;
            grid.AutoSize = true;
            grid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            grid.BackColor = Color.Transparent;
            grid.Margin = new Padding(0);
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));

            grid.Controls.Add(Ui.Field("Масштаб"), 0, 0);
            _largeScale = MakeNumeric(0.20m, 2.00m, 0.01m, 1.00m, 105);
            grid.Controls.Add(_largeScale, 1, 0);

            grid.Controls.Add(Ui.Field("Смещение по X"), 2, 0);
            _largeOffsetX = MakeNumeric(-200, 200, 5, 0, 105);
            grid.Controls.Add(_largeOffsetX, 3, 0);

            grid.Controls.Add(Ui.Field("Смещение по Y"), 0, 1);
            _largeOffsetY = MakeNumeric(-200, 200, 5, 0, 105);
            grid.Controls.Add(_largeOffsetY, 1, 1);

            Ui.Row(stack, grid);

            Ui.Row(stack, Ui.Buttons(
                Ui.Secondary("Сбросить масштаб и сдвиг", delegate { ResetLargeMap(); }),
                Ui.Secondary("Клавиши и метки", delegate { _main.ShowPage("overlay"); })));

            Ui.Row(stack, Ui.Hint(
                "При слежении за героем подстройте масштаб и сдвиг, чтобы метка совпала со стрелкой игры."));

            return card;
        }

        /// <summary>Card with scale, opacity and offsets.</summary>
        private TableLayoutPanel BuildTuningCard()
        {
            TableLayoutPanel stack;
            TableLayoutPanel card = Ui.Card("Масштаб и вид миникарты", out stack);

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.ColumnCount = 4;
            grid.RowCount = 3;
            grid.AutoSize = true;
            grid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            grid.BackColor = Color.Transparent;
            grid.Margin = new Padding(0);
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));

            grid.Controls.Add(Ui.Field("Масштаб"), 0, 0);
            _scale = MakeNumeric(0.2m, 4.0m, 0.05m, 1.00m, 110);
            grid.Controls.Add(_scale, 1, 0);

            grid.Controls.Add(Ui.Field("Плотность, 0–255"), 2, 0);
            _opacity = MakeNumeric(0, 255, 1, 45, 110);
            grid.Controls.Add(_opacity, 3, 0);

            grid.Controls.Add(Ui.Field("Смещение по X"), 0, 1);
            _offsetX = MakeNumeric(-200, 200, 1, 0, 110);
            grid.Controls.Add(_offsetX, 1, 1);

            grid.Controls.Add(Ui.Field("Смещение по Y"), 2, 1);
            _offsetY = MakeNumeric(-200, 200, 1, 0, 110);
            grid.Controls.Add(_offsetY, 3, 1);

            grid.Controls.Add(Ui.Field("Размер панели, px"), 0, 2);
            _panelSize = MakeNumeric(120, 900, 10, 340, 110);
            grid.Controls.Add(_panelSize, 1, 2);

            Ui.Row(stack, grid);

            Ui.Row(stack, Ui.Buttons(
                Ui.Secondary("Сбросить вид", delegate { ResetTuning(); })));

            Ui.Row(stack, Ui.Hint(
                "Масштаб 1.00 совпадает с миникартой игры. Смещение помогает выровнять карту, " +
                "если окно игры растянуто или обрезано."));

            return card;
        }

        /// <summary>Card that explains what the reader does and does not do.</summary>
        private TableLayoutPanel BuildNotesCard()
        {
            TableLayoutPanel stack;
            TableLayoutPanel card = Ui.Card("Диагностика", out stack);
            _stateGame = Ui.State("", Ui.MutedColor);
            _stateBuild = Ui.State("", Ui.MutedColor);
            _gamePath = Ui.Hint("");
            Ui.Row(stack, _stateGame);
            Ui.Row(stack, _stateBuild);
            Ui.Row(stack, _gamePath);
            _probe = Ui.Primary("Проверить геометрию", delegate { Probe(); });
            Ui.Row(stack, Ui.Buttons(_probe,
                Ui.Secondary("Плагины", delegate { _main.ShowPage("plugins"); })));
            _details = Ui.Hint("");
            Ui.Row(stack, _details);
            _details.Visible = false;
            Ui.Row(stack, Ui.Hint(
                "Доступны загруженные сцены и контуры посещённых зон. Проверка читает данные игры без их изменения."));

            return card;
        }

        private NumericUpDown MakeNumeric(decimal min, decimal max, decimal step, decimal value, int width)
        {
            NumericUpDown n = new NumericUpDown();
            n.Font = Ui.FontBody;
            n.BackColor = Ui.Panel2;
            n.ForeColor = Ui.Text;
            n.BorderStyle = BorderStyle.FixedSingle;
            n.Minimum = min;
            n.Maximum = max;
            n.Increment = step;
            n.DecimalPlaces = step < 1m ? 2 : 0;
            n.Value = value;
            n.Width = width;
            n.Height = 26;
            n.Margin = new Padding(0, 2, 0, 2);
            n.ValueChanged += delegate { Apply(); };
            return n;
        }

        // ------------------------------------------------------------------
        // Settings
        // ------------------------------------------------------------------

        /// <summary>Loads the stored settings into the controls.</summary>
        public void Reload()
        {
            MapSettings s = _main.MapSettings;
            _loading = true;
            try
            {
                _enabled.Checked = s.Enabled;
                _showMinimap.Checked = s.ShowMinimap;
                _bossDirection.Checked = s.ShowBossDirection;
                _showPanel.Checked = s.ShowPanel;
                _panelLocked.Checked = s.PanelLocked;
                _scale.Value = Clamp(_scale, (decimal)s.Scale);
                _offsetX.Value = Clamp(_offsetX, (decimal)s.OffsetX);
                _offsetY.Value = Clamp(_offsetY, (decimal)s.OffsetY);
                _opacity.Value = Clamp(_opacity, (decimal)s.Opacity);
                _panelSize.Value = Clamp(_panelSize, (decimal)s.PanelSize);
                _showLargeMap.Checked = s.ShowLargeMap;
                _detection.SelectedIndex = (int)s.DetectionMode;
                _largeFit.Checked = s.LargeFit;
                _largeScale.Value = Clamp(_largeScale, (decimal)s.LargeScale);
                _largeOffsetX.Value = Clamp(_largeOffsetX, (decimal)s.LargeOffsetX);
                _largeOffsetY.Value = Clamp(_largeOffsetY, (decimal)s.LargeOffsetY);
            }
            finally
            {
                _loading = false;
            }
            RefreshStatus();
        }

        private static decimal Clamp(NumericUpDown box, decimal value)
        {
            if (value < box.Minimum) return box.Minimum;
            if (value > box.Maximum) return box.Maximum;
            return value;
        }

        /// <summary>Writes the controls back into the settings and saves them.</summary>
        public void Apply()
        {
            if (_loading) return;

            MapSettings s = _main.MapSettings;
            s.Enabled = _enabled.Checked;
            s.ShowMinimap = _showMinimap.Checked;
            s.ShowBossDirection = _bossDirection.Checked;
            s.ShowPanel = _showPanel.Checked;
            s.PanelLocked = _panelLocked.Checked;
            s.Scale = (double)_scale.Value;
            s.OffsetX = (double)_offsetX.Value;
            s.OffsetY = (double)_offsetY.Value;
            s.Opacity = (int)_opacity.Value;
            s.PanelSize = (int)_panelSize.Value;
            s.Configured = true;

            s.ShowLargeMap = _showLargeMap.Checked;
            s.DetectionMode = (MapDetectionMode)Math.Max(0, _detection.SelectedIndex);
            s.LargeFit = _largeFit.Checked;
            s.LargeFollow = !_largeFit.Checked;
            s.LargeScale = (double)_largeScale.Value;
            s.LargeOffsetX = (double)_largeOffsetX.Value;
            s.LargeOffsetY = (double)_largeOffsetY.Value;

            // Turning the overlay on without a target would show nothing, so a
            // sensible default is selected for the user.
            if (s.Enabled && !s.ShowMinimap && !s.ShowPanel && !s.ShowLargeMap)
            {
                s.ShowMinimap = true;
                _loading = true;
                try { _showMinimap.Checked = true; }
                finally { _loading = false; }
            }

            AppPaths.Settings.Save();
            _main.OnMapSettingsChanged();
            RefreshStatus();
        }

        private void ResetLargeMap()
        {
            _loading = true;
            try
            {
                _largeScale.Value = 1.00m;
                _largeOffsetX.Value = 0;
                _largeOffsetY.Value = 0;
            }
            finally
            {
                _loading = false;
            }
            Apply();
            _main.SetStatus("Настройки большой карты сброшены.");
        }

        private void ResetTuning()
        {
            _loading = true;
            try
            {
                _scale.Value = 1.00m;
                _opacity.Value = 45;
                _offsetX.Value = 0;
                _offsetY.Value = 0;
                _panelSize.Value = 340;
            }
            finally
            {
                _loading = false;
            }
            Apply();
            _main.SetStatus("Вид карты сброшен к стандартному.");
        }

        // ------------------------------------------------------------------
        // State
        // ------------------------------------------------------------------

        /// <summary>Runs a single capture and reports what the reader found.</summary>
        private async void Probe()
        {
            if (!_probe.Enabled) return;
            _probe.Enabled = false;
            SetDetails("Проверяем геометрию…", Ui.MutedColor);
            try
            {
                string report = await System.Threading.Tasks.Task.Run(delegate
                {
                    MapSnapshot snapshot = MapReader.Capture();
                    List<MapPolygon> polygons = MapGeometry.Build(snapshot);
                    int cells = 0;
                    foreach (MapPolygon p in polygons) if (!p.CachedFootprint) cells++;
                    return string.Format("Сцен {0}   ·   Ячеек {1}   ·   В кэше {2}",
                        snapshot.Scenes.Count, cells, snapshot.CachedScenes.Count);
                });
                if (IsDisposed || Disposing) return;
                SetDetails(report, Ui.Ok);
                _main.Log("Карта · " + report);
            }
            catch (Exception ex)
            {
                if (IsDisposed || Disposing) return;
                SetDetails("Не удалось прочитать карту. " + ex.Message, Ui.DangerColor);
                _main.Log("Карта · " + ex.Message);
            }
            finally
            {
                if (!IsDisposed && !Disposing) _probe.Enabled = true;
            }
        }

        /// <summary>Sets the single details line, keeping the card compact.</summary>
        private void SetDetails(string text, Color color)
        {
            if (_details == null) return;
            _details.Text = text ?? "";
            _details.ForeColor = color;
            _details.Visible = !string.IsNullOrEmpty(_details.Text);
        }

        public void RefreshStatus()
        {
            MapSettings settings = _main.MapSettings;
            _panelLocked.Enabled = _panelSize.Enabled = settings.ShowPanel;
            _bossDirection.Enabled = settings.ShowMinimap && _main.HudSettings.ShowMonsterMarkers;
            _largeScale.Enabled = _largeOffsetX.Enabled = _largeOffsetY.Enabled = !settings.LargeFit;
            string key = HudOverlayPage.KeyName(_main.HudSettings.LargeMapKey);
            switch (settings.DetectionMode)
            {
                case MapDetectionMode.Toggle:
                    _detectionHint.Text = key + " переключает наложение. Если оно рассинхронизировалось, нажмите F9.";
                    break;
                case MapDetectionMode.Hold:
                    _detectionHint.Text = "Держите " + key + " для показа карты. При отпускании наложение исчезнет.";
                    break;
                case MapDetectionMode.Manual:
                    _detectionHint.Text = "F9 показывает и скрывает наложение. При выходе из игры или смене мира оно скроется.";
                    break;
                default:
                    _detectionHint.Text = "Проверяется панель масштаба вверху активного окна игры. Изображения не сохраняются. F9 — ручное переключение.";
                    break;
            }

            MapService map = _main.MapService;
            if (map == null) return;
            Game.GameService game = _main.GameService;
            bool connected = game != null && game.IsAttached;
            bool running = connected || InputSender.IsGameRunning();
            Ui.SetState(_stateGame, running ? "Diablo III запущена" : "Diablo III не запущена",
                running ? Ui.Ok : Ui.MutedColor);
            bool ready = map.BuildChecked && map.BuildSupported;
            string exe = map.BuildChecked ? map.GameExecutable : "";
            _gamePath.Text = !string.IsNullOrEmpty(exe) ? exe :
                (map.BuildChecked ? "Укажите путь к игре на странице «Обзор»." : "Ожидание проверки клиента");
            Ui.SetState(_stateBuild, !map.BuildChecked ? "Версия клиента ещё не проверена" :
                string.IsNullOrEmpty(exe) ? "Клиент не найден" :
                ready ? "Поддерживаемая сборка " + MapReader.SupportedVersion :
                "Эта версия не поддерживается. Нужна сборка " + MapReader.SupportedVersion,
                ready ? Ui.Ok : map.BuildChecked && !string.IsNullOrEmpty(exe) ? Ui.DangerColor : Ui.MutedColor);

            bool error = !string.IsNullOrEmpty(map.LastError);
            string summary = !settings.Enabled ? "Наложение выключено" :
                !running ? "Ожидание запуска Diablo III" : map.Status;
            if (settings.Enabled && connected && !error && _main.FramesPerSecond > 0)
                summary += string.Format("    ·    HUD  {0:F0} кадр/с    ·    {1:F1} мс", _main.FramesPerSecond, _main.AverageFrameMs);
            Ui.SetState(_stateReader, summary, !settings.Enabled ? Ui.MutedColor : error && running ? Ui.DangerColor :
                connected && ready ? Ui.Ok : Ui.MutedColor);
            Ui.SetState(_signal, "Последняя проверка   ·   " + (connected ? _main.MapSignal : "Нет активного мира"),
                connected ? Ui.Accent : Ui.MutedColor);
            Game.MonsterMarker boss = connected ? game.Actors.NearestBoss : null;
            _boss.Visible = boss != null;
            if (boss != null) Ui.SetState(_boss, "Ближайший босс   ·   " + boss.BossCaption, Ui.AccentHover);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null) _timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
