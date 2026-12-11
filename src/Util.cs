using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace HaruLauncher
{
    public static class Paths
    {
        public static string Root { get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); } }
        public static string Web { get { return Path.Combine(Root, "web"); } }
        public static string Builds { get { return Path.Combine(Root, "builds"); } }
        public static string Mods { get { return Path.Combine(Root, "mods"); } }
        public static string Saves { get { return Path.Combine(Root, "saves"); } }
        public static string Backups { get { return Path.Combine(Root, "backups"); } }
        public static string Cache { get { return Path.Combine(Root, "cache"); } }
        public static string State { get { return Path.Combine(Root, "state"); } }
        public static string Logs { get { return Path.Combine(Root, "logs"); } }
        public static string ConfigFile { get { return Path.Combine(Root, "haru-launcher.json"); } }
        public static string InstalledModsFile { get { return Path.Combine(State, "installed-mods.json"); } }
        public static string SavesIndexFile { get { return Path.Combine(State, "saves-index.json"); } }

        public static void EnsureAll()
        {
            Ensure(Root); Ensure(Web); Ensure(Builds); Ensure(Mods); Ensure(Saves);
            Ensure(Backups); Ensure(Cache); Ensure(State); Ensure(Logs);
        }

        public static string Ensure(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static class Json
    {
        private static JavaScriptSerializer NewSerializer()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = 32 * 1024 * 1024;
            return s;
        }

        public static string Serialize(object value)
        {
            return NewSerializer().Serialize(value);
        }

        public static object Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            try { return NewSerializer().DeserializeObject(text); }
            catch { return null; }
        }

        public static Dictionary<string, object> Obj(object o)
        {
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d != null) return d;
            return new Dictionary<string, object>();
        }

        public static object[] Arr(object o)
        {
            object[] a = o as object[];
            if (a != null) return a;
            System.Collections.ArrayList list = o as System.Collections.ArrayList;
            if (list != null) return list.ToArray();
            if (o is string) return new object[0];
            System.Collections.IEnumerable enumerable = o as System.Collections.IEnumerable;
            if (enumerable != null)
            {
                List<object> items = new List<object>();
                foreach (object item in enumerable) items.Add(item);
                return items.ToArray();
            }
            return new object[0];
        }

        public static List<Dictionary<string, object>> List(object o)
        {
            List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
            object[] arr = Arr(o);
            foreach (object item in arr)
            {
                Dictionary<string, object> d = item as Dictionary<string, object>;
                if (d != null) result.Add(d);
            }
            return result;
        }

        public static string Str(object o, string fallback)
        {
            if (o == null) return fallback;
            string s = o as string;
            if (s != null) return s;
            return Convert.ToString(o, CultureInfo.InvariantCulture);
        }

        public static int Int(object o, int fallback)
        {
            if (o == null) return fallback;
            try
            {
                if (o is int) return (int)o;
                if (o is double) return (int)(double)o;
                if (o is long) return (int)(long)o;
                return int.Parse(Convert.ToString(o, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            }
            catch { return fallback; }
        }

        public static double Dbl(object o, double fallback)
        {
            if (o == null) return fallback;
            try
            {
                if (o is double) return (double)o;
                if (o is int) return (int)o;
                return double.Parse(Convert.ToString(o, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            }
            catch { return fallback; }
        }

        public static bool Bool(object o, bool fallback)
        {
            if (o == null) return fallback;
            if (o is bool) return (bool)o;
            string s = Convert.ToString(o, CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(s)) return fallback;
            if (s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
            if (s == "0" || s.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
            return fallback;
        }

        public static object Opt(Dictionary<string, object> map, string key)
        {
            if (map == null) return null;
            object value;
            if (map.TryGetValue(key, out value)) return value;
            return null;
        }

        public static Dictionary<string, object> PathGet(object root, string key)
        {
            Dictionary<string, object> map = Obj(root);
            object cur = root;
            foreach (string part in key.Split('.'))
            {
                if (cur == null) return new Dictionary<string, object>();
                Dictionary<string, object> d = Obj(cur);
                if (!d.ContainsKey(part)) return new Dictionary<string, object>();
                cur = d[part];
            }
            return Obj(cur);
        }

        public static object PathGetRaw(object root, string key)
        {
            object cur = root;
            foreach (string part in key.Split('.'))
            {
                if (cur == null) return null;
                Dictionary<string, object> d = Obj(cur);
                if (!d.ContainsKey(part)) return null;
                cur = d[part];
            }
            return cur;
        }
    }

    public static class Net
    {
        public const string UserAgent = "HaruLauncher/1.0 (+https://localhost)";

        public static void EnsureTls()
        {
            try
            {
                System.Net.ServicePointManager.SecurityProtocol =
                    System.Net.SecurityProtocolType.Tls12 |
                    (System.Net.SecurityProtocolType.Tls11) |
                    (System.Net.SecurityProtocolType.Tls);
            }
            catch { }
        }

        public static string Get(string url, int timeoutMs)
        {
            HttpWebRequest req = null;
            try
            {
                EnsureTls();
                req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = UserAgent;
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                req.Accept = "application/json,text/html,*/*";
                req.Headers[HttpRequestHeader.CacheControl] = "no-cache";
                req.Headers[HttpRequestHeader.Pragma] = "no-cache";
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                using (Stream s = res.GetResponseStream())
                using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                {
                    return r.ReadToEnd();
                }
            }
            catch (Exception ex)
            {
                Log.Write("net.get", url + " -> " + ex.Message);
                return null;
            }
            finally
            {
                if (req != null) { try { req.Abort(); } catch { } }
            }
    }

        public static string GetWithUri(string url, int timeoutMs, out string finalUri)
        {
            HttpWebRequest req = null;
            finalUri = url;
            try
            {
                EnsureTls();
                req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = UserAgent;
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.AllowAutoRedirect = true;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                req.Accept = "text/html,application/json,*/*";
                req.Headers[HttpRequestHeader.CacheControl] = "no-cache";
                req.Headers[HttpRequestHeader.Pragma] = "no-cache";
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    finalUri = res.ResponseUri == null ? url : res.ResponseUri.ToString();
                    using (Stream s = res.GetResponseStream())
                    using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                    {
                        return r.ReadToEnd();
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write("net.geturi", url + " -> " + ex.Message);
                return null;
            }
            finally
            {
                if (req != null) { try { req.Abort(); } catch { } }
            }
        }

        /// <summary>Downloads a URL to disk with progress reporting and optional resume.</summary>
        public static bool Download(string url, string destPath, Action<int, long, long> progress,
                                    Func<bool> cancel, string referer)
        {
            HttpWebRequest req = null;
            FileStream outStream = null;
            try
            {
                long existing = 0;
                if (File.Exists(destPath))
                {
                    try { existing = new FileInfo(destPath).Length; } catch { existing = 0; }
                }

                req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = UserAgent;
                req.Timeout = 30000;
                req.ReadWriteTimeout = 120000;
                req.AllowAutoRedirect = true;
                if (referer != null && referer.Length > 0) req.Referer = referer;
                if (existing > 0) req.AddRange(existing);

                HttpWebResponse res = (HttpWebResponse)req.GetResponse();
                long total = res.ContentLength;
                if (total < 0) total = 0;
                if (res.StatusCode == HttpStatusCode.PartialContent)
                {
                    total += existing;
                }
                else
                {
                    existing = 0;
                }

                string dir = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                outStream = new FileStream(destPath, existing > 0 ? FileMode.Append : FileMode.Create,
                                           FileAccess.Write, FileShare.Read, 1 << 16);

                long written = existing;
                using (Stream inStream = res.GetResponseStream())
                {
                    byte[] buffer = new byte[1 << 16];
                    int read;
                    while ((read = inStream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (cancel != null && cancel()) { outStream.Flush(); return false; }
                        outStream.Write(buffer, 0, read);
                        written += read;
                        if (progress != null) progress(0, written, total);
                    }
                }
                outStream.Flush();
                if (progress != null) progress(1, written, total);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("net.download", url + " -> " + ex.Message);
                return false;
            }
            finally
            {
                if (outStream != null) { try { outStream.Dispose(); } catch { } }
                if (req != null) { try { req.Abort(); } catch { } }
            }
        }

        public static void ExtractZip(string zipPath, string destDir, Action<string, string> onFile)
        {
            Paths.Ensure(destDir);
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string target = Path.GetFullPath(Path.Combine(destDir, entry.FullName));
                    if (!target.StartsWith(Path.GetFullPath(destDir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (entry.Name.Length == 0) { Paths.Ensure(target); continue; }
                    Paths.Ensure(Path.GetDirectoryName(target));
                    if (onFile != null) onFile(entry.FullName, target);
                    entry.ExtractToFile(target, true);
                }
            }
        }

        public static long DirSize(string dir)
        {
            if (!Directory.Exists(dir)) return 0;
            long total = 0;
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(f).Length; } catch { }
                }
            }
            catch { }
            return total;
        }

        public static void CopyDirectory(string source, string dest)
        {
            if (!Directory.Exists(source)) return;
            Paths.Ensure(dest);
            foreach (string dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            {
                Paths.Ensure(dir.Replace(source, dest));
            }
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string target = file.Replace(source, dest);
                Paths.Ensure(Path.GetDirectoryName(target));
                File.Copy(file, target, true);
            }
        }
    }

    public static class Log
    {
        private static readonly object Sync = new object();

        public static void Write(string tag, string message)
        {
            try
            {
                lock (Sync)
                {
                    Paths.Ensure(Paths.Logs);
                    string file = Path.Combine(Paths.Logs, "haru-launcher-" + DateTime.Now.ToString("yyyy-MM-dd") + ".log");
                    File.AppendAllText(file, string.Format(CultureInfo.InvariantCulture, "[{0:HH:mm:ss}] {1}: {2}{3}",
                        DateTime.Now, tag, message, Environment.NewLine));
                }
            }
            catch { }
        }
    }

    public static class Fmt
    {
        public static string Safe(string value)
        {
            if (string.IsNullOrEmpty(value)) return "build";
            StringBuilder sb = new StringBuilder();
            foreach (char c in value)
            {
                if (char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_') sb.Append(c);
                else sb.Append('-');
            }
            string result = sb.ToString();
            return result.Length == 0 ? "build" : result;
        }

        public static string Bytes(long value)
        {
            string[] units = new string[] { "B", "KB", "MB", "GB", "TB" };
            double v = value;
            int i = 0;
            while (v >= 1024 && i < units.Length - 1) { v /= 1024; i++; }
            return v.ToString(i == 0 ? "0" : "0.0", CultureInfo.InvariantCulture) + " " + units[i];
        }

        public static string Duration(double seconds)
        {
            if (double.IsNaN(seconds) || seconds <= 0) return "--";
            if (seconds < 60) return seconds.ToString("0", CultureInfo.InvariantCulture) + "s";
            int m = (int)(seconds / 60);
            int s = (int)(seconds % 60);
            if (m < 60) return m + "m " + s.ToString("00", CultureInfo.InvariantCulture) + "s";
            return (m / 60).ToString() + "h " + (m % 60).ToString("00", CultureInfo.InvariantCulture) + "m";
        }
    }
}
