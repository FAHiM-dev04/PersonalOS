using System.Diagnostics;
using System.Runtime.InteropServices;
using PersonalOS.Application.Abstractions.Services;

namespace PersonalOS.Infrastructure.Services;

/// <summary>
/// Privacy-preserving Windows activity observer: checks only system idle duration and foreground process name.
/// Never captures keystrokes, window titles, passwords, or screenshots, and never transmits data externally.
/// </summary>
public sealed class ActivityObserverService : IActivityObserverService
{
    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    public ActivityObservationSnapshot CaptureSnapshot(TimeSpan idleThreshold)
    {
        var idleDuration = GetSystemIdleDuration();
        var isIdle = idleDuration >= idleThreshold;
        var processName = isIdle ? null : TryGetForegroundProcessName();
        return new ActivityObservationSnapshot(isIdle, idleDuration, processName);
    }

    private static TimeSpan GetSystemIdleDuration()
    {
        if (!OperatingSystem.IsWindows()) return TimeSpan.Zero;

        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref info))
        {
            return TimeSpan.Zero;
        }

        uint tickCount = unchecked((uint)Environment.TickCount);
        uint elapsedMs = unchecked(tickCount - info.dwTime);
        return TimeSpan.FromMilliseconds(elapsedMs);
    }

    private static string? TryGetForegroundProcessName()
    {
        if (!OperatingSystem.IsWindows()) return null;

        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return null;

            _ = GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0) return null;

            using var proc = Process.GetProcessById((int)pid);
            return proc.ProcessName;
        }
        catch
        {
            return null;
        }
    }
}
