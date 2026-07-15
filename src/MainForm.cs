using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FmatschSecureMailbox
{
    class MainForm : Form
    {
        private const int WM_QUERYENDSESSION = 0x0011;
        private const int WM_ENDSESSION = 0x0016;
        private const string RUN_KEY = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RUN_VALUE = "fmatschSecureMailbox";

        private readonly Settings _settings;
        private readonly bool _startMinimized;
        private bool _allowVisible;
        private bool _exiting;
        private bool _blockReasonSet;
        private bool _balloonShown;
        private Thread _backupThread;

        private TextBox _tbOst;
        private TextBox _tbTarget;
        private CheckBox _cbAutostart;
        private Button _btnBackupNow;
        private ProgressBar _progress;
        private Label _lblStatus;
        private Label _lblLast;
        private NotifyIcon _tray;
        private System.Windows.Forms.Timer _autoTimer;
        private Icon _appIcon;

        public MainForm(bool startMinimized)
        {
            _settings = Settings.Load();
            _startMinimized = startMinimized;
            _allowVisible = !startMinimized;

            _appIcon = CreateAppIcon();
            BuildUi();
            BuildTray();

            // Fensterhandle sofort erzeugen, damit WM_QUERYENDSESSION/WM_ENDSESSION
            // auch ankommen, wenn das Fenster nie sichtbar war (Start im Infobereich).
            IntPtr forceHandle = this.Handle;

            _autoTimer = new System.Windows.Forms.Timer();
            _autoTimer.Interval = 120000; // alle 2 Minuten prüfen
            _autoTimer.Tick += delegate { TryAutoBackup(); };
            _autoTimer.Start();

            // Kurz nach dem Start einmal prüfen (z. B. falls Outlook gerade nicht läuft)
            System.Windows.Forms.Timer startupCheck = new System.Windows.Forms.Timer();
            startupCheck.Interval = 15000;
            startupCheck.Tick += delegate
            {
                startupCheck.Stop();
                startupCheck.Dispose();
                TryAutoBackup();
            };
            startupCheck.Start();

            UpdateLastBackupLabel();
            SetStatus("Bereit.");
        }

        // ------------------------------------------------------------------ UI

        private void BuildUi()
        {
            this.Text = "fmatschSecureMailbox";
            this.Icon = _appIcon;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(540, 352);
            this.Font = new Font("Segoe UI", 9f);

            Label lblOst = new Label();
            lblOst.Text = "Outlook-Datendatei (.ost):";
            lblOst.Location = new Point(14, 15);
            lblOst.AutoSize = true;
            this.Controls.Add(lblOst);

            _tbOst = new TextBox();
            _tbOst.Location = new Point(16, 37);
            _tbOst.Size = new Size(396, 25);
            _tbOst.Text = _settings.OstPath;
            _tbOst.Leave += delegate { _settings.OstPath = _tbOst.Text.Trim(); _settings.Save(); };
            this.Controls.Add(_tbOst);

            Button btnOst = new Button();
            btnOst.Text = "Durchsuchen…";
            btnOst.Location = new Point(420, 35);
            btnOst.Size = new Size(104, 27);
            btnOst.Click += delegate { PickOstFile(); };
            this.Controls.Add(btnOst);

            Button btnSearch = new Button();
            btnSearch.Text = "OST-Dateien automatisch suchen…";
            btnSearch.Location = new Point(16, 68);
            btnSearch.Size = new Size(220, 27);
            btnSearch.Click += delegate { SearchOstFiles(); };
            this.Controls.Add(btnSearch);

            Label lblTarget = new Label();
            lblTarget.Text = "Zielverzeichnis der Sicherung:";
            lblTarget.Location = new Point(14, 106);
            lblTarget.AutoSize = true;
            this.Controls.Add(lblTarget);

            _tbTarget = new TextBox();
            _tbTarget.Location = new Point(16, 128);
            _tbTarget.Size = new Size(396, 25);
            _tbTarget.Text = _settings.TargetDir;
            _tbTarget.Leave += delegate { _settings.TargetDir = _tbTarget.Text.Trim(); _settings.Save(); };
            this.Controls.Add(_tbTarget);

            Button btnTarget = new Button();
            btnTarget.Text = "Auswählen…";
            btnTarget.Location = new Point(420, 126);
            btnTarget.Size = new Size(104, 27);
            btnTarget.Click += delegate { PickTargetDir(); };
            this.Controls.Add(btnTarget);

            _cbAutostart = new CheckBox();
            _cbAutostart.Text = "Mit Windows starten (empfohlen)";
            _cbAutostart.Location = new Point(16, 166);
            _cbAutostart.AutoSize = true;
            _cbAutostart.Checked = IsAutostartEnabled();
            _cbAutostart.CheckedChanged += delegate { SetAutostart(_cbAutostart.Checked); };
            this.Controls.Add(_cbAutostart);

            _btnBackupNow = new Button();
            _btnBackupNow.Text = "Jetzt sichern";
            _btnBackupNow.Location = new Point(16, 198);
            _btnBackupNow.Size = new Size(120, 32);
            _btnBackupNow.Click += delegate { ManualBackup(); };
            this.Controls.Add(_btnBackupNow);

            _progress = new ProgressBar();
            _progress.Location = new Point(150, 202);
            _progress.Size = new Size(374, 24);
            this.Controls.Add(_progress);

            _lblStatus = new Label();
            _lblStatus.Location = new Point(14, 242);
            _lblStatus.Size = new Size(510, 20);
            _lblStatus.Text = "";
            this.Controls.Add(_lblStatus);

            _lblLast = new Label();
            _lblLast.Location = new Point(14, 264);
            _lblLast.Size = new Size(510, 20);
            _lblLast.ForeColor = Color.FromArgb(0, 100, 0);
            this.Controls.Add(_lblLast);

            Label lblHint = new Label();
            lblHint.Location = new Point(14, 290);
            lblHint.Size = new Size(510, 50);
            lblHint.ForeColor = Color.Gray;
            lblHint.Text = "Die Sicherung erfolgt automatisch, sobald die Datei nicht in Verwendung ist – " +
                           "spätestens beim Herunterfahren. Das Herunterfahren wird dabei verzögert, " +
                           "bis die Kopie abgeschlossen ist. Schließen (X) minimiert in den Infobereich.";
            this.Controls.Add(lblHint);
        }

        private void BuildTray()
        {
            _tray = new NotifyIcon();
            _tray.Icon = _appIcon;
            _tray.Text = "fmatschSecureMailbox";
            _tray.Visible = true;
            _tray.DoubleClick += delegate { ShowWindow(); };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Öffnen", null, delegate { ShowWindow(); });
            menu.Items.Add("Jetzt sichern", null, delegate { ShowWindow(); ManualBackup(); });
            menu.Items.Add("Protokoll anzeigen", null, delegate { OpenLog(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Beenden", null, delegate { ExitApp(); });
            _tray.ContextMenuStrip = menu;
        }

        protected override void SetVisibleCore(bool value)
        {
            base.SetVisibleCore(_allowVisible && value);
        }

        private void ShowWindow()
        {
            _allowVisible = true;
            this.Show();
            this.WindowState = FormWindowState.Normal;
            this.Activate();
        }

        private void ExitApp()
        {
            _exiting = true;
            _tray.Visible = false;
            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
                if (!_balloonShown)
                {
                    _balloonShown = true;
                    _tray.ShowBalloonTip(3000, "fmatschSecureMailbox",
                        "Die App läuft im Hintergrund weiter und sichert Ihre OST-Datei automatisch.",
                        ToolTipIcon.Info);
                }
                return;
            }
            base.OnFormClosing(e);
        }

        // ------------------------------------------------------- Datei-Auswahl

        private void PickOstFile()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Outlook-Datendatei auswählen";
                dlg.Filter = "Outlook-Datendateien (*.ost)|*.ost|Alle Dateien (*.*)|*.*";
                string defaultDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Microsoft\Outlook");
                if (!string.IsNullOrEmpty(_settings.OstPath) && File.Exists(_settings.OstPath))
                    dlg.InitialDirectory = Path.GetDirectoryName(_settings.OstPath);
                else if (Directory.Exists(defaultDir))
                    dlg.InitialDirectory = defaultDir;

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _tbOst.Text = dlg.FileName;
                    _settings.OstPath = dlg.FileName;
                    _settings.Save();
                }
            }
        }

        private void SearchOstFiles()
        {
            using (OstSearchForm dlg = new OstSearchForm(_appIcon))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                {
                    _tbOst.Text = dlg.SelectedPath;
                    _settings.OstPath = dlg.SelectedPath;
                    _settings.Save();
                }
            }
        }

        private void PickTargetDir()
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Zielverzeichnis für die Sicherung auswählen";
                if (!string.IsNullOrEmpty(_settings.TargetDir) && Directory.Exists(_settings.TargetDir))
                    dlg.SelectedPath = _settings.TargetDir;

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _tbTarget.Text = dlg.SelectedPath;
                    _settings.TargetDir = dlg.SelectedPath;
                    _settings.Save();
                }
            }
        }

        // ------------------------------------------------------------ Autostart

        private static string AutostartCommand()
        {
            return "\"" + Application.ExecutablePath + "\" --minimized";
        }

        private static bool IsAutostartEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RUN_KEY, false))
            {
                if (key == null) return false;
                object val = key.GetValue(RUN_VALUE);
                return val != null && string.Equals(val.ToString(), AutostartCommand(), StringComparison.OrdinalIgnoreCase);
            }
        }

        private void SetAutostart(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RUN_KEY))
                {
                    if (enable) key.SetValue(RUN_VALUE, AutostartCommand());
                    else if (key.GetValue(RUN_VALUE) != null) key.DeleteValue(RUN_VALUE);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Autostart konnte nicht geändert werden:\n" + ex.Message,
                    "fmatschSecureMailbox", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ------------------------------------------------------------ Sicherung

        private bool SettingsValid(out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(_settings.OstPath) || !File.Exists(_settings.OstPath))
            {
                error = "Bitte zuerst eine vorhandene OST-Datei auswählen.";
                return false;
            }
            if (string.IsNullOrEmpty(_settings.TargetDir) || !Directory.Exists(_settings.TargetDir))
            {
                error = "Bitte zuerst ein vorhandenes Zielverzeichnis auswählen.";
                return false;
            }
            string targetFile = Path.Combine(_settings.TargetDir, Path.GetFileName(_settings.OstPath));
            if (string.Equals(Path.GetFullPath(targetFile), Path.GetFullPath(_settings.OstPath), StringComparison.OrdinalIgnoreCase))
            {
                error = "Das Zielverzeichnis darf nicht der Ordner der Quelldatei sein.";
                return false;
            }
            return true;
        }

        /// <summary>Sicherung nötig? (Quelle seit letzter Sicherung geändert oder Ziel fehlt)</summary>
        private bool IsBackupPending()
        {
            string err;
            if (!SettingsValid(out err)) return false;
            string target = Path.Combine(_settings.TargetDir, Path.GetFileName(_settings.OstPath));
            if (!File.Exists(target)) return true;
            return File.GetLastWriteTimeUtc(_settings.OstPath).Ticks != _settings.LastBackupSourceTicks;
        }

        private bool BackupRunning
        {
            get { Thread t = _backupThread; return t != null && t.IsAlive; }
        }

        private void TryAutoBackup()
        {
            if (BackupRunning) return;
            if (!IsBackupPending()) return;
            if (BackupEngine.IsFileLocked(_settings.OstPath)) return; // Outlook läuft noch
            StartBackupThread(false);
        }

        private void ManualBackup()
        {
            string err;
            if (!SettingsValid(out err))
            {
                MessageBox.Show(this, err, "fmatschSecureMailbox", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (BackupRunning)
            {
                MessageBox.Show(this, "Es läuft bereits eine Sicherung.", "fmatschSecureMailbox",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (BackupEngine.IsFileLocked(_settings.OstPath))
            {
                DialogResult r = MessageBox.Show(this,
                    "Die Datei ist gerade in Verwendung (vermutlich läuft Outlook).\n\n" +
                    "Soll Outlook geschlossen und danach gesichert werden?",
                    "fmatschSecureMailbox", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;
                StartBackupThread(true);
                return;
            }
            StartBackupThread(false);
        }

        private void StartBackupThread(bool closeOutlookFirst)
        {
            _backupThread = new Thread(delegate()
            {
                try
                {
                    if (closeOutlookFirst)
                    {
                        UiStatus("Outlook wird geschlossen…");
                        CloseOutlookAndWait(60);
                        if (BackupEngine.IsFileLocked(_settings.OstPath))
                        {
                            UiStatus("Sicherung abgebrochen: Die Datei ist weiterhin in Verwendung.");
                            Settings.Log("Sicherung abgebrochen: Datei weiterhin in Verwendung (Outlook ließ sich nicht schließen).");
                            return;
                        }
                    }
                    UiStatus("Sicherung läuft…");
                    BackupEngine.RunBackup(_settings, delegate(int pct) { UiProgress(pct); });
                    UiProgress(100);
                    UiStatus("Sicherung erfolgreich abgeschlossen.");
                    UiUpdateLastBackup();
                }
                catch (Exception ex)
                {
                    Settings.Log("FEHLER bei der Sicherung: " + ex.Message);
                    UiStatus("Fehler bei der Sicherung: " + ex.Message);
                }
            });
            _backupThread.IsBackground = true;
            _backupThread.Start();
        }

        private static void CloseOutlookAndWait(int timeoutSeconds)
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("OUTLOOK");
                foreach (Process p in procs)
                {
                    try { p.CloseMainWindow(); } catch { }
                }
                DateTime deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
                foreach (Process p in procs)
                {
                    int remaining = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                    if (remaining > 0) { try { p.WaitForExit(remaining); } catch { } }
                    p.Dispose();
                }
            }
            catch { }
        }

        // Thread-sichere UI-Helfer
        private void UiStatus(string text)
        {
            try { this.BeginInvoke((MethodInvoker)delegate { SetStatus(text); }); }
            catch { }
        }

        private void UiProgress(int pct)
        {
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (pct >= 0 && pct <= 100) _progress.Value = pct;
                });
            }
            catch { }
        }

        private void UiUpdateLastBackup()
        {
            try { this.BeginInvoke((MethodInvoker)delegate { UpdateLastBackupLabel(); }); }
            catch { }
        }

        private void SetStatus(string text)
        {
            _lblStatus.Text = "Status: " + text;
        }

        private void UpdateLastBackupLabel()
        {
            _lblLast.Text = string.IsNullOrEmpty(_settings.LastBackupInfo)
                ? "Letzte Sicherung: noch keine"
                : "Letzte Sicherung: " + _settings.LastBackupInfo;
        }

        private void OpenLog()
        {
            try
            {
                if (!File.Exists(Settings.LogFile)) Settings.Log("Protokoll angelegt.");
                Process.Start("notepad.exe", "\"" + Settings.LogFile + "\"");
            }
            catch { }
        }

        // --------------------------------------------- Herunterfahren / Abmelden

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_QUERYENDSESSION)
            {
                // Herunterfahren ankündigen lassen; falls eine Sicherung nötig ist,
                // Blockierungsgrund setzen, damit Windows auf uns wartet.
                if ((IsBackupPending() || BackupRunning) && !_blockReasonSet)
                {
                    _blockReasonSet = NativeMethods.ShutdownBlockReasonCreate(this.Handle,
                        "Die Outlook-Datendatei wird gesichert. Bitte warten…");
                }
                m.Result = (IntPtr)1; // Herunterfahren erlauben
                return;
            }

            if (m.Msg == WM_ENDSESSION)
            {
                if (m.WParam != IntPtr.Zero)
                {
                    // Es wird wirklich heruntergefahren/abgemeldet. Outlook wurde dank
                    // niedriger Shutdown-Priorität bereits vor uns beendet.
                    try { RunShutdownBackup(); }
                    catch (Exception ex) { Settings.Log("FEHLER bei der Shutdown-Sicherung: " + ex.Message); }
                }
                if (_blockReasonSet)
                {
                    NativeMethods.ShutdownBlockReasonDestroy(this.Handle);
                    _blockReasonSet = false;
                }
                m.Result = IntPtr.Zero;
                return;
            }

            base.WndProc(ref m);
        }

        private void RunShutdownBackup()
        {
            // Läuft gerade eine Sicherung? Dann deren Abschluss abwarten.
            Thread t = _backupThread;
            if (t != null && t.IsAlive)
            {
                Settings.Log("Herunterfahren: warte auf laufende Sicherung…");
                t.Join(600000); // max. 10 Minuten
                return;
            }

            if (!IsBackupPending()) return;

            Settings.Log("Herunterfahren erkannt: Sicherung wird durchgeführt…");

            // Warten, bis die Datei freigegeben ist (Outlook wird gerade vom System beendet).
            DateTime deadline = DateTime.UtcNow.AddSeconds(120);
            while (BackupEngine.IsFileLocked(_settings.OstPath) && DateTime.UtcNow < deadline)
                Thread.Sleep(1000);

            if (BackupEngine.IsFileLocked(_settings.OstPath))
            {
                Settings.Log("Shutdown-Sicherung übersprungen: Datei war nach 120 s weiterhin in Verwendung.");
                return;
            }

            BackupEngine.RunBackup(_settings, null);
        }

        // ------------------------------------------------------------------ Icon

        private static Icon CreateAppIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(0, 92, 158)))
                        g.FillEllipse(b, 0, 0, 31, 31);
                    using (Pen p = new Pen(Color.White, 2f))
                    {
                        g.DrawRectangle(p, 7, 11, 18, 11);
                        g.DrawLine(p, 7, 11, 16, 19);
                        g.DrawLine(p, 25, 11, 16, 19);
                    }
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_tray != null) _tray.Dispose();
                if (_autoTimer != null) _autoTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
