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
        Environment.SetEnvironmentVariable("LARP_HARU_VODKA", "0");
        Check(Builds.Installed().Count == 1 && (string)Builds.Installed()[0]["id"] == "clancy", "official catalog");
    }
}
