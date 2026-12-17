using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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

                string errMsg;
                bool ok = Net.Download(job.Url, job.DestPath,
                    delegate (int state, long written, long total)
                    {
                        job.Bytes = written;
                        job.Total = total;
                        DateTime now = DateTime.Now;
                        if (now - lastTick > TimeSpan.FromMilliseconds(400))
                        {
                            double delta = (now - lastTick).TotalSeconds;
                            job.Speed = (written - lastBytes) / delta;
                            lastTick = now;
                            lastBytes = written;
                        }
                    },
                    delegate () { return job.CancelRequested; },
                    null,
                    out errMsg);

                if (job.CancelRequested)
                {
                    job.Status = "canceled";
                    Log.Write("download.cancel", job.Label);
                }
                else if (ok)
                {
                    job.Status = "done";
                    job.Bytes = new FileInfo(job.DestPath).Length;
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
