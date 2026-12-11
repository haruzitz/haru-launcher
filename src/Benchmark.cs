using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace HaruLauncher
{
    public static class Benchmark
    {
        private static readonly object Sync = new object();
        private static string active = "";
        private static string ResultsPath { get { return Path.Combine(Paths.State, "benchmarks.json"); } }

        public static Dictionary<string, object> Start(string id)
        {
            lock (Sync)
            {
                if (id != "clancy") return Error("Esta build ainda não tem coleta de FPS e VRAM integrada.");
                if (active.Length > 0 || System.Diagnostics.Process.GetProcessesByName("clancy").Length > 0)
                    return Error("Finalize a sessão de medição ou feche o Clancy antes de começar.");
                string path = Path.Combine(Paths.State, "benchmark-" + Guid.NewGuid().ToString("N") + ".csv");
                Dictionary<string, object> result = Builds.Launch(id, false, "", path);
                if (Json.Bool(Json.Opt(result, "ok"), false)) active = path;
                return result;
            }
        }

        public static Dictionary<string, object> Finish(bool discard)
        {
            lock (Sync)
            {
                if (active.Length == 0) return Error("Nenhum benchmark em andamento.");
                if (discard) { active = ""; return Status(); }
                if (!File.Exists(active)) return Error("Ainda não há métricas. Entre no jogo e aguarde.");
                double fps, low, ram, vram;
                using (var stream = new FileStream(active, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream))
                if (!Measure(reader, out fps, out low, out ram, out vram))
                    return Error("São necessários 60 segundos de quadros válidos com RAM e VRAM registradas.");
                SaveRun("clancy", "Clancy Larp", "Clancy", fps, low, ram, vram);
                active = "";
                return Status();
            }
        }

        public static Dictionary<string, object> Import(string id, string csv)
        {
            lock (Sync)
            {
                var build = Builds.Installed().Find(entry => Json.Str(Json.Opt(entry, "id"), "") == id &&
                    Json.Bool(Json.Opt(entry, "exeExists"), false));
                if (build == null) return Error("Selecione uma build instalada.");
                if (csv.Length == 0 || csv.Length > 4000000) return Error("Selecione um CSV de até 4 MB.");
                double fps, low, ram, vram;
                using (var reader = new StringReader(csv))
                    if (!Measure(reader, out fps, out low, out ram, out vram))
                        return Error("O CSV precisa de 60 segundos válidos e das colunas frame_ms, ram_working_set_mb e vram_used_mb.");
                SaveRun(id, Json.Str(Json.Opt(build, "name"), id), "CSV", fps, low, ram, vram);
                return Status();
            }
        }

        private static void SaveRun(string id, string name, string origin, double fps, double low, double ram, double vram)
        {
            var runs = ReadRuns();
            runs.Insert(0, new Dictionary<string, object>
            {
                { "id", id }, { "name", name }, { "origin", origin }, { "fps", Math.Round(fps, 1) },
                { "fps99", Math.Round(low, 1) }, { "ramMb", Math.Round(ram) }, { "vramMb", Math.Round(vram) },
                { "at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture) }
            });
            File.WriteAllText(ResultsPath, Json.Serialize(runs.Take(30).ToList()));
        }

        private static bool Measure(TextReader reader, out double fps, out double low, out double ram, out double vram)
        {
            fps = low = ram = vram = 0;
            var frames = new Queue<double[]>();
            double duration = 0;
            {
                string[] headers = (reader.ReadLine() ?? "").TrimStart('\uFEFF').Split(',').Select(value => value.Trim().Trim('"')).ToArray();
                int[] columns = new[] { "frame_ms", "ram_working_set_mb", "vram_used_mb" }
                    .Select(name => Array.IndexOf(headers, name)).ToArray();
                if (columns.Any(i => i < 0)) return false;
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] cells = line.Split(',');
                    double[] values = new double[3];
                    for (int i = 0; i < values.Length; i++)
                        if (columns[i] < cells.Length)
                            double.TryParse(cells[columns[i]].Trim().Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]);
                    if (values.Any(v => v <= 0 || double.IsNaN(v) || double.IsInfinity(v))) continue;
                    frames.Enqueue(values);
                    duration += values[0];
                    while (duration - frames.Peek()[0] >= 60000) duration -= frames.Dequeue()[0];
                }
            }
            if (duration < 60000 || frames.Count < 60) return false;
            double[] times = frames.Select(f => f[0]).OrderBy(t => t).ToArray();
            fps = 1000 * frames.Count / duration;
            low = 1000 / times[(int)Math.Ceiling(times.Length * 0.99) - 1];
            ram = frames.Max(f => f[1]);
            vram = frames.Max(f => f[2]);
            return true;
        }

        public static Dictionary<string, object> Status()
        {
            lock (Sync)
            {
                var runs = ReadRuns();
                var best = runs.GroupBy(r => Json.Str(Json.Opt(r, "id"), "")).Select(g => g.First())
                    .OrderByDescending(r => Json.Dbl(Json.Opt(r, "fps99"), 0))
                    .ThenByDescending(r => Json.Dbl(Json.Opt(r, "fps"), 0))
                    .ThenBy(r => Json.Dbl(Json.Opt(r, "vramMb"), 0))
                    .ThenBy(r => Json.Dbl(Json.Opt(r, "ramMb"), 0)).ToList();
                return new Dictionary<string, object> { { "ok", true }, { "active", active.Length > 0 },
                    { "runs", runs }, { "best", best.Count > 1 ? best[0] : null } };
            }
        }

        private static List<Dictionary<string, object>> ReadRuns()
        {
            return File.Exists(ResultsPath) ? Json.List(Json.Parse(File.ReadAllText(ResultsPath))) : new List<Dictionary<string, object>>();
        }

        private static Dictionary<string, object> Error(string message)
        {
            return new Dictionary<string, object> { { "ok", false }, { "error", message } };
        }
    }
}
