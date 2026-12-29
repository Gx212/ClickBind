using System;
using System.Threading;
using System.Windows.Forms;

namespace ClickBind
{
    internal static class Program
    {
        private const string MutexName = "Local\\ClickBind_SingleInstance_Mutex";
        private const string WakeEventName = "Local\\ClickBind_SingleInstance_Wake";

        [STAThread]
        private static void Main()
        {
            NativeMethods.EnableDpiAwareness();

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (EventWaitHandle existingWake = EventWaitHandle.OpenExisting(WakeEventName))
                        {
                            existingWake.Set();
                        }
                    }
                    catch
                    {
                        MessageBox.Show("ClickBind 已在运行中，请在系统托盘查看。", "ClickBind", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    return;
                }

                using (EventWaitHandle wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WakeEventName))
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new MainForm(wakeEvent));
                }
            }
        }
    }
}
