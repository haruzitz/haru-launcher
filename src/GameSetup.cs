using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using System.Collections.Generic;

namespace HaruLauncher
{
    internal static class GameSetup
    {
        const string Title = "game_scarlett_master.exe";
        internal static bool Valid(string path)
        {
            return !String.IsNullOrWhiteSpace(path) && path.Length >= 3 && Char.IsLetter(path[0]) &&
                path[1] == ':' && path[2] == Path.DirectorySeparatorChar && File.Exists(Path.Combine(path,Title));
        }
        internal static Dictionary<string,object> Handle(string action, string input)
        {
            var reply = new Dictionary<string,object>();
            string folder = Builds.GameFolder();
            if (action == "browse")
            {
                folder = "";
                Exception failure = null;
                Thread picker = new Thread(new ThreadStart(delegate {
                    try {
                        using (var dialog = new OpenFileDialog()) {
                            dialog.Title = "GTA VI  •  " + Title;
                            dialog.Filter = "GTA VI|" + Title;
                            dialog.FileName = Title;
                            dialog.RestoreDirectory = true;
                            if (dialog.ShowDialog() == DialogResult.OK) folder = Path.GetDirectoryName(dialog.FileName);
                        }
                    } catch (Exception ex) { failure = ex; }
                }));
                picker.SetApartmentState(ApartmentState.STA);
                picker.Start(); picker.Join();
                if (failure != null) throw failure;
            }
            if (action == "detect")
            {
                var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                    foreach (string name in new [] { "", "Games", "Jogos", "GTA VI", "GTA6", "XboxGames",
                        @"Program Files\Rockstar Games", @"Program Files (x86)\Steam\steamapps\common" })
                    try {
                        string root = Path.Combine(drive.Name,name);
                        if (!Directory.Exists(root)) continue;
                        if (Valid(root)) found.Add(root);
                        foreach (string path in Directory.EnumerateDirectories(root)) {
                            string leaf = Path.GetFileName(path);
                            if (leaf.IndexOf("GTA",StringComparison.OrdinalIgnoreCase)<0 &&
                                leaf.IndexOf("Grand Theft Auto",StringComparison.OrdinalIgnoreCase)<0) continue;
                            if (Valid(path)) found.Add(path);
                            string content = Path.Combine(path,"Content");
                            if (Valid(content)) found.Add(content);
                        }
                    } catch (UnauthorizedAccessException) {} catch (IOException) {}
                }
                reply["matches"] = new List<string>(found);
            }
            if (action == "save")
            {
                folder = input.Trim().Trim('"');
                if (String.Equals(Path.GetFileName(folder),Title,StringComparison.OrdinalIgnoreCase))
                    folder = Path.GetDirectoryName(folder);
                if (Valid(folder)) {
                    folder = Path.GetFullPath(folder);
                    lock (Updates.FilesLock) {
                        Builds.RequireGameClosed();
                        Paths.Ensure(Workspace.GameRoot);
                        string dest = Path.Combine(Workspace.GameRoot,"game.json");
                        var data = File.Exists(dest) ? Json.Obj(Json.Parse(File.ReadAllText(dest))) : new Dictionary<string,object>();
                        data["path"] = folder;
                        string temp = dest + ".new";
                        File.WriteAllText(temp,Json.Serialize(data));
                        if (File.Exists(dest)) File.Replace(temp,dest,null);
                        else File.Move(temp,dest);
                    }
                }
            }
            reply["path"] = folder;
            reply["valid"] = Valid(folder);
            return reply;
        }
    }
}
