using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class Program {
    public const string Version = "1.3.0";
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
            if (!created) { MessageBox.Show("Fawzi Translate est déjà ouvert."); return; }
            Application.EnableVisualStyles();
            Application.Run(new UpdateForm());
        }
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

