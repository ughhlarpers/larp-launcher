using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class Warmup {
    public sealed class Request {
        public string Exe,Arguments,Folder;
        public bool Warm;
        public Dictionary<string,string> Environment;
    }
    static readonly string stateDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LarpLauncher","warmups");
    static string StatePath(int pid,DateTime start) {
        return Path.Combine(stateDir,pid+"-"+start.ToUniversalTime().Ticks+".txt");
    }
    public static string State(GameSession session) {
        string file=StatePath(session.Id,session.Start);
        try {return File.Exists(file)?File.ReadAllText(file):"";}catch(IOException){return "";}
    }
    internal static bool Ready(string line) {
        return line!=null && line.Contains("pipelines: every queued one is made, the title gets its input");
    }
    // A detached monitor owns the pipes, so closing the launcher cannot interrupt the game.
    public static int Start(ProcessStartInfo game,bool warm=true) {
        var request=new Request {Exe=game.FileName,Arguments=game.Arguments,Folder=game.WorkingDirectory,Warm=warm,Environment=new Dictionary<string,string>()};
        foreach(string k in game.EnvironmentVariables.Keys)if(k.StartsWith("LARP_",StringComparison.OrdinalIgnoreCase))request.Environment[k]=game.EnvironmentVariables[k];
        string monitor=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LarpSessionMonitor.exe");
        var helper=new ProcessStartInfo(File.Exists(monitor)?monitor:Application.ExecutablePath,"--warmup-monitor"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true};
        using(var p=Process.Start(helper)) {
            p.StandardInput.WriteLine(new JavaScriptSerializer().Serialize(request));p.StandardInput.Close();
            string response=p.StandardOutput.ReadLine();int pid;
            if(!Int32.TryParse(response,out pid))throw new IOException(response??"warm-up monitor did not start");
            return pid;
        }
    }
    public static void Monitor() {
        string state=null;
        try {
            var req=new JavaScriptSerializer().Deserialize<Request>(Console.ReadLine());
            var info=new ProcessStartInfo(req.Exe,req.Arguments){WorkingDirectory=req.Folder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
            foreach(string key in info.EnvironmentVariables.Keys.Cast<string>().Where(k=>k.StartsWith("LARP_",StringComparison.OrdinalIgnoreCase)).ToArray())info.EnvironmentVariables.Remove(key);
            foreach(var kv in req.Environment)info.EnvironmentVariables[kv.Key]=kv.Value;
            string filter=info.EnvironmentVariables["LARP_LOG"]??info.EnvironmentVariables["RUST_LOG"]??"warn";
            if(req.Warm)info.EnvironmentVariables["LARP_LOG"]=filter+",larp_gpu::pipeline::make=info";
            Directory.CreateDirectory(stateDir);
            using(var p=new Process {StartInfo=info}) {
                bool ready=false;var recent=new Queue<string>();
                p.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e){
                    if(e.Data==null)return;
                    if(recent.Count>=18)recent.Dequeue();recent.Enqueue(e.Data.Length>1200?e.Data.Substring(0,1200):e.Data);
                    if(req.Warm && !ready && Ready(e.Data)){try{File.WriteAllText(state,"ready");ready=true;}catch(IOException){}}
                };
                p.OutputDataReceived+=delegate {};
                p.Start();state=StatePath(p.Id,p.StartTime);File.WriteAllText(state,req.Warm?"warming":"playing");
                p.BeginErrorReadLine();p.BeginOutputReadLine();
                Console.WriteLine(p.Id);Console.Out.Flush();p.WaitForExit();
                if(p.ExitCode!=0 && !File.Exists(state+".ended")){
                    string dir=Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(stateDir),"reports")).FullName;
                    string log=Path.Combine(dir,Path.GetFileNameWithoutExtension(state)+".log");
                    File.WriteAllText(log,"runtime: "+req.Exe+"\r\nexit code: 0x"+unchecked((uint)p.ExitCode).ToString("X8")+"\r\n"+String.Join("\r\n",recent));
                }
            }
        } catch(Exception ex){Console.WriteLine(ex.Message);}
        finally{if(state!=null)try{File.Delete(state);File.Delete(state+".ended");}catch(IOException){}}
    }
    public static void MarkEnding(GameSession s){string f=StatePath(s.Id,s.Start);if(File.Exists(f))File.WriteAllText(f+".ended","");}
}
