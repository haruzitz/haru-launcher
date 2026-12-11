using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace HaruLauncher
{
    /// <summary>
    /// Mods locais: os que o usuario fez para uso pessoal ou que vieram de outra origem
    /// (fora do catalogo do site). Ficam em mods/local/&lt;id&gt;/ com o conteudo em payload/.
    /// </summary>
    public static class LocalMods
    {
        public static List<Dictionary<string, object>> List()
        {
            List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
            result.AddRange(ListFolder(Workspace.ModsLocal, "local"));
            result.AddRange(ListFolder(Workspace.ModsCatalog, "catalogo"));
            result.Sort(delegate (Dictionary<string, object> a, Dictionary<string, object> b)
            {
                return string.Compare(Json.Str(Json.Opt(a, "name"), ""), Json.Str(Json.Opt(b, "name"), ""), StringComparison.OrdinalIgnoreCase);
            });
            return result;
        }

        private static List<Dictionary<string, object>> ListFolder(string root, string origin)
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            if (!Directory.Exists(root)) return list;

            foreach (string dir in Directory.GetDirectories(root))
            {
                string id = Path.GetFileName(dir);
                bool disabled = id.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
                string cleanId = disabled ? id.Substring(0, id.Length - ".disabled".Length) : id;

                Dictionary<string, object> manifest = ReadManifest(Path.Combine(dir, "mod.json"));
                if (manifest.Count == 0)
                    manifest = ReadManifest(Path.Combine(dir, "payload", "mod.json"));

                Dictionary<string, object> entry = new Dictionary<string, object>();
                entry["id"] = cleanId;
                entry["name"] = Json.Str(Json.Opt(manifest, "name"), CleanName(cleanId));
                entry["origin"] = origin;
                entry["path"] = dir;
                entry["payload"] = Path.Combine(dir, "payload");
                entry["enabled"] = !disabled;
                entry["description"] = Json.Str(Json.Opt(manifest, "description"), "");
                entry["source"] = Json.Str(Json.Opt(manifest, "source"), "");
                entry["repo"] = Json.Str(Json.Opt(manifest, "repo"), "");
                entry["version"] = Json.Str(Json.Opt(manifest, "version"), "");
                entry["installedAt"] = Json.Str(Json.Opt(manifest, "installedAt"), "");
                entry["size"] = Net.DirSize(dir);
                entry["files"] = CountFiles(dir);
                entry["hasPayload"] = Directory.Exists(Json.Str(Json.Opt(entry, "payload"), ""));
                list.Add(entry);
            }
            return list;
        }

        private static int CountFiles(string dir)
        {
            int count = 0;
            try
            {
                foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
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
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;

            foreach (Dictionary<string, object> entry in List())
            {
                if (Json.Str(Json.Opt(entry, "id"), "") != id) continue;

                string path = Json.Str(Json.Opt(entry, "path"), "");
                string plain = path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)
                    ? path.Substring(0, path.Length - ".disabled".Length) : path;

                try
                {
                    if (enabled && Directory.Exists(plain + ".disabled"))
                    {
                        if (Directory.Exists(plain)) Directory.Delete(plain, true);
                        Directory.Move(plain + ".disabled", plain);
                    }
                    else if (!enabled && Directory.Exists(plain))
                    {
                        string disabled = plain + ".disabled";
                        if (Directory.Exists(disabled)) Directory.Delete(disabled, true);
                        Directory.Move(plain, disabled);
                    }
                    result["ok"] = true;
                    result["enabled"] = enabled;
                    result["id"] = id;
                    return result;
                }
                catch (Exception ex)
                {
                    result["error"] = ex.Message;
                    return result;
                }
            }

            result["error"] = "Mod local nao encontrado.";
            return result;
        }

        public static Dictionary<string, object> Remove(string id)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;

            foreach (Dictionary<string, object> entry in List())
            {
                if (Json.Str(Json.Opt(entry, "id"), "") != id) continue;

                string path = Json.Str(Json.Opt(entry, "path"), "");
                try
                {
                    string trash = Path.Combine(Workspace.RemovedRoot, id + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
                    Paths.Ensure(trash);
                    if (Directory.Exists(path))
                    {
                        Net.CopyDirectory(path, trash);
                        Directory.Delete(path, true);
                    }
                    result["ok"] = true;
                    result["backup"] = trash;
                    result["message"] = "Mod '" + Json.Str(Json.Opt(entry, "name"), id) + "' removido. Copia guardada em " + trash + ".";
                    Log.Write("localmods.remove", id + " -> " + trash);
                    return result;
                }
                catch (Exception ex)
                {
                    result["error"] = ex.Message;
                    return result;
                }
            }

            result["error"] = "Mod local nao encontrado.";
            return result;
        }

        /// <summary>Importa um .zip ou uma pasta de fora para mods/local/&lt;id&gt;/payload.</summary>
        public static Dictionary<string, object> Import(string sourcePath, string name, string description)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;

            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath) && !Directory.Exists(sourcePath))
            {
                result["error"] = "Informe um .zip ou uma pasta que exista.";
                return result;
            }

            string id = Catalog.Slug(string.IsNullOrEmpty(name) ? Path.GetFileNameWithoutExtension(sourcePath) : name);
            if (id.Length == 0) id = "mod-local";
            string target = Path.Combine(Workspace.ModsLocal, id);
            string payload = Path.Combine(target, "payload");

            try
            {
                if (Directory.Exists(target)) Directory.Delete(target, true);
                Paths.Ensure(payload);

                if (Directory.Exists(sourcePath))
                {
                    Net.CopyDirectory(sourcePath, payload);
                }
                else if (sourcePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    Net.ExtractZip(sourcePath, payload, null);
                }
                else
                {
                    result["error"] = "Formato nao suportado. Use uma pasta ou um .zip.";
                    return result;
                }

                Dictionary<string, object> manifest = new Dictionary<string, object>();
                manifest["name"] = string.IsNullOrEmpty(name) ? CleanName(id) : name;
                manifest["description"] = description ?? "";
                manifest["source"] = sourcePath;
                manifest["origin"] = "importado";
                manifest["installedAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                File.WriteAllText(Path.Combine(target, "mod.json"), Json.Serialize(manifest));

                result["ok"] = true;
                result["id"] = id;
                result["path"] = target;
                result["message"] = "Mod '" + manifest["name"] + "' importado.";
                Log.Write("localmods.import", id + " <- " + sourcePath);
            }
            catch (Exception ex)
            {
                result["error"] = ex.Message;
            }
            return result;
        }

        /// <summary>Grava o manifesto de um mod (usado pela instalacao do catalogo).</summary>
        public static void WriteManifest(string folder, string name, string description, string source, string repo, string version)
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
                manifest["installedAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                manifest["origin"] = "catalogo";
                File.WriteAllText(Path.Combine(folder, "mod.json"), Json.Serialize(manifest));
            }
            catch (Exception ex) { Log.Write("localmods.manifest", ex.Message); }
        }
    }
}
