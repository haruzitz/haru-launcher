using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace HaruLauncher
{
    /// <summary>
    /// Gerencia todos os mods instalados localmente (tanto os importados/pessoais em mods/local
    /// quanto os baixados do catalogo PortWatch VI em mods/catalog).
    /// </summary>
    public static class LocalMods
    {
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
                entry["repo"] = Json.Str(Json.Opt(manifest, "repo"), Json.Str(Json.Opt(stateRec, "repo"), ""));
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
            lock (Updates.FilesLock)
            {
                Dictionary<string, object> result = new Dictionary<string, object>();
                result["ok"] = false;

                if (string.IsNullOrEmpty(sourcePath) || (!File.Exists(sourcePath) && !Directory.Exists(sourcePath)))
                {
                    result["error"] = "Informe um arquivo (.zip, .asi, .dll) ou uma pasta válida.";
                    return result;
                }

                string id = Catalog.Slug(string.IsNullOrEmpty(name) ? Path.GetFileNameWithoutExtension(sourcePath) : name);
                if (id.Length == 0) id = "mod-local";
                string target = Path.Combine(Workspace.ModsLocal, id);
                string payload = Path.Combine(target, "payload");

                try
                {
                    if (Directory.Exists(target)) Directory.Delete(target, true);
                    if (Directory.Exists(target + ".disabled")) Directory.Delete(target + ".disabled", true);
                    Paths.Ensure(payload);

                    if (Directory.Exists(sourcePath))
                    {
                        Net.CopyDirectory(sourcePath, payload);
                    }
                    else if (sourcePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        Net.ExtractZip(sourcePath, payload, null);
                    }
                    else if (sourcePath.EndsWith(".asi", StringComparison.OrdinalIgnoreCase) ||
                             sourcePath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(sourcePath, Path.Combine(payload, Path.GetFileName(sourcePath)), true);
                    }
                    else
                    {
                        result["error"] = "Formato não suportado. Use uma pasta, .zip, .asi ou .dll.";
                        return result;
                    }

                    Dictionary<string, object> manifest = new Dictionary<string, object>();
                    manifest["name"] = string.IsNullOrEmpty(name) ? CleanName(id) : name;
                    manifest["description"] = description ?? "";
                    manifest["source"] = sourcePath;
                    manifest["origin"] = "local";
                    manifest["category"] = "local";
                    manifest["installedAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                    File.WriteAllText(Path.Combine(target, "mod.json"), Json.Serialize(manifest));

                    LiveSync.SyncModsToAllBuilds("import");

                    result["ok"] = true;
                    result["id"] = id;
                    result["path"] = target;
                    result["message"] = "Mod '" + manifest["name"] + "' importado e ativado em todos os ports!";
                    Log.Write("localmods.import", id + " <- " + sourcePath);
                }
                catch (Exception ex)
                {
                    result["error"] = ex.Message;
                }
                return result;
            }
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
