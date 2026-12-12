using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace HaruLauncher {
internal static class Essentials {
    internal class Package {
        public string Id, Repo, Version, Name, Url, Digest;
        public Package(string id,string repo,string version,string name,string digest) {
            Id=id; Repo=repo; Version=version; Name=name; Digest=digest;
            Url=(id=="native"?"https://git.gtahub.st/":"https://github.com/")+repo+"/releases/download/"+(id=="native"?"release3":"v"+version)+"/"+name;
        }
        public string Download() {
            string file=Path.Combine(Paths.Ensure(Paths.Cache),Name);
            if(Digest!="" && TrueKeys.Hash(file)==Digest) return file;
            string temp=file+"."+Guid.NewGuid().ToString("N");
            try {
                Net.EnsureTls();
                using(var client=new WebClient()){
                    client.Headers["User-Agent"]="HaruLauncher";
                    client.DownloadFile(Url,temp);
                }
                if(Digest!="" && TrueKeys.Hash(temp)!=Digest) throw new IOException("SHA-256: "+Name);
                if(File.Exists(file)) File.Replace(temp,file,null); else File.Move(temp,file);
                return file;
            } finally { if(File.Exists(temp))File.Delete(temp); }
        }
    }
    internal static readonly Package[] baseline={
        new Package("keys","FiveNine/truekeys","0.4.1","truekeys-0.4.1-windows.zip","35CD3A0456836B48788AD5BF694110161495C8B5A0F8CA1799CE5328D5F4CFDD"),
        new Package("hook","modpapi/scripthook-vi","0.5.0","scripthook-vi-0.5.0-runner.zip","AA51036E2777E8A7872F68914FDCFED86E26086E07459AEE1349712C1C5E515C"),
        new Package("native","rdtg/native-settings","0.2.1","NativeSettings-scripthookvi-v0.2.1.zip","AB5B996A1862FAB4D19498D18BFB8ECAC3A1DF312639488FC6C46150717353E1"),
        new Package("icons","thyaguster/gta-vi-controller-icons-mod","0.8.11","GTA-VI-Controller-Icons-v0.8.11-Windows-x64.zip","1940C962394049ECB85EE4CD7A93441E8BB074BD4A9D94F40CF64127F6FD2598")
    };
    static readonly string[] styles={"Keyboard","Xbox","PlayStation"};
    static string Field(Map m,string key){return m==null?"":Json.Str(Json.Opt(m,key),"");}
    static readonly object gate=new object();
    static Dictionary<string,Package> latest=new Dictionary<string,Package>();
    static List<Map> catalog=new List<Map>();
    static bool checking;
    static DateTime checkedAt=DateTime.MinValue;
    static int failed;
    static Package Find(Package p){
        var info=p.Id=="native"?Json.Obj(Json.Parse(Net.Get("https://git.gtahub.st/api/v1/repos/rdtg/native-settings/releases/latest",15000))):Mods.LatestRelease(p.Repo,true);
        string pattern="^"+Regex.Escape(p.Name).Replace(Regex.Escape(p.Version),@"(\d+\.\d+\.\d+)")+"$";
        foreach(Map asset in Json.List(Json.Opt(info,"assets"))){
            string name=Field(asset,"name");
            var match=Regex.Match(name,pattern);
            if(!match.Success)continue;
            string v=match.Groups[1].Value;
            if(new Version(v)<=new Version(p.Version))return p;
            string digest=Field(asset,"digest").Replace("sha256:","").ToUpperInvariant();
            if(!Regex.IsMatch(digest,"^[A-F0-9]{64}$") && p.Id!="native")continue;
            var result=new Package(p.Id,p.Repo,v,name,digest);
            string url=Field(asset,"browser_download_url");
            if(p.Id=="native"&&Regex.IsMatch(url,@"^https://git\.gtahub\.st/rdtg/native-settings/releases/download/[\w.-]+/"+Regex.Escape(name)+"$"))result.Url=url;
            if(url==result.Url)return result;
        }
        return null;
    }
    internal static void Check(bool force){
        lock(gate){
            if(checking||(!force&&(DateTime.UtcNow-checkedAt).TotalMinutes<30))return;
            checking=true;
        }
        System.Threading.ThreadPool.QueueUserWorkItem(delegate{
            var list=new List<Map>();int errors=0;
            try{
                foreach(var p in baseline)try{
                    var found=Find(p);
                    if(found!=null){lock(gate)latest[p.Id]=found;}else errors++;
                } catch{errors++;}
                foreach(var m in Mods.Installed())try{
                    string repo=Field(m,"repo"), current=Field(m,"version");
                    if(!Regex.IsMatch(repo,@"^[\w.-]+/[\w.-]+$")||current=="")continue;
                    string v=Field(Mods.LatestRelease(repo,true),"tag_name");
                    if(v==""){errors++;continue;}
                    Version oldVer,newVer;
                    if(v!=current&&(!Version.TryParse(v.TrimStart('v'),out newVer)||!Version.TryParse(current.TrimStart('v'),out oldVer)||newVer>oldVer))
                        list.Add(new Map{{"name",Field(m,"name")},{"id",Field(m,"id")},{"targetBuild",Field(m,"targetBuild")},{"version",v}});
                } catch{errors++;}
            }finally{lock(gate){catalog=list;failed=errors;checking=false;checkedAt=DateTime.UtcNow;}}
        });
    }
    static string Bin(string id){
        if(!Regex.IsMatch(id,@"^[a-zA-Z0-9_-][\w.-]*$")) return "";
        string bin=Path.Combine(Paths.Builds,id,"bin");
        if(File.Exists(Path.Combine(bin,id=="clancy"?"clancy.exe":"larp.exe")))return bin;
        return "";
    }
    static string[] Files(string id){
        if(id=="hook")return new[]{"shvi/ScriptHookVI.dll","shvi/shvi_crash.exe","shvi/natives/1794606036.json","xinput1_4.dll"};
        if(id=="native")return new[]{"shvi/plugins/NativeSettings.asi","shvi/plugins/NativeSettings.xml"};
        return new[]{"dxgi.dll","larp-button-icons.ini"};
    }
    static string Marker(string bin){return Path.Combine(bin,"haru-essentials.json");}
    static Map Read(string bin){
        return bin!=""&&File.Exists(Marker(bin))?Json.Obj(Json.Parse(File.ReadAllText(Marker(bin)))):new Map();
    }
    static string Installed(string bin,Map m,string id){
        if(id=="keys")return TrueKeys.InstalledVersion();
        if(bin=="")return "";
        foreach(string name in Files(id)){
            string path=Path.Combine(bin,name);
            if(!File.Exists(path)||!m.ContainsKey(name))return "";
            if(!name.EndsWith(".xml")&&TrueKeys.Hash(path)!=Field(m,name))return "";
        }
        return Field(m,id);
    }
    internal static Map Status(string build){
        Check(false);
        string bin=Bin(build);
        var m=Read(bin);
        var items=new List<Map>();
        foreach(var p in baseline){
            string v=Installed(bin,m,p.Id);
            Package next;
            lock(gate)latest.TryGetValue(p.Id,out next);
            items.Add(new Map{{"id",p.Id},{"version",v},{"supported",bin!=""||p.Id=="keys"},
                {"latest",(next??p).Version},{"update",v!=""&&new Version((next??p).Version)>new Version(v)}});
        }
        lock(gate)return new Map{{"items",items},{"mods",catalog.FindAll(delegate(Map item){var current=Mods.InstalledState(Field(item,"id"));return current!=null&&Field(current,"version")!=Field(item,"version");})},{"checking",checking},{"failed",failed+(AppUpdate.Failed?1:0)},
            {"style",Field(m,"style")},{"auto",Config.Get("essentials.auto",true)},{"app",AppUpdate.Available},{"managed",AppUpdate.Managed}};
    }
    static void Put(string path,byte[] bytes,string backup,List<Action> undo){
        Paths.Ensure(Path.GetDirectoryName(path));
        string old=Path.Combine(backup,undo.Count.ToString()+"-"+Path.GetFileName(path));
        bool exists=File.Exists(path);
        if(exists)File.Copy(path,old);
        undo.Add(delegate{if(exists)File.Copy(old,path,true);else if(File.Exists(path))File.Delete(path);});
        File.WriteAllBytes(path,bytes);
    }
    static void Deploy(string bin,Map m,Package p,string style,string backup,List<Action> undo){
        string[] files=Files(p.Id);
        foreach(string name in files){
            string path=Path.Combine(bin,name);
            if(File.Exists(path)&&(!m.ContainsKey(name)||(!name.EndsWith(".xml")&&TrueKeys.Hash(path)!=Field(m,name))))
                throw new IOException("Manual file / arquivo externo: "+path);
        }
        using(var zip=ZipFile.OpenRead(p.Download())){
            foreach(string name in files){
                string path=Path.Combine(bin,name);
                byte[] bytes=null;
                if(name.EndsWith(".ini"))bytes=Encoding.ASCII.GetBytes("style="+style+"\r\npack=\r\n");
                else {
                    string source=p.Id=="hook"?"runner/"+name:p.Id=="icons"?Path.GetFileNameWithoutExtension(p.Name)+"/payload/button-icons-dxgi.dll":Path.GetFileName(name);
                    var entry=zip.GetEntry(source);
                    if(entry==null||entry.Length>67108864||entry.Length==0)throw new IOException("Invalid package: "+source);
                    if(name.EndsWith(".xml")&&File.Exists(path)&&TrueKeys.Hash(path)!=Field(m,name))continue;
                    using(var stream=entry.Open())using(var buffer=new MemoryStream()){stream.CopyTo(buffer);bytes=buffer.ToArray();}
                }
                Put(path,bytes,backup,undo);
                m[name]=TrueKeys.Hash(path);
            }
        }
        m[p.Id]=p.Version;
        if(p.Id=="icons")m["style"]=style;
    }
    internal static void BeforeLaunch(string id,bool online){
        string bin=Bin(id);
        if(online){
            if(bin!=""&&File.Exists(Path.Combine(bin,"shvi","ScriptHookVI.dll")))
                throw new IOException("Native Settings / ScriptHook VI: offline only · somente modo história.");
            return;
        }
        if(Json.Bool(Config.Get("essentials.auto",true),true))Apply(id,false,"");
    }
    internal static void Apply(string id,bool update,string style){
        lock(Updates.FilesLock){
            Builds.RequireGameClosed();
            string bin=Bin(id);
            var m=Read(bin);
            if(style=="")style=Field(m,"style");
            if(style=="")style="Keyboard";
            if(Array.IndexOf(styles,style)<0)throw new IOException("Invalid style");
            var undo=new List<Action>();
            string backup=Path.Combine(Paths.Backups,"essentials",Guid.NewGuid().ToString("N"));
            try{
                foreach(var p in baseline){
                    if(p.Id!="keys"&&bin=="")continue;
                    string v=Installed(bin,m,p.Id);
                    Package next;
                    lock(gate)latest.TryGetValue(p.Id,out next);
                    var target=update&&next!=null?next:p;
                    if(v!=""&&(!update||new Version(v)>=new Version(target.Version))){
                        if(p.Id!="icons"||style==Field(m,"style"))continue;
                        Paths.Ensure(backup);
                        string ini="larp-button-icons.ini";
                        Put(Path.Combine(bin,ini),Encoding.ASCII.GetBytes("style="+style+"\r\npack=\r\n"),backup,undo);
                        m[ini]=TrueKeys.Hash(Path.Combine(bin,ini));m["style"]=style;
                        continue;
                    }
                    if(p.Id=="keys"){TrueKeys.ApplyPackage(target);continue;}
                    if(File.Exists(Path.Combine(bin,"VISE.dll"))||File.Exists(Path.Combine(Builds.GameFolder(),"VISE.dll")))
                        throw new IOException("VISE detected. Check Native Settings compatibility.");
                    Paths.Ensure(backup);
                    Deploy(bin,m,target,style,backup,undo);
                }
                if(undo.Count>0){
                    Put(Marker(bin),Encoding.UTF8.GetBytes(Json.Serialize(m)),backup,undo);
                    string legacy=Path.Combine(bin,"mods","button-icons-dxgi.dll");
                    string index=Path.Combine(bin,"mods","haru-managed.txt");
                    if(File.Exists(index)&&Array.IndexOf(File.ReadAllLines(index),"button-icons-dxgi.dll")>=0&&
                       TrueKeys.Hash(legacy)=="C62EDA8ABCCF14C5E123173C762867234B566C0241EEC0AB751A331F5A552F9D")
                        File.Move(legacy,Path.Combine(backup,"button-icons-dxgi.dll"));
                }
            }catch{
                undo.Reverse();
                foreach(var restore in undo)try{restore();}catch(Exception e){Log.Write("essentials.rollback",e.Message);}
                throw;
            }
        }
    }
    internal static Map Native(string build,Map change){
        lock(Updates.FilesLock)try{
            string bin=Bin(build);
            string schema=Path.Combine(bin,"shvi","plugins","NativeSettings.xml");
            if(bin==""||!File.Exists(schema))return new Map{{"rows",new List<Map>()}};
            string root=Path.Combine(Paths.Builds,build,"data","7952987A");
            var xml=new System.Xml.XmlDocument{XmlResolver=null};
            using(var reader=System.Xml.XmlReader.Create(schema,new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,MaxCharactersInDocument=2097152}))xml.Load(reader);
            if(xml.DocumentElement.HasAttribute("data-dir"))throw new IOException("Native Settings: custom data-dir");
            var rows=new List<Map>();
            foreach(string file in new[]{"settings","menu","controls"}){
                string path=file=="controls"?Path.Combine(Paths.Builds,build,"controls.ini"):Path.Combine(root,file=="settings"?"settings.ini":"menu_style.ini");
                if(!File.Exists(path))continue;
                string hash=TrueKeys.Hash(path);
                var lines=File.ReadAllLines(path);
                var keys=new Dictionary<string,int>();
                for(int i=0;i<lines.Length;i++){
                    int pos=lines[i].IndexOf('=');
                    if(pos>0)keys[lines[i].Substring(0,pos).Trim()]=i;
                }
                foreach(System.Xml.XmlElement row in xml.SelectNodes("//row[@file='"+file+"']")){
                    string key=row.GetAttribute("key");
                    if(!Regex.IsMatch(key,@"^\w+$")||!keys.ContainsKey(key)||row.GetAttribute("mode")=="read-only")continue;
                    int index=keys[key];
                    string value=lines[index].Substring(lines[index].IndexOf('=')+1).Trim();
                    var options=new Map();
                    foreach(System.Xml.XmlElement choice in row.SelectNodes("choice")){
                        string val=choice.GetAttribute("value");
                        if(Regex.IsMatch(val,@"\A[a-zA-Z0-9_.+-]{1,64}\z"))options[val]=choice.GetAttribute("label");
                    }
                    if(options.Count==0)continue;
                    if(change!=null&&Field(change,"file")==file&&Field(change,"key")==key){
                        Builds.RequireGameClosed();
                        string next=Field(change,"value");
                        if(!options.ContainsKey(next)||hash!=Field(change,"hash"))throw new IOException("Setting changed. Reload / Configuração alterada. Recarregue.");
                        lines[index]=key+" = "+next;
                        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                        try{
                            File.WriteAllLines(tmp,lines);
                            if(TrueKeys.Hash(path)!=hash)throw new IOException("File changed / Arquivo alterado");
                            File.Replace(tmp,path,Path.Combine(Paths.Ensure(Path.Combine(Paths.Backups,"native-settings")),build+"-"+file+".bak"));
                        }finally{if(File.Exists(tmp))File.Delete(tmp);}
                        return new Map{{"ok",true}};
                    }
                    rows.Add(new Map{{"label",row.GetAttribute("label")},{"section",row.ParentNode.Attributes["label"].Value},{"key",key},{"file",file},{"hash",hash},{"value",value},{"options",options}});
                }
            }
            if(change!=null)throw new IOException("Native Settings: unknown setting");
            return new Map{{"rows",rows}};
        }catch(Exception e){return new Map{{"error",e.Message}};}
    }
    internal static Map ActionRequest(Map body){
        try{
            string action=Field(body,"action");
            if(action=="check"){Check(true);Updates.StartCheck(true);AppUpdate.Request(false);}
            else if(action=="app")AppUpdate.Request(true);
            else if(action=="auto")Config.Set("essentials.auto",Json.Bool(Json.Opt(body,"enabled"),true));
            else if(action=="apply")Apply(Field(body,"build"),true,Field(body,"style"));
            else throw new IOException("Unknown action");
            return new Map{{"ok",true}};
        }catch(Exception ex){return new Map{{"ok",false},{"error",ex.Message}};}
    }
}
}
