using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

sealed class Warmup {
    static readonly string appData=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LarpLauncher");
    static readonly Dictionary<int,Warmup> sessions=new Dictionary<int,Warmup>();
    readonly Queue<string> recent=new Queue<string>();
    readonly bool warm;
    readonly string executable;
    string cachePath;
    public static string SessionCache(){lock(sessions){foreach(var session in sessions.Values)return session.cachePath;return null;}}
    readonly PipelineProgress progress=new PipelineProgress("warming up · waiting for queue counts");
    public static PipelineProgress Progress(){lock(sessions){foreach(var item in sessions.Values)if(item.warm)return new PipelineProgress(item.progress.Label){Percent=item.progress.Percent};return null;}}
    bool ready, ending;
    DateTime start;
    int pid;

    Warmup(bool warm,string executable){this.warm=warm;this.executable=executable;}
    public static bool Active { get {lock(sessions)return sessions.Count!=0;} }
    public static string State(GameSession session){
        lock(sessions){
            Warmup current;
            if(sessions.TryGetValue(session.Id,out current) && current.start==session.Start)
                return current.warm?(current.ready?"ready":"warming"):"playing";
        }
        return "";
    }
    public static void MarkEnding(GameSession session){
        lock(sessions){
            Warmup current;
            if(sessions.TryGetValue(session.Id,out current) && current.start==session.Start)current.ending=true;
        }
    }
    internal static bool Ready(string line){
        return line!=null && line.Contains("pipelines: every queued one is made, the title gets its input");
    }
    void Capture(object sender,DataReceivedEventArgs e){
        if(e.Data==null)return;
        lock(sessions){
            if(recent.Count==18)recent.Dequeue();
            recent.Enqueue(e.Data.Length>1200?e.Data.Substring(0,1200):e.Data);
            if(warm){progress.Read(e.Data);if(Ready(e.Data))ready=true;}
        }
    }
    public static int Start(ProcessStartInfo info,bool warm,Action<int,DateTime,string> completed){
        info.RedirectStandardError=true;info.RedirectStandardOutput=true;info.CreateNoWindow=true;
        if(warm){
            string filter=info.EnvironmentVariables["LARP_LOG"]??info.EnvironmentVariables["RUST_LOG"]??"warn";
            info.EnvironmentVariables["LARP_LOG"]=filter+",larp_gpu::pipeline::make=info";
        }
        var session=new Warmup(warm,info.FileName);
        string cache=info.EnvironmentVariables["LARP_CACHE_DIR"];
        if(!String.IsNullOrWhiteSpace(cache))session.cachePath=Storage.Resolve(cache,info.WorkingDirectory);
        var process=new Process{StartInfo=info};
        process.ErrorDataReceived+=session.Capture;
        process.OutputDataReceived+=delegate{};
        try{
            process.Start();
            session.pid=process.Id;session.start=process.StartTime;
            lock(sessions)sessions.Add(session.pid,session);
            process.BeginErrorReadLine();process.BeginOutputReadLine();
        }catch{
            lock(sessions)sessions.Remove(session.pid);
            process.Dispose();throw;
        }
        Task.Run(()=>session.Finish(process,completed));
        return session.pid;
    }
    void Finish(Process process,Action<int,DateTime,string> completed){
        string error=null;
        try{
            // Parameterless WaitForExit also drains both async readers before the report is saved.
            if(!warm)PlayHistory.Track(process,Path.GetFileName(Path.GetDirectoryName(executable)));
            process.WaitForExit();
            bool intentional;
            lock(sessions)intentional=ending;
            if(process.ExitCode!=0 && !intentional){
                var dir=Directory.CreateDirectory(Path.Combine(appData,"reports"));
                string name=pid+"-"+start.ToUniversalTime().Ticks+".log";
                File.WriteAllText(Path.Combine(dir.FullName,name),"runtime: "+executable+"\r\nexit code: 0x"+
                    unchecked((uint)process.ExitCode).ToString("X8")+"\r\n"+String.Join("\r\n",recent));
            }
        }catch(Exception ex){error=ex.Message;}
        finally{
            process.Dispose();
            lock(sessions)sessions.Remove(pid);
            completed(pid,start,error);
        }
    }
}
