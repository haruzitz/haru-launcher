using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace HaruLauncher
{
    // A renderer can explicitly show its window despite SW_HIDE. Never switch to this desktop.
    internal sealed class PipelineProcess : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct Startup {
            public int size;
            public string reserved, desktop, title;
            public int x,y,w,h,cols,rows,fill,flags;
            public short show,reservedLength;
            public IntPtr reservedData,input,output,error;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Handles { public IntPtr process,thread; public int pid,tid; }
        [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,int flags,int access,IntPtr security);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool CreateProcess(string exe,StringBuilder command,IntPtr ps,IntPtr ts,bool inherit,
            int flags,IntPtr env,string cwd,ref Startup info,out Handles handles);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h,int ms);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h,out int code);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool TerminateProcess(IntPtr h,int code);
        IntPtr desktop, process;
        public int Pid;
        // Forks keep the upstream environment prefix even when the repository changes.
        internal static string Protocol(string exe)
        {
            if (!File.Exists(exe)) return "";
            bool clancy=false, larp=false, completion=false;
            using (var stream=File.OpenRead(exe)) {
                byte[] bytes=new byte[131072];
                int n;
                string tail="";
                while ((n=stream.Read(bytes,0,bytes.Length))>0) {
                    string data=tail+Encoding.ASCII.GetString(bytes,0,n);
                    clancy |= data.Contains("CLANCY_PRELOAD");
                    larp |= data.Contains("LARP_PRELOAD");
                    completion |= data.Contains("preload done, leaving");
                    tail=data.Substring(Math.Max(0,data.Length-64));
                }
            }
            return !completion || clancy==larp ? "" : clancy ? "CLANCY_" : "LARP_";
        }
        public string LogFile;
        public bool Done { get { return WaitForSingleObject(process,0)==0; } }
        public int ExitCode { get { int code; return GetExitCodeProcess(process,out code)?code:-1; } }
        public void Cancel() {
            if (!Done && !TerminateProcess(process,1223)) throw new Win32Exception();
        }
        public void Dispose() {
            if(process!=IntPtr.Zero) CloseHandle(process);
            if(desktop!=IntPtr.Zero) CloseDesktop(desktop);
            desktop=process=IntPtr.Zero;
        }
        public static PipelineProcess Start(string exe,string root,string game,string prefix)
        {
            var p = new PipelineProcess();
            string name="HaruPipelines_"+Guid.NewGuid().ToString("N");
            var env = new SortedDictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(System.Collections.DictionaryEntry item in Environment.GetEnvironmentVariables())
                env[(string)item.Key]=(string)item.Value;
            env[prefix+"PRELOAD"]="1";
            env[prefix+"PIPELINE_HOLD"]="all";
            env[prefix+"NO_MODS"]="1";
            env[prefix+"LOG"]="info";
            env[prefix+"GAME_DIR"]=game;
            env[prefix+"DATA_DIR"]=Path.Combine(root,"data");
            env[prefix+"CACHE_DIR"]=Path.Combine(root,"cache");
            if(prefix=="CLANCY_") env[prefix+"FSR_PATH"]=Path.Combine(root,"bin","fsr");
            var block=new StringBuilder();
            foreach(var item in env) block.Append(item.Key).Append('=').Append(item.Value).Append((char)0);
            Directory.CreateDirectory(Paths.Logs);
            p.LogFile=Path.Combine(Paths.Logs,"pipelines-"+Path.GetFileName(root)+".log");
            var command=new StringBuilder("\""+exe+"\" run \""+Path.Combine(game,"game_scarlett_master.exe")+"\" --execute --console series-x");
            IntPtr ptr=Marshal.StringToHGlobalUni(block.ToString());
            try {
                p.desktop=CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x01ff,IntPtr.Zero);
                if(p.desktop==IntPtr.Zero) throw new Win32Exception();
                using(var log=new FileStream(p.LogFile,FileMode.Create,FileAccess.Write,FileShare.ReadWrite|FileShare.Inheritable))
                using(var input=new FileStream(p.LogFile,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Inheritable)) {
                    var si=new Startup();
                    si.size=Marshal.SizeOf(si);
                    si.desktop=name;
                    si.flags=0x101;
                    si.output=si.error=log.SafeFileHandle.DangerousGetHandle();
                    si.input=input.SafeFileHandle.DangerousGetHandle();
                    Handles pi;
                    if(!CreateProcess(exe,command,IntPtr.Zero,IntPtr.Zero,true,0x08000400,ptr,root,ref si,out pi))
                        throw new Win32Exception();
                    p.process=pi.process;
                    p.Pid=pi.pid;
                    CloseHandle(pi.thread);
                }
                return p;
            } catch { p.Dispose(); throw; }
            finally { Marshal.FreeHGlobal(ptr); }
        }
    }
}
