using System.Runtime.InteropServices;
namespace BtClipboardBridge;

static class Native
{
    public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000;
    public const int WM_HOTKEY = 0x0312;

    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public InputUnion U; }
    [StructLayout(LayoutKind.Explicit)] struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

    const uint KEYUP = 2, UNICODE = 4;

    static void Send(ushort vk, ushort scan, uint flags)
    {
        var inputs = new INPUT[2];
        for (int i = 0; i < 2; i++)
        {
            inputs[i].type = 1;
            inputs[i].U.ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags | (i == 1 ? KEYUP : 0) };
        }
        SendInput(2, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void TypeChar(char c)
    {
        if (c == '\n') Send(0x0D, 0, 0);          // Enter
        else if (c == '\t') Send(0x09, 0, 0);     // Tab
        else Send(0, c, UNICODE);                 // any Unicode UTF-16 unit
    }

    public static bool ModifiersDown()
    {
        foreach (var vk in new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C })
            if ((GetAsyncKeyState(vk) & 0x8000) != 0) return true;
        return false;
    }
}
