namespace BtClipboardBridge;

/// Invisible message window: owns the hotkeys and the clipboard (needs an STA UI thread). Never shown.
sealed class HiddenForm : Form
{
    public event Action<int>? HotkeyPressed;

    public HiddenForm()
    {
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        Opacity = 0;
        CreateHandle();
    }

    protected override void SetVisibleCore(bool value) => base.SetVisibleCore(false);

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_HOTKEY) HotkeyPressed?.Invoke(m.WParam.ToInt32());
        base.WndProc(ref m);
    }

    public void RegisterHotkeys()
    {
        uint mod = Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT;
        var keys = new[] { (1, (uint)Keys.V, "V"), (2, (uint)Keys.P, "P"), (3, (uint)Keys.X, "X") };
        foreach (var (id, vk, name) in keys)
            if (!Native.RegisterHotKey(Handle, id, mod, vk))
                Log.Write($"Could not register Ctrl+Alt+{name} (already used by another program?)");
    }

    public void UnregisterHotkeys()
    {
        for (int id = 1; id <= 3; id++) Native.UnregisterHotKey(Handle, id);
    }

    public string? GetClipboardText()
    {
        for (int i = 0; i < 5; i++)
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; }
            catch { Thread.Sleep(50); }
        }
        return null;
    }

    public Task<bool> SetClipboardAsync(string text)
    {
        var tcs = new TaskCompletionSource<bool>();
        BeginInvoke(new Action(() =>
        {
            try
            {
                var t = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
                Clipboard.SetDataObject(t, true, 10, 100);
                tcs.SetResult(true);
            }
            catch (Exception ex) { Log.Write("Clipboard set failed: " + ex.Message); tcs.SetResult(false); }
        }));
        return tcs.Task;
    }
}
