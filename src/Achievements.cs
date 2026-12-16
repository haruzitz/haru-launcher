using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Threading;

namespace HaruLauncher
{
    public static class Achievements
    {
        public const string Repo = "Kindeeer/local-achievements";
        public const string ReleasesUrl = "https://github.com/Kindeeer/local-achievements/releases/latest";

        private static readonly object Gate = new object();
        private static readonly object DlGate = new object();
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private static bool _initializedProgress;
        private static readonly HashSet<int> KnownUnlockedIds = new HashSet<int>();
        private static readonly List<Dictionary<string, object>> PendingToasts = new List<Dictionary<string, object>>();

        private static string _latestVersion = "";
        private static string _latestAssetUrl = "";
        private static string _latestAssetName = "";
        private static long _latestAssetSize;
        private static DateTime _lastCheckUtc = DateTime.MinValue;
        private static volatile bool _checking;

        private static volatile bool _downloading;
        private static int _downloadPercent;
        private static double _downloadedMb;
        private static double _totalMb;
        private static string _downloadMsg = "";
        private static string _downloadError = "";

        private static readonly string[] OrderedIniKeys = new[]
        {
            "total", "language", "key", "pad_button", "popup", "sound", "sound_style",
            "volume", "popup_seconds", "popup_position", "accent", "popup_theme",
            "list_scale", "list_side", "list_opacity", "checklist", "hide_missions", "pause_game"
        };

        public static string StoreDir
        {
            get { return Paths.Ensure(Path.Combine(Paths.Root, "tools", "local-achievements")); }
        }

        public static string DllPath
        {
            get { return Path.Combine(StoreDir, "local_achievements.dll"); }
        }

        private static string MetaPath
        {
            get { return Path.Combine(StoreDir, "version.json"); }
        }

        public static string VaultFile
        {
            get { return Path.Combine(Paths.Ensure(Path.Combine(Paths.Saves, "shared")), "local_achievements.txt"); }
        }

        public static bool Enabled
        {
            get { return Json.Bool(Config.Get("achievements.enabled", true), true); }
            set { Config.Set("achievements.enabled", value); }
        }

        public static bool Installed
        {
            get { return File.Exists(DllPath) && new FileInfo(DllPath).Length > 1024; }
        }

        private static string ReadInstalledVersion()
        {
            try
            {
                if (!Installed) return "";
                if (File.Exists(MetaPath))
                {
                    Dictionary<string, object> meta = Json.Obj(Json.Parse(File.ReadAllText(MetaPath, Encoding.UTF8)));
                    string v = Json.Str(Json.Opt(meta, "version"), "");
                    if (v.Length > 0) return v;
                }
                return "instalado";
            }
            catch { return Installed ? "instalado" : ""; }
        }

        private static void WriteInstalledMeta(string version, string assetName)
        {
            try
            {
                Dictionary<string, object> meta = new Dictionary<string, object>();
                meta["version"] = version ?? "";
                meta["asset"] = assetName ?? "";
                meta["repo"] = Repo;
                meta["updatedAt"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                File.WriteAllText(MetaPath, Json.Serialize(meta), Utf8NoBom);
            }
            catch { }
        }

        private static bool IsNewerTag(string latest, string current)
        {
            if (string.IsNullOrEmpty(latest)) return false;
            if (string.IsNullOrEmpty(current) || current == "instalado") return true;
            Version vl, vc;
            if (Version.TryParse(latest.TrimStart('v', 'V'), out vl) &&
                Version.TryParse(current.TrimStart('v', 'V'), out vc))
            {
                return vl > vc;
            }
            return !string.Equals(latest.TrimStart('v', 'V'), current.TrimStart('v', 'V'), StringComparison.OrdinalIgnoreCase);
        }

        // ------------------------------------------------------------------ Catalog (56 Achievements)

        private sealed class CatalogEntry
        {
            public int Id;
            public string NamePt = "";
            public string DescPt = "";
            public string NameEn = "";
            public string DescEn = "";
            public int Points;
            public int Goal = 1;
            public bool Secret;
        }

        private static List<CatalogEntry> LoadCatalog()
        {
            Dictionary<int, CatalogEntry> map = new Dictionary<int, CatalogEntry>();
            string dir = Path.Combine(Paths.Web, "achievements");
            ParseCatalogFile(Path.Combine(dir, "7952987A-en.txt"), map, false);
            ParseCatalogFile(Path.Combine(dir, "7952987A-pt.txt"), map, true);
            List<CatalogEntry> list = new List<CatalogEntry>(map.Values);
            list.Sort(delegate(CatalogEntry a, CatalogEntry b) { return a.Id.CompareTo(b.Id); });
            return list;
        }

        private static void ParseCatalogFile(string path, Dictionary<int, CatalogEntry> map, bool isPt)
        {
            if (!File.Exists(path)) return;
            foreach (string rawLine in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = (rawLine ?? "").Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                int id;
                if (!int.TryParse(line.Substring(0, eq).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out id) || id <= 0)
                    continue;

                string rest = line.Substring(eq + 1);
                string[] parts = rest.Split('|');
                string name = parts.Length > 0 ? parts[0].Trim() : "";
                string desc = parts.Length > 1 ? parts[1].Trim() : "";
                int points = 0;
                int goal = 1;
                bool secret = false;
                for (int i = 2; i < parts.Length; i++)
                {
                    string tok = parts[i].Trim();
                    if (string.Equals(tok, "secret", StringComparison.OrdinalIgnoreCase))
                    {
                        secret = true;
                    }
                    else if (tok.StartsWith("/"))
                    {
                        int g;
                        if (int.TryParse(tok.Substring(1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out g) && g > 1)
                            goal = g;
                    }
                    else
                    {
                        int pts;
                        if (int.TryParse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture, out pts) && pts > 0)
                            points = pts;
                    }
                }

                CatalogEntry entry;
                if (!map.TryGetValue(id, out entry))
                {
                    entry = new CatalogEntry { Id = id };
                    map[id] = entry;
                }
                if (isPt)
                {
                    if (name.Length > 0) entry.NamePt = name;
                    if (desc.Length > 0) entry.DescPt = desc;
                }
                else
                {
                    if (name.Length > 0) entry.NameEn = name;
                    if (desc.Length > 0) entry.DescEn = desc;
                }
                if (points > 0) entry.Points = points;
                if (goal > 1) entry.Goal = goal;
                if (secret) entry.Secret = true;
            }
        }

        // ------------------------------------------------------------------ Multi-part File Format (store.rs compatible)

        private sealed class ProgressEntry
        {
            public int Id;
            public int Percent;
            public long UnlockedAt;
        }

        private static string SharedReadText(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader sr = new StreamReader(fs, Encoding.UTF8, true))
            {
                return sr.ReadToEnd();
            }
        }

        private static void AtomicWriteText(string path, string content)
        {
            Paths.Ensure(Path.GetDirectoryName(path));
            string tmp = path + ".tmp-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            File.WriteAllText(tmp, content, Utf8NoBom);
            if (File.Exists(path))
            {
                File.Copy(tmp, path, true);
                try { File.Delete(tmp); } catch { }
            }
            else
            {
                File.Move(tmp, path);
            }
        }

        private static List<KeyValuePair<string, string>> ParseParts(string text)
        {
            List<KeyValuePair<string, string>> parts = new List<KeyValuePair<string, string>>();
            string curName = null;
            StringBuilder curBody = new StringBuilder();
            string[] lines = (text ?? "").Replace("\r\n", "\n").Split('\n');
            foreach (string line in lines)
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith("[[") && trimmed.EndsWith("]]") && trimmed.Length > 4)
                {
                    if (curName != null)
                    {
                        string body = curBody.ToString();
                        if (body.EndsWith("\n\n")) body = body.Substring(0, body.Length - 1);
                        parts.Add(new KeyValuePair<string, string>(curName, body));
                    }
                    curName = trimmed.Substring(2, trimmed.Length - 4);
                    curBody.Length = 0;
                }
                else if (curName != null)
                {
                    curBody.Append(line).Append('\n');
                }
            }
            if (curName != null)
            {
                string body = curBody.ToString();
                if (body.EndsWith("\n\n")) body = body.Substring(0, body.Length - 1);
                parts.Add(new KeyValuePair<string, string>(curName, body));
            }
            return parts;
        }

        private static string FormatParts(List<KeyValuePair<string, string>> parts)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("; Local Achievements: your progress, settings and ticks, kept on this PC only.\n");
            sb.Append("; Delete this file to start anew.\n");
            foreach (KeyValuePair<string, string> kv in parts)
            {
                sb.Append("\n[[").Append(kv.Key).Append("]]\n").Append(kv.Value);
                if (!kv.Value.EndsWith("\n")) sb.Append('\n');
            }
            return sb.ToString();
        }

        private static void SetPart(List<KeyValuePair<string, string>> parts, string name, string body)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                if (string.Equals(parts[i].Key, name, StringComparison.OrdinalIgnoreCase))
                {
                    parts[i] = new KeyValuePair<string, string>(name, body);
                    return;
                }
            }
            parts.Add(new KeyValuePair<string, string>(name, body));
        }

        private static string GetPart(List<KeyValuePair<string, string>> parts, string name)
        {
            foreach (KeyValuePair<string, string> kv in parts)
            {
                if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase)) return kv.Value;
            }
            return "";
        }

        private static Dictionary<int, ProgressEntry> ParseProgressBody(string body)
        {
            Dictionary<int, ProgressEntry> map = new Dictionary<int, ProgressEntry>();
            if (string.IsNullOrEmpty(body)) return map;
            foreach (string rawLine in body.Replace("\r\n", "\n").Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                string[] cols = line.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (cols.Length < 2) continue;
                int id, pct;
                long when = 0;
                if (!int.TryParse(cols[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out id) || id <= 0) continue;
                if (!int.TryParse(cols[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out pct)) continue;
                if (pct < 0) pct = 0;
                if (pct > 100) pct = 100;
                if (cols.Length >= 3) long.TryParse(cols[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out when);
                ProgressEntry existing;
                if (map.TryGetValue(id, out existing))
                {
                    if (pct > existing.Percent) existing.Percent = pct;
                    if (when > 0 && (existing.UnlockedAt == 0 || when < existing.UnlockedAt)) existing.UnlockedAt = when;
                }
                else
                {
                    map[id] = new ProgressEntry { Id = id, Percent = pct, UnlockedAt = when };
                }
            }
            return map;
        }

        private static string FormatProgressBody(Dictionary<int, ProgressEntry> map)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("# VODKA achievement progress, kept on this PC only: <id>\t<percent>\t<unlocked at, Unix seconds>\n");
            List<int> ids = new List<int>(map.Keys);
            ids.Sort();
            foreach (int id in ids)
            {
                ProgressEntry e = map[id];
                sb.Append(e.Id.ToString(CultureInfo.InvariantCulture))
                  .Append('\t')
                  .Append(e.Percent.ToString(CultureInfo.InvariantCulture))
                  .Append('\t')
                  .Append(e.UnlockedAt.ToString(CultureInfo.InvariantCulture))
                  .Append('\n');
            }
            return sb.ToString();
        }

        private static Dictionary<string, string> DefaultIniMap()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            d["total"] = "0";
            d["language"] = "auto";
            d["key"] = "F7";
            d["pad_button"] = "on";
            d["popup"] = "on";
            d["sound"] = "on";
            d["sound_style"] = "steam";
            d["volume"] = "100";
            d["popup_seconds"] = "6";
            d["popup_position"] = "bottom-right";
            d["accent"] = "#6BBF3A";
            d["popup_theme"] = "own";
            d["list_scale"] = "100";
            d["list_side"] = "middle";
            d["list_opacity"] = "92";
            d["checklist"] = "auto";
            d["hide_missions"] = "on";
            d["pause_game"] = "on";
            return d;
        }

        private static Dictionary<string, string> ParseIniBody(string body)
        {
            Dictionary<string, string> map = DefaultIniMap();
            if (string.IsNullOrEmpty(body)) return map;
            foreach (string rawLine in body.Replace("\r\n", "\n").Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";") || line.StartsWith("[")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                if (k.Length > 0 && v.Length > 0) map[k] = v;
            }
            return map;
        }

        private static string FormatIniBody(Dictionary<string, string> map)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("; Local Achievements settings synced by Six Apples\n");
            HashSet<string> emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string k in OrderedIniKeys)
            {
                string v;
                if (map.TryGetValue(k, out v) && !string.IsNullOrEmpty(v))
                {
                    sb.Append(k).Append(" = ").Append(v).Append('\n');
                    emitted.Add(k);
                }
            }
            foreach (KeyValuePair<string, string> kv in map)
            {
                if (!emitted.Contains(kv.Key) && !string.IsNullOrEmpty(kv.Value))
                {
                    sb.Append(kv.Key).Append(" = ").Append(kv.Value).Append('\n');
                }
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ Cross-Port Sync & Live Unlock Detection

        private static string KelvaroqModsDirIfActive()
        {
            return Kelvaroq.IsInstalled() ? Kelvaroq.ModsDir() : "";
        }

        private static List<string> AllPortAchievementFiles()
        {
            List<string> paths = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(Paths.Builds))
            {
                foreach (Dictionary<string, object> b in Builds.Installed())
                {
                    string bid = Json.Str(Json.Opt(b, "id"), "");
                    if (string.IsNullOrEmpty(bid)) continue;
                    string exePath = Json.Str(Json.Opt(b, "exe"), "");
                    if (Builds.IsKelvaroqBuild(bid, exePath)) continue;
                    string buildDir = Workspace.BuildFolder(bid);
                    if (!Directory.Exists(buildDir)) continue;
                    string binDir = Path.Combine(buildDir, "bin");
                    if (!Directory.Exists(binDir) && !string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                        binDir = Path.GetDirectoryName(exePath);

                    List<string> roots = new List<string>();
                    if (!string.IsNullOrEmpty(binDir) && Directory.Exists(binDir))
                    {
                        roots.Add(Path.Combine(binDir, "mods"));
                    }
                    string rootMods = Path.Combine(buildDir, "mods");
                    if (Directory.Exists(rootMods)) roots.Add(rootMods);

                    foreach (string mr in roots)
                    {
                        string f = Path.Combine(mr, "Local-interactives", "local_achievements.txt");
                        string norm = Path.GetFullPath(f);
                        if (seen.Add(norm)) paths.Add(norm);
                    }
                }
            }
            string kMods = KelvaroqModsDirIfActive();
            if (!string.IsNullOrEmpty(kMods))
            {
                string kf = Path.GetFullPath(Path.Combine(kMods, "Local-interactives", "local_achievements.txt"));
                if (seen.Add(kf)) paths.Add(kf);
            }
            return paths;
        }

        private static bool IsPortModDirForSync(string buildDir, string binDir, string modsDir)
        {
            if (string.IsNullOrEmpty(binDir)) return false;
            return string.Equals(
                Path.GetFullPath(modsDir).TrimEnd('\\'),
                Path.GetFullPath(Path.Combine(binDir, "mods")).TrimEnd('\\'),
                StringComparison.OrdinalIgnoreCase);
        }

        public static int SyncAllBuilds()
        {
            int count = 0;
            bool active = Enabled && Installed;

            foreach (Dictionary<string, object> b in Builds.Installed())
            {
                string bid = Json.Str(Json.Opt(b, "id"), "");
                if (string.IsNullOrEmpty(bid)) continue;
                string exePath = Json.Str(Json.Opt(b, "exe"), "");
                if (Builds.IsKelvaroqBuild(bid, exePath)) continue;
                string buildDir = Workspace.BuildFolder(bid);
                string binDir = Path.Combine(buildDir, "bin");
                if (!Directory.Exists(binDir) && !string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                    binDir = Path.GetDirectoryName(exePath);
                if (string.IsNullOrEmpty(binDir) || !Directory.Exists(binDir)) continue;

                string modsDir = Paths.Ensure(Path.Combine(binDir, "mods"));
                string destDll = Path.Combine(modsDir, "local_achievements.dll");

                if (active)
                {
                    try
                    {
                        bool needWrite = !File.Exists(destDll) ||
                                         new FileInfo(destDll).Length != new FileInfo(DllPath).Length;
                        if (needWrite)
                        {
                            if (File.Exists(destDll)) File.Delete(destDll);
                            if (!Native.CreateHardLink(destDll, DllPath, IntPtr.Zero))
                            {
                                File.Copy(DllPath, destDll, true);
                            }
                        }
                        string portFile = Path.Combine(modsDir, "Local-interactives", "local_achievements.txt");
                        if (!File.Exists(portFile))
                        {
                            if (!File.Exists(VaultFile)) EnsureVaultInitialized();
                            Paths.Ensure(Path.GetDirectoryName(portFile));
                            File.Copy(VaultFile, portFile, false);
                        }
                        count++;
                    }
                    catch (Exception ex)
                    {
                        Log.Write("achievements.sync", bid + " -> " + ex.Message);
                    }
                }
                else
                {
                    if (File.Exists(destDll))
                    {
                        try { File.Delete(destDll); } catch { }
                    }
                }
            }

            string kModsDir = KelvaroqModsDirIfActive();
            if (!string.IsNullOrEmpty(kModsDir))
            {
                Paths.Ensure(kModsDir);
                string destDll = Path.Combine(kModsDir, "local_achievements.dll");
                if (active)
                {
                    try
                    {
                        bool needWrite = !File.Exists(destDll) ||
                                         new FileInfo(destDll).Length != new FileInfo(DllPath).Length;
                        if (needWrite)
                        {
                            if (File.Exists(destDll)) File.Delete(destDll);
                            if (!Native.CreateHardLink(destDll, DllPath, IntPtr.Zero))
                            {
                                File.Copy(DllPath, destDll, true);
                            }
                        }
                        string kFile = Path.Combine(kModsDir, "Local-interactives", "local_achievements.txt");
                        if (!File.Exists(kFile))
                        {
                            if (!File.Exists(VaultFile)) EnsureVaultInitialized();
                            Paths.Ensure(Path.GetDirectoryName(kFile));
                            File.Copy(VaultFile, kFile, false);
                        }
                        count++;
                    }
                    catch (Exception ex)
                    {
                        Log.Write("achievements.sync", "kelvaroq -> " + ex.Message);
                    }
                }
                else if (File.Exists(destDll))
                {
                    try { File.Delete(destDll); } catch { }
                }
            }
            return count;
        }

        private static void EnsureVaultInitialized()
        {
            if (File.Exists(VaultFile)) return;
            List<KeyValuePair<string, string>> parts = new List<KeyValuePair<string, string>>();
            SetPart(parts, "achievements.txt", FormatProgressBody(new Dictionary<int, ProgressEntry>()));
            SetPart(parts, "achievements.ini", FormatIniBody(DefaultIniMap()));
            AtomicWriteText(VaultFile, FormatParts(parts));
        }

        public static void ReconcileProgress()
        {
            lock (Gate)
            {
                try
                {
                    EnsureVaultInitialized();
                    List<string> candidates = new List<string>();
                    candidates.Add(VaultFile);
                    foreach (string pf in AllPortAchievementFiles())
                    {
                        if (File.Exists(pf)) candidates.Add(pf);
                    }

                    Dictionary<int, ProgressEntry> mergedProgress = new Dictionary<int, ProgressEntry>();
                    List<KeyValuePair<string, string>> vaultParts = ParseParts(SharedReadText(VaultFile));
                    List<KeyValuePair<string, string>> mergedParts = new List<KeyValuePair<string, string>>(vaultParts);

                    DateTime newestIniTime = File.GetLastWriteTimeUtc(VaultFile);
                    string newestIniBody = GetPart(vaultParts, "achievements.ini");
                    DateTime newestChecklistTime = File.GetLastWriteTimeUtc(VaultFile);
                    string newestChecklistBody = GetPart(vaultParts, "checklist.txt");

                    foreach (string path in candidates)
                    {
                        if (!File.Exists(path)) continue;
                        string raw;
                        try { raw = SharedReadText(path); }
                        catch { continue; }
                        DateTime mtime = File.GetLastWriteTimeUtc(path);
                        List<KeyValuePair<string, string>> parts = ParseParts(raw);

                        Dictionary<int, ProgressEntry> prog = ParseProgressBody(GetPart(parts, "achievements.txt"));
                        foreach (KeyValuePair<int, ProgressEntry> kv in prog)
                        {
                            ProgressEntry cur;
                            if (!mergedProgress.TryGetValue(kv.Key, out cur))
                            {
                                mergedProgress[kv.Key] = new ProgressEntry
                                {
                                    Id = kv.Value.Id,
                                    Percent = kv.Value.Percent,
                                    UnlockedAt = kv.Value.UnlockedAt
                                };
                            }
                            else
                            {
                                if (kv.Value.Percent > cur.Percent) cur.Percent = kv.Value.Percent;
                                if (kv.Value.UnlockedAt > 0 && (cur.UnlockedAt == 0 || kv.Value.UnlockedAt < cur.UnlockedAt))
                                    cur.UnlockedAt = kv.Value.UnlockedAt;
                            }
                        }

                        string iniB = GetPart(parts, "achievements.ini");
                        if (!string.IsNullOrWhiteSpace(iniB) && (string.IsNullOrWhiteSpace(newestIniBody) || mtime > newestIniTime))
                        {
                            newestIniBody = iniB;
                            newestIniTime = mtime;
                        }

                        string chkB = GetPart(parts, "checklist.txt");
                        if (!string.IsNullOrWhiteSpace(chkB) && (string.IsNullOrWhiteSpace(newestChecklistBody) || mtime > newestChecklistTime))
                        {
                            newestChecklistBody = chkB;
                            newestChecklistTime = mtime;
                        }

                        foreach (KeyValuePair<string, string> kv in parts)
                        {
                            if (!string.Equals(kv.Key, "achievements.txt", StringComparison.OrdinalIgnoreCase) &&
                                !string.Equals(kv.Key, "achievements.ini", StringComparison.OrdinalIgnoreCase) &&
                                !string.Equals(kv.Key, "checklist.txt", StringComparison.OrdinalIgnoreCase) &&
                                !string.IsNullOrWhiteSpace(kv.Value))
                            {
                                SetPart(mergedParts, kv.Key, kv.Value);
                            }
                        }
                    }

                    string finalProgBody = FormatProgressBody(mergedProgress);
                    SetPart(mergedParts, "achievements.txt", finalProgBody);
                    SetPart(mergedParts, "achievements.ini", FormatIniBody(ParseIniBody(newestIniBody)));
                    if (!string.IsNullOrWhiteSpace(newestChecklistBody))
                        SetPart(mergedParts, "checklist.txt", newestChecklistBody);

                    string finalText = FormatParts(mergedParts);
                    string existingVault = File.Exists(VaultFile) ? SharedReadText(VaultFile) : "";
                    if (!string.Equals(existingVault, finalText, StringComparison.Ordinal))
                    {
                        AtomicWriteText(VaultFile, finalText);
                    }

                    if (Installed)
                    {
                        foreach (Dictionary<string, object> b in Builds.Installed())
                        {
                            string bid = Json.Str(Json.Opt(b, "id"), "");
                            if (string.IsNullOrEmpty(bid)) continue;
                            string exePath = Json.Str(Json.Opt(b, "exe"), "");
                            if (Builds.IsKelvaroqBuild(bid, exePath)) continue;
                            string buildDir = Workspace.BuildFolder(bid);
                            string binDir = Path.Combine(buildDir, "bin");
                            if (!Directory.Exists(binDir) && !string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                                binDir = Path.GetDirectoryName(exePath);
                            if (string.IsNullOrEmpty(binDir) || !Directory.Exists(binDir)) continue;

                            string portFile = Path.Combine(binDir, "mods", "Local-interactives", "local_achievements.txt");
                            if (!Directory.Exists(Path.Combine(binDir, "mods"))) continue;
                            try
                            {
                                string curPort = File.Exists(portFile) ? SharedReadText(portFile) : "";
                                if (!string.Equals(curPort, finalText, StringComparison.Ordinal))
                                {
                                    AtomicWriteText(portFile, finalText);
                                }
                            }
                            catch { }
                        }

                        string kModsReconcile = KelvaroqModsDirIfActive();
                        if (!string.IsNullOrEmpty(kModsReconcile) && Directory.Exists(kModsReconcile))
                        {
                            string kFile = Path.Combine(kModsReconcile, "Local-interactives", "local_achievements.txt");
                            try
                            {
                                string curK = File.Exists(kFile) ? SharedReadText(kFile) : "";
                                if (!string.Equals(curK, finalText, StringComparison.Ordinal))
                                {
                                    AtomicWriteText(kFile, finalText);
                                }
                            }
                            catch { }
                        }
                    }

                    DetectUnlockNotifications(mergedProgress);
                }
                catch (Exception ex)
                {
                    Log.Write("achievements.reconcile", ex.Message);
                }
            }
        }

        private static void DetectUnlockNotifications(Dictionary<int, ProgressEntry> mergedProgress)
        {
            List<int> newlyUnlocked = new List<int>();
            foreach (KeyValuePair<int, ProgressEntry> kv in mergedProgress)
            {
                if (kv.Value.Percent >= 100 && !KnownUnlockedIds.Contains(kv.Key))
                {
                    newlyUnlocked.Add(kv.Key);
                    KnownUnlockedIds.Add(kv.Key);
                }
            }
            if (!_initializedProgress)
            {
                _initializedProgress = true;
                return;
            }
            if (newlyUnlocked.Count == 0) return;

            List<CatalogEntry> catalog = LoadCatalog();
            Dictionary<int, CatalogEntry> byId = new Dictionary<int, CatalogEntry>();
            foreach (CatalogEntry c in catalog) byId[c.Id] = c;

            foreach (int id in newlyUnlocked)
            {
                CatalogEntry c;
                Dictionary<string, object> toast = new Dictionary<string, object>();
                toast["id"] = id;
                if (byId.TryGetValue(id, out c))
                {
                    toast["namePt"] = c.NamePt;
                    toast["nameEn"] = c.NameEn;
                    toast["descPt"] = c.DescPt;
                    toast["descEn"] = c.DescEn;
                    toast["points"] = c.Points;
                }
                else
                {
                    toast["namePt"] = "Conquista #" + id;
                    toast["nameEn"] = "Achievement #" + id;
                    toast["descPt"] = "";
                    toast["descEn"] = "";
                    toast["points"] = 0;
                }
                PendingToasts.Add(toast);
                LiveSync.Bump("achievements", "🏆 Conquista desbloqueada: " + Json.Str(toast["namePt"], "#" + id));
            }
        }

        public static List<Dictionary<string, object>> ConsumeRecentUnlocks()
        {
            lock (Gate)
            {
                if (PendingToasts.Count == 0) return new List<Dictionary<string, object>>();
                List<Dictionary<string, object>> copy = new List<Dictionary<string, object>>(PendingToasts);
                PendingToasts.Clear();
                return copy;
            }
        }

        // ------------------------------------------------------------------ GitHub Check & Installer / Updater

        public static void CheckUpdate(bool force)
        {
            lock (DlGate)
            {
                if (_checking) return;
                if (!force && (DateTime.UtcNow - _lastCheckUtc).TotalMinutes < 20) return;
                _checking = true;
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    RefreshLatestMetadata(force);
                }
                catch (Exception ex) { Log.Write("achievements.check", ex.Message); }
                finally { _checking = false; }
            });
        }

        private static void RefreshLatestMetadata(bool force)
        {
            Dictionary<string, object> rel = Mods.LatestRelease(Repo, force);
            string tag = Json.Str(Json.Opt(rel, "tag_name"), "");
            string url = "";
            string assetName = "";
            long size = 0;
            foreach (object raw in Json.Arr(Json.Opt(rel, "assets")))
            {
                Dictionary<string, object> asset = Json.Obj(raw);
                string n = Json.Str(Json.Opt(asset, "name"), "");
                if (n.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    assetName = n;
                    url = Json.Str(Json.Opt(asset, "browser_download_url"), "");
                    object szObj = Json.Opt(asset, "size");
                    if (szObj != null) long.TryParse(Convert.ToString(szObj, CultureInfo.InvariantCulture), out size);
                    break;
                }
            }
            lock (DlGate)
            {
                if (tag.Length > 0) _latestVersion = tag;
                if (url.Length > 0) _latestAssetUrl = url;
                if (assetName.Length > 0) _latestAssetName = assetName;
                if (size > 0) _latestAssetSize = size;
                _lastCheckUtc = DateTime.UtcNow;
            }
        }

        public static Dictionary<string, object> StartInstallOrUpdate()
        {
            lock (DlGate)
            {
                if (_downloading)
                {
                    return new Dictionary<string, object>
                    {
                        { "ok", true },
                        { "started", false },
                        { "message", "Download já em andamento." }
                    };
                }
                _downloading = true;
                _downloadPercent = 0;
                _downloadedMb = 0;
                _totalMb = _latestAssetSize > 0 ? Math.Round(_latestAssetSize / 1048576.0, 1) : 0;
                _downloadMsg = "Consultando release oficial no GitHub…";
                _downloadError = "";
            }

            Thread worker = new Thread(new ThreadStart(delegate
            {
                string tmpZip = Path.Combine(Paths.Ensure(Paths.Cache), "local-achievements-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".zip");
                string tmpDll = Path.Combine(StoreDir, "local_achievements.dll.tmp");
                try
                {
                    Builds.RequireGameClosed();
                    RefreshLatestMetadata(true);
                    string url, version, assetName;
                    long expectedSize;
                    lock (DlGate)
                    {
                        url = _latestAssetUrl;
                        version = _latestVersion;
                        assetName = _latestAssetName;
                        expectedSize = _latestAssetSize;
                    }
                    if (string.IsNullOrEmpty(url))
                        throw new IOException("Não foi possível localizar o pacote ZIP em Kindeeer/local-achievements.");

                    Net.EnsureTls();
                    lock (DlGate) _downloadMsg = "Baixando " + (assetName.Length > 0 ? assetName : "Local Achievements") + "…";

                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.UserAgent = "SixApples/1.1";
                    req.AllowAutoRedirect = true;
                    req.Timeout = 30000;
                    req.ReadWriteTimeout = 30000;
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (Stream inStream = resp.GetResponseStream())
                    using (FileStream outStream = new FileStream(tmpZip, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        long total = resp.ContentLength > 0 ? resp.ContentLength : expectedSize;
                        byte[] buf = new byte[65536];
                        long received = 0;
                        int read;
                        DateTime lastUi = DateTime.MinValue;
                        while ((read = inStream.Read(buf, 0, buf.Length)) > 0)
                        {
                            outStream.Write(buf, 0, read);
                            received += read;
                            if ((DateTime.UtcNow - lastUi).TotalMilliseconds >= 200)
                            {
                                lastUi = DateTime.UtcNow;
                                lock (DlGate)
                                {
                                    _downloadedMb = Math.Round(received / 1048576.0, 1);
                                    _totalMb = total > 0 ? Math.Round(total / 1048576.0, 1) : 0;
                                    _downloadPercent = total > 0 ? (int)Math.Min(92, (received * 92L) / total) : 0;
                                    _downloadMsg = total > 0
                                        ? string.Format(CultureInfo.InvariantCulture, "Baixando {0:0.0} / {1:0.0} MB…", _downloadedMb, _totalMb)
                                        : string.Format(CultureInfo.InvariantCulture, "Baixando {0:0.0} MB…", _downloadedMb);
                                }
                            }
                        }
                    }

                    lock (DlGate)
                    {
                        _downloadPercent = 94;
                        _downloadMsg = "Extraindo local_achievements.dll…";
                    }

                    bool extracted = false;
                    using (ZipArchive zip = ZipFile.OpenRead(tmpZip))
                    {
                        foreach (ZipArchiveEntry entry in zip.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.Name)) continue;
                            if (string.Equals(entry.Name, "local_achievements.dll", StringComparison.OrdinalIgnoreCase))
                            {
                                entry.ExtractToFile(tmpDll, true);
                                extracted = true;
                                break;
                            }
                        }
                    }
                    if (!extracted || !File.Exists(tmpDll))
                        throw new IOException("local_achievements.dll não encontrado dentro do pacote ZIP.");

                    if (File.Exists(DllPath)) File.Delete(DllPath);
                    File.Move(tmpDll, DllPath);
                    WriteInstalledMeta(version, assetName);
                    Enabled = true;

                    lock (DlGate)
                    {
                        _downloadPercent = 98;
                        _downloadMsg = "Vinculando aos ports instalados…";
                    }
                    SyncAllBuilds();
                    ReconcileProgress();
                    LiveSync.Bump("achievements", "Local Achievements " + version + " instalado e ativo em todos os ports");
                    lock (DlGate)
                    {
                        _downloadPercent = 100;
                        _downloadMsg = "Local Achievements " + version + " pronto para jogar!";
                    }
                }
                catch (Exception ex)
                {
                    lock (DlGate) { _downloadError = ex.Message; _downloadMsg = ex.Message; }
                    Log.Write("achievements.install", ex.Message);
                }
                finally
                {
                    try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
                    try { if (File.Exists(tmpDll)) File.Delete(tmpDll); } catch { }
                    lock (DlGate) { _downloading = false; }
                }
            }));
            worker.IsBackground = true;
            worker.Start();

            return new Dictionary<string, object>
            {
                { "ok", true },
                { "started", true },
                { "message", "Instalação iniciada." }
            };
        }

        // ------------------------------------------------------------------ UI Status & Settings API

        public static Dictionary<string, object> Status(bool forceCheck)
        {
            ReconcileProgress();
            CheckUpdate(forceCheck);

            string installedVer = ReadInstalledVersion();
            string latestVer;
            bool downloading;
            int dlPct;
            double dlMb, totMb;
            string dlMsg, dlErr;
            lock (DlGate)
            {
                latestVer = _latestVersion;
                downloading = _downloading;
                dlPct = _downloadPercent;
                dlMb = _downloadedMb;
                totMb = _totalMb;
                dlMsg = _downloadMsg;
                dlErr = _downloadError;
            }

            List<KeyValuePair<string, string>> parts = File.Exists(VaultFile)
                ? ParseParts(SharedReadText(VaultFile))
                : new List<KeyValuePair<string, string>>();
            Dictionary<int, ProgressEntry> progress = ParseProgressBody(GetPart(parts, "achievements.txt"));
            Dictionary<string, string> ini = ParseIniBody(GetPart(parts, "achievements.ini"));

            List<CatalogEntry> catalog = LoadCatalog();
            List<Dictionary<string, object>> items = new List<Dictionary<string, object>>(catalog.Count);
            int unlockedCount = 0;
            int totalPoints = 0;
            int earnedPoints = 0;

            foreach (CatalogEntry c in catalog)
            {
                ProgressEntry pe;
                progress.TryGetValue(c.Id, out pe);
                int pct = pe != null ? pe.Percent : 0;
                long when = pe != null ? pe.UnlockedAt : 0;
                bool unlocked = pct >= 100;
                totalPoints += c.Points;
                if (unlocked)
                {
                    unlockedCount++;
                    earnedPoints += c.Points;
                }
                Dictionary<string, object> row = new Dictionary<string, object>();
                row["id"] = c.Id;
                row["namePt"] = c.NamePt;
                row["descPt"] = c.DescPt;
                row["nameEn"] = c.NameEn;
                row["descEn"] = c.DescEn;
                row["points"] = c.Points;
                row["goal"] = c.Goal;
                row["secret"] = c.Secret;
                row["percent"] = pct;
                row["unlocked"] = unlocked;
                row["unlockedAt"] = when;
                items.Add(row);
            }

            int totalCount = catalog.Count;
            int completionPct = totalCount > 0 ? (unlockedCount * 100) / totalCount : 0;
            Dictionary<string, object> settingsObj = new Dictionary<string, object>();
            foreach (KeyValuePair<string, string> kv in ini) settingsObj[kv.Key] = kv.Value;

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["ok"] = true;
            res["installed"] = Installed;
            res["enabled"] = Enabled;
            res["version"] = installedVer;
            res["latestVersion"] = latestVer;
            res["updateAvailable"] = Installed && IsNewerTag(latestVer, installedVer);
            res["downloading"] = downloading;
            res["downloadPercent"] = dlPct;
            res["downloadedMb"] = dlMb;
            res["totalMb"] = totMb;
            res["downloadMsg"] = dlMsg;
            res["downloadError"] = dlErr;
            res["releasesUrl"] = ReleasesUrl;
            res["totalCount"] = totalCount;
            res["unlockedCount"] = unlockedCount;
            res["totalPoints"] = totalPoints;
            res["earnedPoints"] = earnedPoints;
            res["completionPercent"] = completionPct;
            res["settings"] = settingsObj;
            res["items"] = items;
            res["recentUnlocks"] = ConsumeRecentUnlocks();
            return res;
        }

        public static Dictionary<string, object> SaveSettings(Dictionary<string, object> body)
        {
            Dictionary<string, object> res = new Dictionary<string, object>();
            res["ok"] = false;
            try
            {
                EnsureVaultInitialized();
                lock (Gate)
                {
                    List<KeyValuePair<string, string>> parts = ParseParts(SharedReadText(VaultFile));
                    Dictionary<string, string> ini = ParseIniBody(GetPart(parts, "achievements.ini"));
                    if (body != null)
                    {
                        string[] allowed = new[]
                        {
                            "language", "key", "pad_button", "popup", "sound", "sound_style",
                            "volume", "popup_seconds", "popup_position", "accent", "popup_theme",
                            "list_scale", "list_side", "list_opacity", "checklist", "hide_missions", "pause_game"
                        };
                        foreach (string k in allowed)
                        {
                            if (!body.ContainsKey(k)) continue;
                            string val = Json.Str(Json.Opt(body, k), "").Trim();
                            if (val.Length > 0 && val.Length <= 64 && val.IndexOf('\n') < 0 && val.IndexOf('\r') < 0)
                                ini[k] = val;
                        }
                    }
                    SetPart(parts, "achievements.ini", FormatIniBody(ini));
                    AtomicWriteText(VaultFile, FormatParts(parts));
                }
                ReconcileProgress();
                LiveSync.Bump("achievements", "Preferências do Local Achievements atualizadas em todos os ports");
                res["ok"] = true;
                res["message"] = "Configurações de conquistas salvas e sincronizadas em todos os ports!";
            }
            catch (Exception ex)
            {
                res["error"] = ex.Message;
            }
            return res;
        }

        public static Dictionary<string, object> SetEnabled(bool enabled)
        {
            Dictionary<string, object> res = new Dictionary<string, object>();
            try
            {
                Enabled = enabled;
                int ports = SyncAllBuilds();
                LiveSync.Bump("achievements", enabled
                    ? ("Conquistas locais ativadas em " + ports + " port(s)")
                    : "Conquistas locais desativadas nos ports (progresso preservado)");
                res["ok"] = true;
                res["enabled"] = Enabled;
                res["syncedPorts"] = ports;
            }
            catch (Exception ex)
            {
                res["ok"] = false;
                res["error"] = ex.Message;
            }
            return res;
        }
    }
}
