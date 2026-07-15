using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace FmatschSecureMailbox
{
    /// <summary>
    /// Durchsucht das Windows-Laufwerk im Hintergrund nach .ost-Dateien.
    /// Der Standard-Outlook-Ordner wird zuerst geprüft, Treffer erscheinen sofort.
    /// </summary>
    class OstSearchForm : Form
    {
        public string SelectedPath;

        private ListView _list;
        private Label _lblStatus;
        private Button _btnOk;
        private Button _btnClose;
        private Thread _searchThread;
        private volatile bool _stop;
        private int _lastStatusTick;
        private readonly HashSet<string> _found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public OstSearchForm(Icon icon)
        {
            this.Text = "OST-Dateien suchen";
            this.Icon = icon;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.ClientSize = new Size(640, 400);
            this.Font = new Font("Segoe UI", 9f);

            Label lblInfo = new Label();
            lblInfo.Text = "Gefundene Outlook-Datendateien (Doppelklick zum Übernehmen):";
            lblInfo.Location = new Point(14, 12);
            lblInfo.AutoSize = true;
            this.Controls.Add(lblInfo);

            _list = new ListView();
            _list.Location = new Point(16, 36);
            _list.Size = new Size(608, 280);
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.MultiSelect = false;
            _list.HideSelection = false;
            _list.Columns.Add("Datei", 380);
            _list.Columns.Add("Größe", 90, HorizontalAlignment.Right);
            _list.Columns.Add("Geändert", 115);
            _list.SelectedIndexChanged += delegate { _btnOk.Enabled = _list.SelectedItems.Count > 0; };
            _list.DoubleClick += delegate { Accept(); };
            this.Controls.Add(_list);

            _lblStatus = new Label();
            _lblStatus.Location = new Point(14, 326);
            _lblStatus.Size = new Size(610, 20);
            _lblStatus.Text = "Suche läuft…";
            _lblStatus.ForeColor = Color.Gray;
            this.Controls.Add(_lblStatus);

            _btnOk = new Button();
            _btnOk.Text = "Übernehmen";
            _btnOk.Location = new Point(408, 356);
            _btnOk.Size = new Size(110, 30);
            _btnOk.Enabled = false;
            _btnOk.Click += delegate { Accept(); };
            this.Controls.Add(_btnOk);

            _btnClose = new Button();
            _btnClose.Text = "Abbrechen";
            _btnClose.Location = new Point(524, 356);
            _btnClose.Size = new Size(100, 30);
            _btnClose.Click += delegate { this.DialogResult = DialogResult.Cancel; this.Close(); };
            this.Controls.Add(_btnClose);

            this.AcceptButton = _btnOk;
            this.CancelButton = _btnClose;

            this.Shown += delegate { StartSearch(); };
            this.FormClosing += delegate { _stop = true; };
        }

        private void Accept()
        {
            if (_list.SelectedItems.Count == 0) return;
            SelectedPath = _list.SelectedItems[0].Text;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void StartSearch()
        {
            _searchThread = new Thread(delegate()
            {
                try
                {
                    // 1) Standardordner von Outlook zuerst - hier liegt die OST fast immer.
                    string outlookDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        @"Microsoft\Outlook");
                    if (Directory.Exists(outlookDir))
                        Walk(outlookDir);

                    // 2) Danach das gesamte Windows-Laufwerk (ohne Systemordner).
                    string root = Path.GetPathRoot(Environment.SystemDirectory); // z. B. C:\
                    Walk(root);

                    UiDone();
                }
                catch { UiDone(); }
            });
            _searchThread.IsBackground = true;
            _searchThread.Start();
        }

        private static readonly string[] SkipRootFolders = new string[]
        {
            "windows", "program files", "program files (x86)",
            "$recycle.bin", "system volume information", "programdata", "recovery", "$windows.~bt"
        };

        private void Walk(string root)
        {
            string rootFull;
            try { rootFull = Path.GetFullPath(root); } catch { return; }

            Stack<string> dirs = new Stack<string>();
            dirs.Push(rootFull);
            bool isDriveRoot = rootFull.Length <= 3; // "C:\"

            while (dirs.Count > 0 && !_stop)
            {
                string dir = dirs.Pop();

                try
                {
                    DirectoryInfo di = new DirectoryInfo(dir);
                    // Verknüpfungen/Junctions überspringen (sonst Endlosschleifen, z. B. in Benutzerprofilen)
                    if ((di.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                }
                catch { continue; }

                UiStatus(dir);

                string[] files = null;
                try { files = Directory.GetFiles(dir, "*.ost"); }
                catch { }
                if (files != null)
                {
                    foreach (string f in files)
                    {
                        if (_found.Add(f)) UiAddResult(f);
                    }
                }

                string[] subs = null;
                try { subs = Directory.GetDirectories(dir); }
                catch { }
                if (subs == null) continue;

                foreach (string s in subs)
                {
                    if (isDriveRoot && string.Equals(Path.GetDirectoryName(s), rootFull, StringComparison.OrdinalIgnoreCase))
                    {
                        string name = Path.GetFileName(s).ToLowerInvariant();
                        bool skip = false;
                        foreach (string sk in SkipRootFolders)
                        {
                            if (name == sk) { skip = true; break; }
                        }
                        if (skip) continue;
                    }
                    dirs.Push(s);
                }
            }
        }

        private void UiAddResult(string path)
        {
            string size = "";
            string modified = "";
            try
            {
                FileInfo fi = new FileInfo(path);
                size = BackupEngine.FormatSize(fi.Length);
                modified = fi.LastWriteTime.ToString("dd.MM.yyyy HH:mm");
            }
            catch { }

            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    ListViewItem item = new ListViewItem(path);
                    item.SubItems.Add(size);
                    item.SubItems.Add(modified);
                    _list.Items.Add(item);
                    if (_list.Items.Count == 1)
                    {
                        item.Selected = true; // ersten Treffer vorauswählen
                        _btnOk.Enabled = true;
                    }
                });
            }
            catch { }
        }

        private void UiStatus(string currentDir)
        {
            int tick = Environment.TickCount;
            if (tick - _lastStatusTick < 250) return; // Anzeige drosseln
            _lastStatusTick = tick;
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    string text = currentDir;
                    if (text.Length > 80) text = text.Substring(0, 77) + "…";
                    _lblStatus.Text = "Suche läuft… (" + _list.Items.Count + " gefunden)  " + text;
                });
            }
            catch { }
        }

        private void UiDone()
        {
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    _lblStatus.Text = _stop
                        ? "Suche abgebrochen."
                        : "Suche abgeschlossen – " + _list.Items.Count + " Datei(en) gefunden.";
                    _lblStatus.ForeColor = Color.FromArgb(0, 100, 0);
                });
            }
            catch { }
        }
    }
}
