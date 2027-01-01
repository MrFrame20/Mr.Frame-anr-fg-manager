using System;
using System.Threading;
using System.Windows.Forms;

namespace AnrFgManager
{
    static class Program
    {
        private static Mutex instanceMutex;
        public static bool StartInTray;

        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool wait = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "/wait", StringComparison.OrdinalIgnoreCase)) wait = true;
                    if (string.Equals(args[i], "/tray", StringComparison.OrdinalIgnoreCase)) StartInTray = true;
                }
            }

            if (args != null && args.Length > 0 && string.Equals(args[0], "/uninstall", StringComparison.OrdinalIgnoreCase))
            {
                try { Uninstaller.Run(); }
                catch (Exception ex)
                {
                    MessageBox.Show("Erro ao desinstalar:\n\n" + ex.Message, "ANR FG Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return;
            }

            // uma instancia so: se o programa ja estiver rodando (ex.: na bandeja), apenas traz a janela de volta
            bool created;
            instanceMutex = new Mutex(true, @"Local\ANRFGManager.SingleInstance", out created);
            if (!created)
            {
                if (wait)
                {
                    // reabertura depois de uma atualizacao: espera a instancia antiga terminar
                    try { created = instanceMutex.WaitOne(20000); }
                    catch (AbandonedMutexException) { created = true; }
                }
                if (!created)
                {
                    try
                    {
                        EventWaitHandle ev = EventWaitHandle.OpenExisting(@"Local\ANRFGManager.Show");
                        ev.Set();
                    }
                    catch { }
                    return;
                }
            }

            AppUpdater.CleanupOldInBackground();
            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Ocorreu um erro inesperado no ANR FG Manager:\n\n" + ex.Message,
                    "ANR FG Manager",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
            finally
            {
                try { instanceMutex.ReleaseMutex(); } catch { }
            }
        }
    }
}
