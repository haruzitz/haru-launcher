using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace HaruLauncher {
 internal static class TrueKeys {
    static readonly object gate = new object();
    const string dllHash = "EE6D42E0CE77F9414AA3FD6532E140CAEC485CFDD037651D2C06DC986CC23A84";
    const string originalHash = "431BDD2E26C0C8214FD7601140EB9FE6D8A249F5000539453A9A9B6A0B7C0EE8";
    internal static string Hash(string path) {
        if (!File.Exists(path)) return "";
        using(var f=File.OpenRead(path)) using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
    }
    static string Known(string hash){
        if(hash==dllHash)return "0.4.0";
        if(hash=="48DE8E8E495A4582EAB8F9FDD26D21CF309BC91295E50438684D76BF769128C2")return "0.4.1";
        if(hash.Length!=64)return "";
        string v=Convert.ToString(Config.Get("truekeys."+hash,""));
        return Regex.IsMatch(v,@"^\d+\.\d+\.\d+$")?v:"";
    }
    internal static bool UninstallIfManaged(){
        lock(gate){
            string dir=Builds.GameFolder();
            if(string.IsNullOrEmpty(dir)||!File.Exists(Path.Combine(dir,"game_scarlett_master.exe")))return false;
            string loader=Path.Combine(dir,"amd_fidelityfx_loader_xbox.dll");
            string backup=Path.Combine(dir,"amd_fidelityfx_loader_xbox_original.dll");
            string ini=Path.Combine(dir,"truekeys.ini");
            string gfx=Path.Combine(dir,"input_icons_truekeys.gfx");
            if(Hash(backup)!=originalHash)return false;
            bool isManaged=Known(Hash(loader))!=""||(File.Exists(ini)&&File.Exists(gfx));
            if(!isManaged)return false;
            Builds.RequireGameClosed();
            if(File.Exists(ini)){
                string bkpDir=Paths.Ensure(Path.Combine(Paths.Backups,"essentials"));
                File.Copy(ini,Path.Combine(bkpDir,"retired-truekeys-"+DateTime.UtcNow.ToString("yyyyMMddHHmmss")+".ini"),true);
                File.Delete(ini);
            }
            if(File.Exists(gfx))File.Delete(gfx);
            File.Copy(backup,loader,true);
            File.Delete(backup);
            return true;
        }
    }
    internal static string InstalledVersion(){
        string dir=Builds.GameFolder();
        if(!Path.IsPathRooted(dir)||!File.Exists(Path.Combine(dir,"truekeys.ini"))||
           !File.Exists(Path.Combine(dir,"input_icons_truekeys.gfx"))||
           Hash(Path.Combine(dir,"amd_fidelityfx_loader_xbox_original.dll"))!=originalHash)return "";
        return Known(Hash(Path.Combine(dir,"amd_fidelityfx_loader_xbox.dll")));
    }
    internal static void ApplyPackage(Essentials.Package package){
        lock(gate){
            string dir=Builds.GameFolder();
            if(!Path.IsPathRooted(dir)||!File.Exists(Path.Combine(dir,"game_scarlett_master.exe")))throw new IOException("GTA VI · Select the game folder / Selecione a pasta do jogo.");
            if(InstalledVersion()==""&&(Hash(Path.Combine(dir,"amd_fidelityfx_loader_xbox.dll"))!=originalHash||File.Exists(Path.Combine(dir,"amd_fidelityfx_loader_xbox_original.dll"))))throw new IOException("TrueKeys: unexpected loader / DLL desconhecida");
            string ini=Path.Combine(dir,"truekeys.ini");
            if(File.Exists(ini))File.Copy(ini,Path.Combine(Paths.Ensure(Path.Combine(Paths.Backups,"essentials")),"truekeys-"+Guid.NewGuid().ToString("N")+".ini"));
            Install(dir,package);
        }
    }
    static void Install(string dir,Essentials.Package package) {
        Builds.RequireGameClosed();
        var tmp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"HaruTK-"+Guid.NewGuid().ToString("N")));
        try {
            string zip=Path.Combine(tmp.FullName,"tk.zip");
            File.Copy(package.Download(),zip);
            if(Hash(zip)!=package.Digest) throw new IOException("TrueKeys SHA-256 mismatch");
            ZipFile.ExtractToDirectory(zip,tmp.FullName);
            string tag=package.Version;
            string folder=Path.Combine(tmp.FullName,"truekeys-"+tag);
            string expected=Hash(Path.Combine(folder,"truekeys.dll"));
            if(expected=="")throw new IOException("Missing truekeys.dll");
            var start=new ProcessStartInfo(Path.Combine(folder,"truekeys-installer.exe"),"--install \""+dir.TrimEnd('\\')+"\""){
                WorkingDirectory=folder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true
            };
            Builds.RequireGameClosed();
            using(var p=Process.Start(start)){
                string error=p.StandardError.ReadToEnd();
                p.WaitForExit();
                if(p.ExitCode!=0) throw new IOException("TrueKeys: "+error);
            }
            if(Hash(Path.Combine(dir,"amd_fidelityfx_loader_xbox.dll"))!=expected)throw new IOException("TrueKeys: verification failed.");
            if(Known(expected)=="")Config.Set("truekeys."+expected,tag);
        } finally { tmp.Delete(true); }
    }
    static string Read(string path) {
        if(new FileInfo(path).Length>1048576) throw new IOException("File too large");
        return File.ReadAllText(path,new UTF8Encoding(false,true));
    }
    static void Replace(string file,string version,string content) {
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllText(tmp,content,new UTF8Encoding(false));
            if(Hash(file)!=version) throw new IOException("File changed. Reload before saving.");
            string backup=file+".haru.bak";
            if(file.EndsWith(".xml",StringComparison.OrdinalIgnoreCase)){
                Paths.Ensure(Paths.Backups);
                backup=Path.Combine(Paths.Backups,"game-settings.xml.bak");
            }
            File.Replace(tmp,file,backup);
        } finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }
    static string Arg(Map body,string key) { return body==null?"":Json.Str(Json.Opt(body,key),""); }
    public static Map Handle(Map body,bool graphics) {
        lock(gate) try {
            if(graphics) return Video(body);
            string dir=Builds.GameFolder();
            if(!Path.IsPathRooted(dir)||!File.Exists(Path.Combine(dir,"game_scarlett_master.exe"))) return new Map{{"status","missing"}};
            string ini=Path.Combine(dir,"truekeys.ini"), loader=Path.Combine(dir,"amd_fidelityfx_loader_xbox.dll");
            string backup=Path.Combine(dir,"amd_fidelityfx_loader_xbox_original.dll");
            if(Arg(body,"action")=="install"){
                if(Hash(loader)!=originalHash || File.Exists(backup)) throw new IOException("Unexpected loader or existing backup");
                Install(dir,Essentials.trueKeysPkg);
            }
            string hash=Hash(loader);
            if(Known(hash)==""||Hash(backup)!=originalHash||!File.Exists(ini)||!File.Exists(Path.Combine(dir,"input_icons_truekeys.gfx")))
                return new Map{{"status",hash==originalHash&&!File.Exists(backup)?"install":"unknown"}};
            string version=Hash(ini), raw=Read(ini);
            if(Arg(body,"action")=="edit"){
                string key=Arg(body,"key"), value=Arg(body,"value");
                if(version!=Arg(body,"version")) return new Map{{"status","conflict"}};
                if(!Regex.IsMatch(key,@"\A@?[A-Za-z0-9_.]{1,64}\z")||!Regex.IsMatch(value,@"\A[ A-Za-z0-9_@.,:+*()/-]{0,4096}\z")) throw new IOException("Invalid binding");
                var lines=raw.Split('\n');
                int i=int.Parse(Arg(body,"line"));
                for(int n=i-1;n>=0;n--){
                    if(!lines[n].TrimStart().StartsWith("[")) continue;
                    if(Regex.IsMatch(lines[n],@"^\s*\[\s*native\s*\]",RegexOptions.IgnoreCase)) Builds.RequireGameClosed();
                    break;
                }
                var m=Regex.Match(lines[i],@"^([ \t]*)@?[\w.]+([ \t]*=[ \t]*)[^#\r]*?([ \t]*(?:#[^\r]*)?\r?)\z");
                if(!m.Success) throw new IOException("Invalid row");
                lines[i]=m.Groups[1].Value+key+m.Groups[2].Value+value+m.Groups[3].Value;
                raw=string.Join("\n",lines);
                Replace(ini,version,raw);
                version=Hash(ini);
            }
            return new Map{{"status","ready"},{"release",Known(hash)},{"version",version},{"raw",raw}};
        } catch(Exception e){return new Map{{"status","error"},{"error",e.Message}};}
    }
    static Map Video(Map body) {
        var candidates=new List<string>();
        if(Directory.Exists(Paths.Builds)) foreach(string folder in Directory.GetDirectories(Paths.Builds))
            candidates.Add(Path.Combine(folder,"data","7952987A"));
        candidates.Add(Path.Combine(Paths.Saves,"shared","7952987A"));
        string path="";
        foreach(string root in candidates){
            string v=Path.Combine(root,"storage","settings","settings.xml");
            if(File.Exists(v)&&(path==""||File.GetLastWriteTimeUtc(v)>File.GetLastWriteTimeUtc(path))) path=v;
        }
        if(path=="") return new Map{{"status","missing"}};
        string version=Hash(path);
        var doc=new XmlDocument{XmlResolver=null,PreserveWhitespace=true};
        doc.LoadXml(Read(path));
        var values=new Map();
        foreach(string name in new[]{"hdr","hdrIntensity","hdrBlackLevels","hdrFilmicMode","gamma","anisotropicFiltering","desiredFPS","fsrQuality","graphicsQualityPreset"}){
            var attr=doc.SelectSingleNode("/rage__fwSystemSettingsCollection/graphics/"+name+"/@value");
            if(attr!=null) values[name]=attr.Value;
        }
        if(body!=null){
            Builds.RequireGameClosed();
            if(Arg(body,"version")!=version) return new Map{{"status","conflict"}};
            string key=Arg(body,"key"), val=Arg(body,"value");
            var rules=new Dictionary<string,string>{
                {"hdr","true|false"},{"hdrFilmicMode","true|false"},{"hdrIntensity","[0-9]{1,2}|100"},
                {"hdrBlackLevels","[0-9]{1,2}|100"},{"gamma","[0-9]|[12][0-9]|30"},{"desiredFPS","30|60"}};
            if(!values.ContainsKey(key)||!rules.ContainsKey(key)||!Regex.IsMatch(val,@"\A(?:"+rules[key]+@")\z"))
                throw new IOException("Invalid setting");
            doc.SelectSingleNode("/rage__fwSystemSettingsCollection/graphics/"+key+"/@value").Value=val;
            Replace(path,version,doc.OuterXml);
            return Video(null);
        }
        return new Map{{"status","ready"},{"version",version},{"values",values}};
    }
 }
}
