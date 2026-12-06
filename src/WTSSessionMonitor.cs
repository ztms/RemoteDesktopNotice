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

    Timer pollTimer;
    WTSSessionState lastKnownState = WTSSessionState.Unknown;

    public event Action<WTSSessionState> StateUpdated;

    public WTSSessionMonitor()
    {
        pollTimer = new Timer();
        pollTimer.Interval = Setting.WTSSessionMonitor.PollMilliseconds;
        pollTimer.Tick += OnPollTimerTick;
        pollTimer.Start();
    }

    public void UpdateState()
    {
        WTSSessionState state = GetFreshState();
        Action<WTSSessionState> handler = StateUpdated;
        if (handler != null)
        {
            handler(state);
        }
    }

    public WTSSessionState GetFreshState()
    {
        WTSSessionState state = Program.IsForceRemote() ? WTSSessionState.ActiveRemote : GetSystemState();

        if (state != WTSSessionState.Unknown)
        {
            lastKnownState = state;
        }

        return state;
    }

    public bool StateHasActiveRemote(WTSSessionState state)
    {
        if (state == WTSSessionState.ActiveRemote)
        {
            return true;
        }

        if (state == WTSSessionState.Unknown)
        {
            if (lastKnownState == WTSSessionState.ActiveRemote)
            {
                return true;
            }
        }

        return false;
    }

    void OnPollTimerTick(object sender, EventArgs e)
    {
        UpdateState();
    }

    static WTSSessionState GetSystemState()
    {
        uint sessionId;
        if (!ProcessIdToSessionId((uint)Process.GetCurrentProcess().Id, out sessionId))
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
            if (buffer == IntPtr.Zero || bytesReturned < 2)
            {
                return false;
            }

            value = Marshal.ReadInt16(buffer);
            return true;
        }
        finally
        {
            if (buffer != IntPtr.Zero)
            {
                WTSFreeMemory(buffer);
            }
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
            if (buffer == IntPtr.Zero || bytesReturned < 4)
            {
                return false;
            }

            value = Marshal.ReadInt32(buffer);
            return true;
        }
        finally
        {
            if (buffer != IntPtr.Zero)
            {
                WTSFreeMemory(buffer);
            }
        }
    }

    public void Dispose()
    {
        pollTimer.Stop();
        pollTimer.Dispose();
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
