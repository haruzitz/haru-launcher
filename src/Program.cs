using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace HaruLauncher
{
    public class LauncherForm : Form
    {
        private WebView2 _web;
        private Label _loading;

        public LauncherForm(int port)
        {
            _port = port;
            Text = "HARU LAUNCHER";
            using (var stream = typeof(LauncherForm).Assembly.GetManifestResourceStream("Haru.AppIcon"))
            using (var icon = new Icon(stream, SystemInformation.IconSize))
                Icon = (Icon)icon.Clone();
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1420, 900);
            MinimumSize = new Size(1120, 720);
            BackColor = Color.FromArgb(26, 12, 38);
            DoubleBuffered = true;
            KeyPreview = true;

            // O WebView2 so inicializa quando o controle esta visivel e criado.
            _web = new WebView2();
            _web.Dock = DockStyle.Fill;
            _web.CoreWebView2InitializationCompleted += OnCoreReady;
            Controls.Add(_web);

            _loading = new Label();
            _loading.Text = "  Loading Haru Launcher…";
            _loading.ForeColor = Color.FromArgb(240, 200, 220);
            _loading.Font = new Font("Bahnschrift", 14F, FontStyle.Regular);
            _loading.AutoSize = true;
            _loading.Location = new Point(28, 28);
            _loading.BackColor = Color.FromArgb(26, 12, 38);
            Controls.Add(_loading);
            _loading.BringToFront();

            Shown += delegate { InitializeWebView(port); AppUpdate.Watch(this); Optimizer.StartMonitor(); };

            // Se o WebView2 nao responder a tempo, a interface abre no navegador padrao.
            Timer watchdog = new Timer();
            watchdog.Interval = 12000;
            watchdog.Tick += delegate
            {
                watchdog.Stop();
                if (_navigated) return;
                Log.Write("ui.watchdog", "WebView2 nao inicializou a tempo; abrindo no navegador.");
                try { System.Diagnostics.Process.Start("http://127.0.0.1:" + port + "/"); }
                catch { }
            };
            watchdog.Start();
        }

        private bool _navigated;

        private void ShowUi(int port)
        {
            if (_navigated) return;
            try
            {
                if (_web.CoreWebView2 == null) return;
                _navigated = true;
                _web.Visible = true;
                _loading.Visible = false;
                _web.BringToFront();
                _web.CoreWebView2.Navigate("http://127.0.0.1:" + port + "/");
                _web.CoreWebView2.NavigationCompleted += delegate (object s, CoreWebView2NavigationCompletedEventArgs args)
                {
                    Log.Write("ui.navigate", "navegacao concluida: " + args.IsSuccess + " " + args.WebErrorStatus + " (" + port + ")");
                };
            }
            catch (Exception ex)
            {
                Log.Write("ui.navigate", ex.Message);
            }
        }

        private async void InitializeWebView(int port)
        {
            try
            {
                string userData = Path.Combine(Paths.State, "webview");
                Paths.Ensure(userData);
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, userData);
                await _web.EnsureCoreWebView2Async(env);
                ShowUi(port);
            }
            catch (Exception ex)
            {
                Log.Write("ui.webview", ex.Message);
                bool english = Convert.ToString(Config.Get("ui.language","en"))=="en";
                MessageBox.Show((english ? "Could not start WebView2." : "Não foi possível iniciar o WebView2.") + "\n\n" + ex.Message +
                                (english ? "\n\nOpening Haru in your default browser." : "\n\nA interface será aberta no navegador padrão."),
                                "HARU LAUNCHER", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                try
                {
                    System.Diagnostics.Process.Start("http://127.0.0.1:" + port + "/");
                }
                catch { }
                Close();
            }
        }

        private void OnCoreReady(object sender, CoreWebView2InitializationCompletedEventArgs e)
        {
            if (!e.IsSuccess)
            {
                Log.Write("ui.webview", "Inicializacao falhou: " + e.InitializationException);
                return;
            }
            try
            {
                CoreWebView2Settings settings = _web.CoreWebView2.Settings;
                settings.AreDefaultContextMenusEnabled = false;
                settings.AreDevToolsEnabled = false;
                settings.IsZoomControlEnabled = true;
                settings.IsStatusBarEnabled = false;
                settings.IsWebMessageEnabled = true;
                _web.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "vicesettings.local", Paths.Web, CoreWebView2HostResourceAccessKind.DenyCors);
                _web.CoreWebView2.NewWindowRequested += delegate (object s, CoreWebView2NewWindowRequestedEventArgs args)
                {
                    args.Handled = true;
                    Uri url; if (Uri.TryCreate(args.Uri,UriKind.Absolute,out url) && (url.Scheme == "https" || url.Scheme == "http"))
                        try { System.Diagnostics.Process.Start(url.AbsoluteUri); } catch { }
                };
            }
            catch (Exception ex)
            {
                Log.Write("ui.settings", ex.Message);
            }
            ShowUi(_port);
        }

        private int _port;

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            BeginInvoke(new Action(delegate { ShowUi(_port); }));
        }

        private void Navigate()
        {
            ShowUi(_port);
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Paths.EnsureAll();
            Workspace.EnsureLayout();
            DiscordPresence.Configure(Json.Obj(Config.Get("ui.preferences",new System.Collections.Generic.Dictionary<string,object>())));
            Migration.WriteFolderMapDoc();
            Log.Write("app", "HARU LAUNCHER iniciado em " + Paths.Root);

            int port = 0;
            bool headless = false;
            foreach (string arg in args)
            {
                if (arg.StartsWith("--port=", StringComparison.OrdinalIgnoreCase))
                {
                    int parsed;
                    if (int.TryParse(arg.Substring(7), out parsed)) port = parsed;
                }
                else if (arg.Equals("--headless", StringComparison.OrdinalIgnoreCase))
                {
                    headless = true;
                }
            }

            try
            {
                Server.Start(port);
            }
            catch (Exception ex)
            {
                MessageBox.Show((Convert.ToString(Config.Get("ui.language","en"))=="en" ? "Could not start the local launcher server.\n" : "Falha ao iniciar o servidor local do launcher.\n") + ex.Message,
                                "HARU LAUNCHER", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            StartUpdateWatcher();

            if (headless)
            {
                // Modo sem janela: apenas a API local (usado em preview e diagnostico).
                while (true) System.Threading.Thread.Sleep(1000);
            }
            Application.Run(new LauncherForm(Server.Port));
            Optimizer.StopWarmup();
            Log.Write("app", "HARU LAUNCHER encerrado");
        }

        /// <summary>Verifica atualizacoes das builds periodicamente, sem travar a interface.</summary>
        private static System.Threading.Timer updateWatcher;
        private static void StartUpdateWatcher()
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                System.Threading.Thread.Sleep(5000);
                Updates.StartCheck(true);
            });

            updateWatcher = new System.Threading.Timer(
                delegate { Updates.StartCheck(false); },
                null,
                TimeSpan.FromMinutes(20),
                TimeSpan.FromMinutes(20));
            Application.ApplicationExit += delegate { updateWatcher.Dispose(); };
        }
    }
}
