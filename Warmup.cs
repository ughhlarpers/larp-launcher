using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

sealed class Warmup {
    static readonly string appData=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LarpLauncher");
    static readonly Dictionary<int,Warmup> sessions=new Dictionary<int,Warmup>();
    readonly Queue<string> recent=new Queue<string>();
    readonly bool warm;
    readonly string executable;
    readonly string game;
    readonly Process process;
    string cachePath;

    readonly object startupLock=new object();
    StreamWriter startupLog;
    int startupChars;
    void StartStartupLog(string path){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            startupLog=new StreamWriter(new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.ReadWrite)){AutoFlush=true};
            LogStartup("launcher","VODKA startup "+DateTime.UtcNow.ToString("o")+" | "+executable);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void LogStartup(string stream,string line){
        if(line==null)return;
        lock(startupLock){
            if(startupLog==null || startupChars>=128*1024)return;
            string record="["+stream+"] "+(line.Length>2048?line.Substring(0,2048):line);
            try{startupLog.WriteLine(record);startupChars+=record.Length+2;}catch(IOException){StopStartupLog();}
        }
    }
    void StopStartupLog(){
        lock(startupLock){
            if(startupLog==null)return;
            try{startupLog.Dispose();}catch(IOException){}
            finally{startupLog=null;}
        }
    }
    public static string SessionCache(){lock(sessions){foreach(var session in sessions.Values)return session.cachePath;return null;}}
    readonly PipelineProgress progress=new PipelineProgress("warming up · waiting for queue counts");
    public static PipelineProgress Progress(){lock(sessions){foreach(var item in sessions.Values)if(item.warm)return new PipelineProgress(item.progress.Label){Percent=item.progress.Percent};return null;}}
    bool ready, ending;
    DateTime start;
    int pid;

    Warmup(bool warm,Process process,string game){
        this.warm=warm;this.process=process;executable=process.StartInfo.FileName;this.game=Path.GetFullPath(game);
    }
    internal static void IncludeManaged(List<GameSession> found,string game){
        if(String.IsNullOrWhiteSpace(game))return;
        string title=Path.GetFullPath(game);
        lock(sessions){
            foreach(var current in sessions.Values){
                if(!String.Equals(current.game,title,StringComparison.OrdinalIgnoreCase) ||
                    found.Any(s=>s.Id==current.pid && s.Start==current.start))continue;
                // A crash can remove the WMI command line before Windows releases the process.
                // The handle we acquired at launch still identifies this exact session.
                if(current.process.WaitForExit(0))continue;
                bool hasWindow=GameSession.MainWindow(current.pid)!=IntPtr.Zero;
                found.Add(new GameSession{Id=current.pid,Start=current.start,Executable=current.executable,HasWindow=hasWindow});
            }
        }
    }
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
    static async Task<string> ReadPreparation(StreamReader stream,Action<string> onProgress){
        string line,last="";
        while((line=await stream.ReadLineAsync())!=null){
            if(line.Length>1200)line=line.Substring(0,1200);
            if(!String.IsNullOrWhiteSpace(line)){last=line;onProgress(line);}
        }
        return last;
    }
    internal static async Task PrepareRecorded(ProcessStartInfo info,Action<string> onProgress,System.Threading.CancellationToken token){
        token.ThrowIfCancellationRequested();
        using(var process=Process.Start(info)){
            if(process==null)throw new IOException("Could not start shader preparation.");
            int id=process.Id;
            DateTime started=process.StartTime;
            NativeSocial.BeginPreparing(id,started);
            try{
                using(token.Register(()=>{try{if(!process.HasExited)process.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}})){
                    var output=ReadPreparation(process.StandardOutput,onProgress);
                    var errors=ReadPreparation(process.StandardError,onProgress);
                    await Task.WhenAll(output,errors,Task.Run(()=>process.WaitForExit()));
                    token.ThrowIfCancellationRequested();
                    if(process.ExitCode!=0)throw new IOException("Preparation exited ("+process.ExitCode+"): "+
                        (!String.IsNullOrWhiteSpace(errors.Result)?errors.Result:output.Result));
                }
            }finally{NativeSocial.End(id,started);}
        }
    }
    void Capture(object sender,DataReceivedEventArgs e){
        if(e.Data==null)return;
        LogStartup("stderr",e.Data);
        bool becamePlayable=false;
        lock(sessions){
            if(recent.Count==18)recent.Dequeue();
            recent.Enqueue(e.Data.Length>1200?e.Data.Substring(0,1200):e.Data);
            if(warm){
                progress.Read(e.Data);
                if(!ready && Ready(e.Data)){ready=true;becamePlayable=true;}
            }
        }
        if(becamePlayable)NativeSocial.MarkPlaying(pid,start,DateTime.UtcNow);
        if(!warm)NativeSocial.Report(pid,e.Data);
    }
    public static int Start(ProcessStartInfo info,bool warm,Action<int,DateTime,string> completed,string game){ return StartWithStartupLog(info,warm,completed,game,null); }
    internal static int StartWithStartupLog(ProcessStartInfo info,bool warm,Action<int,DateTime,string> completed,string game,string startupLogPath){
        return StartWithLaunchBadge(info,warm,completed,game,startupLogPath,null);
    }
    internal static int StartWithLaunchBadge(ProcessStartInfo info,bool warm,Action<int,DateTime,string> completed,string game,string startupLogPath,System.Drawing.Icon icon){
        info.RedirectStandardError=true;info.RedirectStandardOutput=true;info.CreateNoWindow=true;
        if(warm){
            string filter=info.EnvironmentVariables["LARP_LOG"]??info.EnvironmentVariables["RUST_LOG"]??"warn";
            info.EnvironmentVariables["LARP_LOG"]=filter+",larp_gpu::pipeline::make=info";
        }
        var process=new Process{StartInfo=info};
        var session=new Warmup(warm,process,game);
        System.Drawing.Icon sessionBadge=null;
        string cache=info.EnvironmentVariables["LARP_CACHE_DIR"];
        if(!String.IsNullOrWhiteSpace(cache))session.cachePath=Storage.Resolve(cache,info.WorkingDirectory);
        process.ErrorDataReceived+=session.Capture;
        process.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){session.LogStartup("stdout",e.Data);};
        if(!String.IsNullOrWhiteSpace(startupLogPath))session.StartStartupLog(startupLogPath);
        try{
            sessionBadge=warm||icon==null?null:(System.Drawing.Icon)icon.Clone();
            process.Start();
            session.pid=process.Id;session.start=process.StartTime;
            lock(sessions)sessions.Add(session.pid,session);
            if(warm)NativeSocial.BeginPreparing(session.pid,session.start);
            else NativeSocial.Begin(session.pid,session.start);
            process.BeginErrorReadLine();process.BeginOutputReadLine();
        }catch{
            session.StopStartupLog();
            NativeSocial.End(session.pid,session.start);
            lock(sessions)sessions.Remove(session.pid);
            process.Dispose();if(sessionBadge!=null)sessionBadge.Dispose();throw;
        }
        Task.Run(()=>session.Finish(completed,sessionBadge));
        return session.pid;
    }
    void Finish(Action<int,DateTime,string> completed,System.Drawing.Icon sessionBadge){
        string error=null;
        try{
            // Parameterless WaitForExit also drains both async readers before the report is saved.
            if(!warm)PlayHistory.Track(process,IceAmd.BuildId(executable),sessionBadge);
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
            StopStartupLog();
            NativeSocial.End(pid,start);
            lock(sessions)sessions.Remove(pid);
            process.Dispose();
            if(sessionBadge!=null)sessionBadge.Dispose();
            completed(pid,start,error);
        }
    }
}
