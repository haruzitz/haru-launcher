using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace HaruLauncher
{
    public class SourceInfo
    {
        public string Id;
        public string Name;
        public string Kind;          // build | launcher | game
        public string Root;
        public string Exe;
        public string DataDir;       // data/7952987A
        public string Notes;
        public bool Detected;

        public Dictionary<string, object> ToDict()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["id"] = Id;
            d["name"] = Name;
            d["kind"] = Kind;
            d["root"] = Root;
            d["exe"] = Exe;
            d["dataDir"] = DataDir;
            d["notes"] = Notes;
            d["detected"] = Detected;
            return d;
        }
    }

    public class PlanItem
    {
        public string Group;     // saves | mods | config | build | backups
        public string Kind;      // texto curto describing the action
        public string Source;
        public string Dest;
        public string Action;    // copiar | referenciar | importar
        public long Bytes;
        public int Files;
        public string Note;
        public bool Exists;

        public Dictionary<string, object> ToDict()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["group"] = Group;
            d["kind"] = Kind;
            d["source"] = Source;
            d["dest"] = Dest;
            d["action"] = Action;
            d["bytes"] = Bytes;
            d["files"] = Files;
            d["note"] = Note;
            d["exists"] = Exists;
            return d;
        }
    }

    public static class Migration
    {
        private static readonly string Parent = Path.GetDirectoryName(Paths.Root) ?? Paths.Root;
        public static readonly string[] KnownRoots =
        {
            Path.Combine(Parent,"GTA6-Launcher"),
            Path.Combine(Parent,"Clancy-Larp"),
            Path.Combine(Parent,"Kaique Larp Launcher"),
            Path.Combine(Parent,"Vertex Launcher"),
            Path.Combine(Parent,"LarpCity-AMD-v1.3.0")
        };

        // ------------------------------------------------------------------ deteccao

        public static List<SourceInfo> Detect()
        {
            List<SourceInfo> sources = new List<SourceInfo>();

            sources.Add(DetectHaru());
            sources.Add(DetectClancy());
            sources.Add(DetectKaique());
            sources.Add(DetectGame());
            return sources;
        }

        private static SourceInfo DetectHaru()
        {
            SourceInfo info = new SourceInfo();
            info.Id = "haru";
            info.Name = "Haru Launcher (legacy)";
            info.Kind = "launcher";
            foreach (string root in KnownRoots)
            {
                if (!File.Exists(Path.Combine(root, "GTA6-Launcher.exe"))) continue;
                info.Root = root;
                info.Detected = true;
                info.DataDir = Path.Combine(root, "data", "7952987A");
                info.Notes = "Launcher agregador: tem o perfil unificado (haru-profile.ini), as teclas (bindings.ini), os mods e os backups de saves.";
                break;
            }
            return info;
        }

        private static SourceInfo DetectClancy()
        {
            SourceInfo info = new SourceInfo();
            info.Id = "clancy";
            info.Name = "Clancy-LARP";
            info.Kind = "build";
            string root = Path.Combine(Parent, "Clancy-Larp");
            if (Directory.Exists(root) && Directory.Exists(Path.Combine(root, "bin")))
            {
                info.Root = root;
                info.Detected = true;
                info.Exe = Path.Combine(root, "bin", "clancy.exe");
                info.DataDir = Path.Combine(root, "data", "7952987A");
                info.Notes = "Build Clancy 1.5.0 com bin/, data/7952987A (saves), mods/ (HaruMenu, ViceHook) e controls.ini/bindings.ini.";
            }
            return info;
        }

        private static SourceInfo DetectKaique()
        {
            SourceInfo info = new SourceInfo();
            info.Id = "kaique";
            info.Name = "Kaique Larp Launcher";
            info.Kind = "build";
            string root = Path.Combine(Parent, "Kaique Larp Launcher");
            if (Directory.Exists(root) && Directory.Exists(Path.Combine(root, "bin")))
            {
                info.Root = root;
                info.Detected = true;
                info.Exe = Path.Combine(root, "bin", "clancy.exe");
                info.DataDir = Path.Combine(root, "data", "7952987A");
                info.Notes = "Build Clancy com cache proprio (pipelines/shaders/dstorage) e launcher.ini de opcoes.";
            }
            return info;
        }

        private static SourceInfo DetectGame()
        {
            SourceInfo info = new SourceInfo();
            info.Id = "game";
            info.Name = "Titulo do jogo (GTA VI Xbox)";
            info.Kind = "game";
            try
            {
                foreach (string dir in Directory.GetDirectories(Parent))
                {
                    string name = Path.GetFileName(dir);
                    if (!name.StartsWith("GTA6.Xbox", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!File.Exists(Path.Combine(dir, "game_scarlett_master.exe"))) continue;
                    info.Root = dir;
                    info.Detected = true;
                    info.Notes = "Pasta do titulo. Nao e copiada: o launcher apenas registra o caminho.";
                    break;
                }
            }
            catch { }
            return info;
        }

        // ------------------------------------------------------------------ plano

        public static List<PlanItem> Plan()
        {
            List<PlanItem> plan = new List<PlanItem>();
            List<SourceInfo> sources = Detect();
            HashSet<string> usedModNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (SourceInfo source in sources)
            {
                if (!source.Detected) continue;

                if (source.Kind == "game")
                {
                    plan.Add(new PlanItem
                    {
                        Group = "build",
                        Kind = "Referenciar o titulo do jogo",
                        Source = source.Root,
                        Dest = Path.Combine(Workspace.GameRoot, "game.json"),
                        Action = "referenciar",
                        Note = "Os ~30 GB do jogo nao sao copiados."
                    });
                    continue;
                }

                if (source.Kind == "build")
                {
                    string buildId = source.Id;
                    string profileDir = Workspace.BuildProfile(buildId);
                    string savesDir = Workspace.BuildSaves(buildId);

                    plan.Add(new PlanItem
                    {
                        Group = "build",
                        Kind = "Registrar build " + source.Name,
                        Source = source.Root,
                        Dest = Workspace.BuildManifest(buildId),
                        Action = "referenciar",
                        Note = "Executavel: " + source.Exe
                    });

                    AddFile(plan, "build", "settings.ini do build",
                        Path.Combine(source.DataDir, "settings.ini"),
                        Path.Combine(profileDir, "settings.ini"),
                        "Graficos e qualidade do build.");

                    AddFile(plan, "build", "launcher.ini do build",
                        Path.Combine(source.Root, "launcher.ini"),
                        Path.Combine(profileDir, "launcher.ini"),
                        "Opcoes do launcher antigo (upscaler, frame gen, prompts).");

                    AddFile(plan, "build", "controls.ini do build",
                        Path.Combine(source.Root, "controls.ini"),
                        Path.Combine(profileDir, "controls.ini"),
                        "Mapeamento de teclas do proprio build.");

                    AddFile(plan, "build", "bindings.ini do build",
                        Path.Combine(source.Root, "bindings.ini"),
                        Path.Combine(profileDir, "bindings.ini"),
                        "Atalhos do build.");

                    AddDirectory(plan, "saves", "Saves do build",
                        Path.Combine(source.DataDir, "saves"),
                        savesDir,
                        "Copiado, nunca movido.");

                    AddDirectory(plan, "build", "Storage do build",
                        Path.Combine(source.DataDir, "storage"),
                        Path.Combine(Workspace.BuildFolder(buildId), "storage"),
                        "Dados persistentes do titulo (cloudcache, settings).");

                    // Mods locais do build
                    string modsDir = Path.Combine(source.Root, "mods");
                    if (Directory.Exists(modsDir))
                    {
                        foreach (string entry in Directory.GetFileSystemEntries(modsDir))
                        {
                            string name = Path.GetFileName(entry);
                            if (name.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
                            {
                                AddFile(plan, "build", "Log do mod: " + name, entry,
                                    Path.Combine(Workspace.BuildFolder(buildId), "logs", name),
                                    "Log de execucao do mod.");
                                continue;
                            }
                            string dest = Path.Combine(Workspace.ModsLocal, UniqueName(usedModNames, source.Id, name));
                            if (Directory.Exists(entry)) AddDirectory(plan, "mods", "Mod local: " + name, entry, Path.Combine(dest, "payload"), "Mod pessoal do build.");
                            else AddFile(plan, "mods", "Mod local: " + name, entry, Path.Combine(dest, "payload", name), "Mod pessoal do build.");
                        }
                    }
                }

                if (source.Kind == "launcher")
                {
                    AddFile(plan, "config", "bindings.ini (teclas do Haru)",
                        Path.Combine(source.Root, "bindings.ini"),
                        Path.Combine(Workspace.ConfigRoot, "binds", "haru-bindings.ini"),
                        "Sensibilidade e atalhos que voce usa.");

                    AddFile(plan, "config", "haru-profile.ini (perfil unificado)",
                        Path.Combine(source.Root, "haru-profile.ini"),
                        Path.Combine(Workspace.ConfigRoot, "binds", "haru-profile.ini"),
                        "FSR, frame generation, prompts, budgets de memoria.");

                    AddFile(plan, "config", "native-keys.txt",
                        Path.Combine(source.Root, "data", "native-keys.txt"),
                        Path.Combine(Workspace.ConfigRoot, "binds", "native-keys.txt"),
                        "Mapa completo de acoes por tecla (referencia do Vertex).");

                    AddFile(plan, "build", "settings.ini do Haru",
                        Path.Combine(source.DataDir, "settings.ini"),
                        Path.Combine(Workspace.BuildProfile("haru"), "settings.ini"),
                        "Graficos aplicados pelo Haru.");

                    AddDirectory(plan, "saves", "Saves do Haru",
                        Path.Combine(source.DataDir, "saves"),
                        Workspace.BuildSaves("haru"),
                        "Copiado, nunca movido.");

                    string modsDir = Path.Combine(source.Root, "mods");
                    if (Directory.Exists(modsDir))
                    {
                        foreach (string entry in Directory.GetFileSystemEntries(modsDir))
                        {
                            string name = Path.GetFileName(entry);
                            if (name.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
                            {
                                AddFile(plan, "build", "Log do mod: " + name, entry,
                                    Path.Combine(Workspace.BuildFolder("haru"), "logs", name),
                                    "Log de execucao do mod.");
                                continue;
                            }
                            string dest = Path.Combine(Workspace.ModsLocal, UniqueName(usedModNames, source.Id, name));
                            if (Directory.Exists(entry)) AddDirectory(plan, "mods", "Mod local: " + name, entry, Path.Combine(dest, "payload"), "Mod pessoal do Haru.");
                            else AddFile(plan, "mods", "Mod local: " + name, entry, Path.Combine(dest, "payload", name), "Mod pessoal do Haru.");
                        }
                    }

                    string backups = Path.Combine(source.Root, "backups_saves");
                    if (Directory.Exists(backups))
                    {
                        foreach (string zip in Directory.GetFiles(backups, "*.zip"))
                        {
                            plan.Add(new PlanItem
                            {
                                Group = "backups",
                                Kind = "Backup de saves: " + Path.GetFileName(zip),
                                Source = zip,
                                Dest = Path.Combine(Workspace.SavesBackups, "imported-" + Path.GetFileName(zip)),
                                Action = "copiar",
                                Bytes = new FileInfo(zip).Length,
                                Files = 1
                            });
                        }
                    }
                }
            }

            return plan;
        }

        /// <summary>Evita colisao de nomes quando dois launchers trazem mods com o mesmo nome.</summary>
        private static string UniqueName(HashSet<string> used, string sourceId, string name)
        {
            string candidate = name;
            if (used.Contains(candidate)) candidate = sourceId + "-" + name;
            int counter = 2;
            while (used.Contains(candidate))
            {
                candidate = sourceId + "-" + name + "-" + counter;
                counter++;
            }
            used.Add(candidate);
            return candidate;
        }

        private static void AddFile(List<PlanItem> plan, string group, string kind, string source, string dest, string note)
        {
            if (!File.Exists(source)) return;
            plan.Add(new PlanItem
            {
                Group = group,
                Kind = kind,
                Source = source,
                Dest = dest,
                Action = "copiar",
                Bytes = new FileInfo(source).Length,
                Files = 1,
                Note = note,
                Exists = File.Exists(dest)
            });
        }

        private static void AddDirectory(List<PlanItem> plan, string group, string kind, string source, string dest, string note)
        {
            if (!Directory.Exists(source)) return;
            long size = 0;
            int count = 0;
            try
            {
                foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
                {
                    count++;
                    try { size += new FileInfo(file).Length; } catch { }
                }
            }
            catch { }
            plan.Add(new PlanItem
            {
                Group = group,
                Kind = kind,
                Source = source,
                Dest = dest,
                Action = "copiar",
                Bytes = size,
                Files = count,
                Note = note,
                Exists = Directory.Exists(dest)
            });
        }

        // ------------------------------------------------------------------ execucao

        public static Dictionary<string, object> Execute()
        {
            Workspace.EnsureLayout();
            List<PlanItem> plan = Plan();
            List<Dictionary<string, object>> results = new List<Dictionary<string, object>>();
            int ok = 0, skipped = 0, failed = 0;

            foreach (PlanItem item in plan)
            {
                Dictionary<string, object> entry = item.ToDict();
                try
                {
                    if (item.Action == "referenciar")
                    {
                        if (item.Group == "build" && item.Kind.StartsWith("Registrar build"))
                        {
                            string buildId = ExtractBuildId(item);
                            RegisterBuild(buildId, item);
                        }
                        else if (item.Group == "build" && item.Kind.Contains("titulo"))
                        {
                            WriteGameReference(item.Source);
                        }
                        entry["status"] = "referenciado";
                        ok++;
                    }
                    else if (item.Action == "copiar")
                    {
                        if (File.Exists(item.Source))
                        {
                            Paths.Ensure(Path.GetDirectoryName(item.Dest));
                            File.Copy(item.Source, item.Dest, true);
                            entry["status"] = "copiado";
                            ok++;
                            WriteModManifest(item);
                        }
                        else if (Directory.Exists(item.Source))
                        {
                            Paths.Ensure(item.Dest);
                            Net.CopyDirectory(item.Source, item.Dest);
                            entry["status"] = "copiado";
                            ok++;
                            WriteModManifest(item);
                        }
                        else
                        {
                            entry["status"] = "faltando";
                            skipped++;
                        }
                    }
                    else
                    {
                        entry["status"] = "ignorado";
                        skipped++;
                    }
                }
                catch (Exception ex)
                {
                    entry["status"] = "erro";
                    entry["error"] = ex.Message;
                    failed++;
                    Log.Write("migration.item", item.Source + " -> " + ex.Message);
                }
                results.Add(entry);
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string reportDir = Path.Combine(Workspace.MigrationsRoot, stamp);
            Paths.Ensure(reportDir);

            Dictionary<string, object> report = new Dictionary<string, object>();
            report["createdAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
            report["items"] = results;
            report["ok"] = ok;
            report["skipped"] = skipped;
            report["failed"] = failed;
            report["sources"] = Detect();
            File.WriteAllText(Path.Combine(reportDir, "relatorio.json"), Json.Serialize(report));
            File.WriteAllText(Path.Combine(reportDir, "relatorio.md"), BuildReport(report));
            File.WriteAllText(Path.Combine(Paths.Root, "ONDE-ESTA-O-QUE.md"), BuildFolderMapDoc());

            Dictionary<string, object> response = new Dictionary<string, object>();
            response["ok"] = failed == 0;
            response["ok_count"] = ok;
            response["skipped"] = skipped;
            response["failed"] = failed;
            response["reportDir"] = reportDir;
            response["reportMd"] = Path.Combine(reportDir, "relatorio.md");
            response["items"] = results;
            Log.Write("migration", "concluida: " + ok + " ok, " + skipped + " ignorados, " + failed + " erros");
            return response;
        }

        private static void WriteModManifest(PlanItem item)
        {
            if (item.Group != "mods") return;
            try
            {
                string folder = Path.GetDirectoryName(item.Dest);
                if (folder == null) return;
                if (!folder.EndsWith("payload", StringComparison.OrdinalIgnoreCase)) folder = Path.GetDirectoryName(folder);
                if (folder == null) return;
                string id = Path.GetFileName(folder);
                string friendly = id;
                if (item.Kind.StartsWith("Mod local: ", StringComparison.OrdinalIgnoreCase))
                    friendly = item.Kind.Substring("Mod local: ".Length);
                LocalMods.WriteManifest(folder, friendly, item.Note, item.Source, "", "");
            }
            catch { }
        }

        private static string ExtractBuildId(PlanItem item)
        {
            string dest = item.Dest;
            string parent = Path.GetDirectoryName(dest);
            return Path.GetFileName(parent);
        }

        private static void RegisterBuild(string buildId, PlanItem item)
        {
            SourceInfo source = null;
            foreach (SourceInfo candidate in Detect())
            {
                if (candidate.Kind == "build" && candidate.Id == buildId) { source = candidate; break; }
            }
            if (source == null) return;

            Paths.Ensure(Workspace.BuildFolder(buildId));
            Paths.Ensure(Workspace.BuildProfile(buildId));

            Dictionary<string, object> manifest = new Dictionary<string, object>();
            manifest["id"] = buildId;
            manifest["name"] = source.Name;
            manifest["exe"] = source.Exe;
            manifest["root"] = source.Root;
            manifest["dataDir"] = source.DataDir;
            manifest["registeredAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
            manifest["origin"] = "migracao do Haru Launcher";
            File.WriteAllText(Workspace.BuildManifest(buildId), Json.Serialize(manifest));
        }

        private static void WriteGameReference(string gameRoot)
        {
            Paths.Ensure(Workspace.GameRoot);
            Dictionary<string, object> game = new Dictionary<string, object>();
            game["path"] = gameRoot;
            game["registeredAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
            game["note"] = "O titulo do jogo nao e copiado; o launcher apenas aponta para esta pasta.";
            File.WriteAllText(Path.Combine(Workspace.GameRoot, "game.json"), Json.Serialize(game));
        }

        // ------------------------------------------------------------------ relatorios

        private static string BuildReport(Dictionary<string, object> report)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Migracao Haru -> HARU LAUNCHER");
            sb.AppendLine();
            sb.AppendLine("Data: " + Json.Str(Json.Opt(report, "createdAt"), ""));
            sb.AppendLine();
            sb.AppendLine("Nada foi movido ou apagado na origem: a migracao **copia** e registra.");
            sb.AppendLine();

            List<Dictionary<string, object>> items = Json.List(Json.Opt(report, "items"));
            string currentGroup = "";
            foreach (Dictionary<string, object> item in items)
            {
                string group = Json.Str(Json.Opt(item, "group"), "outros");
                if (group != currentGroup)
                {
                    currentGroup = group;
                    sb.AppendLine();
                    sb.AppendLine("## " + group.ToUpperInvariant());
                    sb.AppendLine();
                    sb.AppendLine("| Item | Origem | Destino | Estado |");
                    sb.AppendLine("| --- | --- | --- | --- |");
                }
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| {0} | `{1}` | `{2}` | {3} |",
                    Json.Str(Json.Opt(item, "kind"), ""),
                    Shorten(Json.Str(Json.Opt(item, "source"), "")),
                    Shorten(Json.Str(Json.Opt(item, "dest"), "")),
                    Json.Str(Json.Opt(item, "status"), "")));
            }

            sb.AppendLine();
            sb.AppendLine("## Como reverter");
            sb.AppendLine();
            sb.AppendLine("Como tudo foi copiado, basta apagar as pastas de destino listadas acima. ");
            sb.AppendLine("As pastas originais são preservadas.");
            sb.AppendLine("O launcher antigo (Haru/Antigravity) ja foi removido depois da migracao: tudo o que importava foi copiado para as pastas acima.");
            return sb.ToString();
        }

        public static void WriteFolderMapDoc()
        {
            try
            {
                File.WriteAllText(Path.Combine(Paths.Root, "ONDE-ESTA-O-QUE.md"), BuildFolderMapDoc());
            }
            catch (Exception ex) { Log.Write("migration", "nao foi possivel gerar o mapa de pastas: " + ex.Message); }
        }

        private static string BuildFolderMapDoc()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# ONDE ESTA O QUE");
            sb.AppendLine();
            sb.AppendLine("Mapa das pastas do HARU LAUNCHER. Tudo que o launcher cria fica dentro de `HaruLauncher\\`.");
            sb.AppendLine();
            foreach (Dictionary<string, object> entry in Workspace.FolderMap())
            {
                sb.AppendLine("## " + Json.Str(Json.Opt(entry, "folder"), ""));
                sb.AppendLine();
                sb.AppendLine(Json.Str(Json.Opt(entry, "what"), ""));
                sb.AppendLine();
                sb.AppendLine("Caminho: `" + Json.Str(Json.Opt(entry, "path"), "") + "`");
                sb.AppendLine();
                List<object> inside = new List<object>();
                foreach (object item in Json.Arr(Json.Opt(entry, "inside"))) inside.Add(item);
                if (inside.Count > 0)
                {
                    sb.AppendLine("Dentro:");
                    foreach (object item in inside) sb.AppendLine("- `" + Json.Str(item, "") + "`");
                    sb.AppendLine();
                }
            }
            sb.AppendLine("## Builds registrados");
            sb.AppendLine();
            try
            {
                foreach (string dir in Directory.GetDirectories(Workspace.BuildsRoot))
                {
                    string manifest = Path.Combine(dir, "build.json");
                    if (!File.Exists(manifest)) continue;
                    object parsed = Json.Parse(File.ReadAllText(manifest));
                    sb.AppendLine("### " + Json.Str(Json.Opt(Json.Obj(parsed), "name"), Path.GetFileName(dir)));
                    sb.AppendLine();
                    sb.AppendLine("- id: `" + Path.GetFileName(dir) + "`");
                    sb.AppendLine("- executavel: `" + Json.Str(Json.Opt(Json.Obj(parsed), "exe"), "") + "`");
                    sb.AppendLine("- pasta original: `" + Json.Str(Json.Opt(Json.Obj(parsed), "root"), "") + "`");
                    sb.AppendLine();
                }
            }
            catch { }
            return sb.ToString();
        }

        private static string Shorten(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            if (path.Length <= 70) return path;
            return "..." + path.Substring(path.Length - 67);
        }
    }
}
