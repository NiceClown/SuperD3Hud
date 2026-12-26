using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using TurboEntry = SuperD3Hud.TurboHud.TurboPluginEntry;

namespace SuperD3Hud
{
    /// <summary>
    /// TurboHUD sources are compiled by the compatibility host.
    /// The other tabs cover two additional kinds of plugins:
    ///
    /// * "Мои плагины" — plugins of SuperD3Hud itself. They are compiled and
    ///   executed by the launcher, so they work without any third-party HUD.
    /// * "Файлы HUD" — .cs files of an installed HUD engine. The launcher only
    ///   lists, enables and disables them; it never executes that code.
    /// </summary>
    public class PluginsPage : UserControl
    {
        private readonly MainForm _main;

        // Local plugins
        private ListView _localList;
        private TextBox _localSearch;
        private Label _localSummary;
        private Label _localName;
        private Label _localPath;
        private Label _localDesc;
        private Label _localState;
        private Label _localError;
        private Button _localToggle;
        private Plugins.PluginEntry _localSelected;
        private bool _localRefreshing;

        // TurboHUD compatibility plugins
        private DataGridView _turboList;
        private ComboBox _turboFilter;
        private Button _resume;
        private Timer _turboTimer;
        private FlowLayoutPanel _turboBar;
        private bool _compiling;
        private TextBox _turboDetails;
        private Label _turboName;
        private TextBox _turboSearch;
        private Label _turboSummary;
        private TurboHud.TurboPluginEntry _turboSelected;
        private bool _turboRefreshing;

        // Engine plugins
        private List<PluginInfo> _all = new List<PluginInfo>();
        private PluginInfo _selected;
        private ListView _list;
        private TextBox _search;
        private Label _summary;
        private Label _detailName;
        private Label _detailPath;
        private Label _detailDesc;
        private TextBox _notes;
        private TextBox _settings;
        private Dictionary<string, string> _notesMap;
        private bool _loadingDetails;
        private bool _engineRefreshing;
        private bool _disposed;

        protected override void Dispose(bool disposing)
        {
            // ListView raises ItemChecked while its handle is being destroyed;
            // toggling a plugin from that callback rebuilds the list and makes
            // Dispose throw.
            _disposed = true;
            if (disposing && _turboTimer != null) _turboTimer.Dispose();
            base.Dispose(disposing);
        }

        public PluginsPage(MainForm main)
        {
            _main = main;
            Dock = DockStyle.Fill;
            BackColor = Ui.Bg;
            Padding = new Padding(24, 18, 24, 18);
            _notesMap = PluginManager.LoadNotes();
            Build();
            RefreshLocal();
            RefreshList();
        }

        private void Build()
        {
            Controls.Add(Ui.Header("Плагины",
                "Отметьте нужные дополнения. Подключайте только проверенные файлы .cs — они выполняются на вашем компьютере."));

            TabControl tabs = new DarkTabs(174);
            tabs.Dock = DockStyle.Fill;
            tabs.Margin = new Padding(0, 8, 0, 0);
            Controls.Add(tabs);
            tabs.BringToFront();

            TabPage local = new TabPage("SuperD3Hud");
            local.BackColor = Ui.Bg;
            local.Padding = new Padding(0, 8, 0, 0);
            BuildLocalTab(local);

            TabPage turbo = new TabPage("TurboHUD");
            turbo.BackColor = Ui.Bg;
            turbo.Padding = new Padding(0, 8, 0, 0);
            tabs.TabPages.Add(turbo);
            tabs.TabPages.Add(local);
            BuildTurboTab(turbo);

            TabPage engine = new TabPage("Движок HUD");
            engine.BackColor = Ui.Bg;
            engine.Padding = new Padding(0, 8, 0, 0);
            tabs.TabPages.Add(engine);
            BuildEngineTab(engine);
        }

        /// <summary>A search box with a small "Поиск:" caption.</summary>
        private static Panel SearchBox(TextBox box)
        {
            Panel host = new Panel();
            host.Width = 270;
            host.Height = 32;
            host.BackColor = Color.Transparent;

            Label caption = Ui.Muted("Поиск:");
            caption.Location = new Point(0, 8);
            caption.AutoSize = true;
            host.Controls.Add(caption);

            box.Location = new Point(52, 3);
            box.Width = 216;
            box.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            host.Controls.Add(box);
            return host;
        }

        /// <summary>True when the filter is empty or matches one of the fields.</summary>
        private static bool Matches(string filter, params string[] fields)
        {
            if (string.IsNullOrEmpty(filter)) return true;
            foreach (string field in fields)
            {
                if (!string.IsNullOrEmpty(field) &&
                    field.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Most TurboHUD plugins do not describe themselves, so the description
        /// is built from the class name; without it the column would be empty.
        /// </summary>
        private static string TurboDescription(TurboHud.TurboPluginEntry entry)
        {
            if (entry == null) return "";
            if (!string.IsNullOrEmpty(entry.Description)) return entry.Description;
            try
            {
                PluginInfo info = new PluginInfo();
                info.Name = entry.ClassName ?? "";
                info.ClassName = entry.ClassName ?? "";
                info.Category = "";
                string text = PluginCatalog.Describe(info);
                if (!string.IsNullOrEmpty(text)) return text;
            }
            catch { }
            return "Плагин TurboHUD «" + entry.ClassName + "».";
        }

        // ------------------------------------------------------------------
        // Local plugins
        // ------------------------------------------------------------------

        private void BuildLocalTab(TabPage host)
        {
            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 40;
            bar.BackColor = Color.Transparent;

            _localSearch = Ui.Input();
            _localSearch.Width = 210;
            _localSearch.TextChanged += delegate { RefreshLocal(); };
            Ui.Tip(_localSearch, "Поиск по названию, описанию и файлу плагина.");
            Panel localSearch = SearchBox(_localSearch);
            localSearch.Location = new Point(0, 4);
            bar.Controls.Add(localSearch);

            FlowLayoutPanel localButtons = Ui.Toolbar();
            localButtons.Location = new Point(286, 4);
            localButtons.Controls.Add(Ui.Secondary("Перечитать", delegate { ReloadLocal(); }));
            localButtons.Controls.Add(Ui.Secondary("Открыть папку", delegate { PluginManager.OpenFolder(_main.PluginRuntime.Folder); }));
            localButtons.Controls.Add(Ui.Secondary("Импорт .cs", delegate { ImportLocal(); }));
            bar.Controls.Add(localButtons);
            host.Controls.Add(bar);

            _localSummary = Ui.Muted("Плагины не найдены.");
            _localSummary.Dock = DockStyle.Bottom;
            _localSummary.Height = 26;
            _localSummary.Padding = new Padding(2, 6, 0, 0);
            Ui.Tip(_localSummary, "Папка: " + _main.PluginRuntime.Folder);
            host.Controls.Add(_localSummary);

            SplitContainer split = new SplitContainer();
            split.Dock = DockStyle.Fill;
            split.BackColor = Ui.Bg;
            split.SplitterWidth = 10;
            split.SizeChanged += delegate
            {
                try
                {
                    int target = (int)(split.Width * 0.62);
                    if (target > 320 && target < split.Width - 320) split.SplitterDistance = target;
                }
                catch { }
            };
            host.Controls.Add(split);
            split.BringToFront();

            Panel left = new Panel();
            left.Dock = DockStyle.Fill;
            left.BackColor = Ui.Panel;
            left.Padding = new Padding(10);
            split.Panel1.Controls.Add(left);

            _localList = new ListView();
            _localList.Dock = DockStyle.Fill;
            _localList.Columns.Add("Плагин", 190);
            _localList.Columns.Add("Состояние", 90);
            _localList.Columns.Add("Что делает", 300);
            _localList.CheckBoxes = true;
            _localList.ShowItemToolTips = true;
            Ui.StyleListView(_localList);
            _localList.SelectedIndexChanged += delegate { ShowLocal(); };
            _localList.ItemChecked += delegate(object sender, ItemCheckedEventArgs e) { LocalChecked(e); };
            _localList.Resize += delegate { FitLocalColumns(); };
            left.Controls.Add(_localList);

            Panel right = new Panel();
            right.Dock = DockStyle.Fill;
            right.BackColor = Ui.Panel;
            right.Padding = new Padding(16);
            split.Panel2.Controls.Add(right);

            _localName = Ui.Section("Выберите плагин");
            _localName.Dock = DockStyle.Top;
            _localName.Height = 34;
            _localName.AutoSize = false;
            _localName.Font = new Font("Segoe UI", 11f, FontStyle.Bold);

            _localState = Ui.Muted("");
            _localState.Dock = DockStyle.Top;
            _localState.Height = 22;
            _localState.AutoSize = false;

            _localPath = Ui.Muted("");
            _localPath.Dock = DockStyle.Top;
            _localPath.Height = 36;
            _localPath.AutoSize = false;
            _localPath.AutoEllipsis = true;

            _localDesc = Ui.Body("");
            _localDesc.Dock = DockStyle.Top;
            _localDesc.Height = 110;
            _localDesc.AutoSize = false;
            _localDesc.MaximumSize = new Size(420, 110);

            _localError = Ui.Muted("");
            _localError.Dock = DockStyle.Top;
            _localError.Height = 60;
            _localError.AutoSize = false;
            _localError.ForeColor = Ui.DangerColor;

            _localToggle = Ui.Primary("Включить плагин", delegate { ToggleLocal(); });
            _localToggle.AutoSize = true;
            _localToggle.Enabled = false;
            Panel toggleHost = new Panel();
            toggleHost.Dock = DockStyle.Top;
            toggleHost.Height = 40;
            toggleHost.BackColor = Color.Transparent;
            _localToggle.Location = new Point(0, 2);
            toggleHost.Controls.Add(_localToggle);

            right.Controls.Add(_localError);
            right.Controls.Add(_localDesc);
            right.Controls.Add(_localPath);
            right.Controls.Add(_localState);
            right.Controls.Add(toggleHost);
            right.Controls.Add(_localName);

            Label note = Ui.Hint(
                "Эти плагины компилируются и выполняются самим SuperD3Hud: сторонний движок не нужен. " +
                "Файлы лежат в plugins-local, настройки — в config. Галочка в списке включает и выключает плагин.");
            note.Dock = DockStyle.Bottom;
            note.AutoSize = false;
            note.Height = 64;
            note.MaximumSize = new Size(420, 64);
            right.Controls.Add(note);
        }

        private void FitLocalColumns()
        {
            if (_localList == null || _localList.Columns.Count < 3) return;
            int width = _localList.ClientSize.Width;
            if (width < 260) return;
            int state = 90;
            int remaining = width - state - 26;
            int name = (int)(remaining * 0.42);
            int desc = remaining - name;
            if (name < 120) name = 120;
            if (desc < 120) desc = 120;
            _localList.Columns[0].Width = name;
            _localList.Columns[1].Width = state;
            _localList.Columns[2].Width = desc;
        }

        public void RefreshLocal()
        {
            if (_main.PluginRuntime == null || _localList == null) return;

            List<Plugins.PluginEntry> entries = _main.PluginRuntime.Plugins;
            string keepPath = _localSelected == null ? null : _localSelected.FilePath;
            string filter = _localSearch == null ? "" : _localSearch.Text.Trim();

            _localRefreshing = true;
            try
            {
                _localList.BeginUpdate();
                _localList.Items.Clear();

                int enabled = 0;
                int broken = 0;
                int shown = 0;
                foreach (Plugins.PluginEntry entry in entries)
                {
                    if (entry.Enabled && entry.Compiled) enabled++;
                    if (!entry.Compiled) broken++;
                    if (!Matches(filter, entry.ClassName, entry.Description, entry.RelativePath)) continue;

                    ListViewItem item = new ListViewItem(entry.ClassName);
                    item.SubItems.Add(entry.StateText);
                    item.SubItems.Add(entry.Description ?? "");
                    item.Tag = entry;
                    item.Checked = entry.Compiled && entry.Enabled;
                    item.ToolTipText = entry.Description ?? "";
                    item.ForeColor = !entry.Compiled ? Ui.DangerColor
                                    : (entry.Enabled ? Ui.Text : Ui.MutedColor);
                    _localList.Items.Add(item);
                    shown++;
                }
                _localList.EndUpdate();

                string summary = string.Format(
                    "Плагинов: {0}   Включено: {1}   С ошибками: {2}   Показано: {3}   Папка: {4}",
                    entries.Count, enabled, broken, shown, Path.GetFileName(_main.PluginRuntime.Folder));
                _localSummary.Text = summary;
            }
            finally
            {
                _localRefreshing = false;
            }

            ListViewItem select = null;
            if (keepPath != null)
            {
                foreach (ListViewItem item in _localList.Items)
                {
                    Plugins.PluginEntry entry = item.Tag as Plugins.PluginEntry;
                    if (entry != null && string.Equals(entry.FilePath, keepPath, StringComparison.OrdinalIgnoreCase))
                    {
                        select = item;
                        break;
                    }
                }
            }
            if (select == null && _localList.Items.Count > 0) select = _localList.Items[0];
            if (select != null && _localList.SelectedItems.Count == 0) select.Selected = true;
        }

        private void ShowLocal()
        {
            if (_localList.SelectedItems.Count == 0)
            {
                _localSelected = null;
                _localName.Text = "Выберите плагин";
                _localState.Text = "";
                _localPath.Text = "";
                _localDesc.Text = "";
                _localError.Text = "";
                _localToggle.Text = "Включить плагин";
                _localToggle.Enabled = false;
                return;
            }

            Plugins.PluginEntry entry = _localList.SelectedItems[0].Tag as Plugins.PluginEntry;
            _localSelected = entry;
            if (entry == null) return;

            _localName.Text = entry.ClassName;
            _localState.Text = entry.StateText +
                (string.IsNullOrEmpty(entry.Version) ? "" : "   •   версия " + entry.Version) +
                (string.IsNullOrEmpty(entry.Author) ? "" : "   •   " + entry.Author);
            _localState.ForeColor = entry.Compiled
                ? (entry.Enabled ? Ui.Ok : Ui.MutedColor)
                : Ui.DangerColor;
            _localPath.Text = entry.FilePath;
            _localDesc.Text = entry.Description;
            _localError.Text = entry.Compiled ? "" : "Ошибка: " + (entry.Error ?? "неизвестно");

            _localToggle.Enabled = entry.Compiled;
            _localToggle.Text = !entry.Compiled ? "Плагин не собрался"
                : (entry.Enabled ? "Отключить плагин" : "Включить плагин");
        }

        private void LocalChecked(ItemCheckedEventArgs e)
        {
            if (_disposed || _main.IsShuttingDown || _localRefreshing) return;
            Plugins.PluginEntry entry = e.Item == null ? null : e.Item.Tag as Plugins.PluginEntry;
            if (entry == null) return;

            if (!entry.Compiled)
            {
                _localRefreshing = true;
                try { e.Item.Checked = false; }
                finally { _localRefreshing = false; }
                MessageBox.Show(this, "Плагин не собрался: " + (entry.Error ?? "неизвестно"),
                    "Плагин", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (entry.Enabled == e.Item.Checked) return;

            try
            {
                _main.PluginRuntime.SetEnabled(entry, e.Item.Checked);
                _main.Log((e.Item.Checked ? "Включён" : "Отключён") + " плагин: " + entry.ClassName);
                _main.SetStatus(e.Item.Checked ? "Плагин включён." : "Плагин отключён.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Плагин", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            RefreshLocal();
        }

        private void ToggleLocal()
        {
            if (_localSelected == null || _main.PluginRuntime == null) return;
            try
            {
                bool state = !_localSelected.Enabled;
                _main.PluginRuntime.SetEnabled(_localSelected, state);
                _main.Log((state ? "Включён" : "Отключён") + " плагин: " + _localSelected.ClassName);
                _main.SetStatus(state ? "Плагин включён." : "Плагин отключён.");
                RefreshLocal();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Плагин", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ReloadLocal()
        {
            if (_main.PluginRuntime == null) return;
            try
            {
                _main.PluginRuntime.Load();
                RefreshLocal();
                _main.SetStatus("Плагины перечитаны.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Плагины", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ------------------------------------------------------------------
        // TurboHUD compatibility plugins
        // ------------------------------------------------------------------

        private void BuildTurboTab(TabPage host)
        {
            host.Padding = new Padding(8, 10, 8, 4);
            FlowLayoutPanel bar = _turboBar = Ui.Toolbar();
            bar.Dock = DockStyle.Top;
            _turboSearch = Ui.Input();
            _turboSearch.AccessibleName = "Найти плагин";
            _turboSearch.TextChanged += delegate { RefreshTurbo(); };
            Ui.Tip(_turboSearch, "Поиск по классу, описанию или пути к файлу");
            Panel search = SearchBox(_turboSearch);
            search.Width = 237;
            search.Margin = new Padding(0, 3, 6, 0);
            bar.Controls.Add(search);

            _turboFilter = Ui.Combo();
            _turboFilter.Width = 157;
            _turboFilter.Margin = new Padding(2, 5, 10, 4);
            _turboFilter.AccessibleName = "Фильтр плагинов";
            _turboFilter.Items.AddRange(new string[] { "Все плагины", "Включённые", "Отключённые",
                "С ошибками", "Медленные", "Мои файлы .cs" });
            _turboFilter.SelectedIndex = 0;
            _turboFilter.SelectedIndexChanged += delegate { RefreshTurbo(); };
            bar.Controls.Add(_turboFilter);
            bar.Controls.Add(Ui.Secondary("Перечитать", async delegate { await ReloadTurbo(); }));
            bar.Controls.Add(Ui.Secondary("Папка", delegate { OpenTurboFolder(); }));
            bar.Controls.Add(Ui.Primary("Импорт .cs", delegate { ImportTurbo(); }));
            bar.Controls.Add(Ui.Secondary("Из TurboHUD", delegate { ImportFromTurboHUD(); }));

            _turboSummary = Ui.Muted("");
            _turboSummary.AutoSize = false;
            _turboSummary.Dock = DockStyle.Top;
            _turboSummary.Height = 35;
            _turboSummary.TextAlign = ContentAlignment.MiddleLeft;
            _turboSummary.AutoEllipsis = true;

            _turboList = new DataGridView();
            DataGridView grid = _turboList;
            Ui.StyleGrid(grid);
            Ui.SetDoubleBuffered(grid);
            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.MultiSelect = false;
            grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = false;
            grid.AllowUserToOrderColumns = false;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = 31;
            grid.RowTemplate.Height = 28;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.None;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Ui.Panel2;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Ui.AccentHover;
            grid.DefaultCellStyle.BackColor = Ui.Panel;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(32, 27, 23);
            grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Enabled", HeaderText = "Вкл.",
                Width = 49, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, FlatStyle = FlatStyle.Flat });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Plugin", HeaderText = "Плагин", FillWeight = 42, MinimumWidth = 160 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "State", HeaderText = "Состояние",
                Width = 119, AutoSizeMode = DataGridViewAutoSizeColumnMode.None });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Cost", HeaderText = "p95, мс",
                Width = 82, AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                ToolTipText = "Время самого медленного обработчика. 95% из последних 128 вызовов заняли не больше указанного времени." });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Purpose", HeaderText = "Назначение", FillWeight = 58, MinimumWidth = 115 });
            foreach (DataGridViewColumn col in grid.Columns) col.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.CellClick += delegate(object sender, DataGridViewCellEventArgs e)
            {
                if (e.ColumnIndex == 0 && e.RowIndex >= 0) ToggleTurbo(grid.Rows[e.RowIndex].Tag as TurboEntry);
            };
            grid.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Space || grid.CurrentRow == null) return;
                e.Handled = e.SuppressKeyPress = true;
                ToggleTurbo(grid.CurrentRow.Tag as TurboEntry);
            };
            grid.SelectionChanged += delegate { ShowTurbo(); };
            grid.CurrentCellChanged += delegate { ShowTurbo(); };

            Panel detail = Ui.Card();
            detail.Dock = DockStyle.Bottom;
            detail.Height = 104;
            detail.Padding = new Padding(10, 5, 10, 8);
            Panel line = new Panel { Dock = DockStyle.Top, Height = 35 };
            _turboName = Ui.State("", Ui.AccentHover);
            _turboName.AutoSize = false;
            _turboName.Font = Ui.FontBold;
            _turboName.TextAlign = ContentAlignment.MiddleLeft;
            _turboName.AutoEllipsis = true;
            _turboName.Dock = DockStyle.Fill;
            _resume = Ui.Secondary("Повторить после ошибок", delegate
            {
                if (_main.TurboRuntime == null) return;
                _main.TurboRuntime.ResumeSuspendedHooks();
                RefreshTurbo();
                _main.SetStatus("Приостановленные обработчики запущены повторно.");
            });
            _resume.Dock = DockStyle.Right;
            line.Controls.Add(_turboName);
            line.Controls.Add(_resume);
            _turboDetails = Ui.Input();
            _turboDetails.Dock = DockStyle.Fill;
            _turboDetails.ReadOnly = true;
            _turboDetails.Multiline = true;
            _turboDetails.ScrollBars = ScrollBars.None;
            _turboDetails.BorderStyle = BorderStyle.None;
            _turboDetails.BackColor = detail.BackColor;
            detail.Controls.Add(_turboDetails);
            detail.Controls.Add(line);
            host.Controls.Add(grid);
            host.Controls.Add(detail);
            host.Controls.Add(_turboSummary);
            host.Controls.Add(bar);
            _turboTimer = new Timer { Interval = 1000 };
            _turboTimer.Tick += delegate { if (!_disposed && grid.Visible) RefreshTurbo(); };
            _turboTimer.Start();
            RefreshTurbo();
        }

        private static bool BuiltIn(TurboEntry entry)
        {
            return (entry.RelativePath ?? "").StartsWith("Default:", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSlow(TurboEntry entry)
        {
            return entry.Enabled && entry.WorstP95Ms > TurboHud.TurboHookState.SlowP95Ms;
        }

        private static string TurboState(TurboEntry entry)
        {
            if (!entry.Compiled || entry.Instance == null) return "Не загружен";
            if (entry.Suspended) return "Часть на паузе";
            if (entry.HasProblem) return "Ошибка";
            if (!entry.Enabled) return "Отключён";
            return IsSlow(entry) ? "Медленный" : "Включён";
        }

        public void RefreshTurbo()
        {
            if (_disposed || _turboList == null || _turboRefreshing || _compiling) return;
            TurboHud.TurboHostRuntime runtime = _main.TurboRuntime;
            if (runtime == null)
            {
                _turboSummary.Text = "Хост TurboHUD не запущен.";
                return;
            }
            _turboRefreshing = true;
            try
            {
                List<TurboEntry> entries = runtime.Plugins;
                List<TurboEntry> show = new List<TurboEntry>();
                string filter = _turboSearch.Text.Trim();
                int category = _turboFilter.SelectedIndex;
                int errors = 0, enabled = 0, slow = 0, suspended = 0;
                foreach (TurboEntry entry in entries)
                {
                    bool active = entry.Compiled && entry.Instance != null && entry.Enabled;
                    if (active) enabled++;
                    if (entry.HasProblem) errors++;
                    if (IsSlow(entry)) slow++;
                    if (entry.Suspended) suspended++;
                    if ((category == 1 && !active) || (category == 2 && active) ||
                        (category == 3 && !entry.HasProblem) || (category == 4 && !IsSlow(entry)) ||
                        (category == 5 && BuiltIn(entry))) continue;
                    if (filter.Length > 0 && !Matches(filter, entry.ClassName, TurboDescription(entry),
                        entry.RelativePath, entry.Error, entry.RuntimeStatus)) continue;
                    show.Add(entry);
                }
                if (category == 4) show.Sort(delegate(TurboEntry a, TurboEntry b) { return b.WorstP95Ms.CompareTo(a.WorstP95Ms); });
                _resume.Visible = suspended > 0;
                _turboSummary.Text = string.Format("Показано {0} из {1}      ·      Включено {2}      ·      С ошибками {3}      ·      Медленных {4}",
                    show.Count, entries.Count, enabled, errors, slow);

                // Preserve focus, scroll position and the details selection on telemetry updates.
                DataGridView grid = _turboList;
                bool rebuild = grid.RowCount != show.Count;
                for (int i = 0; !rebuild && i < show.Count; i++)
                    rebuild = !object.ReferenceEquals(show[i], grid.Rows[i].Tag);
                string keep = _turboSelected == null ? null : _turboSelected.StateKey;
                int selected = 0;
                int top = grid.IsHandleCreated ? grid.FirstDisplayedScrollingRowIndex : -1;
                if (rebuild) grid.Rows.Clear();
                for (int i = 0; i < show.Count; i++)
                {
                    TurboEntry entry = show[i];
                    if (rebuild)
                    {
                        grid.Rows.Add(false, entry.ClassName ?? Path.GetFileName(entry.RelativePath), "", "", TurboDescription(entry));
                        grid.Rows[i].Tag = entry;
                        if (entry.StateKey == keep) selected = i;
                    }
                    DataGridViewRow row = grid.Rows[i];
                    bool active = entry.Compiled && entry.Instance != null && entry.Enabled;
                    string cost = !active || entry.WorstP95Ms <= 0f ? "—" :
                        (entry.WorstP95Ms < 0.01f ? "< 0,01" : entry.WorstP95Ms.ToString("F2"));
                    SetValue(row.Cells[0], active);
                    SetValue(row.Cells[2], TurboState(entry));
                    SetValue(row.Cells[3], cost);
                    row.DefaultCellStyle.ForeColor = active ? Ui.Text : Ui.MutedColor;
                    row.Cells[2].Style.ForeColor = entry.HasProblem ? Color.Salmon :
                        !active ? Ui.MutedColor : IsSlow(entry) ? Ui.AccentHover : Ui.Ok;
                    row.Cells[2].Style.SelectionForeColor = row.Cells[2].Style.ForeColor;
                }
                if (rebuild && show.Count > 0)
                {
                    grid.CurrentCell = grid.Rows[selected].Cells[1];
                    if (top >= 0 && top <= selected && selected < top + grid.DisplayedRowCount(false))
                        grid.FirstDisplayedScrollingRowIndex = top;
                }
            }
            finally { _turboRefreshing = false; }
            ShowTurbo();
        }

        private static void SetValue(DataGridViewCell cell, object value)
        {
            if (!object.Equals(cell.Value, value)) cell.Value = value;
        }

        private void ShowTurbo()
        {
            if (_disposed || _turboRefreshing || _turboList == null || _turboName == null) return;
            _turboSelected = _turboList.CurrentRow == null ? null : _turboList.CurrentRow.Tag as TurboEntry;
            TurboEntry entry = _turboSelected;
            if (entry == null)
            {
                _turboName.Text = "Подходящих плагинов нет";
                _turboDetails.Text = "Измените фильтр или очистите строку поиска.";
                return;
            }
            _turboName.Text = entry.ClassName + "    ·    " + TurboState(entry) + "    ·    " +
                (BuiltIn(entry) ? "Встроенный" : entry.RelativePath);
            string error = !string.IsNullOrEmpty(entry.Error) ? entry.Error : entry.RuntimeStatus;
            _turboDetails.ForeColor = entry.HasProblem ? Color.Salmon : Ui.Text;
            string body = TurboDescription(entry);
            if (!string.IsNullOrEmpty(error)) body = error + Environment.NewLine + body;
            if (body != _turboDetails.Text)
            {
                _turboDetails.ScrollBars = entry.HasProblem || body.Length > 220 ? ScrollBars.Vertical : ScrollBars.None;
                _turboDetails.Text = body;
            }
        }

        private void ToggleTurbo(TurboEntry entry)
        {
            if (_disposed || _compiling || _turboRefreshing || entry == null || _main.TurboRuntime == null) return;
            if (!entry.Compiled || entry.Instance == null)
            {
                _main.SetStatus("Плагин не загружен. Причина указана под списком.");
                return;
            }
            try
            {
                _main.TurboRuntime.SetEnabled(entry, !entry.Enabled);
                _main.ApplyHudSettings();
                _main.SetStatus(entry.ClassName + (entry.Enabled ? " включён." : " отключён."));
                // Customizers can change any peer. Recreate the graph to remove
                // all their previous effects, including Order and decorators.
                if (entry.Instance is Turbo.Plugins.ICustomizer && IsHandleCreated)
                {
                    BeginInvoke(new MethodInvoker(StartTurbo));
                    return;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Плагин TurboHUD", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            // Filters can remove the clicked row. Finish the native click first.
            if (!_disposed && IsHandleCreated) BeginInvoke(new MethodInvoker(RefreshTurbo));
        }

        internal async void StartTurbo()
        {
            await ReloadTurbo();
        }

        private async System.Threading.Tasks.Task<bool> ReloadTurbo()
        {
            TurboHud.TurboHostRuntime runtime = _main.TurboRuntime;
            if (runtime == null || _compiling || _disposed) return false;
            _compiling = true;
            _turboSummary.Text = "Компиляция плагинов TurboHUD…";
            _turboBar.Enabled = false;
            try
            {
                var compiled = await System.Threading.Tasks.Task.Run(() => runtime.CompileSources());
                if (_disposed || _main.IsDisposed || _main.TurboRuntime != runtime) return false;
                runtime.Install(compiled);
                _main.ApplyHudSettings();
                _main.SetStatus("Плагины TurboHUD загружены.");
                return true;
            }
            catch (Exception ex)
            {
                if (!_disposed)
                {
                    _main.Log("TurboHUD · " + ex.Message);
                    _main.SetStatus("Ошибка загрузки плагинов. " + ex.Message);
                }
                return false;
            }
            finally
            {
                _compiling = false;
                if (!_disposed)
                {
                    _turboBar.Enabled = true;
                    RefreshTurbo();
                }
            }
        }

        private void OpenTurboFolder()
        {
            TurboHud.TurboHostRuntime runtime = _main.TurboRuntime;
            if (runtime == null) return;
            try { PluginManager.OpenFolder(runtime.Folder); }
            catch { }
        }

        private async void ImportTurbo()
        {
            TurboHud.TurboHostRuntime runtime = _main.TurboRuntime;
            if (runtime == null) return;

            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Импорт плагина TurboHUD";
                dlg.Filter = "C# плагины (*.cs)|*.cs";
                dlg.Multiselect = true;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    string[] files = dlg.FileNames;
                    await ImportSources(runtime, null, files);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Импорт", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        /// <summary>
        /// Returns a plausible source folder with TurboHUD plugins, derived
        /// from the configured HUD location instead of a fixed path.
        /// </summary>
        private static string FindEnginePluginsFolder(string targetFolder)
        {
            List<string> candidates = new List<string>();
            if (!string.IsNullOrEmpty(AppPaths.HudRoot))
            {
                candidates.Add(Path.Combine(AppPaths.HudRoot, "TurboHUD", "plugins"));
                candidates.Add(Path.Combine(AppPaths.HudRoot, "plugins"));
            }
            if (!string.IsNullOrEmpty(AppPaths.PluginsDir)) candidates.Add(AppPaths.PluginsDir);

            string target = null;
            try { if (!string.IsNullOrEmpty(targetFolder)) target = Path.GetFullPath(targetFolder); }
            catch { }

            foreach (string candidate in candidates)
            {
                try
                {
                    if (!Directory.Exists(candidate)) continue;
                    string full = Path.GetFullPath(candidate);
                    if (target != null && string.Equals(full, target, StringComparison.OrdinalIgnoreCase)) continue;
                    return full;
                }
                catch { }
            }
            return "";
        }

        private async void ImportFromTurboHUD()
        {
            TurboHud.TurboHostRuntime runtime = _main.TurboRuntime;
            if (runtime == null) return;

            // Never use a path from the developer's machine: the engine can be
            // installed anywhere. Look at the configured HUD root first.
            string candidateDir = FindEnginePluginsFolder(runtime.Folder);
            string sourceDir = null;

            if (!string.IsNullOrEmpty(candidateDir))
            {
                DialogResult res = MessageBox.Show(this,
                    "Найдена папка с плагинами TurboHUD:\n" + candidateDir + "\n\nСкопировать плагины оттуда?",
                    "Импорт из TurboHUD",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);

                if (res == DialogResult.Cancel) return;
                if (res == DialogResult.Yes)
                {
                    sourceDir = candidateDir;
                }
            }

            if (string.IsNullOrEmpty(sourceDir))
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.Description = "Выберите папку plugins установленного TurboHUD";
                    fbd.ShowNewFolderButton = false;
                    if (fbd.ShowDialog(this) != DialogResult.OK) return;
                    sourceDir = fbd.SelectedPath;
                }
            }

            if (string.IsNullOrEmpty(sourceDir) || !Directory.Exists(sourceDir)) return;

            try
            {
                await ImportSources(runtime, sourceDir, null);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Ошибка импорта: " + ex.Message, "Импорт", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async System.Threading.Tasks.Task ImportSources(TurboHud.TurboHostRuntime runtime,
            string source, string[] files)
        {
            if (_compiling || _disposed) return;
            bool bundled = false;
            foreach (TurboEntry entry in runtime.Plugins)
                if (entry.RelativePath.StartsWith("Default:", StringComparison.OrdinalIgnoreCase))
                { bundled = true; break; }
            _compiling = true;
            _turboBar.Enabled = false;
            _turboSummary.Text = "Импорт плагинов TurboHUD…";
            TurboHud.TurboPluginImport result;
            try
            {
                result = await System.Threading.Tasks.Task.Run(delegate
                {
                    return TurboHud.TurboPluginImport.Copy(source, files, runtime.Folder, bundled);
                });
            }
            finally
            {
                _compiling = false;
                if (!_disposed) { _turboBar.Enabled = true; RefreshTurbo(); }
            }
            if (_disposed || !await ReloadTurbo()) return;
            string status = "Скопировано файлов " + result.Copied + ", пропущено " + result.Skipped + ".";
            if (result.Backups > 0) status += " Старые версии сохранены рядом как .bak.";
            _main.Log(status);
            _main.SetStatus(status);
        }

        private void ImportLocal()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Импорт плагина SuperD3Hud";
                dlg.Filter = "C# плагины|*.cs|Все файлы|*.*";
                dlg.Multiselect = true;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    string folder = _main.PluginRuntime.Folder;
                    Directory.CreateDirectory(folder);
                    foreach (string file in dlg.FileNames)
                    {
                        string dest = Path.Combine(folder, Path.GetFileName(file));
                        int n = 1;
                        while (File.Exists(dest))
                        {
                            dest = Path.Combine(folder,
                                Path.GetFileNameWithoutExtension(file) + "_" + n + ".cs");
                            n++;
                        }
                        File.Copy(file, dest);
                        _main.Log("Импортирован плагин: " + dest);
                    }
                    ReloadLocal();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Импорт", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        /// <summary>Rebuilds the description file for the engine plugins.</summary>
        private void GenerateDescriptions()
        {
            try
            {
                int added = PluginCatalog.FillMissingDescriptions(PluginManager.Scan());
                PluginCatalog.Invalidate();
                RefreshList();
                _main.SetStatus("Описания плагинов обновлены: добавлено " + added + ".");
                MessageBox.Show(this,
                    "Описания плагинов обновлены.\n\nДобавлено: " + added +
                    "\nФайл: config\\plugin_descriptions.json\n\n" +
                    "Его можно открыть и отредактировать: свои формулировки имеют приоритет.",
                    "Описания", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Описания", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ------------------------------------------------------------------
        // Engine plugins
        // ------------------------------------------------------------------

        private void BuildEngineTab(TabPage host)
        {
            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 40;
            bar.BackColor = Color.Transparent;

            _search = Ui.Input();
            _search.Width = 210;
            _search.Margin = new Padding(0, 3, 8, 0);
            _search.TextChanged += delegate { RefreshList(); };
            Ui.Tip(_search, "Поиск по названию, категории и описанию.");

            Panel searchHost = SearchBox(_search);
            searchHost.Location = new Point(0, 4);

            FlowLayoutPanel buttons = Ui.Toolbar();
            buttons.Location = new Point(286, 4);
            buttons.Controls.Add(Ui.Secondary("Обновить", delegate { RefreshList(); }));
            buttons.Controls.Add(Ui.Secondary("Импорт .cs", delegate { ImportPlugins(); }));
            buttons.Controls.Add(Ui.Secondary("Открыть файл", delegate { OpenSelected(); }));
            buttons.Controls.Add(Ui.Secondary("Папка плагинов", delegate { PluginManager.OpenFolder(AppPaths.PluginsDir); }));
            buttons.Controls.Add(Ui.Secondary("Описания", delegate { GenerateDescriptions(); }));

            bar.Controls.Add(buttons);
            bar.Controls.Add(searchHost);
            host.Controls.Add(bar);

            _summary = Ui.Muted("Плагины не найдены.");
            _summary.Dock = DockStyle.Bottom;
            _summary.Height = 26;
            _summary.Padding = new Padding(2, 6, 0, 0);
            if (!string.IsNullOrEmpty(AppPaths.PluginsDir)) Ui.Tip(_summary, "Папка: " + AppPaths.PluginsDir);
            host.Controls.Add(_summary);

            SplitContainer split = new SplitContainer();
            split.Dock = DockStyle.Fill;
            split.BackColor = Ui.Bg;
            split.SplitterWidth = 10;
            split.SizeChanged += delegate
            {
                try
                {
                    int target = (int)(split.Width * 0.66);
                    if (target > 300 && target < split.Width - 300) split.SplitterDistance = target;
                }
                catch { }
            };
            host.Controls.Add(split);
            split.BringToFront();

            Panel left = new Panel();
            left.Dock = DockStyle.Fill;
            left.BackColor = Ui.Panel;
            left.Padding = new Padding(10);
            split.Panel1.Controls.Add(left);

            _list = new ListView();
            _list.Dock = DockStyle.Fill;
            _list.Columns.Add("Плагин", 190);
            _list.Columns.Add("Состояние", 86);
            _list.Columns.Add("Категория", 120);
            _list.Columns.Add("Что делает", 260);
            _list.CheckBoxes = true;
            _list.ShowItemToolTips = true;
            Ui.StyleListView(_list);
            _list.SelectedIndexChanged += delegate { ShowSelected(); };
            _list.ItemChecked += delegate(object sender, ItemCheckedEventArgs e) { EngineChecked(e); };
            _list.Resize += delegate { FitColumns(); };
            left.Controls.Add(_list);

            Panel right = new Panel();
            right.Dock = DockStyle.Fill;
            right.BackColor = Ui.Panel;
            right.Padding = new Padding(14);
            split.Panel2.Controls.Add(right);

            _detailName = Ui.Section("Выберите плагин");
            _detailName.Dock = DockStyle.Top;
            _detailName.Height = 56;
            _detailName.AutoSize = false;
            _detailName.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);

            _detailPath = Ui.Muted("");
            _detailPath.Dock = DockStyle.Top;
            _detailPath.Height = 38;
            _detailPath.AutoSize = false;
            _detailPath.AutoEllipsis = true;

            _detailDesc = Ui.Body("");
            _detailDesc.Dock = DockStyle.Top;
            _detailDesc.Height = 110;
            _detailDesc.AutoSize = false;
            _detailDesc.MaximumSize = new Size(400, 110);

            right.Controls.Add(_detailDesc);
            right.Controls.Add(_detailPath);
            right.Controls.Add(_detailName);

            TabControl tabs = new DarkTabs(94);
            tabs.Dock = DockStyle.Fill;
            tabs.Font = new Font("Segoe UI", 9f);
            tabs.Padding = new Point(10, 4);
            right.Controls.Add(tabs);
            tabs.BringToFront();

            TabPage notesPage = new TabPage("Заметка");
            notesPage.BackColor = Ui.Panel;
            notesPage.Padding = new Padding(8);
            _notes = MakeEditor();
            _notes.Dock = DockStyle.Fill;
            FlowLayoutPanel nb = Ui.Toolbar();
            nb.Dock = DockStyle.Bottom;
            nb.Controls.Add(Ui.Primary("Сохранить заметку", delegate { SaveNotes(); }));
            notesPage.Controls.Add(_notes);
            notesPage.Controls.Add(nb);
            tabs.TabPages.Add(notesPage);

            TabPage settingsPage = new TabPage("JSON");
            settingsPage.BackColor = Ui.Panel;
            settingsPage.Padding = new Padding(8);
            _settings = MakeEditor();
            _settings.Dock = DockStyle.Fill;
            FlowLayoutPanel sb = Ui.Toolbar();
            sb.Dock = DockStyle.Bottom;
            sb.Controls.Add(Ui.Primary("Сохранить JSON", delegate { SaveSettings(); }));
            sb.Controls.Add(Ui.Secondary("Сбросить", delegate { ReloadSettings(); }));
            settingsPage.Controls.Add(_settings);
            settingsPage.Controls.Add(sb);
            tabs.TabPages.Add(settingsPage);

            TabPage infoPage = new TabPage("Справка");
            infoPage.BackColor = Ui.Panel;
            infoPage.Padding = new Padding(10);
            Label info = Ui.Muted(
                "Это плагины установленного HUD-движка. SuperD3Hud не исполняет их и не меняет код: " +
                "он только переносит .cs-файл между папками plugins и plugins.disabled и хранит заметки. " +
                "Галочка в списке включает и выключает плагин.\n\n" +
                "Описание каждого плагина собирается автоматически и хранится в config\\plugin_descriptions.json. " +
                "Откройте этот файл, чтобы исправить или уточнить любой текст — ваши формулировки имеют приоритет.\n\n" +
                "Свои плагины, которые работают без стороннего движка, лежат на вкладке «Плагины SuperD3Hud».");
            info.Dock = DockStyle.Fill;
            info.AutoSize = false;
            info.Padding = new Padding(2, 4, 8, 4);
            infoPage.Controls.Add(info);
            tabs.TabPages.Add(infoPage);
        }

        private static TextBox MakeEditor()
        {
            TextBox t = new TextBox();
            t.Multiline = true;
            t.ScrollBars = ScrollBars.Both;
            t.AcceptsReturn = true;
            t.WordWrap = false;
            t.Font = Ui.FontMono;
            t.BackColor = Ui.Panel2;
            t.ForeColor = Ui.Text;
            t.BorderStyle = BorderStyle.FixedSingle;
            return t;
        }

        private void FitColumns()
        {
            if (_list == null || _list.Columns.Count < 4) return;
            int width = _list.ClientSize.Width;
            if (width < 300) return;
            int state = 86, category = 120;
            int remaining = width - state - category - 26;
            int name = (int)(remaining * 0.45);
            int desc = remaining - name;
            if (name < 120) name = 120;
            if (desc < 120) desc = 120;
            _list.Columns[0].Width = name;
            _list.Columns[1].Width = state;
            _list.Columns[2].Width = category;
            _list.Columns[3].Width = desc;
        }

        public void RefreshList()
        {
            _all = PluginManager.Scan();
            string filter = _search == null ? "" : _search.Text.Trim();
            string keepPath = _selected == null ? null : _selected.RelativePath;

            _engineRefreshing = true;
            try
            {
                _list.BeginUpdate();
                _list.Items.Clear();
                int enabled = 0;
                int shown = 0;
                foreach (PluginInfo p in _all)
                {
                    if (p.Enabled) enabled++;
                    if (!Matches(filter, p.Name, p.RelativePath, p.Category, p.Description)) continue;

                    ListViewItem item = new ListViewItem(p.Name);
                    item.SubItems.Add(p.StateText);
                    item.SubItems.Add(p.Category);
                    item.SubItems.Add(p.Description ?? "");
                    item.Tag = p;
                    item.Checked = p.Enabled;
                    item.ToolTipText = p.Description ?? "";
                    item.ForeColor = p.Enabled ? Ui.Text : Ui.MutedColor;
                    _list.Items.Add(item);
                    shown++;
                }
                _list.EndUpdate();

                _summary.Text = string.Format("Всего: {0}   Включено: {1}   Показано: {2}   Папка: {3}",
                    _all.Count, enabled, shown, Path.GetFileName(AppPaths.PluginsDir));
            }
            finally
            {
                _engineRefreshing = false;
            }

            ListViewItem select = null;
            if (keepPath != null)
            {
                foreach (ListViewItem item in _list.Items)
                {
                    PluginInfo p = item.Tag as PluginInfo;
                    if (p != null && string.Equals(p.RelativePath, keepPath, StringComparison.OrdinalIgnoreCase))
                    {
                        select = item;
                        break;
                    }
                }
            }
            if (select == null && _list.Items.Count > 0) select = _list.Items[0];
            if (select != null && _list.SelectedItems.Count == 0) select.Selected = true;
        }

        private void ShowSelected()
        {
            if (_list.SelectedItems.Count == 0)
            {
                _selected = null;
                _detailName.Text = "Выберите плагин";
                _detailPath.Text = "";
                _detailDesc.Text = "";
                _notes.Text = "";
                _settings.Text = "";
                return;
            }
            PluginInfo p = _list.SelectedItems[0].Tag as PluginInfo;
            _selected = p;
            if (p == null) return;
            _loadingDetails = true;
            _detailName.Text = p.Name + (p.Enabled ? "  ●" : "  ○");
            _detailName.ForeColor = p.Enabled ? Ui.Text : Ui.MutedColor;
            _detailPath.Text = p.FullPath;
            _detailDesc.Text = p.Description;
            string note;
            _notes.Text = _notesMap.TryGetValue(p.RelativePath, out note) ? note : "";
            _settings.Text = PluginManager.LoadSettingsText(p);
            _loadingDetails = false;
        }

        private void EngineChecked(ItemCheckedEventArgs e)
        {
            if (_disposed || _main.IsShuttingDown || _engineRefreshing) return;
            PluginInfo plugin = e.Item == null ? null : e.Item.Tag as PluginInfo;
            if (plugin == null) return;
            if (plugin.Enabled == e.Item.Checked) return;

            try
            {
                PluginManager.SetEnabled(plugin, e.Item.Checked);
                _main.Log((e.Item.Checked ? "Включён" : "Отключён") + " плагин: " + plugin.RelativePath);
                _main.SetStatus(e.Item.Checked ? "Плагин HUD включён." : "Плагин HUD отключён.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Плагин", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            RefreshList();
        }

        private void ImportPlugins()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Импорт плагинов HUD";
                dlg.Filter = "C# плагины|*.cs|Все файлы|*.*";
                dlg.Multiselect = true;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    foreach (string file in dlg.FileNames)
                    {
                        string dest = PluginManager.Import(file);
                        _main.Log("Импортирован плагин: " + dest);
                    }
                    RefreshList();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Импорт", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OpenSelected()
        {
            if (_selected == null) return;
            try { PluginManager.OpenInEditor(_selected); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Открыть", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void SaveNotes()
        {
            if (_selected == null || _loadingDetails) return;
            _notesMap[_selected.RelativePath] = _notes.Text;
            PluginManager.SaveNotes(_notesMap);
            _main.SetStatus("Заметка сохранена.");
        }

        private void SaveSettings()
        {
            if (_selected == null) return;
            try
            {
                PluginManager.SaveSettingsText(_selected, _settings.Text);
                _main.SetStatus("Локальные настройки сохранены.");
                _main.Log("Настройки плагина сохранены: " + _selected.RelativePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "JSON", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ReloadSettings()
        {
            if (_selected == null) return;
            _settings.Text = PluginManager.LoadSettingsText(_selected);
        }
    }
}
