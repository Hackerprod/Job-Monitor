using System.Diagnostics;
using System.Windows.Forms;
using JobMonitor.Agent.Core;
using JobMonitor.Agent.Core.Storage;

namespace JobMonitor.Agent.Tray;

static class Program
{
    private const string MutexName = "Global\\JobMonitor.SingleInstance";

    [STAThread]
    static void Main()
    {
        using var mutex = new System.Threading.Mutex(true, MutexName, out var created);
        if (!created)
        {
            MessageBox.Show("JobMonitor ya se está ejecutando.", "JobMonitor",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();

        try
        {
            var opts = new AgentOptions();
            var cfg = LocalConfigStore.Load();

            if (string.IsNullOrWhiteSpace(cfg.DisplayName))
            {
                using var welcome = new WelcomeForm(suggestedName: Environment.UserName);
                if (welcome.ShowDialog() != DialogResult.OK) return;
                cfg.DisplayName = welcome.DisplayName;
                LocalConfigStore.Save(cfg);
            }

            Application.Run(new TrayAppContext(opts, cfg));
        }
        catch (Exception ex)
        {
            try { EventLog.WriteEntry("Application", "JobMonitor fatal: " + ex, EventLogEntryType.Error); }
            catch { }
            MessageBox.Show("Error al iniciar el agente: " + ex.Message, "JobMonitor",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
