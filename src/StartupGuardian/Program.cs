using System.Threading;
using HectorBravo.StartupGuardian.Forms;

namespace HectorBravo.StartupGuardian;

internal static class Program
{
    private static Mutex? _mutex;

    [STAThread]
    static void Main()
    {
        const string mutexName = @"Global\HectorBravo_StartupGuardian_SingleInstance";
        bool createdNew;
        try
        {
            _mutex = new Mutex(true, mutexName, out createdNew);
            if (!createdNew)
            {
                // Try to take over from a dead instance
                try
                {
                    if (_mutex.WaitOne(TimeSpan.FromSeconds(2)))
                        createdNew = true; // got abandoned mutex, we're the new owner
                }
                catch (AbandonedMutexException) { createdNew = true; }
            }
        }
        catch { createdNew = true; }

        if (!createdNew)
        {
            MessageBox.Show("Startup Guardian is already running.", "Startup Guardian", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Forms.MainForm());
        try { _mutex?.ReleaseMutex(); } catch { }
        _mutex?.Dispose();
    }
}
