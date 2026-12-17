using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace HaruLauncher
{
    // A renderer can explicitly show its window despite SW_HIDE. Never switch to this desktop.
    internal sealed class PipelineProcess : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct Startup {
            public int size;
            public string reserved, desktop, title;
            public int x,y,w,h,cols,rows,fill,flags;
            public short show,reservedLength;
            public IntPtr reservedData,input,output,error;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Handles { public IntPtr process,thread; public int pid,tid; }
        [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,int flags,int access,IntPtr security);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool CreateProcess(string exe,StringBuilder command,IntPtr ps,IntPtr ts,bool inherit,
            int flags,IntPtr env,string cwd,ref Startup info,out Handles handles);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h,int ms);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h,out int code);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool TerminateProcess(IntPtr h,int code);
        delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool EnumDesktopWindows(IntPtr hDesktop, EnumWindowsProc lpfn, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        IntPtr desktop, process;
        public int Pid;
        public bool SelfExits = true;
        private DateTime closeRequestedUtc = DateTime.MinValue;
        // Forks keep the upstream environment prefix even when the repository changes.
        internal static string Protocol(string exe)
        {
            bool selfExits, hasPrepare;
            return Protocol(exe, out selfExits, out hasPrepare);
        }
        internal static string Protocol(string exe, out bool selfExits, out bool hasPrepareShaders)
        {
            selfExits = false;
            hasPrepareShaders = false;
            if (!File.Exists(exe)) return "";
            bool preloadExit = false, vodkaDone = false, prepare = false;
            var prefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var stream=File.OpenRead(exe)) {
                byte[] bytes=new byte[131072];
                int n;
                string tail="";
                while ((n=stream.Read(bytes,0,bytes.Length))>0) {
                    string data=tail+Encoding.ASCII.GetString(bytes,0,n);
                    if (data.Contains("CLANCY_PRELOAD")) prefixes.Add("CLANCY_");
                    if (data.Contains("LARP_PRELOAD")) prefixes.Add("LARP_");
                    if (data.Contains("KOVAK_PRELOAD")) prefixes.Add("KOVAK_");
                    if (data.Contains("TEQUILA_PRELOAD")) prefixes.Add("TEQUILA_");
                    else if (data.Contains("_PRELOAD"))
                    {
                        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(data, @"\b([A-Z][A-Z0-9]{2,15}_)PRELOAD\b"))
                        {
                            string candidate = m.Groups[1].Value;
                            if (candidate != "ENABLE_" && candidate != "NO_" && candidate != "USE_" && candidate != "SKIP_")
                                prefixes.Add(candidate);
                        }
                    }
                    preloadExit |= data.Contains("preload done, leaving");
                    vodkaDone |= data.Contains("every queued pipeline was made") || data.Contains("host pipelines: all made");
                    prepare |= data.Contains("prepare-shaders");
                    tail=data.Substring(Math.Max(0,data.Length-96));
                }
            }
            hasPrepareShaders = prepare;
            if (prefixes.Count == 1 && (preloadExit || vodkaDone)) {
                selfExits = preloadExit;
                foreach (string pfx in prefixes) return pfx;
            }
            if (prepare) {
                selfExits = true;
                return "PREPARE_";
            }
            return "";
        }
        public string LogFile;
        public bool Done { get { return WaitForSingleObject(process,0)==0; } }
        public int ExitCode { get { int code; return GetExitCodeProcess(process,out code)?code:-1; } }
        public void RequestGracefulStop()
        {
            if (Done) return;
            if (closeRequestedUtc == DateTime.MinValue)
            {
                closeRequestedUtc = DateTime.UtcNow;
                if (desktop != IntPtr.Zero)
                {
                    EnumDesktopWindows(desktop, delegate(IntPtr hwnd, IntPtr lp)
                    {
                        PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);
                        return true;
                    }, IntPtr.Zero);
                }
            }
            else if ((DateTime.UtcNow - closeRequestedUtc).TotalSeconds >= 3.0)
            {
                TerminateProcess(process, 0);
            }
        }
        public void Cancel() {
            if (!Done && !TerminateProcess(process,1223)) throw new Win32Exception();
        }
        public void Dispose() {
            if(process!=IntPtr.Zero) CloseHandle(process);
            if(desktop!=IntPtr.Zero) CloseDesktop(desktop);
            desktop=process=IntPtr.Zero;
        }
        public static PipelineProcess Start(string exe, string buildId, string root, string game, string prefix, bool selfExits, bool usePrepareCli)
        {
            var p = new PipelineProcess();
            p.SelfExits = usePrepareCli ? true : selfExits;
            string detected = Builds.DetectRunnerEnvPrefix(buildId, exe);
            string envPrefix = (!string.IsNullOrEmpty(prefix) && prefix != "PREPARE_")
                ? prefix
                : (detected.Length > 0 ? detected : "LARP_");
            string exeDir = Path.GetDirectoryName(exe);
            string name="HaruPipelines_"+Guid.NewGuid().ToString("N");
            var env = new SortedDictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(System.Collections.DictionaryEntry item in Environment.GetEnvironmentVariables())
                env[(string)item.Key]=(string)item.Value;
            env[envPrefix+"NO_MODS"]="1";
            env[envPrefix+"LOG"]="info";
            env["NO_COLOR"]="1";
            env[envPrefix+"GAME_DIR"]=game;
            env[envPrefix+"DATA_DIR"]=Path.Combine(root,"data");
            env[envPrefix+"CACHE_DIR"]=Path.Combine(root,"cache");
            if (Directory.Exists(Path.Combine(exeDir, "fsr")))
                env[envPrefix+"FSR_PATH"]=Path.Combine(exeDir,"fsr");
            if (Directory.Exists(Path.Combine(exeDir, "xess")))
                env[envPrefix+"XESS_PATH"]=Path.Combine(exeDir,"xess");
            Dictionary<string, object> hw = Hardware.Report();
            string gpuName = Json.Str(Json.PathGetRaw(hw, "gpu.name"), "");
            int vramMb = Json.Int(Json.PathGetRaw(hw, "gpu.vramMb"), 0);
            string vendor = Hardware.VendorOf(gpuName);
            string shaderReplaceAmd = Path.Combine(exeDir, "shader-replace-amd");
            if (vendor == "amd" && Directory.Exists(shaderReplaceAmd))
                env[envPrefix+"SHADER_REPLACE"]=shaderReplaceAmd;
            else if (Directory.Exists(Path.Combine(exeDir, "shader-replace")))
                env[envPrefix+"SHADER_REPLACE"]=Path.Combine(exeDir,"shader-replace");
            if (Directory.Exists(Path.Combine(exeDir, "whiskey-shader-replace")))
                env[envPrefix+"SHADER_REPLACE"]=Path.Combine(exeDir,"whiskey-shader-replace");
            if (!usePrepareCli)
            {
                env[envPrefix+"PRELOAD"]="1";
                env[envPrefix+"PIPELINE_HOLD"]="all";
                if (Builds.IsVodkaSchemaBuild(buildId, exe))
                {
                    bool rtx = vendor == "nvidia" && gpuName.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (rtx) env[envPrefix + "DLSS_PATH"] = Path.Combine(exeDir, "dlss");
                    env[envPrefix + "UPSCALER"] = rtx ? "dlss" : "fsr";
                    env[envPrefix + "FRAME_GENERATOR"] = rtx ? "xess" : "fsr";
                    env[envPrefix + "FRAME_GENERATION"] = "2x";
                    env[envPrefix + "KEPT_MIPS_MB"] = vramMb >= 16000 ? "2560" : vramMb >= 11500 ? "1536" : vramMb >= 9500 ? "1024" : vramMb >= 7500 ? "192" : "128";
                    env[envPrefix + "VRS"] = (vendor == "amd" || Builds.IsWhiskeyHybridBuild(buildId, exe) || Builds.IsMiniXsBuild(buildId, exe)) ? "0" : "1";
                    env[envPrefix + "PRELOAD_NO_DEPTH"] = "auto";
                }
            }
            var block=new StringBuilder();
            foreach(var item in env) block.Append(item.Key).Append('=').Append(item.Value).Append((char)0);
            Directory.CreateDirectory(Paths.Logs);
            p.LogFile=Path.Combine(Paths.Logs,"pipelines-"+Path.GetFileName(root)+".log");
            string cfgConsole = Graphics.ConsoleTargetFor(buildId);
            string consoleArg = (cfgConsole == "series-s" || cfgConsole == "series-x")
                ? cfgConsole
                : (Builds.IsVodkaSchemaBuild(buildId, exe) ? "series-s" : "series-x");
            string cwd = (Directory.Exists(Path.Combine(exeDir, "shader-replace")) || Directory.Exists(Path.Combine(exeDir, "whiskey-shader-replace"))) ? exeDir : root;
            string createdShaders = Path.Combine(root, "cache", "pipelines", "created-shaders.bin");
            string prepareTarget = File.Exists(createdShaders) ? createdShaders : game;
            var command = usePrepareCli
                ? new StringBuilder("\""+exe+"\" prepare-shaders --prepare-mode balanced \""+prepareTarget+"\"")
                : new StringBuilder("\""+exe+"\" run \""+Path.Combine(game,"game_scarlett_master.exe")+"\" --execute --console "+consoleArg);
            IntPtr ptr=Marshal.StringToHGlobalUni(block.ToString());
            try {
                p.desktop=CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x01ff,IntPtr.Zero);
                if(p.desktop==IntPtr.Zero) throw new Win32Exception();
                using(var log=new FileStream(p.LogFile,FileMode.Create,FileAccess.Write,FileShare.ReadWrite|FileShare.Inheritable))
                using(var input=new FileStream(p.LogFile,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Inheritable)) {
                    var si=new Startup();
                    si.size=Marshal.SizeOf(si);
                    si.desktop=name;
                    si.flags=0x101;
                    si.output=si.error=log.SafeFileHandle.DangerousGetHandle();
                    si.input=input.SafeFileHandle.DangerousGetHandle();
                    Handles pi;
                    if(!CreateProcess(exe,command,IntPtr.Zero,IntPtr.Zero,true,0x08000400,ptr,cwd,ref si,out pi))
                        throw new Win32Exception();
                    p.process=pi.process;
                    p.Pid=pi.pid;
                    CloseHandle(pi.thread);
                }
                return p;
            } catch { p.Dispose(); throw; }
            finally { Marshal.FreeHGlobal(ptr); }
        }
    }
}
