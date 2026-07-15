using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace FmatschSecureMailbox
{
    class Settings
    {
        public string OstPath = "";
        public string TargetDir = "";
        public long LastBackupSourceTicks = 0;   // LastWriteTimeUtc der Quelle bei der letzten Sicherung
        public string LastBackupInfo = "";       // Anzeigetext "15.07.2026 18:32"

        private static readonly object _fileLock = new object();

        public static string AppDataDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "fmatschSecureMailbox");
            }
        }

        public static string SettingsFile { get { return Path.Combine(AppDataDir, "settings.txt"); } }
        public static string LogFile { get { return Path.Combine(AppDataDir, "protokoll.log"); } }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (File.Exists(SettingsFile))
                {
                    foreach (string line in File.ReadAllLines(SettingsFile, Encoding.UTF8))
                    {
                        int i = line.IndexOf('=');
                        if (i <= 0) continue;
                        string key = line.Substring(0, i).Trim();
                        string val = line.Substring(i + 1).Trim();
                        if (key == "OstPath") s.OstPath = val;
                        else if (key == "TargetDir") s.TargetDir = val;
                        else if (key == "LastBackupSourceTicks")
                        {
                            long t;
                            if (long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out t))
                                s.LastBackupSourceTicks = t;
                        }
                        else if (key == "LastBackupInfo") s.LastBackupInfo = val;
                    }
                }
            }
            catch { /* defekte Datei -> Standardwerte */ }
            return s;
        }

        public void Save()
        {
            lock (_fileLock)
            {
                Directory.CreateDirectory(AppDataDir);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("OstPath=" + OstPath);
                sb.AppendLine("TargetDir=" + TargetDir);
                sb.AppendLine("LastBackupSourceTicks=" + LastBackupSourceTicks.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("LastBackupInfo=" + LastBackupInfo);
                File.WriteAllText(SettingsFile, sb.ToString(), Encoding.UTF8);
            }
        }

        public static void Log(string message)
        {
            lock (_fileLock)
            {
                try
                {
                    Directory.CreateDirectory(AppDataDir);
                    File.AppendAllText(LogFile,
                        DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss") + "  " + message + Environment.NewLine,
                        Encoding.UTF8);
                }
                catch { }
            }
        }
    }
}
