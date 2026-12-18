using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

namespace HaruLauncher
{
    public class DownloadJob
    {
        public string Id;
        public string Label;
        public string Url;
        public string DestPath;
        public string Status = "queued";
        public long Bytes;
        public long Total;
        public double Speed;
        public string Error = "";
        public string Kind = "file";
        public DateTime Started = DateTime.Now;
        public volatile bool CancelRequested;
        public List<string> PartUrls;
        public List<string> PartSha256s;
        public long TotalHint;

        public Dictionary<string, object> ToDict()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["id"] = Id;
            d["label"] = Label;
            d["url"] = Url;
            d["dest"] = DestPath;
            d["status"] = Status;
            d["bytes"] = Bytes;
            d["total"] = Total;
            d["speed"] = Math.Round(Speed, 1);
            d["error"] = Error;
            d["kind"] = Kind;
            d["percent"] = Total > 0 ? Math.Round(Bytes * 100.0 / Total, 1) : (Status == "done" ? 100.0 : 0.0);
            d["etaSeconds"] = Total > 0 && Speed > 1 ? Math.Round((Total - Bytes) / Speed, 0) : 0;
            d["startedAt"] = Started.ToString("o", CultureInfo.InvariantCulture);
            return d;
        }
    }

    public static class Downloads
    {
        private static readonly List<DownloadJob> Jobs = new List<DownloadJob>();
        private static readonly object Sync = new object();
        private static Thread _worker;

        public static DownloadJob Start(string label, string url, string destPath, string kind)
        {
            lock (Sync)
            {
                if (!string.IsNullOrEmpty(url))
                {
                    foreach (DownloadJob existing in Jobs)
                    {
                        if ((existing.Status == "queued" || existing.Status == "downloading") &&
                            !existing.CancelRequested &&
                            string.Equals(existing.Url, url, StringComparison.OrdinalIgnoreCase))
                        {
                            return existing;
                        }
                    }
                }

                DownloadJob job = new DownloadJob();
                job.Id = Guid.NewGuid().ToString("N").Substring(0, 10);
                job.Label = label;
                job.Url = url;
                job.DestPath = destPath;
                job.Kind = kind;

                Jobs.Insert(0, job);
                if (Jobs.Count > 40) Jobs.RemoveAt(Jobs.Count - 1);
                EnsureWorker();
                return job;
            }
        }

        public static DownloadJob StartMultiPart(string label, List<string> partUrls, string destPath, string kind, long totalHint, List<string> partSha256s)
        {
            if (partUrls == null || partUrls.Count == 0)
                throw new ArgumentException("Nenhuma URL informada para download em partes.");
            if (partUrls.Count == 1)
                return Start(label, partUrls[0], destPath, kind);

            lock (Sync)
            {
                string firstUrl = partUrls[0];
                if (!string.IsNullOrEmpty(firstUrl))
                {
                    foreach (DownloadJob existing in Jobs)
                    {
                        if ((existing.Status == "queued" || existing.Status == "downloading") &&
                            !existing.CancelRequested &&
                            string.Equals(existing.Url, firstUrl, StringComparison.OrdinalIgnoreCase))
                        {
                            return existing;
                        }
                    }
                }

                DownloadJob job = new DownloadJob();
                job.Id = Guid.NewGuid().ToString("N").Substring(0, 10);
                job.Label = label;
                job.Url = firstUrl;
                job.DestPath = destPath;
                job.Kind = kind;
                job.PartUrls = new List<string>(partUrls);
                job.PartSha256s = partSha256s != null ? new List<string>(partSha256s) : null;
                job.TotalHint = totalHint;
                job.Total = totalHint;

                Jobs.Insert(0, job);
                if (Jobs.Count > 40) Jobs.RemoveAt(Jobs.Count - 1);
                EnsureWorker();
                return job;
            }
        }

        private static void EnsureWorker()
        {
            if (_worker != null && _worker.IsAlive) return;
            _worker = new Thread(WorkerLoop);
            _worker.IsBackground = true;
            _worker.Start();
        }

        private static void WorkerLoop()
        {
            while (true)
            {
                DownloadJob job = null;
                lock (Sync)
                {
                    foreach (DownloadJob candidate in Jobs)
                    {
                        if (candidate.Status == "queued") { job = candidate; break; }
                    }
                }
                if (job == null) { Thread.Sleep(700); continue; }

                job.Status = "downloading";
                job.Started = DateTime.Now;
                Log.Write("download.start", job.Label + " -> " + job.Url);

                DateTime lastTick = DateTime.Now;
                long lastBytes = 0;

                string errMsg = "";
                bool ok = false;
                if (job.PartUrls != null && job.PartUrls.Count > 1)
                {
                    ok = RunMultiPartDownload(job, ref lastTick, ref lastBytes, out errMsg);
                }
                else
                {
                    ok = Net.Download(job.Url, job.DestPath,
                        delegate (int state, long written, long total)
                        {
                            job.Bytes = written;
                            job.Total = total;
                            DateTime now = DateTime.Now;
                            if (now - lastTick > TimeSpan.FromMilliseconds(400))
                            {
                                double delta = (now - lastTick).TotalSeconds;
                                if (delta > 0) job.Speed = (written - lastBytes) / delta;
                                lastTick = now;
                                lastBytes = written;
                            }
                        },
                        delegate () { return job.CancelRequested; },
                        null,
                        out errMsg);
                }

                if (job.CancelRequested)
                {
                    job.Status = "canceled";
                    Log.Write("download.cancel", job.Label);
                }
                else if (ok)
                {
                    job.Status = "done";
                    job.Bytes = new FileInfo(job.DestPath).Length;
                    if (job.Total < job.Bytes) job.Total = job.Bytes;
                    Log.Write("download.done", job.Label + " (" + Fmt.Bytes(job.Bytes) + ")");
                }
                else
                {
                    job.Status = "error";
                    job.Error = !string.IsNullOrEmpty(errMsg)
                        ? errMsg
                        : "Falha no download. Verifique a conexão e tente novamente.";
                    Log.Write("download.error", job.Label + " -> " + job.Error);
                }
            }
        }

        private static bool RunMultiPartDownload(DownloadJob job, ref DateTime lastTick, ref long lastBytes, out string errMsg)
        {
            errMsg = "";
            List<string> partPaths = new List<string>();
            long completedBytes = 0;
            bool assembled = false;

            try
            {
                for (int i = 0; i < job.PartUrls.Count; i++)
                {
                    if (job.CancelRequested)
                    {
                        errMsg = "Download cancelado.";
                        return false;
                    }

                    string partPath = job.DestPath + ".part" + (i + 1).ToString(CultureInfo.InvariantCulture);
                    partPaths.Add(partPath);
                    DateTime tickRef = lastTick;
                    long bytesRef = lastBytes;
                    long baseOffset = completedBytes;

                    string partErr;
                    bool ok = Net.Download(job.PartUrls[i], partPath,
                        delegate (int state, long written, long total)
                        {
                            long overall = baseOffset + written;
                            long estTotal = baseOffset + (total > 0 ? total : written);
                            job.Bytes = overall;
                            job.Total = job.TotalHint > estTotal ? job.TotalHint : estTotal;
                            DateTime now = DateTime.Now;
                            if (now - tickRef > TimeSpan.FromMilliseconds(400))
                            {
                                double delta = (now - tickRef).TotalSeconds;
                                if (delta > 0) job.Speed = (overall - bytesRef) / delta;
                                tickRef = now;
                                bytesRef = overall;
                            }
                        },
                        delegate () { return job.CancelRequested; },
                        null,
                        out partErr);

                    lastTick = tickRef;
                    lastBytes = bytesRef;

                    if (!ok)
                    {
                        errMsg = !string.IsNullOrEmpty(partErr) ? partErr : ("Falha ao baixar parte " + (i + 1) + ".");
                        return false;
                    }

                    if (job.PartSha256s != null && i < job.PartSha256s.Count && !string.IsNullOrEmpty(job.PartSha256s[i]))
                    {
                        string expected = job.PartSha256s[i];
                        string actual;
                        using (SHA256 sha = SHA256.Create())
                        using (FileStream fs = File.OpenRead(partPath))
                            actual = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
                        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                        {
                            errMsg = "O SHA-256 da parte " + (i + 1) + " nao corresponde ao publicado pela release.";
                            return false;
                        }
                    }

                    completedBytes += new FileInfo(partPath).Length;
                }

                string dir = Path.GetDirectoryName(job.DestPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

                byte[] buffer = new byte[1 << 16];
                using (FileStream outStream = new FileStream(job.DestPath, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16))
                {
                    for (int i = 0; i < partPaths.Count; i++)
                    {
                        using (FileStream inStream = new FileStream(partPaths[i], FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16))
                        {
                            int read;
                            while ((read = inStream.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                if (job.CancelRequested)
                                {
                                    errMsg = "Download cancelado.";
                                    return false;
                                }
                                outStream.Write(buffer, 0, read);
                            }
                        }
                    }
                    outStream.Flush();
                }

                assembled = true;
                return true;
            }
            catch (Exception ex)
            {
                errMsg = ex.Message;
                return false;
            }
            finally
            {
                for (int i = 0; i < partPaths.Count; i++)
                {
                    try { if (File.Exists(partPaths[i])) File.Delete(partPaths[i]); } catch { }
                }
                if (!assembled && !string.IsNullOrEmpty(job.DestPath) && File.Exists(job.DestPath))
                {
                    try { File.Delete(job.DestPath); } catch { }
                }
            }
        }

        public static DownloadJob Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            lock (Sync)
            {
                foreach (DownloadJob job in Jobs)
                {
                    if (string.Equals(job.Id, id, StringComparison.OrdinalIgnoreCase)) return job;
                }
            }
            return null;
        }

        public static List<Dictionary<string, object>> List()
        {
            lock (Sync)
            {
                List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
                foreach (DownloadJob job in Jobs) list.Add(job.ToDict());
                return list;
            }
        }

        public static bool Cancel(string id)
        {
            lock (Sync)
            {
                foreach (DownloadJob job in Jobs)
                {
                    if (job.Id == id)
                    {
                        if (job.Status == "queued") { job.Status = "canceled"; return true; }
                        job.CancelRequested = true;
                        return true;
                    }
                }
            }
            return false;
        }

        public static Dictionary<string, object> Active()
        {
            lock (Sync)
            {
                foreach (DownloadJob job in Jobs)
                {
                    if (job.Status == "downloading" || job.Status == "queued") return job.ToDict();
                }
            }
            return new Dictionary<string, object>();
        }
    }
}
