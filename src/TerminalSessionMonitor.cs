using System;
using System.Windows.Forms;

class TerminalSessionMonitor : IDisposable
{
    bool forceRemote;
    bool hasSeenRemoteSession;
    int retryCount;
    TerminalSessionState lastKnownState = TerminalSessionState.Unknown;
    Timer pollTimer;
    Timer retryTimer;

    public event Action<TerminalSessionState> StateUpdated;

    public TerminalSessionMonitor(bool forceRemote)
    {
        this.forceRemote = forceRemote;

        pollTimer = new Timer();
        pollTimer.Interval = Setting.TerminalSession.PollMilliseconds;
        pollTimer.Tick += OnPollTimerTick;

        retryTimer = new Timer();
        retryTimer.Interval = Setting.TerminalSession.RetryMilliseconds;
        retryTimer.Tick += OnRetryTimerTick;
    }

    public TerminalSessionState LastKnownState
    {
        get { return lastKnownState; }
    }

    public void Start()
    {
        pollTimer.Start();
        RefreshNow();
    }

    public void RefreshNow()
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
        return forceRemote ? TerminalSessionState.ActiveRemote : TerminalSession.GetState();
    }

    public void Dispose()
    {
        pollTimer.Stop();
        pollTimer.Dispose();
        retryTimer.Stop();
        retryTimer.Dispose();
    }
}
