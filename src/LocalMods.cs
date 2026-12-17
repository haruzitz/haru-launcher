using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace HaruLauncher
{
    /// <summary>
    /// Gerencia todos os mods instalados localmente (tanto os importados/pessoais em mods/local
    /// quanto os baixados do catalogo PortWatch VI em mods/catalog).
    /// </summary>
    public static class LocalMods
    {
        private static readonly object UpdateLock = new object();
        private static Dictionary<string, Dictionary<string, object>> _updateCache = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
        private static DateTime _lastUpdateCheck = DateTime.MinValue;
        private static volatile bool _checkingUpdates = false;
        public static List<Dictionary<string, object>> List()
        {
            LiveSync.HealInstalledModsPaths();
            List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
            result.AddRange(ListFolder(Workspace.ModsCatalog, "catalogo"));
            result.AddRange(ListFolder(Workspace.ModsLocal, "local"));
            result.Sort(delegate(Dictionary<string, object> a, Dictionary<string, object> b)
            {
                bool ea = Json.Bool(Json.Opt(a, "enabled"), false);
                bool eb = Json.Bool(Json.Opt(b, "enabled"), false);
                if (ea != eb) return eb.CompareTo(ea);
                return string.Compare(Json.Str(Json.Opt(a, "name"), ""), Json.Str(Json.Opt(b, "name"), ""), StringComparison.OrdinalIgnoreCase);
            });
            return result;
        }

        private static List<Dictionary<string, object>> ListFolder(string root, string origin)
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            if (!Directory.Exists(root)) return list;

            List<Dictionary<string, object>> stateRecords = Mods.Installed();

            foreach (string dir in Directory.GetDirectories(root))
            {
                string folderName = Path.GetFileName(dir);
                bool disabled = folderName.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
                string cleanId = disabled ? folderName.Substring(0, folderName.Length - ".disabled".Length) : folderName;

                Dictionary<string, object> manifest = ReadManifest(Path.Combine(dir, "mod.json"));
                if (manifest.Count == 0)
                    manifest = ReadManifest(Path.Combine(dir, "payload", "mod.json"));

                Dictionary<string, object> stateRec = null;
                foreach (Dictionary<string, object> sr in stateRecords)
                {
                    if (string.Equals(Json.Str(Json.Opt(sr, "id"), ""), cleanId, StringComparison.OrdinalIgnoreCase))
                    {
                        stateRec = sr;
                        break;
                    }
                }

                string payloadDir = Path.Combine(dir, "payload");
                List<string> plugins = ListPluginNames(payloadDir);
                string aiPy = FindAiHelperPy(payloadDir);
                bool aiConfigured = false;
                bool aiNeedsStudio = false;
                ReadAiKeysStatus(aiPy, out aiConfigured, out aiNeedsStudio);

                string repoVal = Json.Str(Json.Opt(manifest, "repo"), Json.Str(Json.Opt(stateRec, "repo"), ""));
                string repoUrlVal = Json.Str(Json.Opt(manifest, "repoUrl"), "");
                if (string.IsNullOrEmpty(repoUrlVal) && !string.IsNullOrEmpty(repoVal))
                {
                    if (repoVal.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                        repoVal.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                        repoUrlVal = repoVal;
                    else if (repoVal.IndexOf('/') > 0 && !repoVal.Contains("."))
                        repoUrlVal = "https://github.com/" + repoVal;
                }

                Dictionary<string, object> updInfo = null;
                lock (UpdateLock)
                {
                    _updateCache.TryGetValue(cleanId, out updInfo);
                }

                int smId = Json.Int(Json.Opt(manifest, "sixmodsId"), 0);
                string siteUrlVal = Json.Str(Json.Opt(manifest, "siteUrl"), "");
                if (smId > 0)
                    siteUrlVal = SixMods.NormalizeSiteUrl(siteUrlVal, Json.Str(Json.Opt(manifest, "slug"), cleanId));
                else if (siteUrlVal.IndexOf("/mods/?mod=", StringComparison.OrdinalIgnoreCase) >= 0)
                    siteUrlVal = Regex.Replace(siteUrlVal, @"/mods/\?mod=", "/mods/#", RegexOptions.IgnoreCase);
                else if (origin == "catalogo" && string.IsNullOrEmpty(siteUrlVal))
                    siteUrlVal = HaruLauncher.Catalog.PortWatchBase + "/mods/#" + Uri.EscapeDataString(cleanId);
                Dictionary<string, object> entry = new Dictionary<string, object>();
                entry["id"] = cleanId;
                entry["name"] = Json.Str(Json.Opt(manifest, "name"), Json.Str(Json.Opt(stateRec, "name"), CleanName(cleanId)));
                entry["origin"] = origin;
                entry["path"] = dir;
                entry["payload"] = payloadDir;
                entry["enabled"] = !disabled;
                entry["description"] = Json.Str(Json.Opt(manifest, "description"), "");
                entry["category"] = Json.Str(Json.Opt(manifest, "category"), Json.Str(Json.Opt(stateRec, "category"), origin == "local" ? "local" : "other"));
                entry["source"] = Json.Str(Json.Opt(manifest, "source"), origin == "catalogo" ? "PortWatch VI" : "Local");
                entry["repo"] = repoVal;
                entry["repoUrl"] = repoUrlVal;
                entry["sixmodsId"] = smId;
                entry["siteUrl"] = siteUrlVal;
                entry["version"] = Json.Str(Json.Opt(manifest, "version"), Json.Str(Json.Opt(stateRec, "version"), ""));
                entry["banner"] = Json.Str(Json.Opt(manifest, "banner"), "");
                entry["icon"] = Json.Str(Json.Opt(manifest, "icon"), "");
                entry["targetBuild"] = Json.Str(Json.Opt(stateRec, "targetBuild"), "");
                entry["installedAt"] = Json.Str(Json.Opt(manifest, "installedAt"), Json.Str(Json.Opt(stateRec, "installedAt"), ""));
                entry["size"] = Net.DirSize(dir);
                entry["files"] = CountFiles(payloadDir);
                entry["plugins"] = plugins.ToArray();
                entry["hasLocalBanner"] = File.Exists(Path.Combine(payloadDir, "banner.png")) || File.Exists(Path.Combine(payloadDir, "banner.jpg"));
                entry["hasPayload"] = Directory.Exists(payloadDir);
                entry["hasAiHelper"] = aiPy.Length > 0;
                entry["aiKeyConfigured"] = aiConfigured;
                entry["aiKeyNeedsStudio"] = aiNeedsStudio;
                entry["canCheckUpdates"] = !string.IsNullOrEmpty(repoVal) || !string.IsNullOrEmpty(repoUrlVal) || smId > 0;
                entry["latestVersion"] = updInfo != null ? Json.Str(Json.Opt(updInfo, "latestVersion"), "") : "";
                entry["updateAvailable"] = updInfo != null && Json.Bool(Json.Opt(updInfo, "updateAvailable"), false);
                entry["updateMessage"] = updInfo != null ? Json.Str(Json.Opt(updInfo, "updateMessage"), "") : "";
                entry["updateState"] = updInfo != null ? Json.Str(Json.Opt(updInfo, "updateState"), "") : "";
                list.Add(entry);
            }
            return list;
        }

        private static List<string> ListPluginNames(string payloadDir)
        {
            List<string> names = new List<string>();
            if (!Directory.Exists(payloadDir)) return names;
            try
            {
                foreach (string file in Directory.GetFiles(payloadDir, "*", SearchOption.AllDirectories))
                {
                    string n = Path.GetFileName(file);
                    if (string.Equals(n, "mod.json", StringComparison.OrdinalIgnoreCase)) continue;
                    string ext = Path.GetExtension(n).ToLowerInvariant();
                    if (ext == ".asi" || ext == ".dll" || ext == ".lua" || ext == ".luau")
                    {
                        if (!names.Contains(n)) names.Add(n);
                    }
                }
            }
            catch { }
            return names;
        }

        private static int CountFiles(string dir)
        {
            int count = 0;
            if (!Directory.Exists(dir)) return 0;
            try
            {
                foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    if (!string.Equals(Path.GetFileName(file), "mod.json", StringComparison.OrdinalIgnoreCase))
                        count++;
                }
            }
            catch { }
            return count;
        }

        private static string CleanName(string id)
        {
            string name = id.Replace("-", " ").Replace("_", " ");
            if (name.Length == 0) return id;
            return char.ToUpperInvariant(name[0]) + name.Substring(1);
        }

        private static Dictionary<string, object> ReadManifest(string path)
        {
            try
            {
                if (!File.Exists(path)) return new Dictionary<string, object>();
                return Json.Obj(Json.Parse(File.ReadAllText(path)));
            }
            catch { return new Dictionary<string, object>(); }
        }

        public static Dictionary<string, object> Toggle(string id, bool enabled)
        {
            lock (Updates.FilesLock)
            {
                Dictionary<string, object> result = new Dictionary<string, object>();
                result["ok"] = false;
                if (string.IsNullOrEmpty(id))
                {
                    result["error"] = "ID do mod inválido.";
                    return result;
                }
                int colon = id.IndexOf(':');
                if (colon >= 0) id = id.Substring(colon + 1);

                // Resolve across both local and catalog folders dynamically (immune to parent folder renames)
                string[] roots = new[] { Workspace.ModsLocal, Workspace.ModsCatalog };
                string foundPlain = null;
                bool isCatalog = false;

                foreach (string root in roots)
                {
                    if (!Directory.Exists(root)) continue;
                    foreach (string dir in Directory.GetDirectories(root))
                    {
                        string leaf = Path.GetFileName(dir);
                        string clean = leaf.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)
                            ? leaf.Substring(0, leaf.Length - ".disabled".Length) : leaf;
                        if (string.Equals(clean, id, StringComparison.OrdinalIgnoreCase))
                        {
                            foundPlain = Path.Combine(root, clean);
                            isCatalog = string.Equals(root, Workspace.ModsCatalog, StringComparison.OrdinalIgnoreCase);
                            break;
                        }
                    }
                    if (foundPlain != null) break;
                }

                if (foundPlain == null)
                {
                    result["error"] = "Mod não encontrado.";
                    return result;
                }

                string disabledPath = foundPlain + ".disabled";
                try
                {
                    if (enabled && Directory.Exists(disabledPath))
                    {
                        if (Directory.Exists(foundPlain)) throw new IOException("Duplicate mod folders / Pastas de mod duplicadas");
                        Directory.Move(disabledPath, foundPlain);
                    }
                    else if (!enabled && Directory.Exists(foundPlain))
                    {
                        if (Directory.Exists(disabledPath)) throw new IOException("Duplicate mod folders / Pastas de mod duplicadas");
                        Directory.Move(foundPlain, disabledPath);
                    }

                    if (isCatalog)
                    {
                        List<Dictionary<string, object>> installed = Mods.Installed();
                        foreach (Dictionary<string, object> m in installed)
                        {
                            if (string.Equals(Json.Str(Json.Opt(m, "id"), ""), id, StringComparison.OrdinalIgnoreCase))
                            {
                                m["enabled"] = enabled;
                                m["path"] = enabled ? foundPlain : disabledPath;
                            }
                        }
                        Paths.Ensure(Paths.State);
                        File.WriteAllText(Paths.InstalledModsFile, Json.Serialize(installed));
                    }

                    Dictionary<string, object> syncRes = LiveSync.SyncModsToAllBuilds("toggle");
                    bool deferred = Json.Bool(Json.Opt(syncRes, "deferred"), false);

                    result["ok"] = true;
                    result["enabled"] = enabled;
                    result["id"] = id;
                    result["deferred"] = deferred;
                    result["message"] = deferred
                        ? (enabled ? "Mod ativado (será carregado ao reiniciar o jogo)." : "Mod desativado (será removido ao fechar o jogo).")
                        : (enabled ? "Mod ativado e vinculado em todos os ports!" : "Mod desativado em todos os ports!");
                    return result;
                }
                catch (Exception ex)
                {
                    result["error"] = ex.Message;
                    return result;
                }
            }
        }

        public static Dictionary<string, object> Remove(string id)
        {
            lock (Updates.FilesLock)
            {
                Dictionary<string, object> result = new Dictionary<string, object>();
                result["ok"] = false;
                if (!string.IsNullOrEmpty(id))
                {
                    int colon = id.IndexOf(':');
                    if (colon >= 0) id = id.Substring(colon + 1);
                }

                foreach (Dictionary<string, object> entry in List())
                {
                    if (!string.Equals(Json.Str(Json.Opt(entry, "id"), ""), id, StringComparison.OrdinalIgnoreCase)) continue;

                    string path = Json.Str(Json.Opt(entry, "path"), "");
                    bool isCatalog = Json.Str(Json.Opt(entry, "origin"), "") == "catalogo";
                    try
                    {
                        string trash = Path.Combine(Paths.Ensure(Workspace.RemovedRoot), id + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
                        Paths.Ensure(trash);
                        if (Directory.Exists(path))
                        {
                            Net.CopyDirectory(path, trash);
                            Directory.Delete(path, true);
                        }

                        if (isCatalog)
                        {
                            List<Dictionary<string, object>> next = new List<Dictionary<string, object>>();
                            foreach (Dictionary<string, object> m in Mods.Installed())
                            {
                                if (!string.Equals(Json.Str(Json.Opt(m, "id"), ""), id, StringComparison.OrdinalIgnoreCase))
                                    next.Add(m);
                            }
                            Paths.Ensure(Paths.State);
                            File.WriteAllText(Paths.InstalledModsFile, Json.Serialize(next));
                        }

                        LiveSync.SyncModsToAllBuilds("remove");

                        result["ok"] = true;
                        result["backup"] = trash;
                        result["message"] = "Mod '" + Json.Str(Json.Opt(entry, "name"), id) + "' removido de todos os ports (backup salvo em mods-removed).";
                        Log.Write("localmods.remove", id + " -> " + trash);
                        return result;
                    }
                    catch (Exception ex)
                    {
                        result["error"] = ex.Message;
                        return result;
                    }
                }

                result["error"] = "Mod não encontrado.";
                return result;
            }
        }

        public static Dictionary<string, object> Import(string sourcePath, string name, string description)
        {
            return Import(sourcePath, name, description, "");
        }

        public static Dictionary<string, object> Import(string sourcePath, string name, string description, string repoUrl)
        {
            string trimmedSource = (sourcePath ?? "").Trim();
            if (trimmedSource.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                trimmedSource.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return InstallFromUrl(trimmedSource, name, description);
            }

            lock (Updates.FilesLock)
            {
                Dictionary<string, object> result = new Dictionary<string, object>();
                result["ok"] = false;

                if (string.IsNullOrEmpty(trimmedSource) || (!File.Exists(trimmedSource) && !Directory.Exists(trimmedSource)))
                {
                    result["error"] = "Informe um arquivo (.zip, .asi, .dll), pasta válida ou URL de mod.";
                    return result;
                }

                string id = Catalog.Slug(string.IsNullOrEmpty(name) ? Path.GetFileNameWithoutExtension(trimmedSource) : name);
                if (id.Length == 0) id = "mod-local";
                string target = Path.Combine(Workspace.ModsLocal, id);
                string payload = Path.Combine(target, "payload");

                try
                {
                    if (Directory.Exists(target)) Directory.Delete(target, true);
                    if (Directory.Exists(target + ".disabled")) Directory.Delete(target + ".disabled", true);
                    Paths.Ensure(payload);

                    if (Directory.Exists(trimmedSource))
                    {
                        Net.CopyDirectory(trimmedSource, payload);
                    }
                    else if (trimmedSource.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        Net.ExtractZip(trimmedSource, payload, null);
                    }
                    else if (trimmedSource.EndsWith(".asi", StringComparison.OrdinalIgnoreCase) ||
                             trimmedSource.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(trimmedSource, Path.Combine(payload, Path.GetFileName(trimmedSource)), true);
                    }
                    else
                    {
                        result["error"] = "Formato não suportado. Use uma pasta, .zip, .asi, .dll ou URL.";
                        return result;
                    }

                    Dictionary<string, object> manifest = new Dictionary<string, object>();
                    manifest["name"] = string.IsNullOrEmpty(name) ? CleanName(id) : name;
                    manifest["description"] = description ?? "";
                    manifest["source"] = trimmedSource;
                    manifest["origin"] = "local";
                    manifest["category"] = "local";
                    if (!string.IsNullOrWhiteSpace(repoUrl))
                    {
                        string cleanUrl = repoUrl.Trim();
                        string ghR, gH, gOR;
                        NormalizeRepoSpec("", cleanUrl, out ghR, out gH, out gOR);
                        manifest["repoUrl"] = cleanUrl;
                        manifest["repo"] = ghR.Length > 0 ? ghR : (gOR.Length > 0 ? gOR : "");
                    }
                    manifest["installedAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                    File.WriteAllText(Path.Combine(target, "mod.json"), Json.Serialize(manifest), new UTF8Encoding(false));

                    LiveSync.SyncModsToAllBuilds("import");

                    result["ok"] = true;
                    result["id"] = id;
                    result["path"] = target;
                    result["message"] = "Mod '" + manifest["name"] + "' importado e ativado em todos os ports!";
                    Log.Write("localmods.import", id + " <- " + trimmedSource);
                }
                catch (Exception ex)
                {
                    result["error"] = ex.Message;
                }
                return result;
            }
        }

        // ------------------------------------------------------------------ Universal External Mod Updates & URL Install

        public static void NormalizeRepoSpec(string repo, string repoUrl, out string ghRepo, out string giteaHost, out string giteaOwnerRepo)
        {
            ghRepo = "";
            giteaHost = "";
            giteaOwnerRepo = "";

            string r = (repo ?? "").Trim().TrimEnd('/');
            string u = (repoUrl ?? "").Trim();

            bool repoUrlPointsElsewhere = false;
            if (u.Length > 0)
            {
                try
                {
                    Uri rUri;
                    if (Uri.TryCreate(u, UriKind.Absolute, out rUri))
                    {
                        string rHost = (rUri.Host ?? "").ToLowerInvariant();
                        if (rHost.Length > 0 && rHost != "github.com" && rHost != "www.github.com" &&
                            !rHost.EndsWith(".github.io", StringComparison.OrdinalIgnoreCase))
                        {
                            repoUrlPointsElsewhere = true;
                        }
                    }
                }
                catch { }
            }

            if (r.Length > 0)
            {
                if (r.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    r.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    if (u.Length == 0) u = r;
                }
                else
                {
                    string[] segs = r.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                    if (segs.Length == 2 && !segs[0].Contains(".") && !repoUrlPointsElsewhere)
                    {
                        ghRepo = StripDotGit(segs[0]) + "/" + StripDotGit(segs[1]);
                        ApplyCanonicalMigrations(ref ghRepo, ref giteaHost, ref giteaOwnerRepo);
                        return;
                    }
                    if (segs.Length >= 3 && segs[0].Contains("."))
                    {
                        giteaHost = segs[0].ToLowerInvariant();
                        giteaOwnerRepo = StripDotGit(segs[1]) + "/" + StripDotGit(segs[2]);
                        ApplyCanonicalMigrations(ref ghRepo, ref giteaHost, ref giteaOwnerRepo);
                        return;
                    }
                }
            }

            if (u.Length == 0) return;

            try
            {
                Uri uri;
                if (!Uri.TryCreate(u, UriKind.Absolute, out uri)) return;
                string host = uri.Host.ToLowerInvariant();
                string[] parts = uri.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);

                if (host == "git.larpcity.xyz")
                {
                    giteaHost = "git.larpcity.xyz";
                    giteaOwnerRepo = parts.Length >= 2 ? (StripDotGit(parts[0]) + "/" + StripDotGit(parts[1])) : "larpcity/larp";
                    return;
                }

                if (host == "github.com" || host == "www.github.com")
                {
                    if (parts.Length >= 2)
                    {
                        ghRepo = StripDotGit(parts[0]) + "/" + StripDotGit(parts[1]);
                        ApplyCanonicalMigrations(ref ghRepo, ref giteaHost, ref giteaOwnerRepo);
                    }
                    return;
                }

                if (host.EndsWith(".github.io", StringComparison.OrdinalIgnoreCase))
                {
                    string owner = host.Substring(0, host.Length - ".github.io".Length);
                    if (owner.Length > 0 && parts.Length >= 1)
                        ghRepo = owner + "/" + StripDotGit(parts[0]);
                    return;
                }

                if (parts.Length >= 2)
                {
                    giteaHost = host;
                    giteaOwnerRepo = StripDotGit(parts[0]) + "/" + StripDotGit(parts[1]);
                    ApplyCanonicalMigrations(ref ghRepo, ref giteaHost, ref giteaOwnerRepo);
                }
            }
            catch { }
        }

        private static void ApplyCanonicalMigrations(ref string ghRepo, ref string giteaHost, ref string giteaOwnerRepo)
        {
            if (string.Equals(ghRepo, "larpcity/larp", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ghRepo, "gamingwithhomie/larp", StringComparison.OrdinalIgnoreCase))
            {
                ghRepo = "";
                giteaHost = "git.larpcity.xyz";
                giteaOwnerRepo = "larpcity/larp";
                return;
            }
            if (string.Equals(ghRepo, "ByBogdy/victory-bogdy", StringComparison.OrdinalIgnoreCase) ||
                (giteaHost == "git.gtahub.st" && string.Equals(giteaOwnerRepo, "ByBogdy/victory-bogdy", StringComparison.OrdinalIgnoreCase)))
            {
                ghRepo = "";
                giteaHost = "git.victorybogdy.com";
                giteaOwnerRepo = "victory-bogdy/victory-bogdy";
            }
        }

        private static string StripDotGit(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? s.Substring(0, s.Length - 4) : s;
        }

        private static void SetUpdateCache(string id, Dictionary<string, object> info)
        {
            lock (UpdateLock)
            {
                _updateCache[id] = info;
            }
        }

        public static void StartUpdateCheck(bool force)
        {
            lock (UpdateLock)
            {
                if (!force && (DateTime.Now - _lastUpdateCheck).TotalMinutes < 20) return;
                if (_checkingUpdates) return;
                _checkingUpdates = true;
            }
            Thread t = new Thread(new ThreadStart(delegate
            {
                try { CheckUpdates(force); }
                catch (Exception ex) { Log.Write("localmods.updates", ex.Message); }
                finally { _checkingUpdates = false; }
            }));
            t.IsBackground = true;
            t.Start();
        }

        public static Dictionary<string, object> CheckUpdates(bool force)
        {
            int checkedCount = 0;
            int updatesAvailable = 0;
            HashSet<string> resolvedByRepo = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (Dictionary<string, object> mod in List())
            {
                string id = Json.Str(Json.Opt(mod, "id"), "");
                string repo = Json.Str(Json.Opt(mod, "repo"), "");
                string repoUrl = Json.Str(Json.Opt(mod, "repoUrl"), "");
                string currentVer = Json.Str(Json.Opt(mod, "version"), "");
                if (string.IsNullOrEmpty(id)) continue;
                if (string.IsNullOrEmpty(repo) && string.IsNullOrEmpty(repoUrl)) continue;

                checkedCount++;
                Dictionary<string, object> cacheEntry = new Dictionary<string, object>();
                try
                {
                    Dictionary<string, object> release = Mods.LatestReleaseAny(repo, repoUrl, force);
                    if (release == null)
                    {
                        cacheEntry["latestVersion"] = "";
                        cacheEntry["updateAvailable"] = false;
                        cacheEntry["updateState"] = "error";
                        cacheEntry["updateMessage"] = "Não foi possível consultar atualizações.";
                        SetUpdateCache(id, cacheEntry);
                        continue;
                    }

                    resolvedByRepo.Add(id);
                    string tag = Json.Str(Json.Opt(release, "tag_name"), "");
                    Dictionary<string, object> best = Mods.SelectBestModAsset(release);
                    bool available = tag.Length > 0 && best != null &&
                                     (string.IsNullOrEmpty(currentVer) || Updates.CompareTags(tag, currentVer) > 0);
                    if (available) updatesAvailable++;

                    cacheEntry["latestVersion"] = tag;
                    cacheEntry["updateAvailable"] = available;
                    cacheEntry["updateState"] = available ? "update" : "ok";
                    cacheEntry["updateAssetUrl"] = best != null ? Json.Str(Json.Opt(best, "browser_download_url"), "") : "";
                    cacheEntry["updateAssetName"] = best != null ? Json.Str(Json.Opt(best, "name"), "") : "";
                    cacheEntry["resolvedRepo"] = Json.Str(Json.Opt(release, "resolvedRepo"), repo);
                    cacheEntry["updateMessage"] = available
                        ? ("Nova versão: " + tag + (currentVer.Length > 0 ? " (instalada: " + currentVer + ")" : ""))
                        : ("Atualizado (" + tag + ")");
                    SetUpdateCache(id, cacheEntry);
                }
                catch (Exception ex)
                {
                    cacheEntry["latestVersion"] = "";
                    cacheEntry["updateAvailable"] = false;
                    cacheEntry["updateState"] = "error";
                    cacheEntry["updateMessage"] = ex.Message;
                    SetUpdateCache(id, cacheEntry);
                }
            }

            try
            {
                Dictionary<string, object> smRes = SixMods.CheckInstalledUpdates();
                Dictionary<int, Dictionary<string, object>> smUpdateById = new Dictionary<int, Dictionary<string, object>>();
                foreach (Dictionary<string, object> u in Json.List(Json.Opt(smRes, "updates")))
                {
                    int rid = Json.Int(Json.Opt(u, "sixmodsId"), 0);
                    if (rid > 0) smUpdateById[rid] = u;
                }
                foreach (Dictionary<string, object> mod in List())
                {
                    int smId = Json.Int(Json.Opt(mod, "sixmodsId"), 0);
                    if (smId <= 0) continue;
                    string id = Json.Str(Json.Opt(mod, "id"), "");
                    if (string.IsNullOrEmpty(id)) continue;
                    if (resolvedByRepo.Contains(id)) continue;
                    checkedCount++;
                    string curVer = Json.Str(Json.Opt(mod, "version"), "");
                    Dictionary<string, object> upd;
                    if (smUpdateById.TryGetValue(smId, out upd))
                    {
                        updatesAvailable++;
                        string lat = Json.Str(Json.Opt(upd, "latestVersion"), "");
                        SetUpdateCache(id, new Dictionary<string, object>
                        {
                            { "latestVersion", lat.Length > 0 ? lat : "Nova versão" },
                            { "updateAvailable", true },
                            { "updateState", "update" },
                            { "updateAssetUrl", Json.Str(Json.Opt(upd, "url"), "") },
                            { "updateMessage", "Nova versão no GTA6-Mods.fr" }
                        });
                    }
                    else
                    {
                        SetUpdateCache(id, new Dictionary<string, object>
                        {
                            { "latestVersion", curVer.Length > 0 ? curVer : "Atual" },
                            { "updateAvailable", false },
                            { "updateState", "ok" },
                            { "updateMessage", "Atualizado" }
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write("localmods.sixmods", ex.Message);
            }

            lock (UpdateLock)
            {
                _lastUpdateCheck = DateTime.Now;
            }

            return new Dictionary<string, object>
            {
                { "ok", true },
                { "checkedCount", checkedCount },
                { "updatesAvailable", updatesAvailable },
                { "mods", List() }
            };
        }

        public static Dictionary<string, object> UpdateMod(string id)
        {
            Dictionary<string, object> res = new Dictionary<string, object>();
            res["ok"] = false;
            if (!string.IsNullOrEmpty(id))
            {
                int colon = id.IndexOf(':');
                if (colon >= 0) id = id.Substring(colon + 1);
            }
            if (string.IsNullOrEmpty(id))
            {
                res["error"] = "ID do mod inválido.";
                return res;
            }

            try { Builds.RequireGameClosed(); }
            catch (IOException ex) { res["error"] = ex.Message; return res; }

            Dictionary<string, object> entry = null;
            foreach (Dictionary<string, object> m in List())
            {
                if (string.Equals(Json.Str(Json.Opt(m, "id"), ""), id, StringComparison.OrdinalIgnoreCase))
                {
                    entry = m;
                    break;
                }
            }
            if (entry == null)
            {
                res["error"] = "Mod não encontrado.";
                return res;
            }

            int smId = Json.Int(Json.Opt(entry, "sixmodsId"), 0);
            string smTitle = Json.Str(Json.Opt(entry, "name"), id);
            string siteUrl = Json.Str(Json.Opt(entry, "siteUrl"), "");
            string repo = Json.Str(Json.Opt(entry, "repo"), "");
            string repoUrl = Json.Str(Json.Opt(entry, "repoUrl"), "");

            if (string.IsNullOrEmpty(repo) && string.IsNullOrEmpty(repoUrl))
            {
                if (smId > 0)
                    return SixMods.OpenInstallWindow(smId, smTitle, siteUrl);
                res["error"] = "Este mod local não possui repositório vinculado para atualização.";
                return res;
            }

            Dictionary<string, object> release = Mods.LatestReleaseAny(repo, repoUrl, false);
            Dictionary<string, object> best = Mods.SelectBestModAsset(release);
            if (release == null || best == null)
            {
                release = Mods.LatestReleaseAny(repo, repoUrl, true);
                best = Mods.SelectBestModAsset(release);
            }
            if (release == null || best == null)
            {
                if (smId > 0)
                    return SixMods.OpenInstallWindow(smId, smTitle, siteUrl);
                res["error"] = "Nenhum pacote compatível encontrado na release mais recente.";
                return res;
            }

            string tag = Json.Str(Json.Opt(release, "tag_name"), "");
            string assetUrl = Json.Str(Json.Opt(best, "browser_download_url"), "");
            string assetName = Json.Str(Json.Opt(best, "name"), id + ".zip");
            string modDir = Json.Str(Json.Opt(entry, "path"), "");
            string modName = Json.Str(Json.Opt(entry, "name"), id);
            string resolvedRepo = Json.Str(Json.Opt(release, "resolvedRepo"), repo);
            string origin = Json.Str(Json.Opt(entry, "origin"), "local");

            string safeAsset = Regex.Replace(Path.GetFileName(assetName), @"[^A-Za-z0-9._-]", "_");
            if (safeAsset.Length == 0) safeAsset = id + ".zip";
            string archive = Path.Combine(Paths.Ensure(Paths.Cache), "upd-" + Catalog.Slug(id) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + "-" + safeAsset);
            DownloadJob job = Downloads.Start("Atualizar " + modName + " (" + tag + ")", assetUrl, archive, "mod");
            if (!string.Equals(job.DestPath, archive, StringComparison.OrdinalIgnoreCase))
            {
                res["ok"] = true;
                res["id"] = id;
                res["version"] = tag;
                res["jobId"] = job.Id;
                res["message"] = "Atualização de '" + modName + "' já está em andamento…";
                return res;
            }

            SetUpdateCache(id, new Dictionary<string, object>
            {
                { "latestVersion", tag },
                { "updateAvailable", true },
                { "updateState", "downloading" },
                { "updateMessage", "Baixando " + tag + "…" }
            });

            ThreadPool.QueueUserWorkItem(delegate
            {
                while (job.Status == "queued" || job.Status == "downloading") Thread.Sleep(350);
                if (job.Status != "done")
                {
                    SetUpdateCache(id, new Dictionary<string, object>
                    {
                        { "latestVersion", tag },
                        { "updateAvailable", true },
                        { "updateState", "error" },
                        { "updateMessage", "Falha no download: " + job.Error }
                    });
                    return;
                }

                try
                {
                    lock (Updates.FilesLock)
                    {
                        string payload = Path.Combine(modDir, "payload");
                        if (Directory.Exists(payload))
                        {
                            string backupDir = Path.Combine(
                                Paths.Ensure(Path.Combine(Paths.Backups, "mods-updated")),
                                id + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
                            Paths.Ensure(backupDir);
                            Net.CopyDirectory(payload, backupDir);
                            Directory.Delete(payload, true);
                        }
                        Paths.Ensure(payload);

                        string ext = (Path.GetExtension(archive) ?? "").ToLowerInvariant();
                        if (ext == ".zip" || ext == ".7z" || ext == ".rar" || ext == ".tgz" ||
                            archive.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
                            Net.ExtractArchive(archive, payload);
                        else
                            File.Copy(archive, Path.Combine(payload, safeAsset), true);

                        string manifestPath = Path.Combine(modDir, "mod.json");
                        Dictionary<string, object> manifest = ReadManifest(manifestPath);
                        manifest["name"] = modName;
                        manifest["description"] = Json.Str(Json.Opt(manifest, "description"), Json.Str(Json.Opt(entry, "description"), ""));
                        manifest["source"] = Json.Str(Json.Opt(manifest, "source"), Json.Str(Json.Opt(entry, "source"), "GitHub"));
                        manifest["repo"] = resolvedRepo;
                        if (repoUrl.Length > 0) manifest["repoUrl"] = repoUrl;
                        manifest["version"] = tag;
                        manifest["category"] = Json.Str(Json.Opt(manifest, "category"), Json.Str(Json.Opt(entry, "category"), "local"));
                        manifest["origin"] = origin;
                        manifest["installedAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                        File.WriteAllText(manifestPath, Json.Serialize(manifest), new UTF8Encoding(false));

                        if (string.Equals(origin, "catalogo", StringComparison.OrdinalIgnoreCase))
                        {
                            List<Dictionary<string, object>> installed = Mods.Installed();
                            foreach (Dictionary<string, object> item in installed)
                            {
                                if (string.Equals(Json.Str(Json.Opt(item, "id"), ""), id, StringComparison.OrdinalIgnoreCase))
                                {
                                    item["version"] = tag;
                                    item["installedAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                                    break;
                                }
                            }
                            Paths.Ensure(Paths.State);
                            File.WriteAllText(Paths.InstalledModsFile, Json.Serialize(installed), new UTF8Encoding(false));
                        }

                        SetUpdateCache(id, new Dictionary<string, object>
                        {
                            { "latestVersion", tag },
                            { "updateAvailable", false },
                            { "updateState", "ok" },
                            { "updateMessage", "Atualizado (" + tag + ")" }
                        });

                        LiveSync.SyncModsToAllBuilds("update");
                        LiveSync.Bump("mods", "Mod '" + modName + "' atualizado para " + tag);
                    }
                }
                catch (Exception ex)
                {
                    SetUpdateCache(id, new Dictionary<string, object>
                    {
                        { "latestVersion", tag },
                        { "updateAvailable", true },
                        { "updateState", "error" },
                        { "updateMessage", ex.Message }
                    });
                    Log.Write("localmods.update", id + " -> " + ex.Message);
                }
                finally
                {
                    try { if (File.Exists(archive)) File.Delete(archive); } catch { }
                }
            });

            res["ok"] = true;
            res["id"] = id;
            res["version"] = tag;
            res["jobId"] = job.Id;
            res["message"] = "Atualizando '" + modName + "' para " + tag + "…";
            return res;
        }

        public static Dictionary<string, object> UpdateAll()
        {
            Dictionary<string, object> res = new Dictionary<string, object>();
            res["ok"] = false;
            try { Builds.RequireGameClosed(); }
            catch (IOException ex) { res["error"] = ex.Message; return res; }

            DateTime lastCheck;
            lock (UpdateLock) { lastCheck = _lastUpdateCheck; }
            if (lastCheck == DateTime.MinValue)
                CheckUpdates(false);

            List<Dictionary<string, object>> currentList = List();
            int started = 0;
            int failed = 0;
            int manualOnly = 0;
            List<string> updatedIds = new List<string>();
            List<string> errors = new List<string>();

            foreach (Dictionary<string, object> mod in currentList)
            {
                if (!Json.Bool(Json.Opt(mod, "updateAvailable"), false)) continue;
                if (string.Equals(Json.Str(Json.Opt(mod, "updateState"), ""), "downloading", StringComparison.OrdinalIgnoreCase))
                    continue;

                string id = Json.Str(Json.Opt(mod, "id"), "");
                string name = Json.Str(Json.Opt(mod, "name"), id);
                string repo = Json.Str(Json.Opt(mod, "repo"), "");
                string repoUrl = Json.Str(Json.Opt(mod, "repoUrl"), "");
                int smId = Json.Int(Json.Opt(mod, "sixmodsId"), 0);

                if (string.IsNullOrEmpty(repo) && string.IsNullOrEmpty(repoUrl) && smId > 0)
                {
                    manualOnly++;
                    continue;
                }

                Dictionary<string, object> r = UpdateMod(id);
                if (Json.Bool(Json.Opt(r, "ok"), false))
                {
                    started++;
                    updatedIds.Add(id);
                }
                else
                {
                    failed++;
                    string err = Json.Str(Json.Opt(r, "error"), "Falha desconhecida");
                    errors.Add(name + ": " + err);
                }
            }

            string msg;
            if (started == 0 && failed == 0 && manualOnly == 0)
                msg = "Todos os mods já estão atualizados!";
            else if (started == 0 && failed == 0 && manualOnly > 0)
                msg = manualOnly + " mod(s) do GTA6-Mods.fr precisam ser atualizados individualmente pela página do mod.";
            else if (started > 0)
            {
                msg = "Atualizando " + started + " mod(s) em segundo plano…";
                if (failed > 0) msg += " (" + failed + " erro(s))";
                if (manualOnly > 0) msg += " (" + manualOnly + " manual(is) do GTA6-Mods.fr)";
            }
            else
                msg = "Falha ao iniciar atualização dos mods (" + string.Join("; ", errors.ToArray()) + ")";

            res["ok"] = started > 0 || failed == 0;
            res["started"] = started;
            res["failed"] = failed;
            res["manualOnly"] = manualOnly;
            res["updatedIds"] = updatedIds.ToArray();
            res["errors"] = errors.ToArray();
            res["message"] = msg;
            if (failed > 0 && started == 0) res["error"] = msg;
            res["mods"] = List();
            return res;
        }

        public static Dictionary<string, object> InstallFromUrl(string url, string customName, string customDescription)
        {
            Dictionary<string, object> res = new Dictionary<string, object>();
            res["ok"] = false;

            string cleanUrl = (url ?? "").Trim();
            if (!cleanUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !cleanUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                res["error"] = "Informe uma URL válida (http:// ou https://).";
                return res;
            }

            string ghRepo, giteaHost, giteaOwnerRepo;
            NormalizeRepoSpec("", cleanUrl, out ghRepo, out giteaHost, out giteaOwnerRepo);
            if (string.IsNullOrEmpty(ghRepo) && string.IsNullOrEmpty(giteaOwnerRepo))
            {
                res["error"] = "URL de repositório não reconhecida. Use link do GitHub, github.io ou Gitea.";
                return res;
            }

            Dictionary<string, object> release = Mods.LatestReleaseAny(ghRepo, cleanUrl, true);
            Dictionary<string, object> best = Mods.SelectBestModAsset(release);
            if (release == null || best == null)
            {
                res["error"] = "Nenhuma release com pacote (.zip/.asi/.dll) foi encontrada nessa URL.";
                return res;
            }

            string tag = Json.Str(Json.Opt(release, "tag_name"), "latest");
            string assetUrl = Json.Str(Json.Opt(best, "browser_download_url"), "");
            string assetName = Json.Str(Json.Opt(best, "name"), "mod.zip");
            string resolvedRepo = Json.Str(Json.Opt(release, "resolvedRepo"), ghRepo);

            string repoLeaf = "";
            if (!string.IsNullOrEmpty(ghRepo)) repoLeaf = ghRepo.Split('/')[1];
            else if (!string.IsNullOrEmpty(giteaOwnerRepo)) repoLeaf = giteaOwnerRepo.Split('/')[1];

            string cleanName = (customName ?? "").Trim();
            string displayName = cleanName.Length > 0 ? cleanName : CleanName(repoLeaf);
            string id = Catalog.Slug(cleanName.Length > 0 ? cleanName : repoLeaf);
            if (string.IsNullOrEmpty(id)) id = "external-mod";

            string modDir = Path.Combine(Workspace.ModsLocal, id);
            string archive = Path.Combine(Paths.Ensure(Paths.Cache), "ext-" + id + "-" + assetName);
            DownloadJob job = Downloads.Start(displayName + " (" + tag + ")", assetUrl, archive, "mod");

            ThreadPool.QueueUserWorkItem(delegate
            {
                while (job.Status == "queued" || job.Status == "downloading") Thread.Sleep(350);
                if (job.Status != "done")
                {
                    Log.Write("localmods.url", id + " download falhou: " + job.Error);
                    return;
                }

                try
                {
                    lock (Updates.FilesLock)
                    {
                        string disabledDir = modDir + ".disabled";
                        bool enabled = !Directory.Exists(disabledDir);
                        string targetDir = enabled ? modDir : disabledDir;
                        string payload = Path.Combine(targetDir, "payload");
                        if (Directory.Exists(payload)) Directory.Delete(payload, true);
                        Paths.Ensure(payload);

                        if (assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                            Net.ExtractZip(archive, payload, null);
                        else
                            File.Copy(archive, Path.Combine(payload, assetName), true);

                        string srcLabel = !string.IsNullOrEmpty(giteaHost) ? giteaHost : "GitHub";
                        Dictionary<string, object> manifest = new Dictionary<string, object>();
                        manifest["name"] = displayName;
                        manifest["description"] = (customDescription ?? "").Trim();
                        manifest["source"] = srcLabel;
                        manifest["repo"] = resolvedRepo;
                        manifest["repoUrl"] = cleanUrl;
                        manifest["version"] = tag;
                        manifest["category"] = "external";
                        manifest["origin"] = "local";
                        manifest["installedAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                        File.WriteAllText(Path.Combine(targetDir, "mod.json"), Json.Serialize(manifest), new UTF8Encoding(false));

                        SetUpdateCache(id, new Dictionary<string, object>
                        {
                            { "latestVersion", tag },
                            { "updateAvailable", false },
                            { "updateState", "ok" },
                            { "updateMessage", "Atualizado (" + tag + ")" }
                        });

                        LiveSync.SyncModsToAllBuilds("install-url");
                        LiveSync.Bump("mods", "Mod externo '" + displayName + "' (" + tag + ") instalado em todos os ports");
                        Log.Write("localmods.url", id + " instalado (" + tag + ")");
                    }
                }
                catch (Exception ex)
                {
                    Log.Write("localmods.url", id + " -> " + ex.Message);
                }
            });

            res["ok"] = true;
            res["id"] = id;
            res["name"] = displayName;
            res["version"] = tag;
            res["downloadUrl"] = assetUrl;
            res["jobId"] = job.Id;
            res["message"] = "Baixando '" + displayName + "' (" + tag + ") e configurando atualização automática…";
            return res;
        }

        public static void WriteManifest(string folder, string name, string description, string source, string repo, string version, string category = "other", string banner = "", string icon = "")
        {
            try
            {
                Paths.Ensure(folder);
                Dictionary<string, object> manifest = new Dictionary<string, object>();
                manifest["name"] = name;
                manifest["description"] = description ?? "";
                manifest["source"] = source ?? "";
                manifest["repo"] = repo ?? "";
                manifest["version"] = version ?? "";
                manifest["category"] = category ?? "other";
                manifest["banner"] = banner ?? "";
                manifest["icon"] = icon ?? "";
                manifest["installedAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                manifest["origin"] = "catalogo";
                File.WriteAllText(Path.Combine(folder, "mod.json"), Json.Serialize(manifest));
            }
            catch (Exception ex) { Log.Write("localmods.manifest", ex.Message); }
        }

        internal static string FindAiHelperPy(string payloadDir)
        {
            try
            {
                if (string.IsNullOrEmpty(payloadDir) || !Directory.Exists(payloadDir)) return "";
                string[] hits = Directory.GetFiles(payloadDir, "ai_npcs_helper.py", SearchOption.AllDirectories);
                return hits.Length > 0 ? hits[0] : "";
            }
            catch { return ""; }
        }

        internal static void ReadAiKeysStatus(string helperPyPath, out bool configured, out bool needsStudio)
        {
            configured = false;
            needsStudio = false;
            try
            {
                if (string.IsNullOrEmpty(helperPyPath)) return;
                string keysFile = Path.Combine(Path.GetDirectoryName(helperPyPath), "keys.env");
                if (!File.Exists(keysFile)) return;
                foreach (string raw in File.ReadAllLines(keysFile, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim().Trim('"', '\'');
                    if (string.Equals(k, "GEMINI_API_KEY", StringComparison.OrdinalIgnoreCase) && v.Length > 0)
                    {
                        configured = true;
                        needsStudio = v.StartsWith("AQ.", StringComparison.Ordinal);
                        return;
                    }
                }
            }
            catch { }
        }

        public static Dictionary<string, object> SaveAiKeys(string id, string geminiKey, string elevenKey)
        {
            lock (Updates.FilesLock)
            {
                Dictionary<string, object> res = new Dictionary<string, object>();
                res["ok"] = false;
                if (string.IsNullOrEmpty(id))
                {
                    res["error"] = "ID do mod inválido.";
                    return res;
                }
                int colon = id.IndexOf(':');
                if (colon >= 0) id = id.Substring(colon + 1);

                string helperPy = "";
                foreach (Dictionary<string, object> entry in List())
                {
                    if (string.Equals(Json.Str(Json.Opt(entry, "id"), ""), id, StringComparison.OrdinalIgnoreCase))
                    {
                        helperPy = FindAiHelperPy(Json.Str(Json.Opt(entry, "payload"), ""));
                        break;
                    }
                }
                if (helperPy.Length == 0)
                {
                    res["error"] = "Helper AI NPCs não encontrado neste mod.";
                    return res;
                }

                try
                {
                    string keysFile = Path.Combine(Path.GetDirectoryName(helperPy), "keys.env");
                    Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    if (File.Exists(keysFile))
                    {
                        foreach (string raw in File.ReadAllLines(keysFile, Encoding.UTF8))
                        {
                            string t = raw.Trim();
                            if (t.Length == 0 || t.StartsWith("#")) continue;
                            int eq = t.IndexOf('=');
                            if (eq > 0) map[t.Substring(0, eq).Trim()] = t.Substring(eq + 1).Trim();
                        }
                    }

                    string cleanGemini = (geminiKey ?? "").Trim().Trim('"', '\'');
                    string cleanEleven = (elevenKey ?? "").Trim().Trim('"', '\'');
                    if (cleanGemini.Length > 0) map["GEMINI_API_KEY"] = cleanGemini;
                    if (cleanEleven.Length > 0) map["ELEVENLABS_API_KEY"] = cleanEleven;

                    List<string> lines = new List<string>();
                    foreach (KeyValuePair<string, string> kv in map)
                    {
                        if (!string.IsNullOrEmpty(kv.Value))
                            lines.Add(kv.Key + "=" + kv.Value);
                    }
                    File.WriteAllLines(keysFile, lines.ToArray(), new System.Text.UTF8Encoding(false));

                    string finalGemini = "";
                    map.TryGetValue("GEMINI_API_KEY", out finalGemini);
                    bool needsStudio = !string.IsNullOrEmpty(finalGemini) && finalGemini.StartsWith("AQ.", StringComparison.Ordinal);

                    res["ok"] = true;
                    res["needsStudio"] = needsStudio;
                    res["message"] = needsStudio
                        ? "Chave salva, mas chaves 'AQ.' do Google Cloud costumam exigir billing; prefira uma chave gratuita 'AIza...' do AI Studio."
                        : "Chaves de IA salvas em helper/keys.env! Pronto para conversar no jogo com MOUSE4.";
                    return res;
                }
                catch (Exception ex)
                {
                    res["error"] = ex.Message;
                    return res;
                }
            }
        }
    }
}
