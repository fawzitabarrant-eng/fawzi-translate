using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class Program {
    public const string Version = "2.0.1";
    public const string Repo = "fawzitabarrant-eng/fawzi-translate";
    [STAThread]
    static void Main(string[] args) {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        if (args.Length == 4 && args[0] == "--apply") {
            try {
                try { Process.GetProcessById(Int32.Parse(args[1])).WaitForExit(30000); } catch (ArgumentException) {}
                var setup = Process.Start(new ProcessStartInfo(args[2], "/S") { UseShellExecute = true });
                setup.WaitForExit();
                if (setup.ExitCode != 0) throw new Exception("Installation interrompue.");
                Process.Start(Path.Combine(args[3], "Fawzi Translate.exe"));
            } catch (Exception e) { MessageBox.Show("Mise à jour impossible : " + e.Message, "Fawzi Translate"); }
            return;
        }
        bool created;
        using (var mutex = new Mutex(true, @"Local\FawziTranslateAuto", out created)) {
            if (!created) {
                if (!RestoreWindow()) MessageBox.Show("Fawzi Translate démarre déjà. Attends quelques secondes puis réessaie.");
                return;
            }
            Application.EnableVisualStyles();
            Application.Run(new UpdateForm());
        }
    }

    delegate bool WindowVisitor(IntPtr hwnd, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visitor, IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int count);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd, int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);

    static bool RestoreWindow() {
        bool found = false;
        EnumWindows(delegate(IntPtr hwnd, IntPtr data) {
            if (!IsWindowVisible(hwnd)) return true;
            var title = new StringBuilder(256);
            GetWindowText(hwnd, title, title.Capacity);
            if (!title.ToString().Equals("Fawzi Translate", StringComparison.OrdinalIgnoreCase)) return true;
            uint pid; GetWindowThreadProcessId(hwnd, out pid);
            try {
                using (var process = Process.GetProcessById((int)pid)) {
                    if (!process.ProcessName.Equals("msedge", StringComparison.OrdinalIgnoreCase)) return true;
                }
                ShowWindowAsync(hwnd, 9);
                SetForegroundWindow(hwnd);
                found = true; return false;
            } catch { return true; }
        }, IntPtr.Zero);
        if (found) return true;
        try {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Traducteur Fawzi");
            string address = File.ReadAllText(Path.Combine(dir, "active-url.txt")).Trim();
            Uri uri;
            if (!Uri.TryCreate(address, UriKind.Absolute, out uri) || uri.Scheme != "http" || uri.Host != "127.0.0.1" || uri.Port < 1024 || uri.AbsolutePath != "/") return false;
            var request = (HttpWebRequest)WebRequest.Create(uri);
            request.Proxy = null; request.Timeout = 1500;
            using (var response = request.GetResponse()) {
                if ((int)((HttpWebResponse)response).StatusCode != 200) return false;
            }
            foreach (string folder in new string[] {Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetEnvironmentVariable("LOCALAPPDATA")}) {
                string edge = Path.Combine(folder, "Microsoft", "Edge", "Application", "msedge.exe");
                if (!File.Exists(edge)) continue;
                Process.Start(new ProcessStartInfo(edge, "--app=" + address + " --user-data-dir=\"" + Path.Combine(dir, "Edge") + "\" --no-first-run") { UseShellExecute = false });
                return true;
            }
        } catch { }
        return false;
    }
}

class UpdateForm : Form {
    Label label = new Label();
    ProgressBar progress = new ProgressBar();
    string root = AppDomain.CurrentDomain.BaseDirectory;
    public UpdateForm() {
        Text = "Fawzi Translate";
        Width = 430; Height = 145; FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen; MaximizeBox = false; MinimizeBox = false;
        label.SetBounds(18, 15, 390, 30); label.Text = "Vérification des mises à jour…";
        progress.SetBounds(18, 52, 382, 18); progress.Style = ProgressBarStyle.Marquee;
        Controls.Add(label); Controls.Add(progress);
        Shown += delegate { Thread t = new Thread(Check); t.IsBackground = true; t.Start(); };
        FormClosing += delegate(object sender, FormClosingEventArgs e) {
            if (!allowClose) e.Cancel = true;
        };
    }
    bool allowClose = false;
    void Ui(Action action) { if (!IsDisposed && IsHandleCreated) BeginInvoke(action); }
    HttpWebRequest Request(string url, int timeout) {
        var r = (HttpWebRequest)WebRequest.Create(url);
        r.UserAgent = "FawziTranslate/" + Program.Version;
        r.Timeout = timeout; r.ReadWriteTimeout = 30000;
        return r;
    }
    void Check() {
        try {
            string json;
            using (var response = Request("https://api.github.com/repos/" + Program.Repo + "/releases/latest", 8000).GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream())) json = reader.ReadToEnd();
            var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            string tag = Convert.ToString(data["tag_name"]);
            if (!Regex.IsMatch(tag, @"^v\d+\.\d+\.\d+$")) { Launch(); return; }
            if (new Version(tag.Substring(1)) <= new Version(Program.Version)) { Launch(); return; }
            Dictionary<string, object> asset = null;
            foreach (object item in (System.Collections.IEnumerable)data["assets"]) {
                var candidate = (Dictionary<string, object>)item;
                if (Convert.ToString(candidate["name"]) == "Fawzi-Translate-Setup.exe") asset = candidate;
            }
            if (asset == null || !asset.ContainsKey("digest")) { Launch(); return; }
            string digest = Convert.ToString(asset["digest"]);
            string url = Convert.ToString(asset["browser_download_url"]);
            string expected = "https://github.com/" + Program.Repo + "/releases/download/" + tag + "/Fawzi-Translate-Setup.exe";
            if (!Regex.IsMatch(digest, @"^sha256:[a-fA-F0-9]{64}$") || url != expected) { Launch(); return; }
            string dir = Path.Combine(Path.GetTempPath(), "FawziTranslate-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "setup.exe");
            Ui(delegate { label.Text = "Téléchargement de " + tag + "…"; progress.Style = ProgressBarStyle.Continuous; });
            using (var response = Request(url, 30000).GetResponse())
            using (var input = response.GetResponseStream())
            using (var output = File.Create(file)) {
                byte[] buffer = new byte[131072]; int n; long total = 0;
                long size = Convert.ToInt64(asset["size"]);
                while ((n = input.Read(buffer, 0, buffer.Length)) > 0) {
                    output.Write(buffer, 0, n); total += n;
                    int pct = size > 0 ? (int)Math.Min(100, total * 100 / size) : 0;
                    Ui(delegate { progress.Value = pct; });
                }
                if (total != size) throw new IOException("Téléchargement incomplet.");
            }
            using (var sha = SHA256.Create())
            using (var input = File.OpenRead(file)) {
                string actual = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
                if (!String.Equals(actual, digest.Substring(7), StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Empreinte du fichier incorrecte.");
            }
            string helper = Path.Combine(dir, "update.exe");
            File.Copy(Application.ExecutablePath, helper);
            var start = new ProcessStartInfo(helper, "--apply " + Process.GetCurrentProcess().Id + " \"" + file + "\" \"" + root.TrimEnd('\\') + "\"");
            start.UseShellExecute = false;
            Process.Start(start);
            Ui(delegate { allowClose = true; Close(); });
        } catch { Launch(); }
    }
    void Launch() {
        Ui(delegate {
            try {
                var start = new ProcessStartInfo(Path.Combine(root, "runtime", "pythonw.exe"),
                    "-X utf8 \"" + Path.Combine(root, "app.py") + "\"");
                start.WorkingDirectory = root; start.UseShellExecute = false;
                var app = Process.Start(start);
                Hide();
                app.EnableRaisingEvents = true;
                app.Exited += delegate { Ui(delegate { allowClose = true; Close(); }); };
                if (app.HasExited) { allowClose = true; Close(); }
            } catch (Exception e) { MessageBox.Show(e.Message); allowClose = true; Close(); }
        });
    }
}

