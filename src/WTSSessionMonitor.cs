using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class WTSSessionMonitor : IDisposable
{
    const int WTS_CONNECTSTATE_CLASS = 8;
    const int WTS_CLIENT_PROTOCOL_TYPE = 16;
    const int WTS_ACTIVE = 0;
    const int WTS_RDP_PROTOCOL = 2;

    static readonly uint currentProcessId = GetCurrentProcessId();

    Timer timer;
    WTSSessionState lastKnownState = WTSSessionState.Unknown;
    WTSSessionState? lastNotifiedState;

    public event Action<WTSSessionState> StateRefreshed;

    public WTSSessionMonitor()
    {
        timer = new Timer();
        timer.Interval = Setting.WTSSession_Polling_Milliseconds;
        timer.Tick += OnTimerTick;
        timer.Start();
    }

    public void RefreshState()
    {
        WTSSessionState state = GetFreshState();
        if (state != WTSSessionState.Unknown)
        {
            lastKnownState = state;
        }

        if (lastNotifiedState == state) return;

        lastNotifiedState = state;
        Action<WTSSessionState> handler = StateRefreshed;
        if (handler != null) handler(state);
    }

    public WTSSessionState GetFreshState()
    {
        return Program.IsForceRemote() ? WTSSessionState.ActiveRemote : GetSystemState();
    }

    public bool StateHasActiveRemote(WTSSessionState state)
    {
        if (state == WTSSessionState.ActiveRemote) return true;

        if (state == WTSSessionState.Unknown)
        {
            if (lastKnownState == WTSSessionState.ActiveRemote) return true;
        }

        return false;
    }

    void OnTimerTick(object sender, EventArgs e)
    {
        RefreshState();
    }

    static uint GetCurrentProcessId()
    {
        using (Process process = Process.GetCurrentProcess()) return (uint)process.Id;
    }

    static WTSSessionState GetSystemState()
    {
        uint sessionId;
        if (!ProcessIdToSessionId(currentProcessId, out sessionId))
        {
            return WTSSessionState.Unknown;
        }

        short protocol;
        if (!TryQueryInt16(sessionId, WTS_CLIENT_PROTOCOL_TYPE, out protocol))
        {
            return WTSSessionState.Unknown;
        }

        if (protocol != WTS_RDP_PROTOCOL)
        {
            return WTSSessionState.NotRemote;
        }

        int state;
        if (!TryQueryInt32(sessionId, WTS_CONNECTSTATE_CLASS, out state))
        {
            return WTSSessionState.Unknown;
        }

        return state == WTS_ACTIVE ? WTSSessionState.ActiveRemote : WTSSessionState.InactiveRemote;
    }

    static bool TryQueryInt16(uint sessionId, int infoClass, out short value)
    {
        value = 0;
        IntPtr buffer;
        int bytesReturned;
        if (!WTSQuerySessionInformation(IntPtr.Zero, sessionId, infoClass, out buffer, out bytesReturned))
        {
            return false;
        }

        try
        {
            if (buffer == IntPtr.Zero || bytesReturned < 2) return false;

            value = Marshal.ReadInt16(buffer);
            return true;
        }
        finally
        {
            if (buffer != IntPtr.Zero) WTSFreeMemory(buffer);
        }
    }

    static bool TryQueryInt32(uint sessionId, int infoClass, out int value)
    {
        value = 0;
        IntPtr buffer;
        int bytesReturned;
        if (!WTSQuerySessionInformation(IntPtr.Zero, sessionId, infoClass, out buffer, out bytesReturned))
        {
            return false;
        }

        try
        {
            if (buffer == IntPtr.Zero || bytesReturned < 4) return false;

            value = Marshal.ReadInt32(buffer);
            return true;
        }
        finally
        {
            if (buffer != IntPtr.Zero) WTSFreeMemory(buffer);
        }
    }

    public void Dispose()
    {
        timer.Stop();
        timer.Dispose();
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool ProcessIdToSessionId(uint processId, out uint sessionId);

    [DllImport("wtsapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool WTSQuerySessionInformation(
        IntPtr serverHandle,
        uint sessionId,
        int infoClass,
        out IntPtr buffer,
        out int bytesReturned);

    [DllImport("wtsapi32.dll")]
    static extern void WTSFreeMemory(IntPtr memory);
}
