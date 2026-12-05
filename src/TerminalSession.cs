using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class TerminalSession : IDisposable
{
    const int WTS_CONNECTSTATE_CLASS = 8;
    const int WTS_CLIENT_PROTOCOL_TYPE = 16;
    const int WTS_ACTIVE = 0;
    const int WTS_RDP_PROTOCOL = 2;

    bool forceRemote;
    bool hasSeenRemoteSession;
    int retryCount;
    TerminalSessionState lastKnownState = TerminalSessionState.Unknown;
    Timer pollTimer;
    Timer retryTimer;

    public event Action<TerminalSessionState> StateUpdated;

    public TerminalSession(bool forceRemote)
    {
        this.forceRemote = forceRemote;

        pollTimer = new Timer();
        pollTimer.Interval = Setting.TerminalSession.PollMilliseconds;
        pollTimer.Tick += OnPollTimerTick;

        retryTimer = new Timer();
        retryTimer.Interval = Setting.TerminalSession.RetryMilliseconds;
        retryTimer.Tick += OnRetryTimerTick;

        pollTimer.Start();
    }

    public TerminalSessionState LastKnownState
    {
        get { return lastKnownState; }
    }

    public void UpdateState()
    {
        if (!retryTimer.Enabled)
        {
            retryCount = 0;
            RefreshState();
        }
    }

    public TerminalSessionState GetCurrentState()
    {
        TerminalSessionState state = ReadState();
        if (state != TerminalSessionState.Unknown)
        {
            lastKnownState = state;
        }

        return state;
    }

    void OnPollTimerTick(object sender, EventArgs e)
    {
        if (!retryTimer.Enabled)
        {
            retryCount = 0;
            RefreshState();
        }
    }

    void OnRetryTimerTick(object sender, EventArgs e)
    {
        retryTimer.Stop();
        RefreshState();
    }

    void RefreshState()
    {
        TerminalSessionState state = ReadState();

        if (state == TerminalSessionState.ActiveRemote || state == TerminalSessionState.InactiveRemote)
        {
            hasSeenRemoteSession = true;
        }
        else if (state == TerminalSessionState.NotRemote && hasSeenRemoteSession)
        {
            state = TerminalSessionState.InactiveRemote;
        }

        if (state == TerminalSessionState.Unknown)
        {
            if (retryCount < Setting.TerminalSession.RetryCountMax)
            {
                retryCount++;
                retryTimer.Start();
            }
        }
        else
        {
            retryCount = 0;
            retryTimer.Stop();
            lastKnownState = state;
        }

        Action<TerminalSessionState> handler = StateUpdated;
        if (handler != null)
        {
            handler(state);
        }
    }

    TerminalSessionState ReadState()
    {
        return forceRemote ? TerminalSessionState.ActiveRemote : GetSystemState();
    }

    static TerminalSessionState GetSystemState()
    {
        uint sessionId;
        if (!ProcessIdToSessionId((uint)Process.GetCurrentProcess().Id, out sessionId))
        {
            return TerminalSessionState.Unknown;
        }

        short protocol;
        if (!TryQueryInt16(sessionId, WTS_CLIENT_PROTOCOL_TYPE, out protocol))
        {
            return TerminalSessionState.Unknown;
        }

        if (protocol != WTS_RDP_PROTOCOL)
        {
            return TerminalSessionState.NotRemote;
        }

        int state;
        if (!TryQueryInt32(sessionId, WTS_CONNECTSTATE_CLASS, out state))
        {
            return TerminalSessionState.Unknown;
        }

        return state == WTS_ACTIVE ? TerminalSessionState.ActiveRemote : TerminalSessionState.InactiveRemote;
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
        retryTimer.Stop();
        retryTimer.Dispose();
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
