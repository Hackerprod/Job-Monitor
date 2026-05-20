using JobMonitor.Agent.Core.Native;

namespace JobMonitor.Agent.Core.Detectors;

public class IdleDetector
{
    private readonly TimeSpan _idleThreshold;

    public IdleDetector(TimeSpan idleThreshold)
    {
        _idleThreshold = idleThreshold;
    }

    public IdleReading Sample(bool paused)
    {
        if (paused) return new IdleReading(false, 0);
        var idleSeconds = GetIdleSeconds();
        var isIdle = idleSeconds >= _idleThreshold.TotalSeconds;
        return new IdleReading(isIdle, idleSeconds);
    }

    private static int GetIdleSeconds()
    {
        var lii = new NativeMethods.LASTINPUTINFO
        {
            cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.LASTINPUTINFO>()
        };
        if (!NativeMethods.GetLastInputInfo(ref lii)) return 0;

        var tick = NativeMethods.GetTickCount();
        var diffMs = unchecked(tick - lii.dwTime);
        return (int)(diffMs / 1000);
    }
}

public sealed record IdleReading(bool IsIdle, int IdleSeconds);
