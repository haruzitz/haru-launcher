using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text.RegularExpressions;

namespace HaruLauncher
{
    public static class Native
    {
        [DllImport("psapi.dll", SetLastError = true)]
        public static extern bool EmptyWorkingSet(IntPtr hProcess);
    }
}

namespace HaruLauncher
{
    public static class Optimizer
    {
        // ------------------------------------------------------------------ status

        public static Dictionary<string, object> Status()
        {
            Dictionary<string, object> status = new Dictionary<string, object>();
            status["ram"] = RamInfo();
            status["processes"] = TopProcesses(8);
            status["power"] = PowerPlan();
            status["gameMode"] = GameModeEnabled();
            status["pipelines"] = PipelineStatus(null);
            status["tips"] = Tips();
            status["virtualMemory"] = VirtualMemory();
            return status;
        }

        public static Dictionary<string, object> RamInfo()
        {
            Dictionary<string, object> ram = new Dictionary<string, object>();
            MemoryStatus.MEMORYSTATUSEX status = new MemoryStatus.MEMORYSTATUSEX();
            status.dwLength = (uint)Marshal.SizeOf(typeof(MemoryStatus.MEMORYSTATUSEX));
            MemoryStatus.GlobalMemoryStatusEx(status);
            ram["totalMb"] = (long)(status.ullTotalPhys / (1024 * 1024));
            ram["availableMb"] = (long)(status.ullAvailPhys / (1024 * 1024));
            ram["usedMb"] = (long)((status.ullTotalPhys - status.ullAvailPhys) / (1024 * 1024));
            ram["loadPercent"] = (int)status.dwMemoryLoad;
            ram["pageFileTotalMb"] = (long)(status.ullTotalPageFile / (1024 * 1024));
            ram["pageFileFreeMb"] = (long)(status.ullAvailPageFile / (1024 * 1024));
            return ram;
        }

        public static List<Dictionary<string, object>> TopProcesses(int count)
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            try
            {
                Process[] processes = Process.GetProcesses();
                List<Dictionary<string, object>> collected = new List<Dictionary<string, object>>();
                foreach (Process process in processes)
                {
                    try
                    {
                        Dictionary<string, object> entry = new Dictionary<string, object>();
                        entry["name"] = process.ProcessName;
                        entry["pid"] = process.Id;
                        entry["workingSetMb"] = process.WorkingSet64 / (1024 * 1024);
                        entry["privateMb"] = process.PrivateMemorySize64 / (1024 * 1024);
                        collected.Add(entry);
                    }
                    catch { }
                    finally { process.Dispose(); }
                }
                collected.Sort(delegate (Dictionary<string, object> a, Dictionary<string, object> b)
                {
                    return Json.Int(Json.Opt(b, "privateMb"), 0).CompareTo(Json.Int(Json.Opt(a, "privateMb"), 0));
                });
                for (int i = 0; i < collected.Count && list.Count < count; i++) list.Add(collected[i]);
            }
            catch { }
            return list;
        }

        public static Dictionary<string, object> PowerPlan()
        {
            Dictionary<string, object> plan = new Dictionary<string, object>();
            plan["active"] = "";
            plan["highPerformance"] = false;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("powercfg", "/getactivescheme");
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.CreateNoWindow = true;
                using (Process process = Process.Start(psi))
                {
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit(5000);
                    plan["active"] = output.Trim();
                    plan["highPerformance"] = output.ToLowerInvariant().Contains("alto desempenho") ||
                                             output.ToLowerInvariant().Contains("high performance");
                }
            }
            catch { }
            return plan;
        }

        public static bool GameModeEnabled()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key =
                    Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\GameBar"))
                {
                    if (key == null) return false;
                    object value = key.GetValue("AllowAutoGameMode");
                    if (value == null) return true; // default is enabled on Windows 11
                    return Json.Int(value, 1) != 0;
                }
            }
            catch { return false; }
        }

        public static Dictionary<string, object> VirtualMemory()
        {
            Dictionary<string, object> vm = new Dictionary<string, object>();
            vm["automatic"] = true;
            vm["sizeMb"] = 0;
            try
            {
                using (Microsoft.Win32.RegistryKey key =
                    Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management"))
                {
                    if (key == null) return vm;
                    object paging = key.GetValue("PagingFiles");
                    if (paging != null)
                    {
                        string value = paging.ToString();
                        vm["automatic"] = value.Trim().Length == 0 || value.ToLowerInvariant().Contains("?");
                        vm["raw"] = value;
                    }
                }
            }
            catch { }
            return vm;
        }

        // ------------------------------------------------------------------ RAM cleanup

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        private static readonly object RamLock=new object();
        private static Timer monitor;
        private static bool automatic;
        private static int pressureSamples,trackedPid;
        private static long startMb,peakMb;
        private static DateTime lastTrim=DateTime.MinValue;
        private static Dictionary<string,object> lastResult;
        private static readonly string[] Candidates={"chrome","firefox","msedge","brave","opera","telegram","notion","slack","whatsapp","steam","epicgameslauncher"};

        internal static void StartMonitor(){
            lock(RamLock){
                automatic=Json.Bool(Config.Get("ram.auto",false),false);
                if(monitor==null)monitor=new Timer(delegate{
                    try{MemoryPanel("sample",false);}catch(Exception e){Log.Write("ram",e.Message);}
                },null,15000,15000);
            }
        }

        internal static bool Pressure(long total,long available){
            return total>0 && available>=0 && available<=Math.Min(2048L,total/10);
        }

        internal static Dictionary<string,object> MemoryPanel(string action,bool enabled){
            lock(RamLock){
                if(action=="auto"){
                    Config.Set("ram.auto",enabled);
                    automatic=enabled;
                    pressureSamples=0;
                }
                int pid=Builds.GamePid;
                long gameMb=0;
                if(pid>0)try{
                    using(var game=Process.GetProcessById(pid))gameMb=game.WorkingSet64/1048576;
                }catch{pid=0;}
                if(pid!=trackedPid){
                    trackedPid=pid;
                    startMb=peakMb=gameMb;
                    pressureSamples=0;
                }
                peakMb=Math.Max(peakMb,gameMb);
                var ram=RamInfo();
                long total=(long)ram["totalMb"],free=(long)ram["availableMb"];
                bool low=Pressure(total,free);
                if(action=="sample"){
                    pressureSamples=automatic&&pid>0&&low?Math.Min(3,pressureSamples+1):0;
                    if(pressureSamples>=3&&(DateTime.UtcNow-lastTrim).TotalMinutes>=10)TrimRam(true,true);
                }
                ram["automatic"]=automatic;
                ram["pressure"]=low;
                ram["startMb"]=startMb;
                ram["gameMb"]=gameMb;
                ram["peakMb"]=peakMb;
                ram["last"]=lastResult;
                return ram;
            }
        }

        public static Dictionary<string,object> TrimRam(bool includeBrowsers,bool includeLaunchers){
            lock(RamLock){
                if(lastResult!=null&&(DateTime.UtcNow-lastTrim).TotalSeconds<30)return lastResult;
                long before=(long)RamInfo()["availableMb"];
                int trimmed=0;
                int session;
                using(var self=Process.GetCurrentProcess())session=self.SessionId;
                foreach(var p in Process.GetProcesses())using(p)try{
                    int rank=Array.IndexOf(Candidates,p.ProcessName.ToLowerInvariant());
                    if(rank<0||p.Id==Builds.GamePid||p.SessionId!=session||p.WorkingSet64<128L*1048576)continue;
                    if((rank<5&&!includeBrowsers)||(rank>=8&&!includeLaunchers))continue;
                    IntPtr window=p.MainWindowHandle;
                    if(window==IntPtr.Zero||window==GetForegroundWindow()||!IsIconic(window))continue;
                    if(Native.EmptyWorkingSet(p.Handle))trimmed++;
                }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
                lastTrim=DateTime.UtcNow;
                pressureSamples=0;
                long after=(long)RamInfo()["availableMb"];
                lastResult=new Dictionary<string,object>{
                    {"ok",true},{"trimmed",trimmed},{"availableBeforeMb",before},{"availableAfterMb",after},
                    {"at",lastTrim.ToString("o",CultureInfo.InvariantCulture)}
                };
                return lastResult;
            }
        }

        public static Dictionary<string, object> SetHighPerformancePower()
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("powercfg", "/setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process process = Process.Start(psi))
                {
                    process.WaitForExit(5000);
                }
                result["ok"] = true;
                result["message"] = "Plano de energia 'Alto Desempenho' ativado.";
            }
            catch (Exception ex)
            {
                result["ok"] = false;
                result["error"] = ex.Message;
            }
            return result;
        }

        // ------------------------------------------------------------------ shader / pipeline cache

        public static List<string> PipelineFolders(string buildId)
        {
            List<string> folders = new List<string>();
            if (!string.IsNullOrEmpty(buildId) && buildId != Catalog.Slug(buildId)) return folders;
            if (!string.IsNullOrEmpty(buildId))
            {
                string buildDir = Path.Combine(Paths.Builds, buildId);
                if (Directory.Exists(buildDir))
                {
                    string[] candidates =
                    {
                        "pipelines", "pipeline-cache", @"cache\pipelines", @"cache\shaders"
                    };
                    foreach (string candidate in candidates)
                    {
                        string path = Path.Combine(buildDir, candidate);
                        if (Directory.Exists(path)) folders.Add(path);
                    }
                }
                return folders;
            }

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] localCandidates =
            {
                @"Rockstar Games\GTA VI",
                @"Rockstar Games",
                @"Vertex",
                @"HaruLauncher"
            };
            foreach (string candidate in localCandidates)
            {
                string path = Path.Combine(local, candidate);
                if (Directory.Exists(path)) folders.Add(path);
            }
            return folders;
        }

        public static Dictionary<string, object> PipelineStatus(string buildId)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            List<Dictionary<string, object>> folders = new List<Dictionary<string, object>>();
            long totalSize = 0;
            long totalFiles = 0;
            DateTime newest = DateTime.MinValue;

            foreach (string folder in PipelineFolders(buildId))
            {
                long size = 0;
                int count = 0;
                DateTime lastWrite = DateTime.MinValue;
                try
                {
                    foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            var info = new FileInfo(file);
                            count++;
                            size += info.Length;
                            DateTime write = info.LastWriteTime;
                            if (write > lastWrite) lastWrite = write;
                        }
                        catch { }
                    }
                }
                catch { }
                totalSize += size;
                totalFiles += count;
                if (lastWrite > newest) newest = lastWrite;
                folders.Add(new Dictionary<string, object>
                {
                    { "path", folder },
                    { "size", size },
                    { "files", count },
                    { "lastWrite", lastWrite == DateTime.MinValue ? "" : lastWrite.ToString("o", CultureInfo.InvariantCulture) }
                });
            }

            result["folders"] = folders;
            result["totalSize"] = totalSize;
            result["totalFiles"] = totalFiles;
            result["lastActivity"] = newest == DateTime.MinValue ? "" : newest.ToString("o", CultureInfo.InvariantCulture);
            result["compiling"] = newest != DateTime.MinValue && (DateTime.Now - newest).TotalMinutes < 5;
            return result;
        }

        private static readonly object WarmSync = new object();
        private static PipelineProcess compiler;
        private static Timer warmWatchTimer;
        private static string warmupBuild = "", warmStatus = "aguardando";
        private static int planned, pending, madeCount;
        private static long offset;
        private static bool canceled, flushed, stopAfterFlush, queuedHasTotal;
        private static readonly Stopwatch timer = new Stopwatch();
        private static readonly Regex AnsiCodes = new Regex(@"\x1b\[[0-9;]*[A-Za-z]");
        private static readonly Regex DrainMade = new Regex(@"\bmade=(\d+)");
        private static readonly Regex QueueCount = new Regex(@"\blisted=\d+\s+queued=(\d+)");
        private static readonly Regex Remaining = new Regex(@"\((\d+) being made\)");
        private static readonly Regex MadePipelines = new Regex(@"\bpipelines=(\d+)");
        private static readonly Regex ShaderScan = new Regex(@"unique shaders:\s*(\d+),\s*processed:\s*(\d+)");
        private static readonly Regex ShaderPrepared = new Regex(@"prepared\s+(\d+)/(\d+)\s+shaders");

        internal static void PipelineLine(string rawLine)
        {
            if (string.IsNullOrEmpty(rawLine)) return;
            string line = AnsiCodes.Replace(rawLine, "");
            Match queue = QueueCount.Match(line);
            if (queue.Success && int.TryParse(queue.Groups[1].Value, out planned))
            {
                queuedHasTotal = planned > 0;
                madeCount = 0;
                pending = planned;
                warmStatus = planned > 0 ? "compilando" : "fila vazia";
            }
            Match made = MadePipelines.Match(line);
            int mCount;
            if (made.Success && int.TryParse(made.Groups[1].Value, out mCount))
            {
                madeCount = mCount;
                if (!queuedHasTotal && pending > 0 && madeCount + pending > planned) planned = madeCount + pending;
            }
            Match left = Remaining.Match(line);
            int count;
            if (left.Success && int.TryParse(left.Groups[1].Value, out count))
            {
                pending = count;
                if (!queuedHasTotal && madeCount + count > planned) planned = madeCount + count;
                warmStatus = count > 0 ? "compilando" : "finalizando";
                if (count == 0 && planned > 0 && compiler != null && !compiler.SelfExits && timer.Elapsed.TotalSeconds > 5.0)
                {
                    flushed = true;
                    stopAfterFlush = true;
                    try { compiler.RequestGracefulStop(); } catch { }
                }
            }
            Match scan = ShaderScan.Match(line);
            int uniq, proc;
            if (scan.Success && int.TryParse(scan.Groups[1].Value, out uniq) && int.TryParse(scan.Groups[2].Value, out proc) && uniq > 0)
            {
                planned = uniq;
                pending = Math.Max(0, uniq - proc);
                warmStatus = "compilando";
            }
            Match prep = ShaderPrepared.Match(line);
            int prepDone, prepTotal;
            if (prep.Success && int.TryParse(prep.Groups[1].Value, out prepDone) && int.TryParse(prep.Groups[2].Value, out prepTotal))
            {
                planned = prepTotal;
                pending = Math.Max(0, prepTotal - prepDone);
                flushed = true;
                warmStatus = "finalizando";
            }
            if (line.Contains("pipelines: preload done, leaving") ||
                line.Contains("pipelines: startup queue drained") ||
                line.Contains("every queued pipeline was made") ||
                line.Contains("host pipelines: all made"))
            {
                Match dm = DrainMade.Match(line);
                int drainedTotal;
                if (dm.Success && int.TryParse(dm.Groups[1].Value, out drainedTotal) && drainedTotal > planned)
                    planned = drainedTotal;
                flushed = true;
                pending = 0;
                if (compiler != null && !compiler.SelfExits)
                {
                    stopAfterFlush = true;
                    warmStatus = "finalizando";
                    try { compiler.RequestGracefulStop(); } catch { }
                }
            }
            if (line.Contains("pipeline warm manifest: saved") && stopAfterFlush && compiler != null && !compiler.Done)
            {
                try { compiler.RequestGracefulStop(); } catch { }
            }
        }

        private static void PollCompiler()
        {
            if (compiler == null) return;
            bool ended = compiler.Done;
            try
            {
                using (var stream = new FileStream(compiler.LogFile,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
                {
                    stream.Position = offset;
                    using (var reader = new StreamReader(stream))
                    {
                        string text = reader.ReadToEnd();
                        int length = ended ? text.Length : text.LastIndexOf('\n') + 1;
                        if (length > 0)
                        {
                            text = text.Substring(0,length);
                            offset += System.Text.Encoding.UTF8.GetByteCount(text);
                            foreach (string line in text.Split('\n')) PipelineLine(line);
                        }
                    }
                }
            }
            catch (IOException) { warmStatus = "aguardando log"; }
            if (!ended && flushed && stopAfterFlush && compiler != null)
            {
                try { compiler.RequestGracefulStop(); } catch { }
                ended = compiler.Done;
            }
            if (!ended) return;
            timer.Stop();
            if (warmWatchTimer != null)
            {
                try { warmWatchTimer.Dispose(); } catch { }
                warmWatchTimer = null;
            }
            int exit = compiler.ExitCode;
            compiler.Dispose();
            compiler = null;
            if (canceled) warmStatus = "cancelado";
            else if (exit != 0 && !(flushed && stopAfterFlush)) warmStatus = "falhou · código " + exit;
            else if (!flushed) warmStatus = "encerrado sem confirmação";
            else
            {
                pending = 0;
                if (planned == 0 && madeCount > 0) planned = madeCount;
                warmStatus = planned > 0 ? "concluído" : "sem fila registrada";
            }
        }

        public static Dictionary<string, object> WarmupState()
        {
            lock (WarmSync)
            {
                PollCompiler();
                return new Dictionary<string, object> {
                    { "running", compiler != null }, { "build", warmupBuild }, { "status", warmStatus },
                    { "elapsedSeconds", timer.Elapsed.TotalSeconds }, { "queued", planned },
                    { "pending", pending },
                    { "confirmed", flushed && compiler == null && warmStatus == "concluído" }
                };
            }
        }

        public static Dictionary<string, object> StartWarmup(string buildId)
        {
            lock (Updates.FilesLock)
            lock (WarmSync)
            {
                try
                {
                    PollCompiler();
                    if (compiler != null) throw new IOException("Já existe uma pré-compilação em andamento.");
                    if (string.IsNullOrEmpty(buildId) || buildId != Catalog.Slug(buildId) || buildId == "." || buildId == "..")
                        throw new IOException("Selecione uma build instalada.");
                    Builds.RequireGameClosed();
                    string root = Path.Combine(Paths.Builds,buildId);
                    string exe = FindGameExecutable(buildId);
                    if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) exe = Path.Combine(root,"bin","clancy.exe");
                    if (!File.Exists(exe)) exe = Path.Combine(root,"bin","larp.exe");
                    if (!File.Exists(exe))
                        throw new IOException("Verifique a instalação desta build.");
                    bool selfExits;
                    bool hasPrepare;
                    string prefix = PipelineProcess.Protocol(exe, out selfExits, out hasPrepare);
                    if (prefix.Length == 0)
                        throw new IOException("Sem modo de pré-compilação confirmado para esta build. Nenhum jogo foi aberto.");
                    string game = Builds.GameFolder();
                    if (string.IsNullOrEmpty(game) || !File.Exists(Path.Combine(game,"game_scarlett_master.exe")))
                        throw new IOException("Verifique a instalação e a pasta do jogo.");
                    string list = Path.Combine(root,"cache","pipelines","created-pipelines.bin");
                    bool hasList = File.Exists(list) && new FileInfo(list).Length > 0;
                    bool usePrepareCli = false;
                    if (!hasList)
                    {
                        if (hasPrepare) usePrepareCli = true;
                        else throw new IOException("A build ainda não registrou pipelines. Inicie o jogo uma vez para gerar a lista.");
                    }
                    else if (prefix == "PREPARE_")
                    {
                        usePrepareCli = true;
                    }
                    Builds.PreparePortDependencies(buildId, root, exe);
                    Graphics.SyncForLaunch(buildId);
                    offset = planned = pending = madeCount = 0;
                    canceled = flushed = stopAfterFlush = queuedHasTotal = false;
                    compiler = PipelineProcess.Start(exe, buildId, root, game, prefix, selfExits, usePrepareCli);
                    warmupBuild = buildId;
                    timer.Restart();
                    warmStatus = "iniciando";
                    if (warmWatchTimer != null)
                    {
                        try { warmWatchTimer.Dispose(); } catch { }
                        warmWatchTimer = null;
                    }
                    warmWatchTimer = new Timer(delegate
                    {
                        lock (WarmSync)
                        {
                            try { PollCompiler(); } catch { }
                        }
                    }, null, 1000, 1000);
                    return new Dictionary<string, object> {
                        { "ok", true },
                        { "message", usePrepareCli
                            ? "Pré-compilação offline de shaders iniciada em segundo plano (sem abrir o jogo)."
                            : "Pré-compilação de pipelines iniciada em segundo plano (sem abrir janela)." }
                    };
                }
                catch (Exception ex) { return new Dictionary<string, object> { { "ok", false }, { "error", ex.Message } }; }
            }
        }

        public static Dictionary<string, object> StopWarmup()
        {
            lock (WarmSync)
            {
                PollCompiler();
                if (compiler != null) { compiler.Cancel(); canceled = true; warmStatus = "cancelando"; }
                return new Dictionary<string, object> { { "ok", true }, { "message", warmStatus } };
            }
        }

        public static string FindGameExecutable(string buildId)
        {
            if (string.IsNullOrEmpty(buildId)) return null;
            string buildDir = Path.Combine(Paths.Builds, buildId);
            return FindExecutableInDirectory(buildDir);
        }

        public static string FindExecutableInDirectory(string buildDir)
        {
            if (string.IsNullOrEmpty(buildDir) || !Directory.Exists(buildDir)) return null;

            string manifest = Path.Combine(buildDir, "build.json");
            if (File.Exists(manifest))
            {
                try
                {
                    Dictionary<string, object> data = Json.Obj(Json.Parse(File.ReadAllText(manifest)));
                    string exe = Json.Str(Json.Opt(data, "exe"), "");
                    if (exe.Length > 0 && File.Exists(exe) && !IsHelperExecutable(Path.GetFileName(exe))) return exe;
                }
                catch { }
            }

            string[] preferred = {
                "clancy.exe", "vodka.exe", "larp.exe", "larp-amd.exe", "larp-xmem.exe",
                "minixs.exe", "victory.exe", "revictory.exe", "victory-xmem.exe", "victory-bogdy.exe",
                "jaxe.exe", "miranda.exe", "vesper.exe", "justcity.exe", "darner.exe",
                "mandy.exe", "oceandrive.exe", "cnf.exe", "gta6.exe", "gta6-win64.exe", "game.exe"
            };

            string binDir = Path.Combine(buildDir, "bin");
            string[] roots = Directory.Exists(binDir) ? new[] { binDir, buildDir } : new[] { buildDir };
            foreach (string root in roots)
            {
                foreach (string name in preferred)
                {
                    string direct = Path.Combine(root, name);
                    if (File.Exists(direct)) return direct;
                }
            }

            try
            {
                string[] allExes = Directory.GetFiles(buildDir, "*.exe", SearchOption.AllDirectories);
                foreach (string pref in preferred)
                {
                    foreach (string candidate in allExes)
                    {
                        if (string.Equals(Path.GetFileName(candidate), pref, StringComparison.OrdinalIgnoreCase))
                            return candidate;
                    }
                }

                string best = null;
                long bestSize = -1;
                foreach (string candidate in allExes)
                {
                    string leaf = Path.GetFileName(candidate);
                    if (IsHelperExecutable(leaf)) continue;
                    long len = 0;
                    try { len = new FileInfo(candidate).Length; } catch { }
                    if (len > bestSize)
                    {
                        bestSize = len;
                        best = candidate;
                    }
                }
                if (best != null) return best;
            }
            catch { }
            return null;
        }

        private static bool IsHelperExecutable(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return true;
            string lower = fileName.ToLowerInvariant();
            if (lower == "game_scarlett_master.exe") return true;
            if (lower.Contains("launcher") || lower.Contains("setup") || lower.Contains("install") ||
                lower.Contains("unins") || lower.Contains("crash") || lower.Contains("updater") ||
                lower.Contains("vc_redist") || lower.Contains("dxsetup"))
                return true;
            return false;
        }

        // ------------------------------------------------------------------ tips

        public static List<Dictionary<string, object>> Tips()
        {
            List<Dictionary<string, object>> tips = new List<Dictionary<string, object>>();
            Dictionary<string, object> hardware = Hardware.Report();
            string vendor = Json.Str(Json.PathGetRaw(hardware, "gpu.vendor"), "unknown");
            long vram = Json.Int(Json.PathGetRaw(hardware, "gpu.vramMb"), 0);
            int ram = Json.Int(Json.PathGetRaw(hardware, "ram.totalMb"), 0);
            bool ssd = Json.Bool(Json.PathGetRaw(hardware, "disk.isSsd"), false);
            bool avx2 = Json.Bool(Json.PathGetRaw(hardware, "features.avx2"), false);

            AddTip(tips, "critical", "Fixe o preset de graficos antes de jogar",
                "Trocar resolucao, sombras ou upscaler invalida os pipelines ja compilados e o jogo recompila tudo de novo. Escolha um preset, jogue com ele e so mude quando sair uma atualizacao do build.");
            AddTip(tips, "critical", "Nao limpe a pasta de shaders/pipelines",
                "O cache de pipelines e o que evita o travamento. Apagar essa pasta faz o jogo recompilar tudo na sua frente. O launcher nunca a remove.");
            AddTip(tips, "high", "Pré-compilação em segundo plano", "Use a lista registrada pela build.");

            if (!ssd)
                AddTip(tips, "high", "Use SSD para o build e o cache",
                    "Compilar pipelines em HD Mecanico gera travamentos de varios segundos. Mova o build e a pasta de cache para o SSD.");
            else
                AddTip(tips, "medium", "Mantenha o cache no SSD",
                    "Seu disco ja e SSD: garanta que o build e o cache de pipelines fiquem nele e nao em pastas de rede ou HD externo.");

            if (ram < 32000)
                AddTip(tips, "high", "Feche o que nao for necessario antes de jogar",
                    "Com " + (ram / 1024) + " GB de RAM, o sistema sobra pouca memoria para o streaming de texturas. Use 'Limpar RAM' antes de entrar.");
            else
                AddTip(tips, "medium", "Mantenha 32 GB ou mais",
                    "Sua RAM e suficiente, mas o streaming de texturas ainda compete com o sistema: deixar o launcher fechado durante o jogo ajuda.");

            if (vendor == "nvidia" && vram >= 8000)
                AddTip(tips, "medium", "DLSS em modo Quality",
                    "Com " + (vram / 1024) + " GB de VRAM, o preset Balanced 1440p + DLSS costuma ser o melhor equilibrio entre nitidez e FPS.");
            else if (vendor == "amd")
                AddTip(tips, "medium", "FSR 3.1 e o caminho natural",
                    "Em placas AMD use FSR no lugar de DLSS: o launcher mantem o preset Performance 1080p com FSR Balanced como padrao.");

            if (!avx2)
                AddTip(tips, "critical", "CPU sem AVX2",
                    "Os builds de Xbox Series X exigem AVX2 no processador. Sem ele, o build pode nao inicializar ou rodar muito lento.");

            AddTip(tips, "medium", "Desative overlays antes de jogar",
                    "Game Bar, Discord e GeForce Overlay competing por GPU causam quedas de quadro. Use a aba Otimizar para desligar o Game Bar.");
            AddTip(tips, "low", "Plano de energia Alto Desempenho",
                    "O plano 'Equilibrado' reduz o clock da CPU durante o jogo. A aba Otimizar ativa o plano 'Alto Desempenho' com um clique.");

            return tips;
        }

        private static void AddTip(List<Dictionary<string, object>> tips, string severity, string title, string body)
        {
            tips.Add(new Dictionary<string, object>
            {
                { "severity", severity },
                { "title", title },
                { "body", body }
            });
        }
    }
}
