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
        private static LauncherForm _instance;
        private WebView2 _web;
        private PictureBox _loading;
        private Label _gameModeNotice;

        public LauncherForm(int port)
        {
            _instance = this;
            FormClosed += delegate { if (_instance == this) _instance = null; };
            _port = port;
            Text = "SIX APPLES";
            using (var stream = typeof(LauncherForm).Assembly.GetManifestResourceStream("Haru.AppIcon"))
            using (var icon = new Icon(stream, SystemInformation.IconSize))
                Icon = (Icon)icon.Clone();
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1420, 900);
            MinimumSize = new Size(1120, 720);
            BackColor = Color.Black;
            DoubleBuffered = true;
            KeyPreview = true;

            // O WebView2 so inicializa quando o controle esta visivel e criado.
            _web = new WebView2();
            _web.Dock = DockStyle.Fill;
            _web.CoreWebView2InitializationCompleted += OnCoreReady;
            Controls.Add(_web);

            _web.DefaultBackgroundColor = BackColor;
            _loading = new PictureBox { BackColor=BackColor, SizeMode=PictureBoxSizeMode.Zoom };
            Action center=delegate {
                int size=(int)Math.Min(ClientSize.Height*.49, ClientSize.Width*.54);
                _loading.Bounds=new Rectangle((ClientSize.Width-size)/2,(ClientSize.Height-size)/2,size,size);
            };
            Resize+=delegate {center();};
            center();
            Controls.Add(_loading);
            _loading.BringToFront();

            _gameModeNotice = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(14, 14, 18),
                ForeColor = Color.FromArgb(228, 228, 236),
                Font = new Font("Segoe UI", 12f, FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "Jogo em execução · Six Apples em modo de baixo consumo (VRAM e CPU liberados).",
                Visible = false
            };
            Controls.Add(_gameModeNotice);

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

                _web.CoreWebView2.NavigationCompleted += delegate (object s, CoreWebView2NavigationCompletedEventArgs args)
                {
                    _loading.Visible=false;
                    _web.BringToFront();
                    Log.Write("ui.navigate", "navegacao concluida: " + args.IsSuccess + " " + args.WebErrorStatus + " (" + port + ")");
                };
                _web.CoreWebView2.Navigate("http://127.0.0.1:" + port + "/");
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
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, userData, new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));
                await _web.EnsureCoreWebView2Async(env);
                ShowUi(port);
            }
            catch (Exception ex)
            {
                Log.Write("ui.webview", ex.Message);
                bool english = Convert.ToString(Config.Get("ui.language","en"))=="en";
                MessageBox.Show((english ? "Could not start WebView2." : "Não foi possível iniciar o WebView2.") + "\n\n" + ex.Message +
                                (english ? "\n\nOpening Six Apples in your default browser." : "\n\nA interface será aberta no navegador padrão."),
                                "SIX APPLES", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                try { _web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low; } catch { }
                _web.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "vicesettings.local", Paths.Web, CoreWebView2HostResourceAccessKind.DenyCors);
                _web.CoreWebView2.NewWindowRequested += delegate (object s, CoreWebView2NewWindowRequestedEventArgs args)
                {
                    args.Handled = true;
                    Uri url; if (Uri.TryCreate(args.Uri,UriKind.Absolute,out url) && (url.Scheme == "https" || url.Scheme == "http"))
                        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true }); } catch { }
                };
            }
            catch (Exception ex)
            {
                Log.Write("ui.settings", ex.Message);
            }
            ShowUi(_port);
        }

        internal static void SetGameMode(bool playing)
        {
            LauncherForm form = _instance;
            if (form == null || form.IsDisposed || !form.IsHandleCreated) return;
            try
            {
                form.BeginInvoke(new Action(delegate { form.ApplyGameMode(playing); }));
            }
            catch { }
        }

        private async void ApplyGameMode(bool playing)
        {
            if (IsDisposed) return;
            try
            {
                if (playing)
                {
                    if (_gameModeNotice != null)
                    {
                        _gameModeNotice.Visible = true;
                        _gameModeNotice.BringToFront();
                    }
                    if (_web != null)
                    {
                        _web.Visible = false;
                        if (_web.CoreWebView2 != null)
                        {
                            try { _web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low; } catch { }
                            try { await _web.CoreWebView2.TrySuspendAsync(); } catch { }
                        }
                    }
                }
                else
                {
                    if (_web != null)
                    {
                        if (_web.CoreWebView2 != null)
                        {
                            try { _web.CoreWebView2.Resume(); } catch { }
                        }
                        _web.Visible = true;
                        _web.BringToFront();
                    }
                    if (_gameModeNotice != null) _gameModeNotice.Visible = false;
                }
            }
            catch (Exception ex)
            {
                Log.Write("ui.gamemode", ex.Message);
            }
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
            Builds.CleanupTrashAsync();
            Migration.WriteFolderMapDoc();
            Log.Write("app", "SIX APPLES iniciado em " + Paths.Root);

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
                LiveSync.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show((Convert.ToString(Config.Get("ui.language","en"))=="en" ? "Could not start the local launcher server.\n" : "Falha ao iniciar o servidor local do launcher.\n") + ex.Message,
                                "SIX APPLES", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
            Log.Write("app", "SIX APPLES encerrado");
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
