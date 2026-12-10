using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class WTSSessionMonitor : IDisposable
{
    const int WTS_CONNECTSTATE_CLASS = 8;
    const int WTS_CLIENT_PROTOCOL_TYPE = 16;
    const int WTS_ACTIVE = 0;
    const int WTS_RDP_PROTOCOL = 2;
    const uint WTS_CURRENT_SESSION = 0xFFFFFFFF;

    // 状態変化は WM_WTSSESSION_CHANGE で通知されるが、ログオン直後はサービス未起動で
    // WTSRegisterSessionNotification が失敗することがあるため、保険としてポーリングも行う。
    Timer timer;
    WTSSessionState lastKnownState = WTSSessionState.Unknown;

    public event Action<WTSSessionState> StateRefreshed;

    public WTSSessionMonitor()
    {
        timer = new Timer();
        timer.Interval = Setting.WTSSession_Polling_Milliseconds;
        timer.Tick += OnTimerTick;
        timer.Start();
    }

    // 取得に失敗した場合（Unknown）は直前の既知の状態を維持する。
    public WTSSessionState LastKnownState
    {
        get { return lastKnownState; }
    }

    public void RefreshState()
    {
        var state = Program.IsForceRemote() ? WTSSessionState.ActiveRemote : GetSystemState();
        if (state == WTSSessionState.Unknown || state == lastKnownState) return;

        lastKnownState = state;
        var handler = StateRefreshed;
        if (handler != null) handler(state);
    }

    void OnTimerTick(object sender, EventArgs e)
    {
        RefreshState();
    }

    static WTSSessionState GetSystemState()
    {
        int protocol;
        if (!TryQuery(WTS_CLIENT_PROTOCOL_TYPE, 2, out protocol))
        {
            return WTSSessionState.Unknown;
        }

        if (protocol != WTS_RDP_PROTOCOL)
        {
            return WTSSessionState.NotRemote;
        }

        int state;
        if (!TryQuery(WTS_CONNECTSTATE_CLASS, 4, out state))
        {
            return WTSSessionState.Unknown;
        }

        return state == WTS_ACTIVE ? WTSSessionState.ActiveRemote : WTSSessionState.InactiveRemote;
    }

    // size: 2 (USHORT) または 4 (INT)
    static bool TryQuery(int infoClass, int size, out int value)
    {
        value = 0;
        IntPtr buffer;
        int bytes;
        if (!WTSQuerySessionInformation(IntPtr.Zero, WTS_CURRENT_SESSION, infoClass, out buffer, out bytes))
        {
            return false;
        }

        try
        {
            if (buffer == IntPtr.Zero || bytes < size) return false;

            value = size == 2 ? Marshal.ReadInt16(buffer) : Marshal.ReadInt32(buffer);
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

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wtsapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool WTSQuerySessionInformation(
        IntPtr serverHandle,
        uint sessionId,
        int infoClass,
        out IntPtr buffer,
        out int bytesReturned);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wtsapi32.dll")]
    static extern void WTSFreeMemory(IntPtr memory);
}
