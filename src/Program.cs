using System;
using System.Threading;
using System.Windows.Forms;

namespace FmatschSecureMailbox
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "fmatschSecureMailbox_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(
                        "fmatschSecureMailbox läuft bereits.\nDas Symbol befindet sich im Infobereich neben der Uhr.",
                        "fmatschSecureMailbox", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                bool startMinimized = false;
                foreach (string a in args)
                {
                    if (string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase))
                        startMinimized = true;
                }

                // Niedrige Shutdown-Priorität: Windows benachrichtigt uns beim Herunterfahren
                // erst NACH Outlook (Standard 0x280) - dann ist die OST-Datei bereits freigegeben.
                NativeMethods.SetProcessShutdownParameters(0x100, 0);

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(startMinimized));
            }
        }
    }
}
