using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class Overlay : Form {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    const int ExStyle = -20, Transparent = 0x20, Layered = 0x80000, HotkeyMessage = 0x0312;
    readonly TextBox captions = new TextBox();
    readonly TrackBar opacity = new TrackBar();
    readonly Button lockButton = new Button();
    readonly Label hint = new Label();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    readonly EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\FawziTranslateOverlayShow");
    string url, token, last = "";
    bool locked, lockAvailable, busy;
    int failures;

    [STAThread] static void Main() {
        string line = Console.ReadLine();
        if (String.IsNullOrEmpty(line)) return;
        var config = new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(line);
        Uri uri;
        if (!Uri.TryCreate(config["url"], UriKind.Absolute, out uri) ||
            uri.Scheme != "http" || uri.Host != "127.0.0.1") return;
        Application.EnableVisualStyles();
        Application.Run(new Overlay(config["url"], config["token"]));
    }

    Overlay(string address, string secret) {
        url = address; token = secret;
        Text = "Fawzi Translate - Direct";
        FormBorderStyle = FormBorderStyle.SizableToolWindow;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        var area = Screen.PrimaryScreen.WorkingArea;
        Size = new Size(Math.Min(610, area.Width - 30), 245);
        Location = new Point(Math.Max(area.Left, area.Right - Width - 20), area.Top + 35);
        MinimumSize = new Size(350, 150);
        BackColor = Color.FromArgb(24, 31, 48);
        ForeColor = Color.White;
        Opacity = 0.78;
        var bar = new Panel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(6), BackColor = Color.FromArgb(32, 42, 63) };
        var opacityLabel = new Label { Text = "Opacité", ForeColor = Color.White, AutoSize = true, Location = new Point(8, 15) };
        opacity.Minimum = 10; opacity.Maximum = 100; opacity.Value = 78;
        opacity.TickStyle = TickStyle.None; opacity.Width = 105; opacity.Height = 30; opacity.Location = new Point(65, 8);
        opacity.ValueChanged += delegate { Opacity = opacity.Value / 100.0; };
        lockButton.Text = "Verrouiller"; lockButton.Size = new Size(95, 29); lockButton.Location = new Point(177, 8);
        lockButton.FlatStyle = FlatStyle.Flat; lockButton.ForeColor = Color.White; lockButton.FlatAppearance.BorderColor = Color.FromArgb(75, 96, 130);
        lockButton.Click += delegate { ToggleLock(); };
        var hide = new Button { Text = "Masquer", Size = new Size(76, 29), Location = new Point(278, 8) };
        hide.Click += delegate { Hide(); };
        bar.Controls.Add(opacityLabel); bar.Controls.Add(opacity); bar.Controls.Add(lockButton); bar.Controls.Add(hide);
        captions.Multiline = true; captions.ReadOnly = true; captions.BorderStyle = BorderStyle.None;
        captions.BackColor = BackColor; captions.ForeColor = Color.White;
        captions.Font = new Font("Segoe UI", 17, FontStyle.Regular);
        captions.Dock = DockStyle.Fill; captions.TabStop = false;
        captions.Text = "La traduction apparaîtra ici.";
        hint.Dock = DockStyle.Bottom; hint.Height = 23; hint.ForeColor = Color.LightGray;
        hint.Text = "Ctrl + Alt + L : clics traversants  |  Ctrl + Alt + T : afficher / masquer";
        Controls.Add(captions); Controls.Add(hint); Controls.Add(bar);
        timer.Interval = 200;
        timer.Tick += async delegate {
            if (showEvent.WaitOne(0)) { Show(); TopMost = true; }
            if (busy) return;
            busy = true;
            try {
                using (var client = new WebClient()) {
                    client.Proxy = null;
                    client.Headers["X-Session-Token"] = token;
                    string response = await client.DownloadStringTaskAsync(url + "/api/overlay-state");
                    var data = json.Deserialize<Dictionary<string,object>>(response);
                    var items = data["events"] as object[];
                    var lines = new List<string>();
                    if (items != null) foreach (var item in items) {
                        var e = item as Dictionary<string,object>;
                        if (e != null && e.ContainsKey("translation")) lines.Add(Convert.ToString(e["translation"]));
                    }
                    string text = String.Join(" ", lines.ToArray()).Trim();
                    if (text != last) {
                        last = text; captions.Text = text.Length == 0 ? "La traduction apparaîtra ici." : text;
                        captions.SelectionStart = captions.TextLength; captions.ScrollToCaret();
                    }
                }
                failures = 0;
            } catch { if (++failures > 35) Close(); }
            finally { busy = false; }
        };
        Shown += delegate { timer.Start(); };
    }
    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        try { int corner = 2; DwmSetWindowAttribute(Handle, 33, ref corner, sizeof(int)); } catch {}
        const uint mods = 0x0002 | 0x0001 | 0x4000;
        lockAvailable = RegisterHotKey(Handle, 1, mods, (uint)Keys.L);
        RegisterHotKey(Handle, 2, mods, (uint)Keys.T);
        if (!lockAvailable) { lockButton.Enabled = false; hint.Text = "Raccourci Ctrl + Alt + L indisponible. Verrouillage désactivé."; }
    }
    protected override void OnHandleDestroyed(EventArgs e) {
        UnregisterHotKey(Handle, 1); UnregisterHotKey(Handle, 2);
        base.OnHandleDestroyed(e);
    }
    void ToggleLock() {
        if (!lockAvailable) return;
        locked = !locked;
        int style = GetWindowLong(Handle, ExStyle) | Layered;
        style = locked ? style | Transparent : style & ~Transparent;
        SetWindowLong(Handle, ExStyle, style);
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0020 | 0x0001 | 0x0002 | 0x0004 | 0x0010);
        lockButton.Text = locked ? "Déverrouiller" : "Verrouiller";
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == HotkeyMessage) {
            if (m.WParam.ToInt32() == 1) ToggleLock();
            if (m.WParam.ToInt32() == 2) { if (Visible) Hide(); else { Show(); TopMost = true; } }
        }
        base.WndProc(ref m);
    }
    protected override void OnFormClosed(FormClosedEventArgs e) {
        timer.Stop(); timer.Dispose(); showEvent.Dispose(); base.OnFormClosed(e);
    }
}
