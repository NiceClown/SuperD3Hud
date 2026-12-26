using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// Установщик SuperD3Hud.
//
// Внутри программы лежит один архив со всеми файлами лаунчера: сам
// SuperD3Hud.exe, библиотеки плагинов TurboHUD, компилятор Roslyn (он нужен,
// чтобы плагины .cs собирались прямо на компьютере пользователя), примеры
// плагинов и настройки по умолчанию.
//
// Установщик распаковывает архив в ту папку, где лежит сам, и запускает
// лаунчер. Никаких путей вне этой папки программа не использует, поэтому
// папку можно скопировать на любой компьютер и запустить установщик оттуда.
static class SetupInfo
{
    public const string PayloadResource = "SuperD3Hud.Setup.payload.zip";
    public const string LauncherName = "SuperD3Hud.exe";
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        bool launch = true, quiet = false;
        string target = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--no-launch") launch = false;
            else if (args[i] == "--quiet") quiet = true;
            else if (args[i] == "--target" && i + 1 < args.Length && !string.IsNullOrWhiteSpace(args[i+1])) target = args[++i];
            else return 2;
        }

        string own = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        if (string.IsNullOrEmpty(own)) own = Environment.CurrentDirectory;
        if (string.IsNullOrEmpty(target)) target = own;

        if (quiet)
        {
            try { SetupWindow.Install(target, null); return 0; }
            catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        SetupWindow window = new SetupWindow(target, launch);
        Application.Run(window);
        return window.ExitCode;
    }
}

sealed class SetupWindow : Form
{
    private readonly string _target;
    private readonly bool _launch;
    private readonly Label _pathLabel;
    private readonly Label _statusLabel;
    private readonly ProgressBar _progress;
    private readonly Button _startButton;
    private readonly CheckBox _launchCheck;
    private int _exitCode = 1;

    public int ExitCode { get { return _exitCode; } }

    public SetupWindow(string target, bool launch)
    {
        _target = target;
        _launch = launch;

        Text = "Установка SuperD3Hud " + SuperD3Hud.ReleaseInfo.Version;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(520, 210);
        MaximizeBox = false;
        MinimizeBox = false;
        Font = new Font("Segoe UI", 9f);
        BackColor = Color.FromArgb(28, 30, 34);
        ForeColor = Color.WhiteSmoke;

        Label title = new Label();
        title.Text = "SuperD3Hud " + SuperD3Hud.ReleaseInfo.Version + " — установка";
        title.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        title.AutoSize = true;
        title.Location = new Point(18, 16);
        title.ForeColor = Color.White;
        Controls.Add(title);

        _pathLabel = new Label();
        _pathLabel.Text = "Папка: " + target;
        _pathLabel.AutoSize = false;
        _pathLabel.AutoEllipsis = true;
        _pathLabel.Location = new Point(18, 52);
        _pathLabel.Size = new Size(484, 20);
        _pathLabel.ForeColor = Color.FromArgb(185, 190, 200);
        Controls.Add(_pathLabel);

        _progress = new ProgressBar();
        _progress.Location = new Point(18, 84);
        _progress.Size = new Size(484, 18);
        _progress.Minimum = 0;
        _progress.Maximum = 100;
        Controls.Add(_progress);

        _statusLabel = new Label();
        _statusLabel.Text = "Подготовка...";
        _statusLabel.AutoSize = false;
        _statusLabel.Location = new Point(18, 110);
        _statusLabel.Size = new Size(484, 40);
        _statusLabel.ForeColor = Color.FromArgb(210, 215, 225);
        Controls.Add(_statusLabel);

        _launchCheck = new CheckBox();
        _launchCheck.Text = "Запустить лаунчер после установки";
        _launchCheck.Checked = launch;
        _launchCheck.Location = new Point(18, 155);
        _launchCheck.AutoSize = true;
        _launchCheck.ForeColor = Color.FromArgb(210, 215, 225);
        Controls.Add(_launchCheck);

        _startButton = new Button();
        _startButton.Text = "Готово";
        _startButton.Location = new Point(406, 152);
        _startButton.Size = new Size(96, 30);
        _startButton.Enabled = false;
        _startButton.Click += delegate { Close(); };
        Controls.Add(_startButton);

        Shown += delegate { StartWork(); };
        FormClosing += delegate(object sender, FormClosingEventArgs e)
        {
            if (!_startButton.Enabled && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
        };
    }

    private void StartWork()
    {
        Thread worker = new Thread(new ThreadStart(Extract));
        worker.IsBackground = true;
        worker.Start();
    }

    private void Extract()
    {
        try
        {
            Install(_target, SetProgress);
            SetProgress(100, "Готово. Файлы распакованы в папку установки.");
            Finish(true);
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось распаковать файлы: " + ex.Message, true);
            Finish(false);
        }
    }

    private sealed class FileUpdate
    {
        public string Path, Temporary, Backup;
        public bool Applied;
    }

    private static void ClearTemporary(string path)
    {
        try { if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path); }
        catch { }
    }

    internal static void Install(string target, Action<int, string> progress)
    {
        string root = Path.GetFullPath(target).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        List<FileUpdate> changes = new List<FileUpdate>();
        bool complete = false;
        try
        {
            // Unpack before replacing any installed files. Temporary and backup files
            // are siblings of their destination, so the final renames stay on one volume.
            using (Stream payload = OpenPayload())
            {
                if (payload == null) throw new InvalidDataException("Не найден архив с файлами.");
                using (ZipArchive zip = new ZipArchive(payload, ZipArchiveMode.Read, true))
                {
                    bool launcher = false;
                    int index = 0;
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        index++;
                        string name = entry.FullName.Replace('\\', '/');
                        if (name.Length == 0) continue;
                        string path = Path.GetFullPath(Path.Combine(root, name));
                        if (name.IndexOf(':') >= 0 || name.StartsWith("/") ||
                            !path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
                            Array.IndexOf(name.Split('/'), "..") >= 0)
                            throw new InvalidDataException("Некорректный путь в архиве.");
                        if (name.EndsWith("/")) { Directory.CreateDirectory(path); continue; }
                        if (name.Equals(SetupInfo.LauncherName, StringComparison.OrdinalIgnoreCase)) launcher = true;
                        if (name.StartsWith("config/", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
                            continue;

                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        FileUpdate change = new FileUpdate { Path = path, Temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp" };
                        changes.Add(change);
                        using (Stream input = entry.Open())
                        using (FileStream file = File.Open(change.Temporary, FileMode.CreateNew, FileAccess.Write))
                        {
                            input.CopyTo(file);
                            if (file.Length != entry.Length) throw new InvalidDataException("Архив повреждён.");
                        }
                        if (progress != null)
                            progress(index * 90 / zip.Entries.Count, "Распаковка: " + Path.GetFileName(path));
                    }
                    if (!launcher) throw new InvalidDataException("Не найден лаунчер.");
                }
            }

            if (progress != null) progress(95, "Обновление файлов…");
            foreach (FileUpdate change in changes)
            {
                if (File.Exists(change.Path))
                {
                    change.Backup = change.Temporary + ".bak";
                    File.Replace(change.Temporary, change.Path, change.Backup);
                }
                else File.Move(change.Temporary, change.Path);
                change.Applied = true;
            }
            complete = true;
        }
        finally
        {
            for (int i = changes.Count - 1; i >= 0; i--)
            {
                FileUpdate change = changes[i];
                if (complete) ClearTemporary(change.Backup);
                else if (change.Applied)
                {
                    try
                    {
                        if (change.Backup != null) File.Replace(change.Backup, change.Path, null);
                        else File.Delete(change.Path);
                    }
                    catch { /* Keep the original .bak if restoration was blocked. */ }
                }
                ClearTemporary(change.Temporary);
            }
        }
    }

    private static Stream OpenPayload()
    {
        Assembly assembly = Assembly.GetExecutingAssembly();
        Stream stream = assembly.GetManifestResourceStream(SetupInfo.PayloadResource);
        if (stream != null) return stream;
        foreach (string name in assembly.GetManifestResourceNames())
        {
            if (name.EndsWith("payload.zip", StringComparison.OrdinalIgnoreCase))
                return assembly.GetManifestResourceStream(name);
        }
        return null;
    }

    private void SetProgress(int percent, string text)
    {
        if (IsDisposed) return;
        try
        {
            if (InvokeRequired) { BeginInvoke(new Action(delegate { SetProgress(percent, text); })); return; }
            _progress.Value = Math.Max(_progress.Minimum, Math.Min(_progress.Maximum, percent));
            _statusLabel.Text = text;
        }
        catch { }
    }

    private void SetStatus(string text, bool error)
    {
        if (IsDisposed) return;
        try
        {
            if (InvokeRequired) { BeginInvoke(new Action(delegate { SetStatus(text, error); })); return; }
            _statusLabel.Text = text;
            _statusLabel.ForeColor = error ? Color.FromArgb(255, 140, 120) : Color.FromArgb(210, 215, 225);
        }
        catch { }
    }

    private void Finish(bool ok)
    {
        if (IsDisposed) return;
        try
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(delegate { Finish(ok); }));
                return;
            }

            _startButton.Enabled = true;
            _startButton.Text = "Закрыть";
            _startButton.BringToFront();

            if (!ok)
            {
                _exitCode = 1;
                return;
            }

            _exitCode = 0;
            if (_launch && _launchCheck.Checked) StartLauncher();
            else _statusLabel.Text = "Готово. Лаунчер можно запустить: " + SetupInfo.LauncherName;
        }
        catch { }
    }

    private void StartLauncher()
    {
        try
        {
            string exe = Path.Combine(_target, SetupInfo.LauncherName);
            if (!File.Exists(exe))
            {
                _statusLabel.Text = "Лаунчер не найден: " + exe;
                return;
            }
            System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(exe);
            psi.WorkingDirectory = _target;
            psi.UseShellExecute = true;
            System.Diagnostics.Process.Start(psi);
            _statusLabel.Text = "Готово. Лаунчер запущен.";
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "Готово, но запустить лаунчер не вышло: " + ex.Message;
        }
    }
}
