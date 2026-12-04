using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

class RdpSessionMonitor
{
    const int WTS_CONNECTSTATE_CLASS = 8;
    const int WTS_CLIENT_PROTOCOL_TYPE = 16;
    const int WTS_ACTIVE = 0;
    const int WTS_RDP_PROTOCOL = 2;

    public const int RetryIntervalMilliseconds = 300;
    public const int MaximumRetryCount = 3;

    public static RdpSessionState GetState()
    {
        uint sessionId;
        if (!ProcessIdToSessionId((uint)Process.GetCurrentProcess().Id, out sessionId))
        {
            return RdpSessionState.Unknown;
        }

        short protocol;
        if (!TryQueryInt16(sessionId, WTS_CLIENT_PROTOCOL_TYPE, out protocol))
        {
            return RdpSessionState.Unknown;
        }

        if (protocol != WTS_RDP_PROTOCOL)
        {
            return RdpSessionState.NotRdp;
        }

        int state;
        if (!TryQueryInt32(sessionId, WTS_CONNECTSTATE_CLASS, out state))
        {
            return RdpSessionState.Unknown;
        }

        return state == WTS_ACTIVE ? RdpSessionState.Active : RdpSessionState.Inactive;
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
