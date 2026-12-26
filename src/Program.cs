using System;
using System.Threading;
using System.Windows.Forms;

namespace PowerTimer
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            bool dryRun = false;
            string traceFile = null;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (arg == "--dry-run")
                {
                    dryRun = true;
                }
                else if (arg == "--trace" && i + 1 < args.Length)
                {
                    traceFile = args[++i];
                }
                else if (arg == "--help" || arg == "-h" || arg == "/?")
                {
                    MessageBox.Show(
                        "PowerTimer · 电源定时助手\n\n用法：PowerTimer.exe [--dry-run] [--trace <文件>]\n\n" +
                        "  --dry-run      演练模式：只记录计划执行的操作，不关机、不睡眠、不休眠。\n" +
                        "  --trace <文件> 演练模式下把记录写入指定文件（默认写入系统临时目录）。",
                        "PowerTimer 帮助", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Ui.Initialize();

            PowerActions.DryRun = dryRun;
            PowerActions.TraceFile = traceFile;

            string suffix = dryRun ? ".DryRun" : string.Empty;
            string mutexName = "Local\\PowerTimer.SingleInstance" + suffix;
            string eventName = "Local\\PowerTimer.ShowWindow" + suffix;

            bool createdNew;
            using (Mutex mutex = new Mutex(true, mutexName, out createdNew))
            using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, eventName))
            {
                if (!createdNew)
                {
                    // Another instance owns the tray icon: ask it to bring its window forward.
                    try { showEvent.Set(); } catch { }
                    return 0;
                }

                MainForm form = new MainForm();
                Thread listener = new Thread(delegate()
                {
                    while (true)
                    {
                        try
                        {
                            showEvent.WaitOne();
                            if (form.IsDisposed) break;
                            form.BeginInvoke((MethodInvoker)delegate { form.ShowMain(); });
                        }
                        catch
                        {
                            break;
                        }
                    }
                });
                listener.IsBackground = true;
                listener.Start();

                Application.Run(form);
            }
            return 0;
        }
    }
}
