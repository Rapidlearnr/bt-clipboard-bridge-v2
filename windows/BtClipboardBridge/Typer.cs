using System.Text.RegularExpressions;
namespace BtClipboardBridge;

sealed class DelayProvider
{
    int v = 150; long last = -10000;
    public int Get()
    {
        var now = Environment.TickCount64;
        if (now - last > 1000) { last = now; v = AppConfig.Load().DelayMs; }
        return v;
    }
}

sealed class Typer
{
    readonly object gate = new();
    readonly ManualResetEventSlim run = new(true);
    CancellationTokenSource? cts;
    bool active, paused;

    public void Start(string? text, Func<int> delay)
    {
        if (string.IsNullOrEmpty(text)) { Status.Typing("Clipboard has no text"); return; }
        lock (gate)
        {
            if (active) return;               // never two typing jobs at once
            active = true; paused = false; run.Set();
            cts = new CancellationTokenSource();
            var token = cts.Token;
            Task.Run(() => Run(text, token, delay));
        }
    }

    public void TogglePause()
    {
        lock (gate)
        {
            if (!active) return;
            paused = !paused;
            if (paused) { run.Reset(); Status.Typing("Paused"); }
            else { run.Set(); Status.Typing("Typing"); }
        }
    }

    public void Stop()
    {
        lock (gate)
        {
            if (!active) return;
            cts?.Cancel();
            run.Set();
        }
    }

    void Run(string text, CancellationToken ct, Func<int> delay)
    {
        try
        {
            Status.Typing("Waiting for Ctrl/Alt release");
            while (Native.ModifiersDown()) { ct.ThrowIfCancellationRequested(); ct.WaitHandle.WaitOne(20); }
            Status.Typing("Typing");
            text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            foreach (Match m in Regex.Matches(text, @"\s*\S+|\s+"))
            {
                foreach (char c in m.Value)
                {
                    ct.ThrowIfCancellationRequested();
                    run.Wait(ct);                 // pause point: position is kept by loop state
                    ct.ThrowIfCancellationRequested();
                    Native.TypeChar(c);
                }
                int d = delay();
                if (d > 0) ct.WaitHandle.WaitOne(d);
            }
            Status.Typing("Finished");
        }
        catch (OperationCanceledException) { Status.Typing("Stopped"); }
        catch (Exception ex) { Log.Write("Typing error: " + ex); Status.Typing("Error: " + ex.Message); }
        finally
        {
            lock (gate) { active = false; paused = false; cts?.Dispose(); cts = null; }
        }
    }
}
