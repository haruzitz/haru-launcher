using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace HaruLauncher
{
    public static class Mods
    {
        private static List<Dictionary<string, object>> _catalogCache;
        private static DateTime _catalogTime;
        private static readonly object Sync = new object();

        // ------------------------------------------------------------------ catalog

        private static readonly object FranceLock=new object();
        private const string FranceApi="https://gta6-mods.fr/en/wp-json/wp/v2/";
        private static string FranceUrl(object value,bool image){
            Uri url;
            if(!Uri.TryCreate(Json.Str(value,""),UriKind.Absolute,out url)||url.Scheme!="https"||
               !(url.Host=="gta6-mods.fr"||(image&&url.Host=="img.gta6-mods.fr")))return "";
            return url.AbsoluteUri;
        }
        public static Dictionary<string,object> France(bool force){
            lock(FranceLock){
                string file=Path.Combine(Paths.Cache,"mods-fr.json");
                var cached=File.Exists(file)?Json.List(Json.Parse(File.ReadAllText(file))):new List<Dictionary<string,object>>();
                if(!force&&cached.Count>0&&DateTime.UtcNow-File.GetLastWriteTimeUtc(file)<TimeSpan.FromMinutes(30))
                    return new Dictionary<string,object>{{"catalog",cached}};
                try{
                    var result=new List<Dictionary<string,object>>();
                    var categories=new Dictionary<string,string>{{"graphiques","graphics"},{"vehicules","vehicles"},{"joueur","player"},{"outils","tools"},{"peintures","paintjobs"},{"armes","weapons"},{"divers","other"}};
                    for(int page=1;page<=20;page++){
                        string raw=Net.Get(FranceApi+"mods?per_page=100&_fields=id,date_gmt,modified_gmt,link,title,featured_media,author,class_list&page="+page,15000);
                        var rows=Json.List(Json.Parse(raw));
                        if(rows.Count==0){if(page==1||String.IsNullOrEmpty(raw))throw new IOException("GTA6-Mods.fr unavailable");break;}
                        var ids=new List<string>();
                        foreach(var row in rows){
                            int media=Json.Int(Json.Opt(row,"featured_media"),0);
                            if(media>0)ids.Add(media.ToString());
                        }
                        var images=new Dictionary<int,string>();
                        if(ids.Count>0){
                            string mediaJson=Net.Get(FranceApi+"media?per_page=100&include="+String.Join(",",ids.ToArray())+"&_fields=id,source_url",15000);
                            foreach(var img in Json.List(Json.Parse(mediaJson)))images[Json.Int(Json.Opt(img,"id"),0)]=FranceUrl(Json.Opt(img,"source_url"),true);
                        }
                        foreach(var row in rows){
                            string link=FranceUrl(Json.Opt(row,"link"),false);
                            string title=System.Net.WebUtility.HtmlDecode(Json.Str(Json.PathGetRaw(row,"title.rendered"),"")).Trim();
                            string category="other";bool skip=false;
                            foreach(object item in Json.Arr(Json.Opt(row,"class_list"))){
                                string c=Json.Str(item,"");
                                if(c.Contains("launcher")||c.Contains("lanceur"))skip=true;
                                if(c.StartsWith("mod_category-"))category=c.Substring(13);
                            }
                            if(skip||title==""||link==""||Regex.IsMatch(title+" "+link,"launcher|lanceur",RegexOptions.IgnoreCase))continue;
                            if(categories.ContainsKey(category))category=categories[category];
                            string image;
                            images.TryGetValue(Json.Int(Json.Opt(row,"featured_media"),0),out image);
                            string id="fr-"+Json.Int(Json.Opt(row,"id"),0);
                            if(String.IsNullOrEmpty(image)){
                                var old=cached.Find(m=>Json.Str(Json.Opt(m,"id"),"")==id);
                                if(old!=null)image=FranceUrl(Json.Opt(old,"banner"),true);
                            }
                            result.Add(new Dictionary<string,object>{
                                {"id",id},{"name",title},{"category",category},{"siteUrl",link},{"banner",image},{"icon",image},
                                {"hasImage",!String.IsNullOrEmpty(image)},{"listedAt",Json.Str(Json.Opt(row,"date_gmt"),"")+"Z"},
                                {"modifiedAt",Json.Str(Json.Opt(row,"modified_gmt"),"")+"Z"}
                            });
                        }
                        if(rows.Count<100)break;
                    }
                    if(result.Count==0)throw new IOException("Empty catalog");
                    Paths.Ensure(Paths.Cache);
                    File.WriteAllText(file,Json.Serialize(result));
                    return new Dictionary<string,object>{{"catalog",result}};
                }catch(Exception e){
                    Log.Write("mods.fr",e.Message);
                    return new Dictionary<string,object>{{"catalog",cached},{"offline",true}};
                }
            }
        }

        private static readonly object SeenLock=new object();
        internal static Dictionary<string,object> Seen(Dictionary<string,object> body){
            lock(SeenLock){
                string file=Path.Combine(Paths.Ensure(Paths.State),"mods-seen.json");
                var seen=new HashSet<string>(StringComparer.Ordinal);
                bool exists=File.Exists(file);
                if(exists){
                    foreach(object id in Json.Arr(Json.Parse(File.ReadAllText(file))))seen.Add(Json.Str(id,""));
                }
                int count=seen.Count;
                if(!exists){
                    foreach(string source in new[]{"pw","fr"}){
                        string cache=Path.Combine(Paths.Cache,source=="pw"?"mods-snapshot.json":"mods-fr.json");
                        if(!File.Exists(cache))continue;
                        foreach(var item in Json.List(Json.Parse(File.ReadAllText(cache)))){
                            string id=Json.Str(Json.Opt(item,"id"),"");
                            if(id!=""&&!IsLauncher(Json.Opt(item,"category")))seen.Add(source+":"+id);
                        }
                    }
                }
                if(body!=null)foreach(object item in Json.Arr(Json.Opt(body,"ids"))){
                    string id=Json.Str(item,"");
                    if(id.Length<=256&&(id.StartsWith("pw:")||id.StartsWith("fr:")))seen.Add(id);
                }
                if(count!=seen.Count){
                    string tmp=file+".tmp";
                    File.WriteAllText(tmp,Json.Serialize(new List<string>(seen)));
                    if(exists)File.Replace(tmp,file,null);else File.Move(tmp,file);
                }
                return new Dictionary<string,object>{{"ids",new List<string>(seen)}};
            }
        }

        internal static volatile bool Offline;
        private static bool IsLauncher(object category){
            string value=Json.Str(category,"").Trim().ToLowerInvariant();
            return value=="launcher"||value=="launchers";
        }

        public static List<Dictionary<string, object>> Catalog(bool force)
        {
            lock (Sync)
            {
                if (!force && _catalogCache != null && (DateTime.Now - _catalogTime).TotalMinutes < 30)
                    return _catalogCache;

                List<Dictionary<string, object>> mods = new List<Dictionary<string, object>>();

                // API do Lab: mesma fonte do site, com texto completo, banner, galeria e comentarios.
                string lab = Net.Get(HaruLauncher.Catalog.PortWatchLabModsUrl, 25000);
                if (!string.IsNullOrEmpty(lab))
                {
                    object parsedLab = Json.Parse(lab);
                    foreach (Dictionary<string, object> mod in Json.List(Json.PathGetRaw(parsedLab, "mods")))
                    {
                        mods.Add(FromLab(mod));
                    }
                }

                string raw = Net.Get(HaruLauncher.Catalog.PortWatchModsUrl, 25000);
                object parsed = null;
                if (!string.IsNullOrEmpty(raw)) try { parsed=Json.Parse(raw); } catch(Exception e){Log.Write("mods.metadata",e.Message);}
                if (mods.Count == 0 && parsed!=null)
                {
                    foreach (Dictionary<string, object> mod in Json.List(Json.PathGetRaw(parsed, "mods")))
                    {
                        Dictionary<string, object> entry = new Dictionary<string, object>();
                        entry["id"] = Json.Str(Json.Opt(mod, "id"), HaruLauncher.Catalog.Slug(Json.Str(Json.Opt(mod, "name"), "mod")));
                        entry["name"] = Json.Str(Json.Opt(mod, "name"), "Mod");
                        entry["repo"] = Json.Str(Json.Opt(mod, "repo"), "");
                        entry["category"] = Json.Str(Json.Opt(mod, "category"), "other");
                        entry["likes"] = Json.Int(Json.Opt(mod, "likes"), 0);
                        entry["trending"] = Json.Int(Json.Opt(mod, "trending"), 0);
                        entry["today"] = Json.Int(Json.Opt(mod, "today"), 0);
                        entry["stale"] = Json.Bool(Json.Opt(mod, "stale"), false);
                        entry["works"] = Json.List(Json.Opt(mod, "works"));
                        entry["also"] = Json.Arr(Json.Opt(mod, "also"));

                        Dictionary<string, object> gh = Json.Obj(Json.Opt(mod, "gh"));
                        entry["description"] = Json.Str(Json.Opt(gh, "description"), "");
                        entry["author"] = Json.Str(Json.Opt(gh, "fullName"), "");
                        entry["stars"] = Json.Int(Json.Opt(gh, "stars"), 0);
                        entry["forks"] = Json.Int(Json.Opt(gh, "forks"), 0);
                        entry["language"] = Json.Str(Json.Opt(gh, "language"), "");
                        entry["license"] = Json.Str(Json.Opt(gh, "licence"), "");
                        entry["pushedAt"] = Json.Str(Json.Opt(gh, "pushedAt"), "");
                        entry["avatar"] = Json.Str(Json.Opt(gh, "avatar"), "");
                        entry["releaseTag"] = gh.ContainsKey("release") && Json.Opt(gh, "release") != null
                            ? Json.Str(Json.Obj(Json.Opt(gh, "release"))["tag"], "") : "";
                        entry["repoUrl"] = Json.Str(Json.Opt(entry, "repo"), "").Length > 0 ? "https://github.com/" + Json.Str(Json.Opt(entry, "repo"), "") : "";
                        entry["body"] = "";
                        entry["banner"] = "";
                        entry["gallery"] = new List<Dictionary<string, object>>();
                        entry["devs"] = new List<Dictionary<string, object>>();
                        entry["siteUrl"] = HaruLauncher.Catalog.PortWatchBase + "/mods/";
                        mods.Add(entry);
                    }
                }

                Offline=mods.Count==0;
                if (Offline) mods = LoadOfflineCatalog();
                mods.RemoveAll(delegate(Dictionary<string,object> m){
                    if(IsLauncher(Json.Opt(m,"category")))return true;
                    foreach(object c in Json.Arr(Json.Opt(m,"also")))if(IsLauncher(c))return true;
                    return false;
                });
                var index=new Dictionary<string,Dictionary<string,object>>();
                foreach(string group in new[]{"mods","waiting"})
                    foreach(var row in Json.List(Json.PathGetRaw(parsed,group)))
                        index[Json.Str(Json.Opt(row,"id"),"")]=row;
                foreach(var m in mods){
                    Dictionary<string,object> meta;
                    if(!index.TryGetValue(Json.Str(Json.Opt(m,"id"),""),out meta))continue;
                    var gh=Json.Obj(Json.Opt(meta,"gh"));
                    if(Json.Opt(m,"listedAt")==null)m["listedAt"]=Json.Opt(meta,"listedAt");
                    m["stars"]=Json.Int(Json.Opt(gh,"stars"),0);
                    m["pushedAt"]=Json.Str(Json.Opt(gh,"pushedAt"),"");
                    m["trending"]=Json.Int(Json.Opt(meta,"trending"),0);
                    m["stale"]=Json.Bool(Json.Opt(meta,"stale"),false);
                    m["hasRelease"]=Json.Opt(gh,"release")!=null;
                    m["hasImage"]=Json.Str(Json.Opt(gh,"image"),"").Length>0;
                }
                mods.Sort(delegate (Dictionary<string, object> a, Dictionary<string, object> b)
                {
                    int t = Json.Int(Json.Opt(b, "trending"), 0).CompareTo(Json.Int(Json.Opt(a, "trending"), 0));
                    if (t != 0) return t;
                    int likes = Json.Int(Json.Opt(b, "likes"), 0).CompareTo(Json.Int(Json.Opt(a, "likes"), 0));
                    if (likes != 0) return likes;
                    int endorsements = Json.Int(Json.Opt(b, "endorsePoints"), 0).CompareTo(Json.Int(Json.Opt(a, "endorsePoints"), 0));
                    if (endorsements != 0) return endorsements;
                    return Json.Int(Json.Opt(b, "today"), 0).CompareTo(Json.Int(Json.Opt(a, "today"), 0));
                });

                _catalogCache = mods;
                _catalogTime = DateTime.Now;
                SaveOfflineCatalog(mods);
                return mods;
            }
        }

        // ------------------------------------------------------------------ installed state

        /// <summary>Converte um mod do formato da API do Lab (o mesmo do site).</summary>
        private static Dictionary<string, object> FromLab(Dictionary<string, object> mod)
        {
            Dictionary<string, object> entry = new Dictionary<string, object>();
            string id = Json.Str(Json.Opt(mod, "id"), HaruLauncher.Catalog.Slug(Json.Str(Json.Opt(mod, "name"), "mod")));
            entry["id"] = id;
            entry["name"] = Json.Str(Json.Opt(mod, "name"), "Mod");
            entry["repo"] = Json.Str(Json.Opt(mod, "repo"), "");
            entry["author"] = Json.Str(Json.Opt(mod, "author"), Json.Str(Json.Opt(mod, "owner"), ""));
            entry["category"] = Json.Str(Json.Opt(mod, "category"), "other");
            entry["licence"] = Json.Str(Json.Opt(mod, "licence"), "");
            entry["summary"] = Json.Str(Json.Opt(mod, "summary"), "");
            entry["body"] = Json.Str(Json.Opt(mod, "body"), "");
            entry["description"] = Json.Str(Json.Opt(mod, "summary"), "");
            entry["likes"] = Json.Int(Json.Opt(mod, "likes"), 0);
            entry["endorsePoints"] = Json.Int(Json.Opt(mod, "endorsePoints"), 0);
            entry["trending"] = Json.Int(Json.Opt(mod, "trending"), 0);
            entry["today"] = Json.Int(Json.Opt(mod, "today"), 0);
            entry["stale"] = false;
            entry["status"] = Json.Str(Json.Opt(mod, "status"), "listed");
            entry["claimed"] = Json.Bool(Json.Opt(mod, "claimed"), false);
            entry["icon"] = Json.Str(Json.Opt(mod, "iconUrl"), "");
            entry["banner"] = Json.Str(Json.Opt(mod, "bannerUrl"), "");
            entry["avatar"] = Json.Str(Json.Opt(mod, "iconUrl"), "");
            entry["createdAt"] = Json.Opt(mod,"createdAt");
            entry["listedAt"] = Json.Opt(mod,"listedAt");
            entry["updatedAt"] = Json.Opt(mod,"updatedAt");

            List<Dictionary<string, object>> gallery = new List<Dictionary<string, object>>();
            foreach (Dictionary<string, object> image in Json.List(Json.Opt(mod, "gallery")))
            {
                string src = Json.Str(Json.Opt(image, "src"), Json.Str(Json.Opt(image, "url"), ""));
                if (src.Length == 0) continue;
                gallery.Add(new Dictionary<string, object>
                {
                    { "src", src },
                    { "caption", Json.Str(Json.Opt(image, "caption"), "") }
                });
            }
            entry["gallery"] = gallery;

            List<Dictionary<string, object>> devs = new List<Dictionary<string, object>>();
            foreach (Dictionary<string, object> dev in Json.List(Json.Opt(mod, "devs")))
            {
                devs.Add(new Dictionary<string, object>
                {
                    { "name", Json.Str(Json.Opt(dev, "name"), "") },
                    { "comment", Json.Str(Json.Opt(dev, "comment"), "") },
                    { "avatar", Json.Str(Json.Opt(dev, "avatar"), "") }
                });
            }
            entry["devs"] = devs;

            List<Dictionary<string, object>> works = new List<Dictionary<string, object>>();
            foreach (Dictionary<string, object> work in Json.List(Json.Opt(mod, "works")))
            {
                works.Add(new Dictionary<string, object>
                {
                    { "build", Json.Str(Json.Opt(work, "build"), "") },
                    { "name", Json.Str(Json.Opt(work, "name"), "") },
                    { "yes", Json.Int(Json.Opt(work, "yes"), 0) },
                    { "n", Json.Int(Json.Opt(work, "n"), 0) }
                });
            }
            entry["works"] = works;
            entry["also"] = Json.Arr(Json.Opt(mod, "also"));

            List<Dictionary<string, object>> releases = new List<Dictionary<string, object>>();
            foreach (Dictionary<string, object> release in Json.List(Json.Opt(mod, "releases")))
            {
                releases.Add(new Dictionary<string, object>
                {
                    { "tag", Json.Str(Json.Opt(release, "tag"), "") },
                    { "name", Json.Str(Json.Opt(release, "name"), "") },
                    { "url", Json.Str(Json.Opt(release, "url"), "") },
                    { "at", Json.Str(Json.Opt(release, "at"), "") }
                });
            }
            entry["releases"] = releases;
            entry["releaseTag"] = releases.Count > 0 ? Json.Str(Json.Opt(releases[0], "tag"), "") : "";

            entry["repoUrl"] = Json.Str(Json.Opt(mod, "repoUrl"), "");
            entry["siteUrl"] = HaruLauncher.Catalog.PortWatchBase + "/mods/?mod=" + id;
            return entry;
        }

        public static List<Dictionary<string, object>> Installed()
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            try
            {
                if (!File.Exists(Paths.InstalledModsFile)) return list;
                object parsed = Json.Parse(File.ReadAllText(Paths.InstalledModsFile));
                list = Json.List(parsed);
            }
            catch { }
            return list;
        }

        private static void SaveInstalled(List<Dictionary<string, object>> list)
        {
            try
            {
                Paths.Ensure(Paths.State);
                File.WriteAllText(Paths.InstalledModsFile, Json.Serialize(list));
            }
            catch (Exception ex) { Log.Write("mods.save", ex.Message); }
        }

        public static Dictionary<string, object> InstalledState(string id)
        {
            foreach (Dictionary<string, object> mod in Installed())
            {
                if (Json.Str(Json.Opt(mod, "id"), "") == id) return mod;
            }
            return null;
        }

        // ------------------------------------------------------------------ install

        public static Dictionary<string, object> Install(string id, string targetBuild)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;

            List<Dictionary<string, object>> catalog = Catalog(false);
            Dictionary<string, object> source = null;
            foreach (Dictionary<string, object> mod in catalog)
            {
                if (Json.Str(Json.Opt(mod, "id"), "") == id) { source = mod; break; }
            }
            if (source == null)
            {
                result["error"] = "Mod não encontrado no catálogo.";
                return result;
            }

            string repo = Json.Str(Json.Opt(source, "repo"), "");
            if (repo.Length == 0)
            {
                result["error"] = "Este mod não expõe um repositório público.";
                return result;
            }

            var previousInstall=InstalledState(id);
            Dictionary<string, object> release = LatestRelease(repo);
            string assetUrl = "";
            string assetName = "";
            string version = "";

            if (release != null)
            {
                version = Json.Str(Json.Opt(release, "tag_name"), "");
                List<Dictionary<string, object>> assets = Json.List(Json.Opt(release, "assets"));
                Dictionary<string, object> best = null;
                foreach (Dictionary<string, object> asset in assets)
                {
                    string name = Json.Str(Json.Opt(asset, "name"), "").ToLowerInvariant();
                    if (name.Contains("source")||name.Contains("linux")||name.Contains("-sdk"))continue;
                    if (name.EndsWith(".zip")) { best = asset; break; }
                    if (best == null && name.EndsWith(".7z")) best = asset;
                }
                if (best != null)
                {
                    assetUrl = Json.Str(Json.Opt(best, "browser_download_url"), "");
                    assetName = Json.Str(Json.Opt(best, "name"), "asset.zip");
                }
            }

            if (assetUrl.Length == 0)
            {
                if(previousInstall!=null&&previousInstall.Count>0){result["error"]="No compatible update package / Sem pacote compatível.";return result;}
                assetUrl = "https://github.com/" + repo + "/archive/refs/heads/main.zip";
                assetName = repo.Replace('/', '-') + "-source.zip";
                version = version.Length > 0 ? version : "main";
            }

            string modDir = Path.Combine(Workspace.ModsCatalog, id);
            Paths.Ensure(modDir);
            string archive = Path.Combine(Paths.Cache, id + "-" + assetName);

            result["downloadUrl"] = assetUrl;
            result["version"] = version;
            result["stage"] = "downloading";

            DownloadJob job = Downloads.Start(Json.Str(Json.Opt(source, "name"), id) + " (" + version + ")", assetUrl, archive, "mod");
            result["jobId"] = job.Id;

            // Download happens in the background; the UI polls /api/mods/status.
            ThreadPool.QueueUserWorkItem(delegate
            {
                while (job.Status == "queued" || job.Status == "downloading")
                {
                    Thread.Sleep(400);
                }
                if (job.Status != "done")
                {
                    Log.Write("mods.install", id + " download falhou: " + job.Error);
                    return;
                }
                try
                {
                    string payload = Path.Combine(modDir, "payload");
                    Paths.Ensure(payload);
                    if (assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                        Net.ExtractZip(archive, payload, null);
                    else
                        File.Copy(archive, Path.Combine(payload, assetName), true);

                    FlattenSingleFolder(payload);

                    List<Dictionary<string, object>> installed = Installed();
                    Dictionary<string, object> record = new Dictionary<string, object>();
                    record["id"] = id;
                    record["name"] = Json.Str(Json.Opt(source, "name"), id);
                    record["repo"] = repo;
                    record["version"] = version;
                    record["category"] = Json.Str(Json.Opt(source, "category"), "other");
                    record["path"] = modDir;
                    record["installedAt"] = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                    record["enabled"] = previousInstall==null||Json.Bool(Json.Opt(previousInstall,"enabled"),true);
                    record["targetBuild"] = targetBuild ?? "";

                    bool replaced = false;
                    for (int i = 0; i < installed.Count; i++)
                    {
                        if (Json.Str(installed[i]["id"], "") == id) { installed[i] = record; replaced = true; break; }
                    }
                    if (!replaced) installed.Insert(0, record);
                    SaveInstalled(installed);

                    LocalMods.WriteManifest(
                        modDir,
                        Json.Str(Json.Opt(source, "name"), id),
                        Json.Str(Json.Opt(source, "description"), Json.Str(Json.Opt(source, "summary"), "")),
                        "catalogo PortWatch VI",
                        repo,
                        version);

                    if (!string.IsNullOrEmpty(targetBuild))
                        DeployToBuild(id, payload, targetBuild);

                    Log.Write("mods.install", id + " instalado (" + version + ")");
                }
                catch (Exception ex)
                {
                    Log.Write("mods.install", id + " -> " + ex.Message);
                }
            });

            result["ok"] = true;
            result["message"] = "Download iniciado. Acompanhe em Downloads.";
            return result;
        }

        private static void FlattenSingleFolder(string dir)
        {
            try
            {
                string[] children = Directory.GetDirectories(dir);
                if (children.Length != 1) return;
                string[] files = Directory.GetFiles(dir);
                if (files.Length != 0) return;
                string inner = children[0];
                string[] innerFiles = Directory.GetFiles(inner);
                if (innerFiles.Length == 0) return;
                foreach (string file in innerFiles)
                {
                    File.Copy(file, Path.Combine(dir, Path.GetFileName(file)), true);
                }
            }
            catch { }
        }

        public static void SyncClancyPlugins(string buildDir)
        {
            string destination = Paths.Ensure(Path.Combine(buildDir, "bin", "mods"));
            string index = Path.Combine(destination, "haru-managed.txt");
            HashSet<string> previous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(index))
                foreach (string name in File.ReadAllLines(index))
                    if (IsNativePlugin(name)) previous.Add(name);
            Dictionary<string, string> desired = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Dictionary<string, object> mod in Mods.Installed())
            {
                if (!Json.Bool(Json.Opt(mod, "enabled"), false)) continue;
                string target = Json.Str(Json.Opt(mod, "targetBuild"), "");
                if (target.Length > 0 && target != "clancy") continue;
                AddClancyPlugins(desired, Path.Combine(Json.Str(Json.Opt(mod, "path"), ""), "payload"));
            }
            foreach (Dictionary<string, object> mod in LocalMods.List())
                if (Json.Str(Json.Opt(mod, "origin"), "") == "local" && Json.Bool(Json.Opt(mod, "enabled"), false))
                {
                    string id = Json.Str(Json.Opt(mod, "id"), "");
                    // Migration kept both packages. The unprefixed copy belongs to old Haru.
                    if (string.Equals(id, "ViceHook.dll", StringComparison.OrdinalIgnoreCase)) continue;
                    AddClancyPlugins(desired, Json.Str(Json.Opt(mod, "payload"), ""));
                }

            if (File.Exists(Path.Combine(buildDir,"bin","haru-essentials.json")) && File.Exists(Path.Combine(buildDir,"bin","dxgi.dll")))
                desired.Remove("button-icons-dxgi.dll");
            foreach (string name in desired.Keys)
                if (File.Exists(Path.Combine(destination, name)) && !previous.Contains(name))
                    throw new IOException("Já existe um mod manual com o nome " + name + ". Desative o mod duplicado no Haru.");

            HashSet<string> recorded = new HashSet<string>(previous, StringComparer.OrdinalIgnoreCase);
            recorded.UnionWith(desired.Keys);
            File.WriteAllLines(index, recorded);
            foreach (KeyValuePair<string, string> item in desired)
                File.Copy(item.Value, Path.Combine(destination, item.Key), true);
            foreach (string old in previous)
                if (!desired.ContainsKey(old)) File.Delete(Path.Combine(destination, old));
            File.WriteAllLines(index, desired.Keys);
        }

        private static bool IsNativePlugin(string name)
        {
            return name == Path.GetFileName(name) && (name.EndsWith(".asi", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
        }

        private static void AddClancyPlugins(Dictionary<string, string> plugins, string folder)
        {
            if (!Directory.Exists(folder)) return;
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (!IsNativePlugin(name)) continue;
                if (plugins.ContainsKey(name))
                    throw new IOException("Dois mods ativos incluem " + name + ". Desative um deles na aba Mods.");
                plugins.Add(name, file);
            }
        }

        public static void DeployToBuild(string id, string payloadDir, string buildId)
        {
            string buildDir = Path.Combine(Paths.Builds, buildId);
            if (!Directory.Exists(buildDir)) return;
            string dest = Path.Combine(buildDir, "HaruLauncherMods", id);
            Paths.Ensure(dest);
            Net.CopyDirectory(payloadDir, dest);
            Log.Write("mods.deploy", id + " -> " + dest);
        }

        public static Dictionary<string, object> Uninstall(string id, bool removeFiles)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = false;

            List<Dictionary<string, object>> installed = Installed();
            Dictionary<string, object> record = null;
            for (int i = 0; i < installed.Count; i++)
            {
                if (Json.Str(installed[i]["id"], "") == id) { record = installed[i]; break; }
            }
            if (record == null)
            {
                result["error"] = "Mod não está instalado.";
                return result;
            }

            string modDir = Json.Str(Json.Opt(record, "path"), Path.Combine(Workspace.ModsCatalog, id));
            try
            {
                if (removeFiles && Directory.Exists(modDir))
                {
                    string trash = Path.Combine(Paths.Backups, "mods-removed", id + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                    Paths.Ensure(trash);
                    Net.CopyDirectory(modDir, trash);
                    Directory.Delete(modDir, true);
                }
                else if (Directory.Exists(modDir))
                {
                    string disabled = modDir + ".disabled";
                    if (Directory.Exists(disabled)) Directory.Delete(disabled, true);
                    Directory.Move(modDir, disabled);
                    record["path"] = disabled;
                    record["enabled"] = false;
                }

                List<Dictionary<string, object>> next = new List<Dictionary<string, object>>();
                foreach (Dictionary<string, object> mod in installed)
                {
                    if (Json.Str(Json.Opt(mod, "id"), "") != id) next.Add(mod);
                }
                SaveInstalled(next);
                result["ok"] = true;
                result["message"] = removeFiles ? "Mod removido (backup guardado em backups/mods-removed)." : "Mod desativado.";
            }
            catch (Exception ex)
            {
                result["error"] = ex.Message;
            }
            return result;
        }

        public static Dictionary<string, object> Toggle(string id, bool enabled)
        {
            List<Dictionary<string, object>> installed = Installed();
            Dictionary<string, object> record = null;
            foreach (Dictionary<string, object> mod in installed)
            {
                if (Json.Str(Json.Opt(mod, "id"), "") == id) { record = mod; break; }
            }
            if (record == null)
            {
                Dictionary<string, object> empty = new Dictionary<string, object>();
                empty["ok"] = false;
                empty["error"] = "Mod não instalado.";
                return empty;
            }

            string path = Json.Str(Json.Opt(record, "path"), "");
            string modDir = path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)
                ? path.Substring(0, path.Length - ".disabled".Length) : path;

            try
            {
                if (enabled && Directory.Exists(modDir + ".disabled"))
                {
                    if (Directory.Exists(modDir)) Directory.Delete(modDir, true);
                    Directory.Move(modDir + ".disabled", modDir);
                    record["path"] = modDir;
                }
                else if (!enabled && Directory.Exists(modDir))
                {
                    string disabled = modDir + ".disabled";
                    if (Directory.Exists(disabled)) Directory.Delete(disabled, true);
                    Directory.Move(modDir, disabled);
                    record["path"] = disabled;
                }
                record["enabled"] = enabled;
            }
            catch (Exception ex)
            {
                Dictionary<string, object> error = new Dictionary<string, object>();
                error["ok"] = false;
                error["error"] = ex.Message;
                return error;
            }

            List<Dictionary<string, object>> next = new List<Dictionary<string, object>>();
            foreach (Dictionary<string, object> mod in installed)
            {
                if (Json.Str(Json.Opt(mod, "id"), "") == id) next.Add(record);
                else next.Add(mod);
            }
            SaveInstalled(next);

            Dictionary<string, object> result = new Dictionary<string, object>();
            result["ok"] = true;
            result["enabled"] = enabled;
            return result;
        }

        // ------------------------------------------------------------------ github

        public static Dictionary<string, object> LatestRelease(string repo)
        {
            return LatestRelease(repo, false);
        }

        public static Dictionary<string, object> LatestRelease(string repo, bool forceRefresh)
        {
            try
            {
                string path = Path.Combine(Paths.Cache, "gh-" + repo.Replace('/', '_') + ".json");
                if (!forceRefresh && File.Exists(path))
                {
                    FileInfo info = new FileInfo(path);
                    if (DateTime.Now - info.LastWriteTime < TimeSpan.FromHours(3))
                        return Json.Obj(Json.Parse(File.ReadAllText(path)));
                }

                string raw = Net.Get("https://api.github.com/repos/" + repo + "/releases/latest", 20000);
                if (!string.IsNullOrEmpty(raw))
                {
                    object parsed = Json.Parse(raw);
                    if (parsed != null && parsed is Dictionary<string, object>)
                    {
                        Dictionary<string, object> map = Json.Obj(parsed);
                        if (map.ContainsKey("tag_name"))
                        {
                            File.WriteAllText(path, raw);
                            return map;
                        }
                    }
                }

                // Fallback: a API do GitHub pode estar com limite de requisicoes por IP.
                // Nesse caso lemos a pagina de releases direto.
                return ReleaseFromHtml(repo);
            }
            catch { return null; }
        }

        private static Dictionary<string, object> ReleaseFromHtml(string repo)
        {
            try
            {
                string finalUri;
                string html = Net.GetWithUri("https://github.com/" + repo + "/releases/latest", 20000, out finalUri);
                if (string.IsNullOrEmpty(html)) return null;

                Match tagMatch = Regex.Match(finalUri ?? "", "/releases/tag/([^/?#]+)");
                string tag = tagMatch.Success ? tagMatch.Groups[1].Value : "";

                List<Dictionary<string, object>> assets = new List<Dictionary<string, object>>();
                HashSet<string> seen = new HashSet<string>();

                if (tag.Length > 0)
                {
                    string assetsHtml = Net.Get("https://github.com/" + repo + "/releases/expanded_assets/" + tag, 20000);
                    if (!string.IsNullOrEmpty(assetsHtml))
                    {
                        MatchCollection links = Regex.Matches(assetsHtml, "href=\"(/" + Regex.Escape(repo) + "/releases/download/[^\"]+)\"");
                        foreach (Match link in links)
                        {
                            string path = link.Groups[1].Value;
                            if (!seen.Add(path)) continue;
                            assets.Add(new Dictionary<string, object>
                            {
                                { "name", Path.GetFileName(path) },
                                { "size", 0 },
                                { "browser_download_url", "https://github.com" + path },
                                { "download_count", 0 }
                            });
                        }
                    }
                }

                if (assets.Count == 0)
                {
                    MatchCollection links = Regex.Matches(html, "href=\"(/" + Regex.Escape(repo) + "/releases/download/[^\"]+)\"");
                    foreach (Match link in links)
                    {
                        string path = link.Groups[1].Value;
                        if (!seen.Add(path)) continue;
                        assets.Add(new Dictionary<string, object>
                        {
                            { "name", Path.GetFileName(path) },
                            { "size", 0 },
                            { "browser_download_url", "https://github.com" + path },
                            { "download_count", 0 }
                        });
                    }
                }

                if (assets.Count == 0 && tag.Length == 0) return null;

                Dictionary<string, object> release = new Dictionary<string, object>();
                release["tag_name"] = tag.Length > 0 ? tag : "latest";
                release["assets"] = assets;
                return release;
            }
            catch { return null; }
        }

        public static List<Dictionary<string, object>> ReleaseAssets(string repo)
        {
            List<Dictionary<string, object>> assets = new List<Dictionary<string, object>>();
            Dictionary<string, object> release = LatestRelease(repo);
            if (release == null) return assets;
            foreach (Dictionary<string, object> asset in Json.List(Json.Opt(release, "assets")))
            {
                assets.Add(new Dictionary<string, object>
                {
                    { "name", Json.Str(Json.Opt(asset, "name"), "") },
                    { "size", Json.Int(Json.Opt(asset, "size"), 0) },
                    { "url", Json.Str(Json.Opt(asset, "browser_download_url"), "") },
                    { "downloads", Json.Int(Json.Opt(asset, "download_count"), 0) }
                });
            }
            return assets;
        }

        private static void SaveOfflineCatalog(List<Dictionary<string, object>> mods)
        {
            try
            {
                Paths.Ensure(Paths.Cache);
                File.WriteAllText(Path.Combine(Paths.Cache, "mods-snapshot.json"), Json.Serialize(mods));
            }
            catch { }
        }

        private static List<Dictionary<string, object>> LoadOfflineCatalog()
        {
            try
            {
                string path = Path.Combine(Paths.Cache, "mods-snapshot.json");
                if (!File.Exists(path)) return new List<Dictionary<string, object>>();
                return Json.List(Json.Parse(File.ReadAllText(path)));
            }
            catch { return new List<Dictionary<string, object>>(); }
        }
    }
}
