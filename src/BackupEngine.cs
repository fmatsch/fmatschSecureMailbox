using System;
using System.IO;

namespace FmatschSecureMailbox
{
    static class BackupEngine
    {
        /// <summary>Prüft, ob die Datei aktuell von einem anderen Programm (z. B. Outlook) verwendet wird.</summary>
        public static bool IsFileLocked(string path)
        {
            try
            {
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)) { }
                return false;
            }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }

        /// <summary>
        /// Kopiert die OST-Datei ins Zielverzeichnis (vorhandene Datei wird überschrieben).
        /// Kopiert zuerst in eine .tmp-Datei, damit im Ziel nie eine halbe Sicherung liegt.
        /// </summary>
        public static void RunBackup(Settings settings, Action<int> progress)
        {
            string source = settings.OstPath;
            string targetDir = settings.TargetDir;

            if (!File.Exists(source))
                throw new FileNotFoundException("Die Quelldatei wurde nicht gefunden: " + source);
            if (!Directory.Exists(targetDir))
                throw new DirectoryNotFoundException("Das Zielverzeichnis wurde nicht gefunden: " + targetDir);

            string fileName = Path.GetFileName(source);
            string target = Path.Combine(targetDir, fileName);
            string temp = target + ".fmsm_tmp";

            long sourceTicks = File.GetLastWriteTimeUtc(source).Ticks;

            Settings.Log("Sicherung gestartet: " + source + "  ->  " + target);

            try
            {
                CopyWithProgress(source, temp, progress);
                if (File.Exists(target)) File.Delete(target);
                File.Move(temp, target);
            }
            catch
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                throw;
            }

            settings.LastBackupSourceTicks = sourceTicks;
            settings.LastBackupInfo = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
            settings.Save();
            Settings.Log("Sicherung erfolgreich abgeschlossen (" + FormatSize(new FileInfo(target).Length) + ").");
        }

        private static void CopyWithProgress(string source, string destination, Action<int> progress)
        {
            const int BUF = 4 * 1024 * 1024;
            using (FileStream input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (FileStream output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] buffer = new byte[BUF];
                long total = input.Length;
                long done = 0;
                int read;
                int lastPct = -1;
                while ((read = input.Read(buffer, 0, BUF)) > 0)
                {
                    output.Write(buffer, 0, read);
                    done += read;
                    int pct = (total > 0) ? (int)(done * 100L / total) : 100;
                    if (pct != lastPct && progress != null)
                    {
                        progress(pct);
                        lastPct = pct;
                    }
                }
            }
            File.SetLastWriteTimeUtc(destination, File.GetLastWriteTimeUtc(source));
        }

        public static string FormatSize(long bytes)
        {
            if (bytes >= 1073741824L) return (bytes / 1073741824.0).ToString("0.0") + " GB";
            if (bytes >= 1048576L) return (bytes / 1048576.0).ToString("0.0") + " MB";
            if (bytes >= 1024L) return (bytes / 1024.0).ToString("0.0") + " KB";
            return bytes + " Bytes";
        }
    }
}
