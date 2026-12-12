using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using HaruLauncher;
using Map = System.Collections.Generic.Dictionary<string,object>;

class ProfileTests
{
    const string Id = "vodka-custom";

    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static void Touch(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, "");
    }

    static void Profile(string exe, string gpu, int mb, string upscaler, string mips, bool int8)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false };
        var env = psi.EnvironmentVariables;
        env["LARP_DLSS_INT8"] = env["LARP_DLSS_INT8_DIR"] = env["LARP_DLSS_INT8_FG"] = "stale";
        typeof(Builds).GetMethod("ConfigureVodka", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { psi, new Map { { "gpu", new Map { { "name", gpu }, { "vramMb", mb } } } } });
        Check(env["LARP_UPSCALER"] == upscaler && env["LARP_KEPT_MIPS_MB"] == mips, gpu + " GPU settings");
        Check(env["LARP_DLSS_INT8"] == (int8 ? "auto-int8" : null) &&
              env["LARP_DLSS_INT8_FG"] == (int8 ? "0" : null) &&
              env["LARP_DLSS_INT8_DIR"] == (int8 ? Path.Combine(Path.GetDirectoryName(exe), "dlss-int8") : null), "INT8");
        Check(env["LARP_XESS_FG"] == "2" && env["LARP_FRAME_GENERATOR"] == "xess" && env["LARP_FRAME_GENERATION"] == "2x", "FG");
        Check(env["LARP_PROMPTS"] == "xbox" && File.Exists(env["LARP_MNK_BINDINGS"]), "input");
        Check(env["LARP_PRELOAD_NO_DEPTH"] == "auto" && env["LARP_HIDE_PIPELINE_BANNER"] == "1" && env["LARP_VRS"] == "1", "preload/VRS");
        Check(env["LARP_DATA_DIR"] == Path.Combine(Paths.Builds, Id, "data") &&
              env["LARP_CACHE_DIR"] == Path.Combine(Paths.Builds, Id, "cache"), "private profile");
        Console.WriteLine("{0}: {1} MiB, {2}, XeSS FG x2, INT8={3}, mips={4}", gpu, mb, upscaler, int8, mips);
    }

    static Map Native(Map change)
    {
        return (Map)typeof(Builds).Assembly.GetType("HaruLauncher.Essentials")
            .GetMethod("Native", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { Id, change });
    }

    static void NativeSettings()
    {
        Environment.SetEnvironmentVariable("LARP_HARU_F10", null);
        string ini = Path.Combine(Paths.Builds, Id, "data", "7952987A", "settings.ini");
        Touch(ini);
        File.WriteAllText(ini, "[picture]\ndraw_scale = 50%\ndraw_scale = 80% ; F10\nupscaler_mode = ultra quality\n[untested]\nvrs_enabled = on\n");
        var data = Native(null);
        var state = (Map)data["state"];
        Check((string)state["edition"] == "f10" && (string)state["reason"] == "", "F10 unavailable without ASI");
        var rows = (System.Collections.Generic.List<Map>)data["rows"];
        var draw = rows.Find(row => (string)row["key"] == "draw_scale");
        Check(rows.Count == 109 && (string)draw["value"] == "80%" && (bool)draw["available"], "native schema");
        Check(((Map)rows.Find(r => (string)r["key"] == "upscaler_mode")["options"]).ContainsKey("ultra quality"), "spaced choice");
        var change = new Map { { "file", "settings" }, { "key", "draw_scale" }, { "hash", draw["hash"] }, { "value", "99%" } };
        Check(Native(change).ContainsKey("error"), "invalid value");
        change["value"] = "70%";
        Check((bool)Native(change)["ok"] && File.ReadAllText(ini).Contains("draw_scale = 70% ; F10"), "save");
        Check(Native(change).ContainsKey("error"), "stale hash");
        change["hash"] = ((System.Collections.Generic.List<Map>)Native(null)["rows"])[0]["hash"];
        change["key"] = "motion_blur";
        change["value"] = "off";
        Check(Native(change).ContainsKey("error"), "missing key");
        Environment.SetEnvironmentVariable("LARP_HARU_F10", "0");
        Check(((System.Collections.Generic.List<Map>)Native(null)["rows"]).Count == 0, "F10 opt-out");
        Console.WriteLine("F10: 109 settings, no ASI, valid edit, rejected invalid/missing/stale writes");
    }

    static int Main()
    {
        try { Run(); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    static void Run()
    {
        Check(Paths.Root.StartsWith(Path.Combine(Path.GetTempPath(), "Haru test "), StringComparison.OrdinalIgnoreCase), "isolated fixture");
        string bin = Path.Combine(Paths.Root, "External build");
        string exe = Path.Combine(bin, "vodka-custom.exe");
        Touch(exe);
        Touch(Path.Combine(bin, "bindings.ini"));
        Touch(Path.Combine(Paths.Builds, "clancy", "bin", "clancy.exe"));
        Environment.SetEnvironmentVariable("LARP_HARU_AUTO", null);
        Environment.SetEnvironmentVariable("LARP_HARU_VODKA", exe);
        var list = Builds.Installed();
        Check(list.Count == 2 && list.Exists(b => (string)b["id"] == Id && (string)b["exe"] == exe), "external build missing");
        Check(!Json.Bool(Builds.Uninstall(Id, true)["ok"], false) && File.Exists(exe), "protected build");
        Check(!Json.Bool(Builds.Launch(Id, false, "")["ok"], false), "missing title");
        Profile(exe, "NVIDIA GeForce RTX 3060", 12288, "dlss", "2560", false);
        Touch(Path.Combine(bin, "dlss-int8", "dlssg_sm86.dll"));
        Profile(exe, "NVIDIA GeForce RTX 3060", 12288, "dlss", "2560", true);
        Profile(exe, "AMD Radeon RX 7600", 8192, "fsr", "1024", false);
        var hw = Hardware.Report();
        Console.WriteLine("Hardware: {0} / {1} MiB", Json.PathGetRaw(hw, "gpu.name"), Json.PathGetRaw(hw, "gpu.vramMb"));
        NativeSettings();
        Environment.SetEnvironmentVariable("LARP_HARU_VODKA", "0");
        Check(Builds.Installed().Count == 1 && (string)Builds.Installed()[0]["id"] == "clancy", "official catalog");
    }
}
