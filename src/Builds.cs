using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace HaruLauncher
{
    public static class Builds
    {
        internal const string VodkaId = "vodka-custom";
        internal static string VodkaExe
        {
            get
            {
                string envPath = Environment.GetEnvironmentVariable("LARP_HARU_VODKA");
                string[] candidates = !string.IsNullOrEmpty(envPath)
                    ? new[] { envPath }
                    : new[]
                    {
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vodka-custom.exe"),
                        Path.Combine(Paths.Builds, VodkaId, "vodka-custom.exe")
                    };
                foreach (string path in candidates)
                {
                    if (!string.IsNullOrEmpty(path) && File.Exists(path) && Path.IsPathRooted(path) &&
                        string.Equals(Path.GetFileName(path), "vodka-custom.exe", StringComparison.OrdinalIgnoreCase))
                        return Path.GetFullPath(path);
                }
                return "";
            }
        }

        private static readonly object ConsoleLock = new object();
        private static readonly Queue<string> ConsoleLines = new Queue<string>();
        private static string consoleBuild = "";
        private static int consoleSession;
        private static int? consoleExitCode;
        private static volatile int gamePid;
        internal static int GamePid { get { return gamePid; } }

        internal static void RequireGameClosed()
        {
            if (gamePid != 0)
            {
                try
                {
                    using (var game = Process.GetProcessById(gamePid))
                        if (!game.HasExited) throw new IOException("Feche o jogo antes de continuar.");
                }
                catch (ArgumentException) { }
            }
            foreach (string name in new[] { "clancy", "larp", "vodka", VodkaId })
                foreach (var game in Process.GetProcessesByName(name))
                    using (game)
                        if (!game.HasExited) throw new IOException("Feche o jogo antes de continuar.");
        }

        public static Dictionary<string, object> GameConsole()
        {
            lock (ConsoleLock)
                return new Dictionary<string, object> { { "build", consoleBuild }, { "lines", ConsoleLines.ToArray() } };
        }

        internal static int? ConsoleExitCode(int session)
        {
            lock (ConsoleLock) return session == consoleSession ? consoleExitCode : null;
        }

        public static Dictionary<string, object> Readiness(string buildId)
        {
            string game = GameFolder();
            string runner = "";
            foreach (var build in Installed())
                if (Json.Str(Json.Opt(build, "id"), "") == buildId)
                    runner = Json.Str(Json.Opt(build, "exe"), "");
            bool clancy = buildId == "clancy";
            return new Dictionary<string, object>
            {
                { "game", game.Length > 0 && File.Exists(Path.Combine(game, "game_scarlett_master.exe")) },
                { "build", File.Exists(runner) },
                { "directX", !clancy || File.Exists(Path.Combine(Paths.Builds, "clancy", "bin", "D3D12", "D3D12Core.dll")) },
                { "clancy", clancy }
            };
        }

        private static void WriteConsole(int session, string line)
        {
            if (line == null) return;
            lock (ConsoleLock)
            {
                if (session != consoleSession) return;
                ConsoleLines.Enqueue(line.Length > 2000 ? line.Substring(0, 2000) + "…" : line);
                while (ConsoleLines.Count > 400) ConsoleLines.Dequeue();
            }
        }
        public static Dictionary<string, object> DownloadRelease(string id, bool install)
        {
            Dictionary<string, object> build = null;
            foreach (Dictionary<string, object> candidate in Catalog.Builds(false))
                if (Json.Str(Json.Opt(candidate, "id"), "") == id) { build = candidate; break; }
            if (build == null) return new Dictionary<string, object> { { "ok", false }, { "error", "Build nao encontrada no catalogo." } };

            string repo = Json.Str(Json.Opt(build, "repo"), "");
            if (repo.Length == 0)
            {
                Match match = Regex.Match(Json.Str(Json.Opt(build, "repoUrl"), ""), @"github\.com/([^/?#]+/[^/?#]+)", RegexOptions.IgnoreCase);
                if (match.Success) repo = match.Groups[1].Value.TrimEnd('.');
            }
            if (!System.Text.RegularExpressions.Regex.IsMatch(repo, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$"))
                return new Dictionary<string, object> { { "ok", false }, { "error", "Este build nao informa um repositorio GitHub para buscar releases." } };

            bool larp = IsLarpCity(repo, Json.Str(Json.Opt(build, "repoUrl"), ""));
            if (larp) repo = "larpcity/larp";
            if (install && id != "clancy" && !larp)
                return new Dictionary<string, object> { { "ok", false }, { "error", "Esta build ainda não tem instalação integrada." } };
            string vendor = install && larp ? Json.Str(Json.PathGetRaw(Hardware.Report(), "gpu.vendor"), "") : "";
            Dictionary<string, object> release = Mods.LatestRelease(repo, true);
            if (release == null) return new Dictionary<string, object> { { "ok", false }, { "error", "Nao foi possivel consultar a ultima release deste projeto." } };

            Dictionary<string, object> selected = null;
            int selectedPriority = int.MaxValue;
            foreach (Dictionary<string, object> asset in Json.List(Json.Opt(release, "assets")))
            {
                string name = Json.Str(Json.Opt(asset, "name"), "");
                string ext = Path.GetExtension(name).ToLowerInvariant();
                if (install && larp &&
                    ((vendor != "amd" && vendor != "nvidia") || !name.EndsWith("-FULL.zip", StringComparison.OrdinalIgnoreCase) ||
                    name.IndexOf("windows", StringComparison.OrdinalIgnoreCase) < 0 ||
                    (name.IndexOf("-amd-", StringComparison.OrdinalIgnoreCase) >= 0) != (vendor == "amd"))) continue;
                int priority = ext == ".zip" ? 0 : install ? int.MaxValue : (ext == ".7z" ? 1 : ext == ".exe" ? 2 : ext == ".msi" ? 3 : ext == ".msix" ? 4 : int.MaxValue);
                if (priority < selectedPriority && name.Length > 0)
                {
                    selected = asset;
                    selectedPriority = priority;
                }
            }
            if (selected == null) return new Dictionary<string, object> { { "ok", false }, { "error", "A ultima release nao oferece um arquivo executavel ou pacote para download." } };

            string expectedSha256 = "";
            if (install)
            {
                string zipName = Json.Str(Json.Opt(selected, "name"), "");
                Match digest = Regex.Match(Json.Str(Json.Opt(selected, "digest"), ""), @"^sha256:([0-9a-fA-F]{64})$");
                if (digest.Success) expectedSha256 = digest.Groups[1].Value;
                if (larp && expectedSha256.Length == 0)
                {
                    if (zipName == "larp-v1.3.0-amd-windows-amd-FULL.zip") expectedSha256 = "e767d83f171e1fbbe5526382f6fc766b973d24fcb01e4c45d59fa1bdea256f73";
                    if (zipName == "larp-v1.3.0-windows-FULL.zip") expectedSha256 = "4b8e5aa91feb90ff199679624efef402dc9864d11773533fc7d075d734873be7";
                }
                foreach (Dictionary<string, object> asset in Json.List(Json.Opt(release, "assets")))
                {
                    if (expectedSha256.Length > 0) break;
                    if (!string.Equals(Json.Str(Json.Opt(asset, "name"), ""), zipName + ".sha256", StringComparison.OrdinalIgnoreCase)) continue;
                    string checksumUrl = Json.Str(Json.Opt(asset, "browser_download_url"), "");
                    if (!checksumUrl.StartsWith("https://github.com/" + repo + "/releases/download/", StringComparison.OrdinalIgnoreCase)) break;
                    string checksumText = Net.Get(checksumUrl, 20000);
                    Match checksum = Regex.Match(checksumText ?? "", @"\b([0-9a-fA-F]{64})\b");
                    if (checksum.Success) expectedSha256 = checksum.Groups[1].Value.ToLowerInvariant();
                    break;
                }
                if (expectedSha256.Length == 0)
                    return new Dictionary<string, object> { { "ok", false }, { "error", "A release não publicou um SHA-256 verificável para o pacote." } };
            }

            string url = Json.Str(Json.Opt(selected, "browser_download_url"), "");
            Uri parsedUrl;
            if (!Uri.TryCreate(url, UriKind.Absolute, out parsedUrl) || parsedUrl.Scheme != Uri.UriSchemeHttps ||
                !string.Equals(parsedUrl.Host, "github.com", StringComparison.OrdinalIgnoreCase) ||
                !url.StartsWith("https://github.com/" + repo + "/releases/download/", StringComparison.OrdinalIgnoreCase))
                return new Dictionary<string, object> { { "ok", false }, { "error", "O link do arquivo da release nao e valido." } };

            string filename = Path.GetFileName(Json.Str(Json.Opt(selected, "name"), ""));
            filename = System.Text.RegularExpressions.Regex.Replace(filename, @"[^A-Za-z0-9._-]", "_");
            if (filename.Length == 0) return new Dictionary<string, object> { { "ok", false }, { "error", "Nome de arquivo invalido na release." } };
            string folder = install
                ? Paths.Cache
                : Path.Combine(Paths.Builds, "_downloads", Catalog.Slug(id));
            Paths.Ensure(folder);
            string destination = Path.Combine(folder, install ? Guid.NewGuid().ToString("N") + "-" + filename : filename);
            DownloadJob job = Downloads.Start(Json.Str(Json.Opt(build, "name"), id) + " " + Json.Str(Json.Opt(release, "tag_name"), "release"), url, destination, "build-release");
            return new Dictionary<string, object>
            {
                { "ok", true }, { "job", job.ToDict() }, { "filename", filename },
                { "version", Json.Str(Json.Opt(release, "tag_name"), "latest") },
                { "archive", destination }, { "repoUrl", larp ? "https://github.com/larpcity/larp" : Json.Str(Json.Opt(build, "repoUrl"), "") },
                { "sha256", expectedSha256 }
            };
        }

        internal static bool IsLarpCity(string repo, string url)
        {
            return string.Equals(repo, "larpcity/larp", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Updates.OwnerRepo(url), "larpcity/larp", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(url.TrimEnd('/'), "https://git.larpcity.xyz/larpcity/larp", StringComparison.OrdinalIgnoreCase);
        }

        public static List<Dictionary<string, object>> Installed()
        {
            List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
            string custom = VodkaExe;
            if (custom.Length != 0)
            {
                string profile = Workspace.BuildFolder(VodkaId);
                result.Add(new Dictionary<string, object>
                {
                    { "id", VodkaId }, { "name", "VODKA Custom" }, { "external", true },
                    { "path", profile }, { "root", profile }, { "size", new FileInfo(custom).Length },
                    { "exe", custom }, { "exeExists", true }, { "saveTransfer", false },
                    { "saveCount", CountFiles(Path.Combine(profile, "data", "7952987A", "saves")) }
                });
            }
            if (!Directory.Exists(Paths.Builds)) return result;

            foreach (string dir in Directory.GetDirectories(Paths.Builds))
            {
                string id = Path.GetFileName(dir);
                if (string.Equals(id, VodkaId, StringComparison.OrdinalIgnoreCase) || id.StartsWith("_", StringComparison.Ordinal)) continue;
                Dictionary<string, object> manifest = new Dictionary<string, object>();
                string manifestPath = Path.Combine(dir, "build.json");
                if (File.Exists(manifestPath))
                {
                    try { manifest = Json.Obj(Json.Parse(File.ReadAllText(manifestPath))); }
                    catch { manifest = new Dictionary<string, object>(); }
                }

                Dictionary<string, object> entry = new Dictionary<string, object>();
                entry["id"] = id;
                entry["name"] = Json.Str(Json.Opt(manifest, "name"), PrettyName(id));
                entry["path"] = dir;
                entry["size"] = DirectorySizeSafe(dir);
                try
                {
                    DirectoryInfo info = new DirectoryInfo(dir);
                    entry["modified"] = info.LastWriteTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                }
                catch { entry["modified"] = ""; }
                entry["origin"] = Json.Str(Json.Opt(manifest, "origin"), "");
                string externalRoot = Json.Str(Json.Opt(manifest, "root"), "");
                if (externalRoot.Length == 0) externalRoot = dir;
                entry["root"] = externalRoot;
                entry["repoUrl"] = Json.Str(Json.Opt(manifest, "repoUrl"), "");
                entry["saveTransfer"] = id == "clancy" || id == "kaique" || id == "larpcity" ||
                    IsLarpCity("", Json.Str(entry["repoUrl"], ""));
                entry["version"] = Json.Str(Json.Opt(manifest, "version"), "");
                entry["previousVersion"] = Updates.PreviousVersion(id);

                string exe = Json.Str(Json.Opt(manifest, "exe"), "");
                string expectedExe = "";
                if (id == "clancy") expectedExe = Path.Combine(dir, "bin", "clancy.exe");
                else if (id == "kaique") expectedExe = Path.Combine(dir, "bin", "clancy.exe");
                else if (id == "larpcity") expectedExe = Path.Combine(dir, "bin", "larp.exe");
                else if (id == "gta6") expectedExe = Path.Combine(dir, "game_scarlett_master.exe");
                if (File.Exists(expectedExe)) exe = expectedExe;
                if (exe.Length > 0 && !File.Exists(exe))
                {
                    string leaf = Path.GetFileName(exe);
                    string[] relocated = Directory.GetFiles(dir, leaf, SearchOption.AllDirectories);
                    if (relocated.Length > 0)
                    {
                        exe = relocated[0];
                        manifest["exe"] = exe;
                        try { File.WriteAllText(manifestPath, Json.Serialize(manifest)); } catch { }
                    }
                }
                if (exe.Length == 0 || !File.Exists(exe))
                {
                    string found = Optimizer.FindGameExecutable(id);
                    if (!string.IsNullOrEmpty(found) && File.Exists(found)) exe = found;
                }
                entry["exe"] = exe;
                entry["exeExists"] = exe.Length > 0 && File.Exists(exe);
                bool versionKnown = Json.Str(Json.Opt(entry, "version"), "").Length > 0;
                if (!versionKnown && id == "clancy" && File.Exists(Path.Combine(dir, "VERSION")))
                    entry["version"] = File.ReadAllText(Path.Combine(dir, "VERSION")).Trim();
                else if (!versionKnown && id == "kaique" && File.Exists(Path.Combine(dir, "bin", "clancy.exe")))
                    entry["version"] = "local";
                else if (!versionKnown && id == "larpcity" && File.Exists(Path.Combine(dir, "BUILD.txt")))
                    entry["version"] = File.ReadAllText(Path.Combine(dir, "BUILD.txt")).Trim();
                entry["root"] = dir;
                entry["hasMods"] = Directory.Exists(Path.Combine(dir, "mods")) || Directory.Exists(Path.Combine(dir, "HaruLauncherMods"));
                entry["saveCount"] = CountFiles(Path.Combine(dir, "data", "7952987A", "saves")) + CountFiles(Path.Combine(dir, "saves"));
                entry["modCount"] = CountFiles(Path.Combine(dir, "mods")) + CountFiles(Path.Combine(dir, "HaruLauncherMods"));
                result.Add(entry);
            }
            result.Sort(delegate (Dictionary<string, object> a, Dictionary<string, object> b)
            {
                return Json.Str(Json.Opt(b, "modified"), "").CompareTo(Json.Str(Json.Opt(a, "modified"), ""));
            });
            return result;
        }

        /// <summary>Tamanho da pasta sem travar o servidor: cacheia por 5 minutos.</summary>
        private static readonly Dictionary<string, object[]> SizeCache = new Dictionary<string, object[]>();

        private static long DirectorySizeSafe(string dir)
        {
            lock (SizeCache)
            {
                object[] cached;
                if (SizeCache.TryGetValue(dir, out cached) && DateTime.Now - (DateTime)cached[0] < TimeSpan.FromMinutes(5))
                    return (long)cached[1];
            }
            long size = Net.DirSize(dir);
            lock (SizeCache) { SizeCache[dir] = new object[] { DateTime.Now, size }; }
            return size;
        }

        private static int CountFiles(string dir)
        {
            int count = 0;
            try
            {
                foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) count++;
            }
            catch { }
            return count;
        }

        public static string PrettyName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "Build";
            string[] parts = id.Split('-');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length > 0) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            }
            return string.Join(" ", parts);
        }

        public static Dictionary<string, object> Install(string buildId, string name, string archivePath, string sourceUrl, string repoUrl, string version, string archiveSha256)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;
            try
            {
                string id = Catalog.Slug(buildId.Length > 0 ? buildId : name);
                bool larp = IsLarpCity("", repoUrl);
                if (id == "clancy" || larp)
                {
                    if (!Regex.IsMatch(archiveSha256 ?? "", @"^[0-9a-fA-F]{64}$"))
                        throw new InvalidDataException("O pacote Clancy nao tem um SHA-256 valido para verificacao.");
                    string actualSha256;
                    using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                    using (FileStream stream = File.OpenRead(archivePath))
                        actualSha256 = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                    if (!string.Equals(actualSha256, archiveSha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("O SHA-256 do pacote Clancy nao corresponde ao publicado pelo release.");
                }
                string dir = Workspace.BuildFolder(id);
                if (id == "clancy" || larp)
                {
                    if (Directory.Exists(dir)) throw new IOException("A pasta da build já existe. Use Atualizações para preservar a instalação.");
                    string stage = Path.Combine(Paths.Cache, "install-" + Guid.NewGuid().ToString("N"));
                    Net.ExtractZip(archivePath, stage, null);
                    string executable = larp ? "larp.exe" : "clancy.exe";
                    string unpacked = stage;
                    string[] folders = Directory.GetDirectories(stage);
                    if (folders.Length == 1 && Directory.GetFiles(stage).Length == 0 && !File.Exists(Path.Combine(stage, "bin", executable)))
                        unpacked = folders[0];
                    if (!File.Exists(Path.Combine(unpacked, "bin", executable)))
                        throw new IOException("A release não contém o executável esperado em bin.");
                    Directory.Move(unpacked, dir);
                    if (unpacked != stage) Directory.Delete(stage);
                }
                else
                {
                    Paths.Ensure(dir);
                    Net.ExtractZip(archivePath, dir, null);
                }

                string manifest = Path.Combine(dir, "build.json");
                Dictionary<string, object> meta = new Dictionary<string, object>();
                if (File.Exists(manifest))
                {
                    try { meta = Json.Obj(Json.Parse(File.ReadAllText(manifest))); }
                    catch { meta = new Dictionary<string, object>(); }
                }
                meta["id"] = id;
                meta["name"] = name.Length > 0 ? name : id;
                meta["sourceUrl"] = sourceUrl ?? "";
                meta["repoUrl"] = repoUrl ?? "";
                if (!meta.ContainsKey("root")) meta["root"] = dir;
                if (!meta.ContainsKey("exe"))
                {
                    string discovered = larp ? Path.Combine(dir, "bin", "larp.exe") : id == "clancy"
                        ? Path.Combine(dir, "bin", "clancy.exe")
                        : Optimizer.FindGameExecutable(id);
                    if (!string.IsNullOrEmpty(discovered)) meta["exe"] = discovered;
                }
                meta["version"] = version ?? "";
                meta["installedAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                File.WriteAllText(manifest, Json.Serialize(meta));

                string dependencyWarning = id == "clancy" ? PrepareClancyDependencies(dir) : "";

                result["ok"] = true;
                result["id"] = id;
                result["message"] = "Build instalada em builds/" + id + ".";
                if (dependencyWarning.Length > 0) result["warning"] = dependencyWarning;
            }
            catch (Exception ex)
            {
                result["error"] = ex.Message;
            }
            return result;
        }

        private static string PrepareClancyDependencies(string buildDir)
        {
            string bin = Path.Combine(buildDir, "bin");
            string agility = Path.Combine(bin, "D3D12", "D3D12Core.dll");
            string fsr = Path.Combine(bin, "fsr", "amd_fidelityfx_loader_dx12.dll");
            if (File.Exists(agility) && File.Exists(fsr)) return "";

            string launcher = Path.Combine(buildDir, "Clancy Launcher.exe");
            if (!File.Exists(launcher)) return "Clancy instalado; abra Clancy Launcher.exe uma vez para preparar as dependencias.";
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(launcher, "--get-deps");
                info.WorkingDirectory = buildDir;
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.RedirectStandardOutput = true;
                info.RedirectStandardError = true;
                using (Process process = Process.Start(info))
                {
                    if (process == null) return "Clancy instalado, mas nao foi possivel preparar as dependencias.";
                    if (!process.WaitForExit(180000))
                    {
                        try { process.Kill(); } catch { }
                        return "O preparo das dependencias do Clancy excedeu o tempo limite. Abra Clancy Launcher.exe para tentar novamente.";
                    }
                    string output = process.StandardOutput.ReadToEnd();
                    string error = process.StandardError.ReadToEnd();
                    if (process.ExitCode == 0 && File.Exists(agility) && File.Exists(fsr)) return "";
                    Log.Write("builds.clancy-deps", output + " " + error);
                    return "Clancy instalado; nao foi possivel completar as dependencias. Abra Clancy Launcher.exe e use os botoes Baixar do painel Status.";
                }
            }
            catch (Exception ex)
            {
                Log.Write("builds.clancy-deps", ex.Message);
                return "Clancy instalado; falhou o preparo das dependencias. Abra Clancy Launcher.exe para concluir.";
            }
        }

        /// <summary>
        /// Remove uma build. Com deleteFiles o launcher apaga de fato os arquivos da build
        /// (a pasta installada e o registro), liberando espaco. Sem isso, so o registro e
        /// removido e a pasta fica intacta.
        /// </summary>
        public static Dictionary<string, object> Uninstall(string buildId, bool deleteFiles)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;

            if (string.Equals(buildId, VodkaId, StringComparison.OrdinalIgnoreCase))
                return new Dictionary<string, object> { { "ok", false }, { "error", "External build / Build externa." } };
            string registry = Workspace.BuildFolder(buildId);
            string manifest = Workspace.BuildManifest(buildId);

            Dictionary<string, object> data = new Dictionary<string, object>();
            if (File.Exists(manifest))
            {
                try { data = Json.Obj(Json.Parse(File.ReadAllText(manifest))); }
                catch { data = new Dictionary<string, object>(); }
            }
            else if (!Directory.Exists(registry))
            {
                result["error"] = "Build nao encontrada.";
                return result;
            }

            string exe = Json.Str(Json.Opt(data, "exe"), "");
            string currentGameFolder = GameFolder();
            string buildRoot = Path.GetFullPath(Paths.Builds).TrimEnd('\\');
            List<string> removed = new List<string>();
            long freed = 0;

            if (deleteFiles)
            {
                // Só apaga diretórios-filhos diretos de Builds. Nunca aceita caminho vindo
                // de um manifesto para fora da pasta dedicada, nem a pasta-raiz inteira.
                // Arquivos gerenciados pelo launcher ficam sempre no diretorio exclusivo Builds/<id>.
                // Nunca apaga root externo, mesmo se um manifesto legado ainda apontar para ele.
                string deleteRoot = registry;
                string fullDeleteRoot = Path.GetFullPath(deleteRoot).TrimEnd('\\');
                if (string.Equals(fullDeleteRoot, buildRoot, StringComparison.OrdinalIgnoreCase) ||
                    !fullDeleteRoot.StartsWith(buildRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    result["error"] = "Por seguranca, so e permitido apagar builds dentro de " + buildRoot + ".";
                    return result;
                }
                if (currentGameFolder.Length > 0 &&
                    (string.Equals(fullDeleteRoot, Path.GetFullPath(currentGameFolder).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) ||
                     Path.GetFullPath(currentGameFolder).StartsWith(fullDeleteRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                {
                    result["error"] = "Esta pasta contem o titulo do jogo. Ele nao sera apagado.";
                    return result;
                }

                if (Directory.Exists(deleteRoot))
                {
                    freed += Net.DirSize(deleteRoot);
                    try
                    {
                        Directory.Delete(deleteRoot, true);
                        removed.Add(deleteRoot);
                    }
                    catch (Exception ex)
                    {
                        result["error"] = "Nao foi possivel apagar " + deleteRoot + ": " + ex.Message;
                        return result;
                    }
                }

                if (!string.Equals(fullDeleteRoot, Path.GetFullPath(registry).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) && Directory.Exists(registry))
                {
                    freed += Net.DirSize(registry);
                    try
                    {
                        Directory.Delete(registry, true);
                        removed.Add(registry);
                    }
                    catch (Exception ex)
                    {
                        result["error"] = "Nao foi possivel apagar o registro da build: " + ex.Message;
                        return result;
                    }
                }
            }
            else
            {
                if (Directory.Exists(registry))
                {
                    try { Directory.Delete(registry, true); removed.Add(registry); }
                    catch (Exception ex) { result["error"] = ex.Message; return result; }
                }
            }

            result["ok"] = true;
            result["removed"] = removed;
            result["freedBytes"] = freed;
            result["message"] = deleteFiles
                ? "Build removida. " + Fmt.Bytes(freed) + " liberados."
                : "Registro da build removido (arquivos mantidos).";
            Log.Write("builds", "build " + buildId + " removida: " + result["message"]);
            return result;
        }

        /// <summary>Pasta do titulo do jogo (protegida contra exclusao).</summary>
        public static string GameFolder()
        {
            try
            {
                string manifest = Path.Combine(Workspace.GameRoot, "game.json");
                if (File.Exists(manifest))
                {
                    Dictionary<string, object> data = Json.Obj(Json.Parse(File.ReadAllText(manifest)));
                    return Json.Str(Json.Opt(data, "path"), "");
                }
            }
            catch { }
            return "";
        }

        public static Dictionary<string, object> ClancyConfig(string kind, Dictionary<string, object> changes)
        {
            string root = Workspace.BuildFolder("clancy");
            if (!File.Exists(Path.Combine(root, "bin", "clancy.exe")))
                return new Dictionary<string, object> { { "ok", false }, { "error", "Instale o Clancy Larp primeiro." } };
            string file;
            if (kind == "controls") file = Path.Combine(root, "controls.ini");
            else if (kind == "graphics") file = Path.Combine(root, "data", "7952987A", "settings.ini");
            else return new Dictionary<string, object> { { "ok", false }, { "error", "Perfil desconhecido." } };
            string[] keys = kind == "controls"
                ? new[] { "move_up", "move_down", "move_left", "move_right", "sprint", "crouch", "reload", "enter_vehicle", "cover", "weapon_wheel", "view", "menu", "pause", "shoot_key", "aim_key" }
                : Graphics.SharedKeys;
            List<string> lines = File.Exists(file) ? new List<string>(File.ReadAllLines(file)) : new List<string>();
            Dictionary<string, object> values = new Dictionary<string, object>();
            Dictionary<string, object> shared = kind == "graphics" ? Graphics.ReadShared() : null;
            foreach (string key in keys)
            {
                string pattern = @"^\s*" + key + @"\s*=\s*";
                string value = "";
                foreach (string line in lines)
                    if (Regex.IsMatch(line, pattern, RegexOptions.IgnoreCase))
                        value = Regex.Replace(line, pattern, "", RegexOptions.IgnoreCase).Trim();
                if (shared != null && shared.ContainsKey(key)) value = Json.Str(shared[key], "");
                if (changes != null && changes.ContainsKey(key))
                {
                    value = Json.Str(changes[key], "").Trim();
                    if (!Regex.IsMatch(value, @"^[A-Za-z0-9_, .+-]{0,80}$"))
                        return new Dictionary<string, object> { { "ok", false }, { "error", "Valor inválido em " + key } };
                    if (value.Length > 0 || kind == "controls")
                    {
                        lines.RemoveAll(line => Regex.IsMatch(line, pattern, RegexOptions.IgnoreCase));
                        if (value.Length > 0) lines.Add(key + " = " + value);
                    }
                }
                values[key] = value;
            }
            if (changes != null && changes.Count > 0)
            {
                if (kind == "controls")
                {
                    lines.RemoveAll(line => Regex.IsMatch(line, @"^\s*profile\s*=", RegexOptions.IgnoreCase));
                    lines.Add("profile = custom");
                }
                Paths.Ensure(Path.GetDirectoryName(file));
                File.WriteAllLines(file, lines.ToArray());
            }
            return new Dictionary<string, object> { { "ok", true }, { "values", values }, { "message", "Perfil do Clancy atualizado." } };
        }

        private static bool IsGameFolder(string path)
        {
            string game = GameFolder();
            if (game.Length == 0) return false;
            return string.Equals(path.TrimEnd('\\'), game.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }

        public static Dictionary<string, object> Launch(string buildId, bool online, string extraArgs)
        {
            return Launch(buildId, online, extraArgs, "");
        }

        public static Dictionary<string, object> Launch(string buildId, bool online, string extraArgs, string metricsFile)
        {
            lock (Updates.FilesLock) return LaunchLocked(buildId, online, extraArgs, metricsFile);
        }

        internal static void ConfigureVodka(ProcessStartInfo psi, Dictionary<string, object> hardware)
        {
            string bin = Path.GetDirectoryName(psi.FileName);
            string profile = Workspace.BuildFolder(VodkaId);
            var env = psi.EnvironmentVariables;
            env["LARP_GAME_DIR"] = GameFolder();
            env["LARP_DATA_DIR"] = Path.Combine(profile, "data");
            env["LARP_CACHE_DIR"] = Path.Combine(profile, "cache");
            env["LARP_CONTROLS_INI"] = Path.Combine(profile, "controls.ini");
            if (env["LARP_HARU_AUTO"] == "0") return;

            string name = Json.Str(Json.PathGetRaw(hardware, "gpu.name"), "");
            int mb = Json.Int(Json.PathGetRaw(hardware, "gpu.vramMb"), 0);
            bool rtx = Hardware.VendorOf(name) == "nvidia" && name.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0;
            foreach (string key in new[] { "DLSS_INT8", "DLSS_INT8_DIR", "DLSS_INT8_FG", "DLSS_PATH", "MFG_UNLOCKER", "STREAMLINE_DIR" })
                env.Remove("LARP_" + key);
            if (rtx)
            {
                env["LARP_DLSS_PATH"] = Path.Combine(bin, "dlss");
                string dir = Path.Combine(bin, "dlss-int8");
                if (File.Exists(Path.Combine(dir, "dlssg_sm86.dll")))
                {
                    env["LARP_DLSS_INT8"] = "auto-int8";
                    env["LARP_DLSS_INT8_DIR"] = dir;
                    env["LARP_DLSS_INT8_FG"] = "0";
                }
            }
            env["LARP_UPSCALER"] = rtx ? "dlss" : "fsr";
            env["LARP_FSR_PATH"] = Path.Combine(bin, "fsr");
            env["LARP_XESS_PATH"] = Path.Combine(bin, "xess");
            env["LARP_XESS_FG"] = "2";
            env["LARP_FRAME_GENERATOR"] = "xess";
            env["LARP_FRAME_GENERATION"] = "2x";
            env["LARP_KEPT_MIPS_MB"] = mb >= 12000 ? "2560" : mb >= 8000 ? "1024" : "256";
            env["LARP_VRS"] = "1";
            env["LARP_PRELOAD_NO_DEPTH"] = "auto";
            env["LARP_HIDE_PIPELINE_BANNER"] = "1";
            env["LARP_PROMPTS"] = "xbox";
            string bindings = Path.Combine(bin, "bindings.ini");
            if (File.Exists(bindings))
            {
                env["LARP_MNK"] = "1";
                env["LARP_MNK_BINDINGS"] = bindings;
            }
        }

        private static Dictionary<string, object> LaunchLocked(string buildId, bool online, string extraArgs, string metricsFile)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;

            string exe = null;
            bool larp = false;
            foreach (Dictionary<string, object> entry in Installed())
            {
                if (Json.Str(Json.Opt(entry, "id"), "") != buildId) continue;
                exe = Json.Str(Json.Opt(entry, "exe"), "");
                larp = IsLarpCity("", Json.Str(Json.Opt(entry, "repoUrl"), "")) && string.Equals(Path.GetFileName(exe), "larp.exe", StringComparison.OrdinalIgnoreCase);
                break;
            }
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
            {
                result["error"] = "Executavel do build nao encontrado.";
                return result;
            }
            string arguments = extraArgs ?? "";
            string workingDirectory = Path.GetDirectoryName(exe);
            bool sharedProfile = buildId == "clancy" || buildId == "kaique" || larp || buildId == "larpcity";
            bool vodka = buildId == VodkaId;
            if (buildId == "clancy" || larp || vodka)
            {
                string gameFolder = GameFolder();
                string gameExe = Path.Combine(gameFolder, "game_scarlett_master.exe");
                if (gameFolder.Length == 0 || !File.Exists(gameExe))
                {
                    result["error"] = "Selecione a pasta do jogo com game_scarlett_master.exe antes de iniciar.";
                    return result;
                }
                string expectedExe = Path.Combine(Paths.Builds, buildId, "bin", larp ? "larp.exe" : "clancy.exe");
                if (!vodka && File.Exists(expectedExe)) exe = expectedExe;
                arguments = "run \"" + gameExe.Replace("\"", "\\\"") + "\" --execute --console " + (vodka ? "series-s" : "series-x") +
                    (string.IsNullOrWhiteSpace(extraArgs) ? "" : " " + extraArgs);
                if (!vodka) workingDirectory = Path.Combine(Paths.Builds, buildId);
            }

            try
            {
                RequireGameClosed();
                Essentials.BeforeLaunch(buildId,online);
                if (sharedProfile) Saves.SyncProfile(buildId,true);
                if (!vodka) Graphics.SyncForLaunch(buildId);
                if (buildId == "clancy")
                    Mods.SyncClancyPlugins(workingDirectory);
                ProcessStartInfo psi = new ProcessStartInfo(exe);
                psi.WorkingDirectory = workingDirectory;
                psi.UseShellExecute = false;
                if (!string.IsNullOrEmpty(arguments)) psi.Arguments = arguments;

                psi.EnvironmentVariables["VICELAUNCH_BUILD"] = buildId;
                psi.EnvironmentVariables["VICELAUNCH_MODE"] = online ? "online" : "single";
                psi.EnvironmentVariables["VICELAUNCH_OPTIMIZED"] = "1";
                if (online) psi.EnvironmentVariables["VICELAUNCH_ONLINE"] = "1";
                if (vodka) ConfigureVodka(psi, Hardware.Report());
                else if (File.Exists(Path.Combine(Path.GetDirectoryName(exe),"shvi","plugins","NativeSettings.asi"))){
                    psi.EnvironmentVariables["LARP_DATA_DIR"]=Path.Combine(workingDirectory,"data");
                    psi.EnvironmentVariables["LARP_CONTROLS_INI"]=Path.Combine(workingDirectory,"controls.ini");
                }
                if (larp)
                {
                    psi.EnvironmentVariables["LARP_GAME_DIR"] = GameFolder();
                    psi.EnvironmentVariables["LARP_DATA_DIR"] = Path.Combine(workingDirectory, "data");
                    psi.EnvironmentVariables["LARP_CACHE_DIR"] = Path.Combine(workingDirectory, "cache");

                }
                if (string.Equals(buildId, "clancy", StringComparison.OrdinalIgnoreCase))
                {
                    psi.EnvironmentVariables["CLANCY_GAME_DIR"] = GameFolder();
                    psi.EnvironmentVariables["CLANCY_DATA_DIR"] = Path.Combine(Paths.Builds, "clancy", "data");
                    psi.EnvironmentVariables["CLANCY_CACHE_DIR"] = Path.Combine(Paths.Builds, "clancy", "cache");
                    psi.EnvironmentVariables["CLANCY_DISPLAY_SIZE"] = "host";
                    psi.EnvironmentVariables["CLANCY_FSR_PATH"] = Path.Combine(Paths.Builds, "clancy", "bin", "fsr");
                    if (metricsFile.Length > 0) psi.EnvironmentVariables["CLANCY_METRICS"] = metricsFile;

                }

                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                Process process = new Process { StartInfo = psi };
                int session;
                int pid;
                lock (ConsoleLock)
                {
                    session = ++consoleSession;
                    consoleExitCode = null;
                    consoleBuild = buildId;
                    ConsoleLines.Clear();
                    process.OutputDataReceived += (sender, e) => WriteConsole(session, e.Data);
                    process.ErrorDataReceived += (sender, e) => WriteConsole(session, e.Data);
                    try
                    {
                        if (!process.Start()) throw new InvalidOperationException("Não foi possível iniciar o processo.");
                        pid = process.Id;
                        gamePid = pid;
                        if (String.IsNullOrEmpty(metricsFile)) DiscordPresence.Start(pid, online);
                        WriteConsole(session, "Processo iniciado · PID " + pid);
                        process.BeginOutputReadLine();
                        process.BeginErrorReadLine();
                    }
                    catch (Exception ex)
                    {
                        WriteConsole(session, ex.Message);
                        process.Dispose();
                        throw;
                    }
                }
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    using (process)
                    {
                        process.WaitForExit();
                        int exitCode = process.ExitCode;
                        lock (ConsoleLock)
                        {
                            if (session == consoleSession) consoleExitCode = exitCode;
                            WriteConsole(session, "Processo encerrado · código " + exitCode);
                        }
                        lock (Updates.FilesLock) {
                            if (gamePid == pid) {
                                gamePid = 0;
                                try { if (sharedProfile) Saves.SyncProfile(buildId,false); }
                                catch (Exception ex) { Log.Write("saves.sync",ex.Message); WriteConsole(session,ex.Message); }
                            }
                        }
                    }
                });
                result["ok"] = true;
                result["pid"] = pid;
                
                result["mode"] = online ? "online" : "single";
                result["message"] = online ? "Jogando online." : "Jogo iniciado.";
            }
            catch (Exception ex)
            {
                result["error"] = ex.Message;
            }
            return result;
        }

        public static List<Dictionary<string, object>> MultiplayerMods()
        {
            List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
            foreach (Dictionary<string, object> mod in Mods.Installed())
            {
                string category = Json.Str(Json.Opt(mod, "category"), "").ToLowerInvariant();
                if (category == "multiplayer" || Json.Str(Json.Opt(mod, "name"), "").ToLowerInvariant().Contains("multiplayer"))
                    result.Add(mod);
            }
            return result;
        }
    }
}
