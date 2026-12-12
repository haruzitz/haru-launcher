using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace HaruLauncher
{
    internal static class AppUpdate
    {
        const string Base = "https://github.com/haruzitz/haru-launcher/releases/";
        static System.Threading.Timer watcher;
        internal static volatile bool Failed;
        static Form owner;
        static readonly object gate=new object();
        internal static volatile string Available="";
        internal static bool Managed {get{return owner!=null;}}
        internal static void Request(bool install){
            if(!Managed)return;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate{lock(gate)Check(owner,install);});
        }
        internal static void Watch(Form form)
        {
            // Only managed installations update themselves. Never overwrite a development checkout.
            if (!File.Exists(Path.Combine(Paths.Root,"haru.version"))) return;
            owner=form;
            watcher = new System.Threading.Timer(delegate { Request(false); },null,12000,6*60*60*1000);
            form.FormClosed += delegate { watcher.Dispose(); };
        }
        internal static bool Verify(string version,string hash,string signature)
        {
            using(var key = new StreamReader(typeof(AppUpdate).Assembly.GetManifestResourceStream("Haru.PublicKey")))
            using(var rsa = new RSACryptoServiceProvider()) {
                rsa.PersistKeyInCsp=false;
                rsa.FromXmlString(key.ReadToEnd());
                return rsa.VerifyData(Encoding.UTF8.GetBytes("HaruLauncher|"+version+"|"+hash),
                    CryptoConfig.MapNameToOID("SHA256"),Convert.FromBase64String(signature));
            }
        }
        static void Check(Form form,bool install)
        {
            if (form.IsDisposed) return;
            try {
                var current = new Version(File.ReadAllText(Path.Combine(Paths.Root,"haru.version")).Trim());
                string raw=Net.Get(Base+"latest/download/update.json",15000);
                if (String.IsNullOrEmpty(raw)) throw new IOException("update.json");
                var manifest=Json.Obj(Json.Parse(raw));
                string version=(string)manifest["version"], hash=(string)manifest["sha256"];
                if (!Verify(version,hash,(string)manifest["signature"])) throw new InvalidDataException("update.json signature");
                Failed=false;
                if(new Version(version)<=current){Available="";return;}
                Available=version;
                if(!install)return;
                bool en=Convert.ToString(Config.Get("ui.language","en"))=="en";
                bool ok=(bool)form.Invoke(new Func<bool>(delegate {
                    return MessageBox.Show(form,(en?"Download and install Haru Launcher ":"Baixar e instalar o Haru Launcher ")+version+
                        (en?"? Finish any downloads first. Haru will close.":"? Termine os downloads antes. O Haru será fechado."),
                        "Haru Launcher",MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes;
                }));
                if (!ok) return;
                Builds.RequireGameClosed();
                string dest=Path.Combine(Path.GetTempPath(),"Haru-"+Guid.NewGuid().ToString("N")+".exe");
                using(var client=new WebClient()) {
                    client.Headers["User-Agent"]="HaruLauncher";
                    client.DownloadFile(Base+"download/v"+version+"/HaruLauncherSetup.exe",dest);
                }
                using(var file=File.OpenRead(dest))
                using(var sha=SHA256.Create()) {
                    if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=hash)
                        throw new InvalidDataException("Invalid installer checksum");
                }
                Builds.RequireGameClosed();
                Process.Start(new ProcessStartInfo(dest,"/DIR=\""+Paths.Root+"\" /NORESTART") {UseShellExecute=true});
                form.BeginInvoke(new Action(form.Close));
            } catch(Exception ex) {
                Log.Write("app.update",ex.Message);
                Failed=true;
                if(install && !form.IsDisposed) {
                    MessageBox.Show((Convert.ToString(Config.Get("ui.language","en"))=="en" ? "Update unavailable. Close the game and try again later.\n" : "Atualização indisponível. Feche o jogo e tente novamente.\n")+ex.Message,"Haru Launcher");
                }
            }
        }
    }
}
