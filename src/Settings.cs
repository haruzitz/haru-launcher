using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace HaruLauncher
{
    public static class Config
    {
        private static Dictionary<string, object> _data;

        public static Dictionary<string, object> Data
        {
            get
            {
                if (_data == null) Load();
                return _data;
            }
        }

        public static void Load()
        {
            try
            {
                if (File.Exists(Paths.ConfigFile))
                    _data = Json.Obj(Json.Parse(File.ReadAllText(Paths.ConfigFile)));
                if (_data == null) _data = new Dictionary<string, object>();
            }
            catch { _data = new Dictionary<string, object>(); }
        }

        public static void Save()
        {
            try
            {
                Paths.Ensure(Paths.State);
                File.WriteAllText(Paths.ConfigFile, Json.Serialize(_data));
            }
            catch (Exception ex) { Log.Write("config.save", ex.Message); }
        }

        public static void Set(string key, object value)
        {
            Load();
            Data[key] = value;
            Save();
        }

        public static object Get(string key, object fallback)
        {
            Load();
            if (Data.ContainsKey(key)) return Data[key];
            return fallback;
        }
    }

    public class GraphicsPreset
    {
        public string Id;
        public string Label;
        public int Width;
        public int Height;
        public int RenderScale;
        public string ShadowQuality;
        public string ReflectionQuality;
        public string LightingQuality;
        public bool RayTracing;
        public string Upscaler;   // off / dlss / fsr
        public string FrameGen;   // off / dlss / fsr
        public int TargetFps;
        public string Notes;

        public Dictionary<string, object> ToDict()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["id"] = Id;
            d["label"] = Label;
            d["width"] = Width;
            d["height"] = Height;
            d["renderScale"] = RenderScale;
            d["shadowQuality"] = ShadowQuality;
            d["reflectionQuality"] = ReflectionQuality;
            d["lightingQuality"] = LightingQuality;
            d["rayTracing"] = RayTracing;
            d["upscaler"] = Upscaler;
            d["frameGen"] = FrameGen;
            d["targetFps"] = TargetFps;
            d["notes"] = Notes;
            return d;
        }
    }

    public static class Graphics
    {
        internal static readonly string[] SharedKeys =
            { "resolution", "frame_rate", "upscaler", "upscaler_mode", "frame_generation" };

        private static string NativeProfile(string id)
        {
            return Path.Combine(Workspace.BuildFolder(id), "data", "7952987A", "settings.ini");
        }

        internal static Dictionary<string, object> ReadShared()
        {
            string latest = Path.Combine(Paths.Saves,"shared","7952987A","settings.ini");
            if (!File.Exists(latest)) latest = "";
            DateTime modified = latest.Length == 0 ? DateTime.MinValue : File.GetLastWriteTimeUtc(latest);
            foreach (string id in new[] { "clancy", "kaique", "larpcity" })
            {
                string file = NativeProfile(id);
                if (!File.Exists(file) || File.GetLastWriteTimeUtc(file) <= modified) continue;
                latest = file;
                modified = File.GetLastWriteTimeUtc(file);
            }
            Dictionary<string, object> values = new Dictionary<string, object>();
            if (latest.Length == 0) return values;
            foreach (string line in File.ReadAllLines(latest))
            {
                int separator = line.IndexOf('=');
                if (separator < 1) continue;
                string key = line.Substring(0, separator).Trim();
                if (Array.IndexOf(SharedKeys, key) >= 0)
                    values[key] = line.Substring(separator + 1).Trim();
            }
            return values;
        }

        internal static void SyncForLaunch(string id)
        {
            if (id != "clancy" && id != "kaique" && id != "larpcity" && !File.Exists(Path.Combine(Workspace.BuildFolder(id),"bin","larp.exe"))) return;
            Dictionary<string, object> values = ReadShared();
            if (values.Count == 0) return;
            string file = NativeProfile(id);
            List<string> lines = File.Exists(file) ? new List<string>(File.ReadAllLines(file)) : new List<string>();
            string original = string.Join("\n", lines.ToArray());
            foreach (KeyValuePair<string, object> item in values)
            {
                int index = lines.FindIndex(line => line.Split('=')[0].Trim() == item.Key && line.Contains("="));
                string value = item.Key + " = " + Json.Str(item.Value, "");
                if (index < 0) lines.Add(value);
                else if (lines[index].Substring(lines[index].IndexOf('=') + 1).Trim() != Json.Str(item.Value, "")) lines[index] = value;
            }
            if (original == string.Join("\n", lines.ToArray())) return;
            Paths.Ensure(Path.GetDirectoryName(file));
            File.WriteAllLines(file, lines.ToArray());
        }
        public static List<GraphicsPreset> Presets()
        {
            List<GraphicsPreset> presets = new List<GraphicsPreset>();

            GraphicsPreset potato = new GraphicsPreset();
            potato.Id = "potato";
            potato.Label = "Performance (1080p)";
            potato.Width = 1920; potato.Height = 1080; potato.RenderScale = 67;
            potato.ShadowQuality = "Low"; potato.ReflectionQuality = "Off"; potato.LightingQuality = "Low";
            potato.RayTracing = false; potato.Upscaler = "fsr"; potato.FrameGen = "off"; potato.TargetFps = 30;
            potato.Notes = "Para GPUs de 4-6 GB de VRAM. Mantém o jogo estável acima de 30 FPS.";
            presets.Add(potato);

            GraphicsPreset performance = new GraphicsPreset();
            performance.Id = "performance";
            performance.Label = "Performance (1080p nativo)";
            performance.Width = 1920; performance.Height = 1080; performance.RenderScale = 100;
            performance.ShadowQuality = "Low"; performance.ReflectionQuality = "Off"; performance.LightingQuality = "Normal";
            performance.RayTracing = false; performance.Upscaler = "fsr"; performance.FrameGen = "off"; performance.TargetFps = 60;
            performance.Notes = "1080p com FSR em modo Balanced. Ponto de partida seguro para RTX 3060 / RX 6700.";
            presets.Add(performance);

            GraphicsPreset balanced = new GraphicsPreset();
            balanced.Id = "balanced";
            balanced.Label = "Balanced (1440p)";
            balanced.Width = 2560; balanced.Height = 1440; balanced.RenderScale = 80;
            balanced.ShadowQuality = "Normal"; balanced.ReflectionQuality = "Off"; balanced.LightingQuality = "Normal";
            balanced.RayTracing = false; balanced.Upscaler = "fsr"; balanced.FrameGen = "off"; balanced.TargetFps = 60;
            balanced.Notes = "1440p com escala interna reduzida. Recomendado para 8-12 GB de VRAM.";
            presets.Add(balanced);

            GraphicsPreset high = new GraphicsPreset();
            high.Id = "high";
            high.Label = "Alta Qualidade (1440p nativo)";
            high.Width = 2560; high.Height = 1440; high.RenderScale = 100;
            high.ShadowQuality = "High"; high.ReflectionQuality = "Normal"; high.LightingQuality = "High";
            high.RayTracing = false; high.Upscaler = "off"; high.FrameGen = "off"; high.TargetFps = 60;
            high.Notes = "Sombras e reflexos altos, 1440p nativo. Para 12 GB+ de VRAM.";
            presets.Add(high);

            GraphicsPreset ultra = new GraphicsPreset();
            ultra.Id = "ultra";
            ultra.Label = "4K Nativo";
            ultra.Width = 3840; ultra.Height = 2160; ultra.RenderScale = 100;
            ultra.ShadowQuality = "Very High"; ultra.ReflectionQuality = "High"; ultra.LightingQuality = "Very High";
            ultra.RayTracing = true; ultra.Upscaler = "off"; ultra.FrameGen = "off"; ultra.TargetFps = 60;
            ultra.Notes = "Qualidade máxima com ray tracing. Exige 16 GB de VRAM e CPU de 8 núcleos.";
            presets.Add(ultra);

            GraphicsPreset rt = new GraphicsPreset();
            rt.Id = "rt";
            rt.Label = "Ray Tracing (1440p + DLSS)";
            rt.Width = 2560; rt.Height = 1440; rt.RenderScale = 75;
            rt.ShadowQuality = "High"; rt.ReflectionQuality = "High"; rt.LightingQuality = "High";
            rt.RayTracing = true; rt.Upscaler = "dlss"; rt.FrameGen = "dlss"; rt.TargetFps = 60;
            rt.Notes = "RT ligado com DLSS e frame generation. Requer GPU NVIDIA RTX.";
            presets.Add(rt);

            return presets;
        }

        public static GraphicsPreset ById(string id)
        {
            foreach (GraphicsPreset preset in Presets())
            {
                if (preset.Id == id) return preset;
            }
            return null;
        }

        public static GraphicsPreset Suggest(Dictionary<string, object> hardware)
        {
            long vram = Json.Int(Json.PathGetRaw(hardware, "gpu.vramMb"), 0);
            string vendor = Json.Str(Json.PathGetRaw(hardware, "gpu.vendor"), "unknown");
            string tier = Json.Str(Json.Opt(hardware, "tier"), "medium");

            if (tier == "high")
                return vendor == "nvidia" ? ById("rt") : ById("high");
            if (tier == "medium")
                return vram >= 9000 ? ById("balanced") : ById("performance");
            return ById("potato");
        }

        /// <summary>Locates a game settings file for the given build.</summary>
        public static string FindSettingsFile(string buildId)
        {
            List<string> candidates = new List<string>();

            if (!string.IsNullOrEmpty(buildId))
            {
                string buildDir = Path.Combine(Paths.Builds, buildId);
                if (Directory.Exists(buildDir))
                {
                    candidates.Add(Path.Combine(buildDir, "settings.xml"));
                    candidates.Add(Path.Combine(buildDir, "settings.ini"));
                    candidates.Add(Path.Combine(buildDir, "config.xml"));
                    candidates.Add(Path.Combine(buildDir, "ViceCity.xml"));
                }
            }

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            candidates.Add(Path.Combine(home, @"Documents\Rockstar Games\GTA VI\settings.xml"));
            candidates.Add(Path.Combine(home, @"Documents\Rockstar Games\GTA VI\Settings.xml"));
            candidates.Add(Path.Combine(home, @"Documents\Rockstar Games\GTA VI\settings.ini"));

            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        public static Dictionary<string, object> Apply(string presetId, string buildId)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;

            GraphicsPreset preset = ById(presetId);
            if (preset == null)
            {
                result["error"] = "Preset desconhecido.";
                return result;
            }

            if (buildId == "clancy" || buildId == "kaique" || buildId == "larpcity" ||
                (string.IsNullOrEmpty(buildId) && File.Exists(Path.Combine(Workspace.BuildFolder("clancy"), "bin", "clancy.exe"))))
            {
                string mode = preset.RenderScale >= 100 ? "native" : preset.RenderScale >= 65 ? "quality" : preset.RenderScale >= 55 ? "balanced" : "performance";
                return Builds.ClancyConfig("graphics", new Dictionary<string, object>
                {
                    { "resolution", preset.Width + "x" + preset.Height },
                    { "frame_rate", preset.TargetFps.ToString(CultureInfo.InvariantCulture) },
                    { "upscaler", preset.Upscaler == "off" ? "taa" : preset.Upscaler },
                    { "upscaler_mode", mode },
                    { "frame_generation", preset.FrameGen == "off" ? "off" : "on" }
                });
            }
            string target = FindSettingsFile(buildId);
            if (target == null)
            {
                result["error"] = "Arquivo de configurações do jogo não encontrado. Selecione um build instalado ou configure o caminho manualmente.";
                result["preset"] = preset.ToDict();
                return result;
            }

            try
            {
                if (target.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                {
                    XmlDocument doc = new XmlDocument();
                    doc.Load(target);
                    SetXmlValue(doc, new string[] { "VideoCard", "videoCard" }, preset.RayTracing ? "on" : "off");
                    SetXmlValue(doc, new string[] { "ResolutionWidth", "width" }, preset.Width);
                    SetXmlValue(doc, new string[] { "ResolutionHeight", "height" }, preset.Height);
                    SetXmlValue(doc, new string[] { "sg.ShadowQuality", "ShadowQuality", "shadowQuality" }, preset.ShadowQuality);
                    SetXmlValue(doc, new string[] { "sg.ReflectionQuality", "ReflectionQuality", "reflectionQuality" }, preset.ReflectionQuality);
                    SetXmlValue(doc, new string[] { "sg.LightingQuality", "LightingQuality", "lightingQuality" }, preset.LightingQuality);
                    SetXmlValue(doc, new string[] { "sg.QualityPreset", "QualityPreset", "qualityPreset" }, preset.Label);
                    SetXmlValue(doc, new string[] { "sg.RenderScale", "RenderScale", "renderScale" }, preset.RenderScale);
                    SetXmlValue(doc, new string[] { "sg.HardwareScalingLevel", "HardwareScalingLevel" },
                        Math.Max(0, 100 - preset.RenderScale));
                    doc.Save(target);
                }
                else
                {
                    File.WriteAllText(target, PresetIni(preset));
                }

                Config.Set("graphics.preset", preset.Id);
                Config.Set("graphics.lastApplied", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));

                result["ok"] = true;
                result["file"] = target;
                result["preset"] = preset.ToDict();
                result["message"] = "Preset aplicado em " + Path.GetFileName(target) + ".";
            }
            catch (Exception ex)
            {
                result["error"] = ex.Message;
            }
            return result;
        }

        private static void SetXmlValue(XmlDocument doc, string[] names, object value)
        {
            foreach (string name in names)
            {
                XmlNode node = doc.SelectSingleNode("//*[local-name()='" + name + "']");
                if (node == null) node = doc.SelectSingleNode("//" + name);
                if (node != null)
                {
                    node.InnerText = Convert.ToString(value, CultureInfo.InvariantCulture);
                    return;
                }
            }
        }

        private static string PresetIni(GraphicsPreset preset)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Vice Launch - preset de graficos");
            sb.AppendLine("ResolutionWidth=" + preset.Width);
            sb.AppendLine("ResolutionHeight=" + preset.Height);
            sb.AppendLine("RenderScale=" + preset.RenderScale);
            sb.AppendLine("ShadowQuality=" + preset.ShadowQuality);
            sb.AppendLine("ReflectionQuality=" + preset.ReflectionQuality);
            sb.AppendLine("LightingQuality=" + preset.LightingQuality);
            sb.AppendLine("RayTracing=" + (preset.RayTracing ? "on" : "off"));
            sb.AppendLine("Upscaler=" + preset.Upscaler);
            sb.AppendLine("FrameGeneration=" + preset.FrameGen);
            sb.AppendLine("TargetFPS=" + preset.TargetFps);
            sb.AppendLine("QualityPreset=" + preset.Label);
            return sb.ToString();
        }
    }

    public static class Binds
    {
        public class Action
        {
            public string Id;
            public string Label;
            public string Context;
            public string Keyboard;
            public string Mouse;
            public string Gamepad;
        }

        public static List<Action> Defaults()
        {
            List<Action> actions = new List<Action>();
            actions.Add(new Action { Id = "move", Label = "Mover", Context = "onfoot", Keyboard = "W A S D", Mouse = "", Gamepad = "Left Stick" });
            actions.Add(new Action { Id = "look", Label = "Olhar", Context = "onfoot", Keyboard = "", Mouse = "Mouse", Gamepad = "Right Stick" });
            actions.Add(new Action { Id = "aim", Label = "Mirar / Interagir", Context = "onfoot", Keyboard = "", Mouse = "Right Button", Gamepad = "L2" });
            actions.Add(new Action { Id = "shoot", Label = "Atirar", Context = "onfoot", Keyboard = "", Mouse = "Left Button", Gamepad = "R2" });
            actions.Add(new Action { Id = "jump", Label = "Pular / Escalar", Context = "onfoot", Keyboard = "Space", Mouse = "", Gamepad = "A" });
            actions.Add(new Action { Id = "melee", Label = "Corpo a corpo", Context = "onfoot", Keyboard = "F", Mouse = "", Gamepad = "B" });
            actions.Add(new Action { Id = "run", Label = "Correr", Context = "onfoot", Keyboard = "Shift", Mouse = "", Gamepad = "Left Stick (clique)" });
            actions.Add(new Action { Id = "crouch", Label = "Agachar", Context = "onfoot", Keyboard = "C", Mouse = "", Gamepad = "Right Stick (clique)" });
            actions.Add(new Action { Id = "cover", Label = "Cobertura", Context = "onfoot", Keyboard = "Q", Mouse = "", Gamepad = "R1" });
            actions.Add(new Action { Id = "lookbehind", Label = "Olhar para tras", Context = "onfoot", Keyboard = "R", Mouse = "", Gamepad = "R3" });
            actions.Add(new Action { Id = "map", Label = "Mapa", Context = "onfoot", Keyboard = "M", Mouse = "", Gamepad = "Back" });
            actions.Add(new Action { Id = "cellphone", Label = "Celular", Context = "onfoot", Keyboard = "T", Mouse = "", Gamepad = "D-pad Up" });
            actions.Add(new Action { Id = "radio", Label = "Radio", Context = "onfoot", Keyboard = "B", Mouse = "", Gamepad = "D-pad Down" });
            actions.Add(new Action { Id = "objective", Label = "Objetivo / Minimapa", Context = "onfoot", Keyboard = "N", Mouse = "", Gamepad = "D-pad Right" });
            actions.Add(new Action { Id = "detonate", Label = "Detonar explosivos", Context = "onfoot", Keyboard = "H", Mouse = "", Gamepad = "D-pad Left" });
            actions.Add(new Action { Id = "pause", Label = "Pausar", Context = "global", Keyboard = "Esc", Mouse = "", Gamepad = "Start" });
            actions.Add(new Action { Id = "enter_vehicle", Label = "Entrar no veiculo", Context = "onfoot", Keyboard = "E", Mouse = "", Gamepad = "A" });
            actions.Add(new Action { Id = "vehicle_accel", Label = "Acelerar", Context = "vehicle", Keyboard = "W", Mouse = "", Gamepad = "R2" });
            actions.Add(new Action { Id = "vehicle_brake", Label = "Frear / Re", Context = "vehicle", Keyboard = "S", Mouse = "", Gamepad = "L2" });
            actions.Add(new Action { Id = "vehicle_steer", Label = "Dirigir", Context = "vehicle", Keyboard = "A D", Mouse = "", Gamepad = "Left Stick" });
            actions.Add(new Action { Id = "vehicle_horn", Label = "Buzina", Context = "vehicle", Keyboard = "H", Mouse = "", Gamepad = "D-pad Up" });
            actions.Add(new Action { Id = "camera", Label = "Camera", Context = "global", Keyboard = "V", Mouse = "", Gamepad = "R3" });
            return actions;
        }

        public static List<Action> Load()
        {
            List<Action> actions = Defaults();
            try
            {
                string path = Path.Combine(Paths.State, "binds.json");
                if (!File.Exists(path)) return actions;
                foreach (Dictionary<string, object> saved in Json.List(Json.Parse(File.ReadAllText(path))))
                {
                    string id = Json.Str(Json.Opt(saved, "id"), "");
                    foreach (Action action in actions)
                    {
                        if (action.Id != id) continue;
                        if (saved.ContainsKey("keyboard")) action.Keyboard = Json.Str(Json.Opt(saved, "keyboard"), action.Keyboard);
                        if (saved.ContainsKey("mouse")) action.Mouse = Json.Str(Json.Opt(saved, "mouse"), action.Mouse);
                        if (saved.ContainsKey("gamepad")) action.Gamepad = Json.Str(Json.Opt(saved, "gamepad"), action.Gamepad);
                    }
                }
            }
            catch (Exception ex) { Log.Write("binds.load", ex.Message); }
            return actions;
        }

        public static List<Dictionary<string, object>> Save(List<Dictionary<string, object>> bindings)
        {
            try
            {
                Paths.Ensure(Paths.State);
                File.WriteAllText(Path.Combine(Paths.State, "binds.json"), Json.Serialize(bindings));
            }
            catch (Exception ex) { Log.Write("binds.save", ex.Message); }
            return Load().ConvertAll(delegate (Action a)
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["id"] = a.Id;
                d["label"] = a.Label;
                d["context"] = a.Context;
                d["keyboard"] = a.Keyboard;
                d["mouse"] = a.Mouse;
                d["gamepad"] = a.Gamepad;
                return d;
            });
        }

        /// <summary>Exports the scheme to a bindings file inside the selected build.</summary>
        public static Dictionary<string, object> Export(string buildId)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;
            try
            {
                string dir = string.IsNullOrEmpty(buildId) ? Paths.State : Path.Combine(Paths.Builds, buildId);
                if (!Directory.Exists(dir)) dir = Paths.State;
                string path = Path.Combine(dir, "haru-launcher-binds.ini");

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("; Vice Launch - esquema de controles");
                foreach (Action action in Load())
                {
                    sb.AppendLine();
                    sb.AppendLine("[" + action.Id + "]");
                    sb.AppendLine("label=" + action.Label);
                    sb.AppendLine("context=" + action.Context);
                    sb.AppendLine("keyboard=" + action.Keyboard);
                    sb.AppendLine("mouse=" + action.Mouse);
                    sb.AppendLine("gamepad=" + action.Gamepad);
                }
                File.WriteAllText(path, sb.ToString());
                result["ok"] = true;
                result["file"] = path;
                result["message"] = "Esquema exportado.";
            }
            catch (Exception ex)
            {
                result["error"] = ex.Message;
            }
            return result;
        }

        /// <summary>Esquemas de teclas importados de outros launchers (INI preservados).</summary>
        public static List<Dictionary<string, object>> ImportedSchemes()
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            List<string> files = new List<string>();

            string bindsDir = Path.Combine(Workspace.ConfigRoot, "binds");
            if (Directory.Exists(bindsDir))
            {
                foreach (string file in Directory.GetFiles(bindsDir, "*.ini")) files.Add(file);
                foreach (string file in Directory.GetFiles(bindsDir, "*.txt")) files.Add(file);
            }
            try
            {
                foreach (string dir in Directory.GetDirectories(Paths.Builds))
                {
                    string profile = Path.Combine(dir, "profile");
                    if (!Directory.Exists(profile)) continue;
                    foreach (string file in Directory.GetFiles(profile, "*.ini")) files.Add(file);
                }
            }
            catch { }

            foreach (string file in files)
            {
                string content = "";
                try
                {
                    content = File.ReadAllText(file);
                    if (content.Length > 40000) content = content.Substring(0, 40000) + "\n... (cortado)";
                }
                catch (Exception ex) { content = "erro ao ler: " + ex.Message; }

                Dictionary<string, object> entry = new Dictionary<string, object>();
                entry["name"] = Path.GetFileName(file);
                entry["path"] = file;
                entry["origin"] = file.Contains(Path.Combine(Workspace.ConfigRoot, "binds")) ? "Haru Launcher" : Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(file)));
                entry["content"] = content;
                list.Add(entry);
            }
            return list;
        }

        public static Dictionary<string, object> AsDict()
        {
            List<Action> actions = Load();
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["actions"] = actions.ConvertAll(delegate (Action a)
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["id"] = a.Id;
                d["label"] = a.Label;
                d["context"] = a.Context;
                d["keyboard"] = a.Keyboard;
                d["mouse"] = a.Mouse;
                d["gamepad"] = a.Gamepad;
                return d;
            });
            result["contexts"] = new string[] { "onfoot", "vehicle", "global" };
            return result;
        }
    }
}
