using System.Diagnostics;
using System.Text;
using JobMonitor.Agent.Core.Native;

namespace JobMonitor.Agent.Core.Detectors;

public class ForegroundWindowTracker
{
    public ForegroundWindow? Sample()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;

        var title = ReadWindowTitle(hwnd);
        var process = ReadProcessName(hwnd);
        if (string.IsNullOrWhiteSpace(process)) return null;
        return new ForegroundWindow(process, title);
    }

    private static string ReadWindowTitle(IntPtr hwnd)
    {
        var len = NativeMethods.GetWindowTextLengthW(hwnd);
        if (len <= 0) return "";
        var sb = new StringBuilder(len + 1);
        NativeMethods.GetWindowTextW(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static string ReadProcessName(IntPtr hwnd)
    {
        try
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0) return "";
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName;
        }
        catch
        {
            return "";
        }
    }
}

public sealed record ForegroundWindow(string ProcessName, string WindowTitle);
