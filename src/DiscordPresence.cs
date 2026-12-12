using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;

namespace HaruLauncher
{
    internal static class DiscordPresence
    {
        internal const string DefaultId = "1581296235757707367";
        private static volatile string client = "";
        internal static void Configure(Dictionary<string,object> prefs)
        {
            string id = Json.Str(Json.Opt(prefs,"discordId"),"").Trim();
            ulong number;
            if (id.Length == 0) id = DefaultId;
            client = Json.Bool(Json.Opt(prefs,"discord"),false) && id.Length>=17 &&
                UInt64.TryParse(id,out number) ? id : "";
        }
        static void Send(Stream pipe,int op,object obj)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(Json.Serialize(obj));
            var writer = new BinaryWriter(pipe);
            writer.Write(op); writer.Write(bytes.Length); writer.Write(bytes); writer.Flush();
        }
        static Dictionary<string,object> Receive(Stream pipe)
        {
            var reader = new BinaryReader(pipe);
            while(true) {
                int op=reader.ReadInt32(), len=reader.ReadInt32();
                if(len<0 || len>1048576 || op==2) throw new IOException();
                var data=Json.Obj(Json.Parse(Encoding.UTF8.GetString(reader.ReadBytes(len))));
                if(op==3) { Send(pipe,4,data); continue; }
                return data;
            }
        }
        internal static void Start(int pid,bool online)
        {
            long start=(long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds;
            ThreadPool.QueueUserWorkItem(delegate {
                try {
                    using(var game=Process.GetProcessById(pid)) {
                        while(!game.HasExited) {
                            string id=client;
                            if(id.Length>0) {
                                for(int i=0;i<10 && id==client && !game.HasExited;i++) {
                                    using(var pipe=new NamedPipeClientStream(".","discord-ipc-"+i,PipeDirection.InOut)) {
                                        try {pipe.Connect(100);} catch(TimeoutException){continue;}
                                        try {
                                            using(var timeout=new Timer(delegate {pipe.Dispose();},null,6000,Timeout.Infinite)) {
                                                Send(pipe,0,new {v=1,client_id=id});
                                                if(Json.Str(Json.Opt(Receive(pipe),"evt"),"")!="READY") break;
                                                bool en=Convert.ToString(Config.Get("ui.language","en"))=="en";
                                                var activity=new {details="Grand Theft Auto VI",state=online?"Online":(en?"Leonida · Open world":"Leonida · Mundo aberto"),
                                                    timestamps=new {start=start},assets=new {large_image="gtavi",large_text="Grand Theft Auto VI"}};
                                                if(game.HasExited || client!=id) break;
                                                Send(pipe,1,new {cmd="SET_ACTIVITY",args=new {pid=pid,activity=activity},nonce=Guid.NewGuid().ToString()});
                                                if(Json.Str(Json.Opt(Receive(pipe),"evt"),"")=="ERROR") {
                                                    Log.Write("discord","Activity rejected. Check the application ID."); break;
                                                }
                                            }
                                            while(client==id && !game.WaitForExit(1000)) {
                                                if(!pipe.IsConnected || !HasDiscord()) break;
                                            }
                                            Send(pipe,1,new {cmd="SET_ACTIVITY",args=new {pid=pid,activity=(object)null},nonce=Guid.NewGuid().ToString()});
                                        } catch(IOException) {} catch(ObjectDisposedException) {}
                                        break;
                                    }
                                }
                            }
                            game.WaitForExit(5000);
                        }
                    }
                } catch(Exception ex) { Log.Write("discord",ex.Message); }
            });
        }
        static bool HasDiscord()
        {
            foreach(string name in new[]{"Discord","DiscordPTB","DiscordCanary"}) {
                var processes=Process.GetProcessesByName(name);
                foreach(var p in processes) p.Dispose();
                if(processes.Length>0) return true;
            }
            return false;
        }
    }
}
