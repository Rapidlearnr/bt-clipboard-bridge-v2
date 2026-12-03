namespace BtClipboardBridge;

static class Program
{
    const string MutexName = @"Local\BtClipboardBridge.Receiver";
    public const string StopEventName = @"Local\BtClipboardBridge.Stop";

    public static bool IsRunning()
    {
        if (Mutex.TryOpenExisting(MutexName, out var m)) { m.Dispose(); return true; }
        return false;
    }

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        bool cfgOnly = args.Contains("--config");
        bool recv = args.Contains("--receiver");

        // Run the exe again while the receiver is active -> opens the settings window.
        if (cfgOnly || (!recv && IsRunning())) { Application.Run(new ConfigForm()); return; }

        using var mutex = new Mutex(true, MutexName, out bool created);
        if (!created) return;
        RunReceiver();
    }

    static void RunReceiver()
    {
        var cfg = AppConfig.Load();
        if (!cfg.StartupAsked)
        {
            var r = MessageBox.Show(
                "BT Clipboard Bridge will now run silently in the background (no window, no tray icon).\n\n" +
                "Start it automatically when Windows starts?\n\n" +
                "To open settings later, just run BtClipboardBridge.exe again.",
                "BT Clipboard Bridge", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            try { Startup.Set(r == DialogResult.Yes); } catch (Exception ex) { Log.Write("Startup set failed: " + ex.Message); }
            cfg.StartupAsked = true;
            cfg.Save();
        }

        var stop = new EventWaitHandle(false, EventResetMode.ManualReset, StopEventName);
        stop.Reset();

        using var form = new HiddenForm();
        var typer = new Typer();
        var delay = new DelayProvider();
        var cts = new CancellationTokenSource();

        form.HotkeyPressed += id =>
        {
            switch (id)
            {
                case 1: typer.Start(form.GetClipboardText(), delay.Get); break;
                case 2: typer.TogglePause(); break;
                case 3: typer.Stop(); break;
            }
        };
        form.RegisterHotkeys();

        var server = new BluetoothServer(form.SetClipboardAsync);
        _ = Task.Run(() => server.RunAsync(cts.Token));

        ThreadPool.RegisterWaitForSingleObject(stop,
            (state, timedOut) => form.BeginInvoke(new Action(Application.ExitThread)), null, -1, true);

        Status.Typing("Idle");
        Application.Run(new ApplicationContext());

        cts.Cancel();
        typer.Stop();
        form.UnregisterHotkeys();
        server.Stop();
        Status.Bt("Stopped");
        Status.Typing("-");
    }
}
