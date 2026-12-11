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
        private static readonly string[] ProtectedProcesses =
        {
            "system", "system idle", "registry", "memcompression", "csrss", "smss", "wininit", "services",
            "lsass", "svchost", "winlogon", "fontdrvhost", "dwm", "sihost", "ctfmon", "explorer",
            "audiodg", "wmiprvse", "w3wp", "searchindexer", "vmmem", "vmmemwsl", "searchapp",
            "shellexperiencehost", "startmenuexperiencehost", "runtimebroker", "textinputhost", "systemsettings"
        };

        private static readonly string[] TrimPriority =
        {
            "chrome", "msedge", "firefox", "opera", "brave", "discord", "telegram", "spotify", "steam",
            "epicgameslauncher", "battle.net", "battlenet", "obs64", "obs32", "photoshop", "premiere",
            "lightshop", "onedrive", "dropbox", "notion", "slack", "teams", "whatsapp", "zoom"
        };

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

        public static Dictionary<string, object> TrimRam(bool includeBrowsers, bool includeLaunchers)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            long before = Json.Int(RamInfo()["availableMb"], 0);
            int trimmed = 0;
            List<string> names = new List<string>();

            Process[] processes = Process.GetProcesses();
            foreach (Process process in processes)
            {
                try
                {
                    string name = process.ProcessName.ToLowerInvariant();
                    if (IsProtected(name)) continue;

                    bool match = false;
                    foreach (string candidate in TrimPriority)
                    {
                        if (!name.StartsWith(candidate, StringComparison.OrdinalIgnoreCase)) continue;
                        match = true;
                        if (candidate == "chrome" || candidate == "msedge" || candidate == "firefox" ||
                            candidate == "brave" || candidate == "opera")
                        {
                            if (!includeBrowsers) { match = false; break; }
                        }
                        else if (candidate == "discord" || candidate == "steam" || candidate == "epicgameslauncher" ||
                                 candidate == "battle.net" || candidate == "battlenet")
                        {
                            if (!includeLaunchers) { match = false; break; }
                        }
                        break;
                    }
                    if (!match) continue;

                    Native.EmptyWorkingSet(process.Handle);
                    trimmed++;
                    names.Add(process.ProcessName);
                }
                catch { }
                finally { process.Dispose(); }
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            long after = Json.Int(RamInfo()["availableMb"], 0);

            result["ok"] = true;
            result["trimmed"] = trimmed;
            result["processes"] = names.ToArray();
            result["freedMb"] = Math.Max(0, after - before);
            result["availableBeforeMb"] = before;
            result["availableAfterMb"] = after;
            result["message"] = trimmed == 0
                ? "Nenhum processo em segundo plano elegivel foi encontrado."
                : trimmed + " processo(s) limpo(s), " + Math.Max(0, after - before) + " MB liberados.";
            return result;
        }

        private static bool IsProtected(string name)
        {
            foreach (string protectedName in ProtectedProcesses)
            {
                if (name == protectedName) return true;
            }
            return false;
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
        private static string warmupBuild = "", warmStatus = "aguardando";
        private static int planned, pending;
        private static long offset;
        private static bool canceled, flushed;
        private static readonly Stopwatch timer = new Stopwatch();
        private static readonly Queue<KeyValuePair<double,int>> samples = new Queue<KeyValuePair<double,int>>();
        private static double eta, lastSample;
        private static readonly Regex QueueCount = new Regex(@"\blisted=\d+\s+queued=(\d+)");
        private static readonly Regex Remaining = new Regex(@"\((\d+) being made\)");

        internal static void PipelineLine(string line, double seconds)
        {
            Match queue = QueueCount.Match(line);
            if (queue.Success && int.TryParse(queue.Groups[1].Value, out planned))
            {
                pending = planned;
                warmStatus = planned > 0 ? "compilando" : "fila vazia";
                samples.Clear();
                eta = 0;
            }
            Match left = Remaining.Match(line);
            int count;
            if (left.Success && int.TryParse(left.Groups[1].Value, out count))
            {
                if (count > pending) { samples.Clear(); eta = 0; }
                pending = count;
                lastSample = seconds;
                samples.Enqueue(new KeyValuePair<double,int>(seconds,count));
                while (samples.Count > 1 && seconds - samples.Peek().Key > 120) samples.Dequeue();
                double interval = seconds - samples.Peek().Key;
                int completed = samples.Peek().Value - count;
                eta = interval >= 15 && completed > 0 ? count * interval / completed : 0;
                warmStatus = count > 0 ? "compilando" : "finalizando";
            }
            if (line.Contains("pipelines: preload done, leaving")) flushed = true;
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
                            foreach (string line in text.Split('\n')) PipelineLine(line,timer.Elapsed.TotalSeconds);
                        }
                    }
                }
            }
            catch (IOException) { warmStatus = "aguardando log"; }
            if (!ended) return;
            timer.Stop();
            int exit = compiler.ExitCode;
            compiler.Dispose();
            compiler = null;
            eta = 0;
            if (canceled) warmStatus = "cancelado";
            else if (exit != 0) warmStatus = "falhou · código " + exit;
            else if (!flushed) warmStatus = "encerrado sem confirmação";
            else { pending = 0; warmStatus = planned > 0 ? "concluído" : "sem fila registrada"; }
        }

        public static Dictionary<string, object> WarmupState()
        {
            lock (WarmSync)
            {
                PollCompiler();
                return new Dictionary<string, object> {
                    { "running", compiler != null }, { "build", warmupBuild }, { "status", warmStatus },
                    { "elapsedSeconds", timer.Elapsed.TotalSeconds }, { "queued", planned },
                    { "pending", pending }, { "etaSeconds", timer.Elapsed.TotalSeconds-lastSample < 30 ? eta : 0 },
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
                    string exe = Path.Combine(root,"bin","clancy.exe");
                    if (!File.Exists(exe)) exe = Path.Combine(root,"bin","larp.exe");
                    string prefix = PipelineProcess.Protocol(exe);
                    if (prefix.Length == 0)
                        throw new IOException("Sem modo de pré-compilação confirmado para esta build. Nenhum jogo foi aberto.");
                    string game = Builds.GameFolder();
                    if (!File.Exists(exe) || !File.Exists(Path.Combine(game,"game_scarlett_master.exe")))
                        throw new IOException("Verifique a instalação e a pasta do jogo.");
                    string list = Path.Combine(root,"cache","pipelines","created-pipelines.bin");
                    if (!File.Exists(list) || new FileInfo(list).Length == 0)
                        throw new IOException("A build ainda não registrou pipelines. Inicie o jogo uma vez para gerar a lista.");
                    Graphics.SyncForLaunch(buildId);
                    compiler = PipelineProcess.Start(exe,root,game,prefix);
                    warmupBuild = buildId;
                    offset = planned = pending = 0;
                    canceled = flushed = false;
                    samples.Clear();
                    lastSample = eta = 0;
                    timer.Restart();
                    warmStatus = "iniciando";
                    return new Dictionary<string, object> { { "ok", true }, { "message", "Pré-compilação iniciada em segundo plano." } };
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
            if (!Directory.Exists(buildDir)) return null;

            string manifest = Path.Combine(buildDir, "build.json");
            if (File.Exists(manifest))
            {
                try
                {
                    Dictionary<string, object> data = Json.Obj(Json.Parse(File.ReadAllText(manifest)));
                    string exe = Json.Str(Json.Opt(data, "exe"), "");
                    if (exe.Length > 0 && File.Exists(exe)) return exe;
                }
                catch { }
            }

            string[] preferred = { "gta6.exe", "gta6-win64.exe", "gta.exe", "game.exe", "launcher.exe", "victory.exe", "vertex.exe" };
            foreach (string name in preferred)
            {
                string path = Path.Combine(buildDir, name);
                if (File.Exists(path)) return path;
            }
            try
            {
                string[] exes = Directory.GetFiles(buildDir, "*.exe", SearchOption.TopDirectoryOnly);
                if (exes.Length > 0) return exes[0];
            }
            catch { }
            return null;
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
            AddTip(tips, "high", "Pré-compilação em segundo plano", "Use a lista registrada pela build. A estimativa acompanha o ritmo da fila.");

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
