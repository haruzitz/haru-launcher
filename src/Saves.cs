using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace HaruLauncher
{
    public static class Saves
    {
        public static Dictionary<string, object> Transfer(string from, string to)
        {
            lock (Updates.FilesLock)
            {
                try
                {
                    Builds.RequireGameClosed();
                    string source = TransferRoot(from);
                    string target = TransferRoot(to);
                    if (source == target) throw new IOException("Escolha duas builds diferentes.");
                    string[] parts = { "saves", "storage" };
                    if (!Directory.Exists(Path.Combine(source, "saves")) || !Directory.Exists(Path.Combine(source, "storage")))
                        throw new IOException("A origem precisa ter saves e storage do mesmo perfil.");
                    Paths.Ensure(target);
                    string stamp = Guid.NewGuid().ToString("N");
                    string stage = Paths.Ensure(Path.Combine(Paths.Cache, "save-transfer-" + stamp));
                    string backup = Paths.Ensure(Path.Combine(Workspace.SavesBackups, "transfer-" + to + "-" + stamp));
                    var moved = new List<string>();
                    var published = new List<string>();
                    File.WriteAllText(Path.Combine(backup, "transfer.json"), Json.Serialize(new { from = from, to = to }));
                    try
                    {
                        foreach (string part in parts)
                            CopyProfileVerified(Path.Combine(source, part), Path.Combine(stage, part));
                        foreach (string part in parts)
                            if (Directory.Exists(Path.Combine(target, part)))
                            {
                                Directory.Move(Path.Combine(target, part), Path.Combine(backup, part));
                                moved.Add(part);
                            }
                        foreach (string part in parts)
                        {
                            Directory.Move(Path.Combine(stage, part), Path.Combine(target, part));
                            published.Add(part);
                        }
                    }
                    catch
                    {
                        foreach (string part in published) Directory.Move(Path.Combine(target, part), Path.Combine(stage, part));
                        foreach (string part in moved) Directory.Move(Path.Combine(backup, part), Path.Combine(target, part));
                        throw;
                    }
                    Directory.Delete(stage);
                    return new Dictionary<string, object> { { "ok", true }, { "backup", backup },
                        { "message", "Saves e storage transferidos. Os dados anteriores ficaram no backup." } };
                }
                catch (Exception ex) { return new Dictionary<string, object> { { "ok", false }, { "error", ex.Message } }; }
            }
        }

        private static void CopyProfileVerified(string source, string target)
        {
            if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("O perfil aponta para uma pasta vinculada.");
            Paths.Ensure(target);
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                foreach (string file in Directory.GetFiles(source))
                {
                    if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("O perfil contém um link que não pode ser transferido.");
                    string destination = Path.Combine(target, Path.GetFileName(file));
                    File.Copy(file, destination);
                    byte[] original, copied;
                    using (var stream = File.OpenRead(file)) original = sha.ComputeHash(stream);
                    using (var stream = File.OpenRead(destination)) copied = sha.ComputeHash(stream);
                    if (!original.SequenceEqual(copied)) throw new IOException("A verificação da cópia do save falhou.");
                }
            }
            foreach (string dir in Directory.GetDirectories(source))
            {
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("O perfil contém uma pasta vinculada.");
                CopyProfileVerified(dir, Path.Combine(target, Path.GetFileName(dir)));
            }
        }

        // A save container is one unit. Never mix a manifest with another version's blobs.
        private static void CheckLocal(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked profile path: " + path);
        }

        private static IEnumerable<string> ProfileFiles(string root)
        {
            CheckLocal(root);
            foreach (var file in Directory.GetFiles(root)) { CheckLocal(file); yield return file; }
            foreach (var sub in Directory.GetDirectories(root))
                foreach (var file in ProfileFiles(sub)) yield return file;
        }

        private static void MergeProfile(string source, string target, string archive)
        {
            if (!Directory.Exists(source)) return;
            CheckLocal(source);
            CheckLocal(Paths.Ensure(target));
            foreach (string part in new[] { "saves", "storage", "menu_style.ini" })
            {
                string path = Path.Combine(source,part);
                if (Directory.Exists(path)) {
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string file in ProfileFiles(path).ToArray()) {
                        if (part=="storage") {
                            MergeItem(source,target,archive,file,false);
                            continue;
                        }
                        if (!Path.GetFileName(file).Equals("manifest",StringComparison.OrdinalIgnoreCase)) continue;
                        string version = Path.GetDirectoryName(file);
                        if (!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(version),@"^v\d+$") ||
                            !File.Exists(Path.Combine(version,"0")) || new FileInfo(file).Length==0) continue;
                        string slot = Path.GetDirectoryName(version);
                        if (!Path.GetFileName(slot).Contains("~") || !seen.Add(slot)) continue;
                        MergeItem(source,target,archive,slot,true);
                    }
                } else if (File.Exists(path)) MergeItem(source,target,archive,path,false);
            }
        }

        private static void MergeItem(string root,string target,string archive,string input,bool folder)
        {
            CheckLocal(input);
            string relative=input.Substring(root.Length+1);
            string output=Path.Combine(target,relative);
            string parent=target;
            foreach(string component in (Path.GetDirectoryName(relative) ?? "").Split(new[]{Path.DirectorySeparatorChar},StringSplitOptions.RemoveEmptyEntries)) {
                parent=Path.Combine(parent,component);
                CheckLocal(Paths.Ensure(parent));
            }
            bool exists=folder?Directory.Exists(output):File.Exists(output);
            if (exists) {
                CheckLocal(output);
                DateTime incoming=folder?ProfileFiles(input).Select(File.GetLastWriteTimeUtc).Max():File.GetLastWriteTimeUtc(input);
                DateTime current=folder?ProfileFiles(output).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty().Max():File.GetLastWriteTimeUtc(output);
                if (incoming<=current) return;
            }
            string stage=Path.Combine(archive,Guid.NewGuid().ToString("N"));
            Paths.Ensure(archive);
            if (folder) CopyProfileVerified(input,stage);
            else File.Copy(input,stage);
            string backup=Path.Combine(archive,relative);
            if (exists) Paths.Ensure(Path.GetDirectoryName(backup));
            if (!folder) {
                if (exists) File.Replace(stage,output,backup);
                else File.Move(stage,output);
                return;
            }
            if (exists) Directory.Move(output,backup);
            try { Directory.Move(stage,output); }
            catch { if (exists) Directory.Move(backup,output); throw; }
        }

        internal static void SyncProfile(string id,bool before)
        {
            string shared=Path.Combine(Paths.Saves,"shared","7952987A");
            string backup=Path.Combine(Paths.Backups,"sync",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N"));
            foreach(string dir in Directory.GetDirectories(Paths.Builds)) {
                string name=Path.GetFileName(dir);
                if (name.StartsWith("_") || (!before && name!=id)) continue;
                if(name!=id && !File.Exists(Path.Combine(dir,"bin","clancy.exe")) && !File.Exists(Path.Combine(dir,"bin","larp.exe"))) continue;
                CheckLocal(dir);
                string data=Path.Combine(dir,"data","7952987A");
                if (Directory.Exists(Path.Combine(dir,"data"))) CheckLocal(Path.Combine(dir,"data"));
                MergeProfile(data,shared,Path.Combine(backup,name));
                string ini=Path.Combine(data,"settings.ini");
                if (File.Exists(ini)) MergeItem(data,Paths.Ensure(shared),Path.Combine(backup,name+"-graphics"),ini,false);
                string keys=Path.Combine(dir,"controls.ini");
                if (File.Exists(keys)) MergeItem(dir,Paths.Ensure(shared),Path.Combine(backup,name+"-keys"),keys,false);
            }
            if (!before) return;
            string build=Workspace.BuildFolder(id);
            string active=Path.Combine(build,"data","7952987A");
            MergeProfile(shared,active,Path.Combine(backup,"active-"+id));
            string controls=Path.Combine(shared,"controls.ini");
            if (File.Exists(controls)) MergeItem(shared,build,Path.Combine(backup,"controls-"+id),controls,false);
        }

        private static string TransferRoot(string id)
        {
            if (!Builds.Installed().Any(build => Json.Str(Json.Opt(build, "id"), "") == id &&
                Json.Bool(Json.Opt(build, "saveTransfer"), false) && Json.Bool(Json.Opt(build, "exeExists"), false)))
                throw new IOException("Selecione uma build instalada com formato de save compatível.");
            return Path.Combine(Workspace.BuildFolder(id), "data", "7952987A");
        }
        public static List<string> SaveRoots()
        {
            List<string> roots = new List<string>();
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            Add(roots, Path.Combine(home, @"Documents\Rockstar Games\GTA VI\Saves"));
            Add(roots, Path.Combine(home, @"Documents\Rockstar Games\GTA VI\Saved Games"));
            Add(roots, Path.Combine(local, @"Rockstar Games\GTA VI\Saves"));
            Add(roots, Path.Combine(local, @"Rockstar Games\GTA VI"));
            Add(roots, Path.Combine(Paths.Saves, "imported"));
            if (Directory.Exists(Paths.Builds))
                foreach (string build in Directory.GetDirectories(Paths.Builds))
                {
                    if (Path.GetFileName(build).StartsWith("_")) continue;
                    Add(roots, Path.Combine(build, "data", "7952987A", "saves"));
                    Add(roots, Path.Combine(build, "saves"));
                }
            return roots;
        }

        private static void Add(List<string> roots, string path)
        {
            if (!string.IsNullOrEmpty(path) && !roots.Contains(path) && Directory.Exists(path)) roots.Add(path);
        }

        public static List<Dictionary<string, object>> List()
        {
            List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
            foreach (string root in SaveRoots())
            {
                Dictionary<string, object> group = new Dictionary<string, object>();
                group["root"] = root;
                group["exists"] = true;
                List<Dictionary<string, object>> files = new List<Dictionary<string, object>>();
                try
                {
                    foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                    {
                        FileInfo info = new FileInfo(file);
                        Dictionary<string, object> entry = new Dictionary<string, object>();
                        entry["id"] = MakeId(root, file);
                        entry["name"] = info.Name;
                        entry["path"] = file;
                        entry["relative"] = file.Substring(root.Length).TrimStart('\\');
                        entry["size"] = info.Length;
                        entry["modified"] = info.LastWriteTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                        entry["isProfile"] = LooksLikeProfile(info.Name);
                        files.Add(entry);
                    }
                }
                catch (Exception ex) { Log.Write("saves.list", ex.Message); }
                files.Sort(delegate (Dictionary<string, object> a, Dictionary<string, object> b)
                {
                    return Json.Str(Json.Opt(b, "modified"), "").CompareTo(Json.Str(Json.Opt(a, "modified"), ""));
                });
                group["files"] = files;
                group["count"] = files.Count;
                result.Add(group);
            }
            return result;
        }

        private static bool LooksLikeProfile(string name)
        {
            string lower = name.ToLowerInvariant();
            return lower.Contains("profile") || lower.Contains("slot") || lower.Contains("autosave") ||
                   lower.EndsWith(".sav") || lower.EndsWith(".dat");
        }

        public static string MakeId(string root, string file)
        {
            string value = root + "|" + file;
            return value.GetHashCode().ToString("x8") + "-" + Math.Abs(file.GetHashCode()).ToString("x8");
        }

        public static Dictionary<string, object> Backup(string label, List<string> ids)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;

            List<Dictionary<string, object>> entries = new List<Dictionary<string, object>>();
            foreach (Dictionary<string, object> group in List())
            {
                foreach (Dictionary<string, object> file in Json.List(Json.Opt(group, "files")))
                {
                    if (ids == null || ids.Count == 0 || ids.Contains(Json.Str(Json.Opt(file, "id"), "")))
                        entries.Add(file);
                }
            }
            if (entries.Count == 0)
            {
                result["error"] = "Nenhum save selecionado.";
                return result;
            }

            try
            {
                Paths.Ensure(Path.Combine(Paths.Backups, "saves"));
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                string safeLabel = RegexSafe(label);
                string zipPath = Path.Combine(Paths.Backups, "saves", string.Format(CultureInfo.InvariantCulture, "{0}-{1}.zip", stamp, safeLabel));

                using (FileStream fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write))
                using (ZipArchive archive = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    foreach (Dictionary<string, object> file in entries)
                    {
                        string path = Json.Str(Json.Opt(file, "path"), "");
                        if (!File.Exists(path)) continue;
                        string entryName = MakeEntryName(path);
                        ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                        using (Stream source = File.OpenRead(path))
                        using (Stream target = entry.Open())
                        {
                            source.CopyTo(target);
                        }
                    }
                }

                Dictionary<string, object> meta = new Dictionary<string, object>();
                meta["name"] = Path.GetFileName(zipPath);
                meta["label"] = label;
                meta["createdAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                meta["size"] = new FileInfo(zipPath).Length;
                meta["fileCount"] = entries.Count;
                meta["files"] = entries.Select(delegate (Dictionary<string, object> f)
                {
                    return Json.Str(Json.Opt(f, "relative"), "");
                }).ToArray();

                List<Dictionary<string, object>> index = LoadIndex();
                index.Insert(0, meta);
                SaveIndex(index);

                result["ok"] = true;
                result["backup"] = meta;
                result["message"] = "Backup criado com " + entries.Count + " arquivo(s).";
            }
            catch (Exception ex)
            {
                result["error"] = ex.Message;
                Log.Write("saves.backup", ex.Message);
            }
            return result;
        }

        private static string MakeEntryName(string path)
        {
            string root = null;
            foreach (string candidate in SaveRoots())
            {
                if (path.StartsWith(candidate, StringComparison.OrdinalIgnoreCase)) { root = candidate; break; }
            }
            if (root == null) return Path.GetFileName(path);
            string relative = path.Substring(root.Length).TrimStart('\\');
            string tag = RootTag(root);
            return tag + "/" + relative.Replace('\\', '/');
        }

        private static string RootTag(string root)
        {
            string prefix = Paths.Builds + Path.DirectorySeparatorChar;
            if (!root.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return Catalog.Slug(Path.GetFileName(root));
            return "build-" + Catalog.Slug(root.Substring(prefix.Length));
        }

        public static Dictionary<string, object> Restore(string backupName)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;
            try
            {
                string zipPath = Path.Combine(Paths.Backups, "saves", backupName);
                if (!File.Exists(zipPath))
                {
                    result["error"] = "Backup não encontrado.";
                    return result;
                }

                // Safety snapshot of the current state before overwriting.
                Backup("pre-restore", null);

                List<string> roots = SaveRoots();
                int restored = 0;
                using (ZipArchive archive = ZipFile.OpenRead(zipPath))
                {
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string name = entry.FullName.Replace('/', '\\');
                        int slash = name.IndexOf('\\');
                        if (slash < 0) continue;
                        string tag = name.Substring(0, slash);
                        string relative = name.Substring(slash + 1);
                        string root = null;
                        foreach (string candidate in roots)
                        {
                            if (RootTag(candidate) == tag) { root = candidate; break; }
                        }
                        if (root == null) continue;
                        string target = Path.GetFullPath(Path.Combine(root, relative));
                        if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                        Paths.Ensure(Path.GetDirectoryName(target));
                        entry.ExtractToFile(target, true);
                        restored++;
                    }
                }
                result["ok"] = true;
                result["restored"] = restored;
                result["message"] = restored + " arquivo(s) restaurado(s).";
            }
            catch (Exception ex)
            {
                result["error"] = ex.Message;
            }
            return result;
        }

        public static List<Dictionary<string, object>> ListBackups()
        {
            List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
            string dir = Path.Combine(Paths.Backups, "saves");
            if (!Directory.Exists(dir)) return result;
            try
            {
                foreach (string file in Directory.GetFiles(dir, "*.zip"))
                {
                    FileInfo info = new FileInfo(file);
                    Dictionary<string, object> entry = new Dictionary<string, object>();
                    entry["name"] = info.Name;
                    entry["size"] = info.Length;
                    entry["createdAt"] = info.CreationTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                    result.Add(entry);
                }
            }
            catch { }
            result.Sort(delegate (Dictionary<string, object> a, Dictionary<string, object> b)
            {
                return Json.Str(Json.Opt(b, "createdAt"), "").CompareTo(Json.Str(Json.Opt(a, "createdAt"), ""));
            });
            return result;
        }

        public static bool DeleteBackup(string name)
        {
            try
            {
                string path = Path.Combine(Paths.Backups, "saves", name);
                if (File.Exists(path)) { File.Delete(path); return true; }
            }
            catch { }
            return false;
        }

        private static List<Dictionary<string, object>> LoadIndex()
        {
            try
            {
                if (!File.Exists(Paths.SavesIndexFile)) return new List<Dictionary<string, object>>();
                return Json.List(Json.Parse(File.ReadAllText(Paths.SavesIndexFile)));
            }
            catch { return new List<Dictionary<string, object>>(); }
        }

        private static void SaveIndex(List<Dictionary<string, object>> index)
        {
            try
            {
                Paths.Ensure(Paths.State);
                File.WriteAllText(Paths.SavesIndexFile, Json.Serialize(index));
            }
            catch { }
        }

        private static string RegexSafe(string value)
        {
            if (string.IsNullOrEmpty(value)) return "backup";
            char[] chars = value.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '-' && chars[i] != '_') chars[i] = '-';
            }
            string result = new string(chars).Trim('-');
            return result.Length == 0 ? "backup" : result;
        }
    }
}

