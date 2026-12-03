using System.Diagnostics;
namespace BtClipboardBridge;

sealed class ConfigForm : Form
{
    readonly Label status = new() { AutoSize = true };
    readonly NumericUpDown delay = new() { Minimum = 0, Maximum = 5000, Increment = 10, Width = 80 };
    readonly CheckBox startup = new() { Text = "Start with Windows", AutoSize = true };
    readonly System.Windows.Forms.Timer timer = new() { Interval = 1000 };

    public ConfigForm()
    {
        Text = "BT Clipboard Bridge - Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(400, 270);

        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(14) };

        var row = new FlowLayoutPanel { AutoSize = true };
        row.Controls.Add(new Label { Text = "Delay between words (ms):", AutoSize = true, Margin = new Padding(0, 6, 6, 0) });
        row.Controls.Add(delay);

        var start = new Button { Text = "Start receiver", AutoSize = true };
        var stop = new Button { Text = "Stop receiver", AutoSize = true };
        var btns = new FlowLayoutPanel { AutoSize = true };
        btns.Controls.AddRange(new Control[] { start, stop });

        flow.Controls.Add(status);
        flow.Controls.Add(row);
        flow.Controls.Add(startup);
        flow.Controls.Add(btns);
        flow.Controls.Add(new Label
        {
            AutoSize = true, Margin = new Padding(0, 14, 0, 0),
            Text = "Ctrl+Alt+V  type clipboard\nCtrl+Alt+P  pause / resume\nCtrl+Alt+X  stop"
        });
        Controls.Add(flow);

        delay.Value = AppConfig.Load().DelayMs;
        startup.Checked = Startup.IsEnabled();

        delay.ValueChanged += (_, _) => { var c = AppConfig.Load(); c.DelayMs = (int)delay.Value; c.Save(); };
        startup.CheckedChanged += (_, _) =>
        {
            try { Startup.Set(startup.Checked); }
            catch (Exception ex) { MessageBox.Show("Could not change startup setting: " + ex.Message); }
        };
        start.Click += (_, _) =>
        {
            if (!Program.IsRunning())
                Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--receiver") { UseShellExecute = false });
        };
        stop.Click += (_, _) =>
        {
            using var e = new EventWaitHandle(false, EventResetMode.ManualReset, Program.StopEventName);
            e.Set();
        };

        timer.Tick += (_, _) => Refresh_();
        timer.Start();
        Refresh_();
    }

    void Refresh_()
    {
        if (!Program.IsRunning()) { status.Text = "Receiver: NOT running"; return; }
        var (bt, typing) = Status.Read();
        status.Text = $"Receiver: running\nBluetooth: {bt}\nTyping: {typing}";
    }
}
