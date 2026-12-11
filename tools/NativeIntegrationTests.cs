using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.IO.Pipes;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

static partial class NativeIntegrationTests {
    const BindingFlags Any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static Assembly app;
    static Type T(string name){return app.GetType(name,true);}
    static object Call(string type,string method,object target,params object[] args){return T(type).GetMethod(method,Any).Invoke(target,args);}
    static void Check(bool value,string step){if(!value)throw new Exception("Failed "+step);}
    static string Hash(string path){using(var s=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant();}
    static Array One(Type type,object item){var a=Array.CreateInstance(type,1);a.SetValue(item,0);return a;}
    static void Rejected(Action action,string step){try{action();}catch(TargetInvocationException ex){if(ex.InnerException is IOException)return;throw;}throw new Exception("Expected rejection: "+step);}
    static string CrashExplanation(string details){
        var type=T("CrashReport");
        var report=Activator.CreateInstance(type,true);
        type.GetField("Details").SetValue(report,details);
        Call("CrashReport","Explain",report);
        return (string)type.GetField("Explanation").GetValue(report);
    }
    static void ViseCrashSignature(){
        const string fault="larp: unhandled exception 0xc0000005 at vise-menu.asi+0x52943 (read 0x18: nothing mapped there)";
        Check(CrashExplanation(fault).Contains("VISE Menu"),"documented VISE fault");
        foreach(var other in new[]{fault.Replace("52943","52944"),fault.Replace("0xc0000005","0x80000003"),
            "larp: host GPU failure: no breadcrumbs\r\n  #5 vise-menu.asi+0x52943",
            "larp: unhandled exception 0xc0000005 at other.dll+0x123\r\n  #7 vise-menu.asi+0x52943"})
            Check(!CrashExplanation(other).Contains("VISE Menu"),"different fault must keep its own diagnosis");
        Console.WriteLine("PASS VISE crash signature and unrelated GPU, address, exception and stack-frame cases");
    }
    static void ModDependencies(string root){
        var title=Call("StoryMod","Find",null,"Window Title");
        var gps=Call("StoryMod","Find",null,"x3GPS");
        Check((string)Call("StoryMod","LoaderFor",title,root,"1.3.0")=="VISE","VISE dependency for Window Title");
        Check((string)Call("StoryMod","LoaderFor",gps,root,"1.3.0")=="","native x3GPS on LarpCity");
        Check((string)Call("StoryMod","LoaderFor",gps,root,"1.0.10")=="VISE + DLL bridge","bridge guidance on older runtime");
        Rejected(()=>Call("StoryMod","CheckLoaders",null,root,"1.3.0","kerosene",new string[]{"Window Title"}),"competing XInput loaders");
        Call("StoryMod","CheckLoaders",null,root,"1.3.0","kerosene",new string[]{"x3GPS"});
        Call("StoryMod","CheckLoaders",null,root,"1.3.0","no mod",new string[]{"Window Title"});
    }
    static void Import(string root){
        string zip=Path.Combine(root,"fixture.zip");
        using(var archive=ZipFile.Open(zip,ZipArchiveMode.Create))using(var writer=new StreamWriter(archive.CreateEntry("sample.txt").Open()))writer.Write("fixture only");
        string digest="sha256:"+Hash(zip),name="Menyoo-DX12-v3.6.1-Windows-x64.zip";
        var release=Activator.CreateInstance(T("Release"));var asset=Activator.CreateInstance(T("Asset"));
        T("Release").GetField("tag_name").SetValue(release,"v3.6.1");
        T("Asset").GetField("name").SetValue(asset,name);
        T("Asset").GetField("size").SetValue(asset,new FileInfo(zip).Length);
        T("Asset").GetField("digest").SetValue(asset,digest);
        T("Asset").GetField("browser_download_url").SetValue(asset,"https://github.com/joeplenty/menyoo-dx12/releases/download/v3.6.1/"+name);
        T("Release").GetField("assets").SetValue(release,One(T("Asset"),asset));
        object source=Call("RuntimeSource","Parse",null,"https://github.com/joeplenty/menyoo-dx12",null);
        Func<object> match=()=>Call("LocalModPackage","Match",null,zip,null,source,One(T("Release"),release));
        object accepted=match();
        var copy=Path.Combine(root,"copy.zip");Call("LocalModPackage","CopyPayload",accepted,copy);
        Check("sha256:"+Hash(copy)==digest,"verified copy");
        T("Asset").GetField("digest").SetValue(asset,"sha256:"+new string('0',64));
        Rejected(()=>match(),"digest mismatch");
        T("Asset").GetField("digest").SetValue(asset,digest);
        byte[] substituted=File.ReadAllBytes(zip);substituted[30]^=1;File.WriteAllBytes(zip,substituted);
        Rejected(()=>Call("LocalModPackage","CopyPayload",accepted,Path.Combine(root,"changed.zip")),"post-review same-size substitution");
    }
    static byte[] Read(Stream s,int length){var b=new byte[length];for(int i=0;i<length;){int n=s.Read(b,i,length-i);if(n==0)throw new EndOfStreamException();i+=n;}return b;}
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    static Dictionary<string,object> Frame(Stream s,int opcode){var h=Read(s,8);Check(BitConverter.ToInt32(h,0)==opcode,"protocol opcode");int n=BitConverter.ToInt32(h,4);Check(n>=0 && n<65536,"length");return Json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(Read(s,n)));}
    static void Send(Stream pipe,object row){var b=Encoding.UTF8.GetBytes(Json.Serialize(row));pipe.Write(BitConverter.GetBytes(1),0,4);pipe.Write(BitConverter.GetBytes(b.Length),0,4);pipe.Write(b,0,b.Length);}
    static void Presence(string root,string expected){
        Environment.SetEnvironmentVariable("LARP_DISCORD_APPLICATION_ID",null);
        string id=(string)Call("NativeSocial","ApplicationId",null);
        Check(id==expected,"packaged application ID");
        if(expected==null){
            Check(app.GetManifestResourceInfo("discord-application-id.txt")==null,"unregistered fork must omit ID resource");
            var attempts=0;
            var factory=T("NativeSocial").GetField("OpenPipe",Any);var parameter=Expression.Parameter(typeof(int),"index");
            Func<int,object> watch=x=>{Interlocked.Increment(ref attempts);throw new Exception("Unexpected connection");};
            factory.SetValue(null,Expression.Lambda(factory.FieldType,Expression.Convert(Expression.Invoke(Expression.Constant(watch),parameter),T("DiscordPipe")),parameter).Compile());
            var enabled=Activator.CreateInstance(T("ActivityPreferences"),true);T("ActivityPreferences").GetField("Enabled").SetValue(enabled,true);
            DateTime start=DateTime.UtcNow;Call("NativeSocial","SetPreferences",null,root,enabled);Call("NativeSocial","Begin",null,483,start);
            Thread.Sleep(300);Call("NativeSocial","End",null,483,start);Check(attempts==0,"unregistered build must not connect");return;
        }
        string pipeName="larp-integrated-"+Guid.NewGuid().ToString("N");
        var op=T("NativeSocial").GetField("OpenPipe",Any);var index=Expression.Parameter(typeof(int),"index");
        var connector=Expression.Lambda(op.FieldType,Expression.New(T("DiscordPipe").GetConstructor(Any,null,new[]{typeof(string),typeof(int)},null),Expression.Constant(pipeName),Expression.Constant(15)),index);
        op.SetValue(null,connector.Compile());
        var seen=new ManualResetEventSlim(false);
        using(var pipe=new NamedPipeServerStream(pipeName,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)){
            var run=Task.Run(delegate{
                pipe.WaitForConnection();Check((string)Frame(pipe,0)["client_id"]==id,"embedded handshake");Send(pipe,new {cmd="DISPATCH",evt="READY"});
                var set=Frame(pipe,1);var activity=(Dictionary<string,object>)((Dictionary<string,object>)set["args"])["activity"];
                var assets=(Dictionary<string,object>)activity["assets"];
                Check((string)activity["details"]=="Playing Grand Theft Auto VI" && activity.ContainsKey("timestamps") &&
                    !String.IsNullOrWhiteSpace((string)assets["large_image"]) && (string)assets["large_text"]=="LARP Launcher",
                    "integration gameplay card with LARP badge and elapsed time");
                Send(pipe,new {cmd="SET_ACTIVITY",nonce=set["nonce"]});seen.Set();
                var clear=Frame(pipe,1);Check(((Dictionary<string,object>)clear["args"])["activity"]==null,"clear opt-out");
                Send(pipe,new {cmd="SET_ACTIVITY",nonce=clear["nonce"]});
            });
            DateTime now=DateTime.UtcNow;
            Call("NativeSocial","Begin",null,384,now);Thread.Sleep(150);Check(!pipe.IsConnected,"sharing off on fresh profile");
            var p=Activator.CreateInstance(T("ActivityPreferences"),true);T("ActivityPreferences").GetField("Enabled").SetValue(p,true);
            Call("NativeSocial","SetPreferences",null,root,p);Check(seen.Wait(5000),"publishing after opt-in");
            p=Activator.CreateInstance(T("ActivityPreferences"),true);Call("NativeSocial","SetPreferences",null,root,p);
            Check(run.Wait(4500),"opt-out while playing");
            Call("NativeSocial","End",null,384,now);
        }
    }
    public static void Main(string[] args){
        if(args.Length!=2)throw new ArgumentException("Pass the packaged launcher path and expected public ID or 'none'.");
        var root=AppDomain.CurrentDomain.BaseDirectory;
        if(File.Exists(Path.Combine(root,"fixture.zip")) || Directory.Exists(Path.Combine(root,"profile")))throw new IOException("Run this tester from a fresh temporary folder.");
        var path=Path.GetFullPath(args[0]);app=Assembly.Load(File.ReadAllBytes(path));
        const string route="/ughhlarpers/larp-launcher/releases/tag/v";
        var next=new Version(app.GetName().Version.Major+1,0,0);
        foreach(string prefix in new[]{route,"https://github.com"+route})
            Check(next.Equals(Call("Launcher","NewerVersionAtReleaseLink",null,prefix+next)), "new stable update");
        foreach(string link in new[]{route+"0.0.0",route+next+"-rc.1","https://example.com"+route+next,"/other/launcher/releases/tag/v"+next,""})
            Check(Call("Launcher","NewerVersionAtReleaseLink",null,link)==null,"unrelated link, older version or prerelease");
        string expected=args[1]=="none"?null:args[1];Presence(root,expected);Import(root);ModDependencies(root);ModFolderRouting(root);ViseCrashSignature();
        Console.WriteLine("PASS: exact executable "+Hash(path)+". "+(expected==null?"No Discord ID or resource and no IPC connection on opt-in.":"Embedded Discord application ID, opt-out default, mock READY/SET_ACTIVITY/clear.")+" Mod ZIP exact digest accepted and copied, incorrect digest rejected, same-length post-review replacement rejected.");
    }
}
