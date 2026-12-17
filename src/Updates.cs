using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace HaruLauncher
{
    /// <summary>
    /// Verificacao automatica de atualizacoes das builds instaladas.
    ///
    /// Cada build instalada guarda em build.json o repositorio de origem e a versao
    /// instalada. O launcher consulta a release mais recente do repositorio e compara
    /// com a versao local. Quando ha versao nova, o usuario pode atualizar direto
    /// pela interface: o arquivo antigo e guardado em backups/builds/ antes de ser trocado.
    /// </summary>
    public static class Updates
    {
        private static readonly object Sync = new object();
        private static Dictionary<string, Dictionary<string, object>> State = new Dictionary<string, Dictionary<string, object>>();
        private static DateTime _lastCheck = DateTime.MinValue;
        private static Thread _worker;

        public static DateTime LastCheck
        {
            get { lock (Sync) { return _lastCheck; } }
        }

        /// <summary>Ultimo resultado da verificacao, sem tocar na rede.</summary>
        public static List<Dictionary<string, object>> Status()
        {
            lock (Sync)
            {
                List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
                foreach (KeyValuePair<string, Dictionary<string, object>> pair in State)
                    list.Add(pair.Value);
                return list;
            }
        }

        /// <summary>Dispara a verificacao em segundo plano (nao bloqueia a interface).</summary>
        public static void StartCheck(bool force)
        {
            lock (Sync)
            {
                if (!force && DateTime.Now - _lastCheck < TimeSpan.FromMinutes(20)) return;
                if (_worker != null && _worker.IsAlive) return;
            }

            _worker = new Thread(new ThreadStart(delegate { Check(force); }));
            _worker.IsBackground = true;
            _worker.Start();
        }

        /// <summary>Verifica todas as builds instaladas contra os repositorios de origem.</summary>
        public static List<Dictionary<string, object>> Check(bool force)
        {
            try { Achievements.CheckUpdate(force); } catch { }
            try { LocalMods.StartUpdateCheck(force); } catch { }
            List<Dictionary<string, object>> results = new List<Dictionary<string, object>>();

            foreach (Dictionary<string, object> build in Builds.Installed())
            {
                string id = Json.Str(Json.Opt(build, "id"), "");
                if (id.Length == 0) continue;

                Dictionary<string, object> status = new Dictionary<string, object>();
                status["id"] = id;
                status["name"] = Json.Str(Json.Opt(build, "name"), id);
                status["version"] = Json.Str(Json.Opt(build, "version"), "");
                status["repoUrl"] = Json.Str(Json.Opt(build, "repoUrl"), "");
                status["updateState"] = "";

                string repoUrl = NormalizeRepoUrl(Json.Str(Json.Opt(build, "repoUrl"), ""));
                status["repoUrl"] = repoUrl;
                string repo = OwnerRepo(repoUrl);
                string gh, gHost, gRepo;
                LocalMods.NormalizeRepoSpec("", repoUrl, out gh, out gHost, out gRepo);
                bool isGitea = repo.Length == 0 && !string.IsNullOrEmpty(gHost) && !string.IsNullOrEmpty(gRepo);

                if (repo.Length == 0 && !isGitea)
                {
                    status["state"] = "no-repo";
                    status["message"] = "Sem repositorio vinculado para comparar.";
                    status["updateAvailable"] = false;
                    results.Add(status);
                    continue;
                }

                status["repo"] = isGitea ? (gHost + "/" + gRepo) : repo;
                Dictionary<string, object> release = isGitea
                    ? Mods.LatestBuildReleaseAny("", repoUrl, force)
                    : Mods.LatestRelease(repo, force);
                if (release == null)
                {
                    status["state"] = "error";
                    status["message"] = "Nao foi possivel consultar o repositorio.";
                    status["updateAvailable"] = false;
                    results.Add(status);
                    continue;
                }

                string tag = Json.Str(Json.Opt(release, "tag_name"), "");
                status["latest"] = tag;

                List<Dictionary<string, object>> assets = new List<Dictionary<string, object>>();
                foreach (Dictionary<string, object> asset in Json.List(Json.Opt(release, "assets")))
                {
                    string url = Json.Str(Json.Opt(asset, "browser_download_url"), "");
                    if (url.Length == 0) continue;
                    assets.Add(new Dictionary<string, object>
                    {
                        { "name", Json.Str(Json.Opt(asset, "name"), Path.GetFileName(url)) },
                        { "url", url },
                        { "size", Json.Int(Json.Opt(asset, "size"), 0) },
                        { "digest", Json.Str(Json.Opt(asset, "digest"), "") }
                    });
                }
                status["assets"] = assets;

                // Um "asset principal" evita que o usuario tente instalar um .sha256 ou um
                // pacote de outra plataforma por engano.
                Dictionary<string, object> main = SelectUpdateAsset(repo, assets);
                if (main != null) status["mainAsset"] = Json.Str(Json.Opt(main, "name"), "");

                string current = Json.Str(Json.Opt(status, "version"), "");
                bool available = tag.Length > 0 && (current.Length == 0 || CompareTags(tag, current) > 0);
                status["updateAvailable"] = available;

                if (available)
                {
                    status["state"] = "update";
                    status["message"] = current.Length == 0
                        ? "Versao " + tag + " disponivel (versao local desconhecida)."
                        : "Nova versao: " + tag + " (voce tem " + current + ").";
                }
                else
                {
                    status["state"] = "ok";
                    status["message"] = tag.Length > 0 ? "Atualizado (" + tag + ")." : "Sem release publicada.";
                }

                results.Add(status);
            }

            Dictionary<string, Dictionary<string, object>> next = new Dictionary<string, Dictionary<string, object>>();
            foreach (Dictionary<string, object> status in results)
                next[Json.Str(Json.Opt(status, "id"), "")] = status;

            lock (Sync)
            {
                // Mantem o andamento de atualizacoes que ja estavam em andamento.
                foreach (KeyValuePair<string, Dictionary<string, object>> pair in State)
                {
                    if (!next.ContainsKey(pair.Key)) continue;
                    string running = Json.Str(Json.Opt(pair.Value, "updateState"), "");
                    if (running.Length > 0) next[pair.Key]["updateState"] = running;
                }
                State = next;
                _lastCheck = DateTime.Now;
            }

            Log.Write("updates", "verificacao concluida: " + results.Count + " builds");
            return results;
        }

        /// <summary>Vincula (ou troca) o repositorio de uma build instalada.</summary>
        public static Dictionary<string, object> Link(string buildId, string repoUrl)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;

            string manifest = Workspace.BuildManifest(buildId);
            if (!File.Exists(manifest))
            {
                result["error"] = "Build nao encontrada.";
                return result;
            }

            Dictionary<string, object> data;
            try { data = Json.Obj(Json.Parse(File.ReadAllText(manifest))); }
            catch { data = new Dictionary<string, object>(); }

            data["repoUrl"] = NormalizeRepoUrl(repoUrl ?? "");
            try
            {
                File.WriteAllText(manifest, Json.Serialize(data));
                result["ok"] = true;
                result["repoUrl"] = data["repoUrl"];
            }
            catch (Exception ex)
            {
                result["error"] = ex.Message;
            }
            return result;
        }

        private static string NormalizeRepoUrl(string url)
        {
            string u = (url ?? "").Trim();
            if (u.TrimEnd('/').Equals("https://git.gtahub.st/ByBogdy/victory-bogdy", StringComparison.OrdinalIgnoreCase))
                return "https://git.victorybogdy.com/victory-bogdy/victory-bogdy";
            return u;
        }

        /// <summary>Baixa e instala a release mais recente da build.</summary>
        public static Dictionary<string, object> Apply(string buildId, string assetName)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;

            List<Dictionary<string, object>> statuses = Status();
            Dictionary<string, object> status = null;
            foreach (Dictionary<string, object> item in statuses)
            {
                if (Json.Str(Json.Opt(item, "id"), "") == buildId) { status = item; break; }
            }
            if (status == null)
            {
                result["error"] = "Rode a verificacao de atualizacoes primeiro.";
                return result;
            }
            try { Builds.RequireGameClosed(); }
            catch (IOException ex) { result["error"] = ex.Message; return result; }

            List<Dictionary<string, object>> assets = new List<Dictionary<string, object>>();
            foreach (Dictionary<string, object> asset in Json.List(Json.Opt(status, "assets")))
                assets.Add(asset);

            string expectedName = Json.Str(Json.Opt(status, "mainAsset"), "");
            if (assetName.Length == 0) assetName = expectedName;
            Dictionary<string, object> chosen = null;
            foreach (Dictionary<string, object> asset in assets)
            {
                if (assetName.Length > 0 && Json.Str(Json.Opt(asset, "name"), "") == assetName) { chosen = asset; break; }
            }
            string repo = Json.Str(Json.Opt(status, "repo"), "");
            if (Builds.IsLarpCity(repo, "") || chosen == null) chosen = SelectUpdateAsset(repo, assets);

            if (chosen == null)
            {
                result["error"] = "A release nao tem arquivo para baixar.";
                return result;
            }

            string url = Json.Str(Json.Opt(chosen, "url"), "");
            string tag = Json.Str(Json.Opt(status, "latest"), "latest");
            string name = Json.Str(Json.Opt(chosen, "name"), "build.zip");
            if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
                !url.StartsWith("https://github.com/" + repo + "/releases/download/", StringComparison.OrdinalIgnoreCase))
            {
                result["error"] = "A atualização precisa ser um ZIP de release do repositório vinculado.";
                return result;
            }
            lock (Sync)
            {
                Dictionary<string, object> curState;
                if (State.TryGetValue(buildId, out curState))
                {
                    string rs = Json.Str(Json.Opt(curState, "updateState"), "");
                    if (rs == "downloading" || rs == "installing")
                    {
                        return new Dictionary<string, object>
                        {
                            { "ok", true },
                            { "message", "Atualizacao de " + Json.Str(Json.Opt(status, "name"), buildId) + " ja esta em andamento." }
                        };
                    }
                }
            }

            string digest = Json.Str(Json.Opt(chosen, "digest"), "");
            string dest = Path.Combine(Paths.Ensure(Paths.Cache), "update-" + Guid.NewGuid().ToString("N") + ".zip");

            DownloadJob job = Downloads.Start("Atualizar " + Json.Str(Json.Opt(status, "name"), buildId),
                                               url, dest, "update");
            if (!string.Equals(job.DestPath, dest, StringComparison.OrdinalIgnoreCase))
            {
                return new Dictionary<string, object>
                {
                    { "ok", true },
                    { "jobId", job.Id },
                    { "message", "Atualizacao de " + Json.Str(Json.Opt(status, "name"), buildId) + " ja esta em andamento." }
                };
            }

            lock (Sync)
            {
                if (State.ContainsKey(buildId)) State[buildId]["updateState"] = "downloading";
            }

            Thread worker = new Thread(new ThreadStart(delegate { WaitAndInstall(buildId, job, dest, tag, name, digest); }));
            worker.IsBackground = true;
            worker.Start();

            result["ok"] = true;
            result["jobId"] = job.Id;
            result["message"] = "Atualizacao de " + Json.Str(Json.Opt(status, "name"), buildId) + " iniciada.";
            return result;
        }

        private static void WaitAndInstall(string buildId, DownloadJob job, string zipPath, string tag, string assetName, string digest)
        {
            try
            {
                while (true)
                {
                    string status = job.Status;
                    if (status == "done") break;
                    if (status == "error" || status == "canceled")
                    {
                        SetUpdateState(buildId, status, !string.IsNullOrEmpty(job.Error) ? job.Error : "Falha ao baixar a release.");
                        return;
                    }
                    Thread.Sleep(700);
                }

                SetUpdateState(buildId, "installing", "Extraindo e trocando os arquivos...");
                if (Regex.IsMatch(digest, @"^sha256:[0-9a-fA-F]{64}$"))
                    using (var sha = System.Security.Cryptography.SHA256.Create())
                    using (var stream = File.OpenRead(zipPath))
                        if (!string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""), digest.Substring(7), StringComparison.OrdinalIgnoreCase))
                            throw new IOException("O hash do ZIP não corresponde ao publicado.");
                string message = Install(buildId, zipPath, tag, assetName);
                SetUpdateState(buildId, "done", message);
                Check(false);
                Log.Write("updates", buildId + " atualizado para " + tag);
            }
            catch (Exception ex)
            {
                SetUpdateState(buildId, "error", ex.Message);
                Log.Write("updates.error", buildId + ": " + ex.Message);
            }
            finally
            {
                try { if (!string.IsNullOrEmpty(zipPath) && File.Exists(zipPath)) File.Delete(zipPath); } catch { }
            }
        }

        /// <summary>Extrai a release por cima da build, guardando os arquivos trocados.</summary>
        internal static readonly object FilesLock = new object();

        private static string Install(string buildId, string zipPath, string tag, string assetName)
        {
            lock (FilesLock) return InstallWithBackup(buildId, zipPath, tag, assetName);
        }

        internal static string PreviousVersion(string buildId)
        {
            string file = RollbackFile(buildId);
            if (!File.Exists(file)) return "";
            return Json.Str(Json.Opt(Json.Obj(Json.Parse(File.ReadAllText(file))), "from"), "");
        }

        private static string RollbackFile(string id)
        {
            return Path.Combine(Workspace.BuildFolder(Catalog.Slug(id)), ".haru-rollback.json");
        }

        public static Dictionary<string, object> Rollback(string id)
        {
            lock (FilesLock)
            {
                try
                {
                    if (id != Catalog.Slug(id) || !File.Exists(RollbackFile(id))) throw new IOException("Nenhuma versão anterior disponível.");
                    Builds.RequireGameClosed();
                    var journal = Json.Obj(Json.Parse(File.ReadAllText(RollbackFile(id))));
                    string current = Json.Str(Json.Opt(Json.Obj(Json.Parse(File.ReadAllText(Workspace.BuildManifest(id)))), "version"), "");
                    if (current != Json.Str(Json.Opt(journal, "to"), "")) throw new IOException("A cópia não corresponde à versão instalada.");
                    RestoreFiles(id, journal);
                    File.Delete(RollbackFile(id));
                    StartCheck(true);
                    return new Dictionary<string, object> { { "ok", true }, { "message", "Versão anterior restaurada." } };
                }
                catch (Exception ex) { return new Dictionary<string, object> { { "ok", false }, { "error", ex.Message } }; }
            }
        }

        private static string Under(string root, string relative)
        {
            string path = Path.GetFullPath(Path.Combine(root, relative));
            if (!path.StartsWith(Path.GetFullPath(root).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Caminho inválido no pacote.");
            return path;
        }

        private static void RestoreFiles(string id, Dictionary<string, object> journal)
        {
            string backup = Under(Path.Combine(Paths.Backups, "builds"), Json.Str(Json.Opt(journal, "backup"), ""));
            string target = Workspace.BuildFolder(id);
            string[] oldFiles = Array.ConvertAll(Json.Arr(Json.Opt(journal, "old")), v => Json.Str(v, ""));
            foreach (string relative in oldFiles)
                if (!File.Exists(Under(backup, relative))) throw new IOException("A cópia de recuperação está incompleta.");
            foreach (string relative in oldFiles)
            {
                string path = Under(target, relative);
                Paths.Ensure(Path.GetDirectoryName(path));
                File.Copy(Under(backup, relative), path, true);
            }
            foreach (object item in Json.Arr(Json.Opt(journal, "added")))
                File.Delete(Under(target, Json.Str(item, "")));
        }

        private static string InstallWithBackup(string buildId, string zipPath, string tag, string assetName)
        {
            Builds.RequireGameClosed();
            string manifest = Workspace.BuildManifest(buildId);
            Dictionary<string, object> data = new Dictionary<string, object>();
            if (File.Exists(manifest))
            {
                try { data = Json.Obj(Json.Parse(File.ReadAllText(manifest))); }
                catch { data = new Dictionary<string, object>(); }
            }

            string target = Workspace.BuildFolder(buildId);
            if (!Directory.Exists(target)) throw new Exception("Pasta da build nao encontrada: " + target);
            string exe = Json.Str(Json.Opt(data, "exe"), "");

            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            string backup = Path.Combine(Paths.Backups, "builds", buildId + "-" + stamp);
            Paths.Ensure(backup);

            string temp = Path.Combine(Paths.Cache, "update-" + buildId + "-" + stamp);
            Paths.Ensure(temp);
            try
            {
                Net.ExtractZip(zipPath, temp, null);
            }
            catch (Exception ex)
            {
                throw new Exception("Nao foi possivel extrair a release: " + ex.Message);
            }

            //ZIPs de build costumam ter uma pasta na raiz: entra nela.
            string rootOfExtract = temp;
            string[] entries = Directory.GetDirectories(temp);
            if (entries.Length == 1 && Directory.GetFiles(temp).Length == 0) rootOfExtract = entries[0];

            bool mapRootToBin = !Directory.Exists(Path.Combine(rootOfExtract, "bin")) &&
                                (Directory.Exists(Path.Combine(target, "bin")) || !File.Exists(exe)) &&
                                Directory.GetFiles(rootOfExtract, "*.exe", SearchOption.TopDirectoryOnly).Length > 0;

            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var oldFiles = new List<string>();
            var added = new List<string>();
            foreach (string file in Directory.GetFiles(rootOfExtract, "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(rootOfExtract.Length).TrimStart('\\', '/');
                string top = relative.Split('\\', '/')[0].ToLowerInvariant();
                if (top == "data" || top == "saves" || top == "storage" || top == "cache" || top == "logs" ||
                    top == "mods" || top == "profile" || top == "harulaunchermods" ||
                    relative.StartsWith(@"bin\mods\", StringComparison.OrdinalIgnoreCase) ||
                    relative.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) || top == "build.json" || top == ".haru-rollback.json") continue;
                if (mapRootToBin) relative = Path.Combine("bin", relative);
                files.Add(relative, file);
            }
            if (files.Count == 0) throw new IOException("O pacote não contém arquivos de atualização.");
            foreach (string relative in files.Keys.Concat(new[] { "build.json" }))
            {
                string destination = Under(target, relative);
                if (File.Exists(destination))
                {
                    string backupFile = Under(backup, relative);
                    Paths.Ensure(Path.GetDirectoryName(backupFile));
                    File.Copy(destination, backupFile, true);
                    oldFiles.Add(relative);
                }
                else added.Add(relative);
            }
            string previous = Json.Str(Json.Opt(data, "version"), "");
            var journal = new Dictionary<string, object> { { "from", previous.Length > 0 ? previous : "versão anterior" },
                { "to", tag }, { "backup", Path.GetFileName(backup) }, { "old", oldFiles }, { "added", added } };
            try
            {
                foreach (var item in files)
                {
                    string destination = Under(target, item.Key);
                    Paths.Ensure(Path.GetDirectoryName(destination));
                    File.Copy(item.Value, destination, true);
                }
                string resolvedExe = Optimizer.FindExecutableInDirectory(target);
                if (resolvedExe.Length > 0 && (exe.Length == 0 || !File.Exists(exe)))
                    data["exe"] = resolvedExe;
                data["version"] = tag;
                data["updatedAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                data["lastAsset"] = assetName;
                File.WriteAllText(manifest, Json.Serialize(data));
                File.WriteAllText(RollbackFile(buildId), Json.Serialize(journal));
                Builds.PreparePortDependencies(buildId, target, Json.Str(Json.Opt(data, "exe"), resolvedExe));
            }
            catch { RestoreFiles(buildId, journal); throw; }

            try { Directory.Delete(temp, true); }
            catch { }

            return files.Count + " arquivos atualizados para " + tag + ".";
        }

        private static void SetUpdateState(string buildId, string state, string message)
        {
            lock (Sync)
            {
                if (!State.ContainsKey(buildId)) State[buildId] = new Dictionary<string, object>();
                State[buildId]["updateState"] = state;
                State[buildId]["updateMessage"] = message;
            }
        }

        private static Dictionary<string, object> SelectUpdateAsset(string repo, List<Dictionary<string, object>> assets)
        {
            if (!Builds.IsLarpCity(repo, "")) return MainAsset(assets);
            string vendor = Json.Str(Json.PathGetRaw(Hardware.Report(), "gpu.vendor"), "");
            if (vendor != "amd" && vendor != "nvidia") return null;
            return assets.Find(asset =>
            {
                string name = Json.Str(Json.Opt(asset, "name"), "").ToLowerInvariant();
                return name.Contains("windows") && name.EndsWith("-update.zip") &&
                    name.Contains("-amd-") == (vendor == "amd");
            });
        }

        private static Dictionary<string, object> MainAsset(List<Dictionary<string, object>> assets)
        {
            Dictionary<string, object> firstZip = null;
            foreach (Dictionary<string, object> asset in assets)
            {
                string name = Json.Str(Json.Opt(asset, "name"), "");
                if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;

                string lower = name.ToLowerInvariant();
                if (lower.Contains("linux") || lower.Contains("macos") || lower.Contains("osx") || lower.Contains("source") ||
                    lower.Contains("symbols") || lower.Contains("debug") || lower.Contains(".pdb"))
                    continue;

                if (firstZip == null) firstZip = asset;
                if (lower.Contains("windows") || lower.Contains("win64") || lower.Contains("win-") || lower.Contains("win_") ||
                    lower.Contains("win.") || lower.Contains("x64") || lower.Contains("amd64"))
                    return asset;
            }
            return firstZip;
        }

        /// <summary>Extrai "owner/repo" de uma URL do GitHub.</summary>
        public static string OwnerRepo(string url)
        {
            if (string.IsNullOrEmpty(url)) return "";
            Match match = Regex.Match(url, @"github\.com/([^/]+)/([^/?#]+)", RegexOptions.IgnoreCase);
            if (!match.Success) return "";
            string owner = match.Groups[1].Value;
            string repo = match.Groups[2].Value;
            if (repo.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) repo = repo.Substring(0, repo.Length - 4);
            if (owner.Length == 0 || repo.Length == 0) return "";
            return owner + "/" + repo;
        }

        /// <summary>Compara duas versoes (aceita "v1.5.4" ou "1.5.4").</summary>
        public static int CompareTags(string left, string right)
        {
            string[] a = Parts(left);
            string[] b = Parts(right);
            int count = Math.Max(a.Length, b.Length);
            for (int i = 0; i < count; i++)
            {
                int x = i < a.Length ? int.Parse(a[i], CultureInfo.InvariantCulture) : 0;
                int y = i < b.Length ? int.Parse(b[i], CultureInfo.InvariantCulture) : 0;
                if (x != y) return x > y ? 1 : -1;
            }
            return 0;
        }

        private static string[] Parts(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return new string[] { "0" };
            string clean = tag.Trim();
            if (clean.StartsWith("v", StringComparison.OrdinalIgnoreCase)) clean = clean.Substring(1);
            string[] raw = clean.Split('.', '-', '_');
            List<string> parts = new List<string>();
            foreach (string item in raw)
            {
                int number;
                if (int.TryParse(item, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                    parts.Add(number.ToString(CultureInfo.InvariantCulture));
                else
                    parts.Add("0");
            }
            return parts.ToArray();
        }
    }
}
