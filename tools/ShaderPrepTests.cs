using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
class ShaderPrepTest {
    static BindingFlags Stat = BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static void Assert(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
    static int Main(string[] args){
        if(args.Length==1){
            Console.WriteLine("PROGRESS 1/3");Console.Error.WriteLine("programs 2 translated of 3");
            if(args[0]=="fail"){Console.Error.WriteLine("fixture error");return 17;}
            if(args[0]=="hold")Thread.Sleep(30000);
            return 0;
        }
        var a=Assembly.LoadFrom(args[0]); string root=args[1], bin=Path.Combine(root,"engine folder"), game=Path.Combine(root,"game folder","game_scarlett_master.exe"), cache=Path.Combine(root,"private cache");
        var vodka=a.GetType("VodkaSetup").GetMethod("ShaderPrepInfo",Stat);
        var psi=new ProcessStartInfo(Path.Combine(bin,"vodka.exe"));psi.EnvironmentVariables["LARP_DATA_DIR"]="must not persist";psi.EnvironmentVariables["LARP_DLSS_PATH"]="preserve";
        vodka.Invoke(null,new object[]{psi,game,cache});
        Assert(psi.Arguments=="prepare-shaders \""+Path.GetDirectoryName(game)+"\" --pipelines","exact shader-prep arguments with a spaced directory");
        Assert(psi.WorkingDirectory==bin && psi.EnvironmentVariables["LARP_CACHE_DIR"]==cache && psi.EnvironmentVariables["LARP_GAME_DIR"]==Path.GetDirectoryName(game) && psi.EnvironmentVariables["LARP_SHADER_REPLACE"]==Path.Combine(bin,"shader-replace"),"same engine and explicit per-build cache");
        Assert(!psi.EnvironmentVariables.ContainsKey("LARP_DATA_DIR") && psi.EnvironmentVariables["LARP_DLSS_PATH"]=="preserve","no save path and other settings retained");
        var p=a.GetType("PipelineProgress");object progress=Activator.CreateInstance(p,"test");
        p.GetMethod("Read").Invoke(progress,new object[]{"PROGRESS 1/3"});Assert((int)p.GetField("Percent").GetValue(progress)==33,"structured shader progress parsed");
        p.GetMethod("Read").Invoke(progress,new object[]{"programs 3 translated of 3"});Assert((int)p.GetField("Percent").GetValue(progress)==99,"progress does not imply a successful exit");
        var runner=a.GetType("Warmup").GetMethod("PrepareRecorded",Stat);
        var output=new ConcurrentQueue<string>();
        Func<string,CancellationToken,Task> run=(mode,ct)=>(Task)runner.Invoke(null,new object[]{new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,mode){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true},new Action<string>(output.Enqueue),ct});
        run("pass",CancellationToken.None).GetAwaiter().GetResult();
        Assert(output.Count>=2,"reads both output streams");
        bool failed=false;try{run("fail",CancellationToken.None).GetAwaiter().GetResult();}catch(IOException ex){failed=ex.Message.Contains("17") && ex.Message.Contains("fixture error");}
        Assert(failed,"non-zero exits retain diagnostic output");
        bool canceled=false; using(var c=new CancellationTokenSource(800)){
            var watch=Stopwatch.StartNew();try{run("hold",c.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){canceled=watch.ElapsedMilliseconds<5000;}
        }
        Assert(canceled,"cancel stops only the owned prep process");
        return 0;
    }
}
