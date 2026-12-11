using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading.Tasks;

static class BuildCleanupTests {
    const BindingFlags Static=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
    const BindingFlags Instance=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static Type api, guard;
    static string root;
    static object reviewed;
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateHardLink(string newFile,string existingFile,IntPtr unused);
    static void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
    static object Call(string method,params object[] args){return api.GetMethod(method,Static).Invoke(null,args);}
    static object Get(object row,string name){return row.GetType().GetField(name,Instance).GetValue(row);}
    static void Seed(string build,bool managed){
        var dir=Directory.CreateDirectory(Path.Combine(root,build)).FullName;
        var file=Path.Combine(dir,build.StartsWith("vodka")?"vodka.exe":"larp.exe");
        File.WriteAllBytes(file,new byte[]{17,22,5});
        if(!managed)return;
        string sha;
        using(var hash=SHA256.Create())sha=BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(file))).Replace("-","").ToLowerInvariant();
        Call("RecordFresh",dir,build,reviewed,Version.Parse(build.Substring(6)),sha);
        Check(File.Exists(Path.Combine(dir,".launcher-content.json")),"Receipt missing: "+build);
    }
    static IDictionary<string,object> ByBuild(object rows){
        return ((IEnumerable)rows).Cast<object>().ToDictionary(x=>(string)Get(x,"Build"),StringComparer.OrdinalIgnoreCase);
    }
    static string Why(IDictionary<string,object> rows,string build){return Convert.ToString(Get(rows[build],"Reason"));}
    static void Pin(object protect,string build){((HashSet<string>)Get(protect,"Builds")).Add(build);}
    static Delegate ConstantGuard(object protect){return Expression.Lambda(typeof(Func<>).MakeGenericType(guard),Expression.Constant(protect,guard)).Compile();}
    static Task<long> Apply(object candidates,object protect,Func<bool> running,Action<string> recycle){
        return (Task<long>)Call("Apply",root,candidates,ConstantGuard(protect),running,recycle);
    }
    static void Block(Task<long> task,string test){
        try{task.GetAwaiter().GetResult();throw new InvalidOperationException("Expected protection: "+test);}
        catch(IOException){}
    }
    static void PipelineBlocked(string build,object protect,bool requireRemoved){
        try{Call("PrivatePipelines",root,build,protect,requireRemoved);throw new InvalidOperationException("Expected pipeline protection: "+build);}
        catch(TargetInvocationException ex){if(!(ex.InnerException is IOException))throw;}
    }
    static int Main(string[] args){
        try{
            root=AppDomain.CurrentDomain.BaseDirectory;
            Check(File.Exists(Path.Combine(root,"cleanup-fixture.txt")),"Use isolated test driver");
            var launcher=Assembly.LoadFrom(Path.Combine(root,"LarpLauncher.exe"));
            api=launcher.GetType("BuildCleanup",true);guard=api.GetNestedType("Protection",BindingFlags.NonPublic);
            reviewed=launcher.GetType("CuratedCatalog",true).GetMethod("InstalledBuild",Static).Invoke(null,new object[]{"vodka-0.5.2"});
            foreach(var build in Enumerable.Range(0,10).Select(i=>"vodka-0.5."+i))Seed(build,true);
            Seed("import-1234567890abcdef",false);Seed("vodka-0.5.10",false);
            var profile=Path.Combine(root,"profile");Directory.CreateDirectory(profile);
            Check(!(bool)Call("Enabled",profile),"Default must be off");
            Call("Enable",profile,true);Check((bool)Call("Enabled",profile),"Opt-in did not persist");
            Call("Enable",profile,false);Check(!(bool)Call("Enabled",profile),"Opt-out did not persist");
            object protect=Activator.CreateInstance(guard,true);
            Pin(protect,"vodka-0.5.1");
            var previous=Path.Combine(profile,"previous-preset-1.json");
            File.WriteAllText(previous,"[{\"Build\":\"vodka-0.5.2\"}]");
            Call("ReadPresetFile",previous,protect,false);
            var recent=Path.Combine(profile,"last-play.json");
            File.WriteAllText(recent,"{\"Build\":\"vodka-0.5.3\"}");
            Call("ReadPresetFile",recent,protect,true);
            ((List<string>)Get(protect,"Paths")).Add(Path.Combine(root,"vodka-0.5.4","some-user-file"));
            File.WriteAllBytes(Path.Combine(root,"vodka-0.5.5","vodka.exe"),new byte[]{9,9,9});
            Directory.CreateDirectory(Path.Combine(root,"vodka-0.5.6","mods"));
            string shared=Path.Combine(root,"reference.bin");
            File.WriteAllText(shared,"shared fixture");
            Check(CreateHardLink(Path.Combine(root,"vodka-0.5.7","sidecar.dll"),shared,IntPtr.Zero),"Could not create hard link test case");
            var plan=Call("Plan",root,protect);
            var rows=ByBuild(plan);
            foreach(string pinned in new[]{"vodka-0.5.1","vodka-0.5.2","vodka-0.5.3"})
                Check(Why(rows,pinned).Contains("pinned"),"Preset could be recycled: "+pinned);
            Check(Why(rows,"vodka-0.5.4").StartsWith("Overlaps"),"Protected game/cache location could be recycled");
            Check(Why(rows,"vodka-0.5.5").Contains("changed"),"Same length file change not detected");
            Check(Why(rows,"vodka-0.5.6").Contains("Protected"),"Mod folder not protected");
            Check(Why(rows,"vodka-0.5.7").Contains("linked/shared"),"Hard link not protected");
            Check(Why(rows,"vodka-0.5.8").StartsWith("Keep") && Why(rows,"vodka-0.5.9").StartsWith("Keep"),"Newest and rollback must stay");
            Check(Why(rows,"import-1234567890abcdef").StartsWith("Imported"),"Import treated as managed");
            Check(Why(rows,"vodka-0.5.10").StartsWith("No verified"),"Unknown folder considered managed");
            var candidates=Call("Candidates",plan,"vodka-0.5.9");
            Check(ByBuild(candidates).Keys.Single()=="vodka-0.5.0","Wrong obsolete candidate");
            int calls=0;Action<string> never=path=>{calls++;};
            Block(Apply(candidates,protect,()=>true,never),"running session");
            object newProtect=Activator.CreateInstance(guard,true);
            Pin(newProtect,"vodka-0.5.0");
            Block(Apply(candidates,newProtect,()=>false,never),"pin added after review");
            int checks=0;
            Block(Apply(candidates,protect,()=>++checks>1,never),"game started during review");
            Check(calls==0,"Recycle operation called with active guards");
            var called=new List<string>();
            long total=Apply(candidates,protect,()=>false,called.Add).GetAwaiter().GetResult();
            Check(called.Single()==Path.Combine(root,"vodka-0.5.0") && total==3,"Unexpected plan/apply disposition");
            Block(Apply(candidates,protect,()=>false,path=>{throw new IOException("Windows declined recycling");}),"recycle disabled");
            Check(Directory.Exists(Path.Combine(root,"vodka-0.5.0")) && File.Exists(shared),"Dry-run unexpectedly changed files");
            string pipeline=Path.Combine(profile,@"build-caches\vodka-0.5.0\pipelines");
            string bucket=Directory.CreateDirectory(Path.Combine(pipeline,@"blobs\00")).FullName;
            File.WriteAllText(Path.Combine(bucket,new string('a',30)),"generated test pipeline");
            File.WriteAllText(Path.Combine(pipeline,"created-pipelines.bin"),"generated test index");
            string shaders=Directory.CreateDirectory(Path.Combine(pipeline,@"..\shaders")).FullName;
            File.WriteAllText(Path.Combine(shaders,"keep.txt"),"shader cache");
            var sharedPipeline=Directory.CreateDirectory(Path.Combine(profile,@"cache\pipelines")).FullName;
            File.WriteAllText(Path.Combine(sharedPipeline,"keep.txt"),"shared cache");
            ((List<string>)Get(protect,"Paths")).Add(profile);
            Check((string)Call("PrivatePipelines",root,"vodka-0.5.0",protect,false)==pipeline,"wrong private pipeline scope");
            Check(!(bool)Call("HasPrivatePipelines",root,"vodka-0.5.1"),"shared cache must not count as private");
            PipelineBlocked("vodka-0.5.0",protect,true);
            PipelineBlocked("import-1234567890abcdef",protect,false);
            var explicitCache=(List<string>)Get(protect,"PipelinePaths");
            explicitCache.Add(Path.GetDirectoryName(pipeline));
            PipelineBlocked("vodka-0.5.0",protect,false);
            explicitCache.Clear();
            string unknown=Path.Combine(pipeline,"unique-user-file.txt");
            File.WriteAllText(unknown,"keep");
            PipelineBlocked("vodka-0.5.0",protect,false);
            File.Delete(unknown);
            string linked=Path.Combine(bucket,new string('b',30));
            Check(CreateHardLink(linked,shared,IntPtr.Zero),"Could not prepare pipeline hardlink fixture");
            PipelineBlocked("vodka-0.5.0",protect,false);
            Check(Directory.Exists(pipeline)&&File.Exists(Path.Combine(shaders,"keep.txt"))&&File.Exists(Path.Combine(sharedPipeline,"keep.txt")),"Planning changed protected files");
            Console.WriteLine("PASS separate pipeline scope, shared/override/import exclusions, unknown file/hardlink guard and build-first order.");
            Console.WriteLine("PASS default opt-out, exact managed receipt, two-build retention, current/last/rollback pins, external path, mutated files, mods, hard link, imports, no receipt, active guard, late pin/start, and injected recycle rejection. No real builds moved.");
            // No-receipt installed builds may be explicitly reviewed, never promoted to automatic receipts.
            foreach(var id in new[]{"1.1.8","1.1.9","1.2.0","1.2.1","1.3.0"}){
                var dir=Directory.CreateDirectory(Path.Combine(root,id)).FullName;
                var exe=new byte[128];exe[0]=0x4d;exe[1]=0x5a;exe[60]=64;exe[64]=0x50;exe[65]=0x45;exe[68]=0x64;exe[69]=0x86;
                File.WriteAllBytes(Path.Combine(dir,"larp.exe"),exe);
                var d3d=Directory.CreateDirectory(Path.Combine(dir,"D3D12")).FullName;
                var shader=Directory.CreateDirectory(Path.Combine(dir,"shader-replace")).FullName;
                File.WriteAllText(Path.Combine(d3d,"D3D12Core.dll"),"synthetic");
                File.WriteAllText(Path.Combine(shader,"0011223344556677.compute.dxil"),"synthetic");
            }
            File.WriteAllText(Path.Combine(root,"1.1.9","controls.ini"),"my controls");
            var manual=ByBuild(Call("ManualPlan",root,protect));
            var old=manual["1.1.8"];
            Check((bool)Get(old,"Manual") && Why(manual,"1.1.8").StartsWith("Manual"),"legacy build missed manual review");
            Check(!(bool)Get(manual["1.1.9"],"Manual") && Why(manual,"1.1.9").Contains("controls.ini"),"user settings not protected");
            Check(!(bool)Get(manual["1.2.0"],"Manual"),"legacy rollback should stay");
            Check(!ByBuild(Call("Candidates",Call("ManualPlan",root,protect),null)).ContainsKey("1.1.8"),"manual-only build entered bulk list");
            Func<object,object,Func<bool>,Action<string>,Task<long>> selected=(row,guardSet,live,move)=>
                (Task<long>)Call("ApplyManual",root,row,ConstantGuard(guardSet),live,move);
            Block(selected(old,protect,()=>true,never),"legacy running session");
            object latePin=Activator.CreateInstance(guard,true);Pin(latePin,"1.1.8");
            Block(selected(old,latePin,()=>false,never),"legacy late pin");
            var target=Path.Combine(root,"1.1.8","shader-replace","0011223344556677.compute.dxil");
            File.WriteAllText(target,"Synthetic");
            Block(selected(old,protect,()=>false,never),"same-size change after legacy review");
            File.WriteAllText(target,"synthetic");
            var legacyMoved=new List<string>();
            selected(old,protect,()=>false,legacyMoved.Add).GetAwaiter().GetResult();
            Check(legacyMoved.Single()==Path.Combine(root,"1.1.8"),"wrong legacy disposition");
            Check(File.Exists(target) && !File.Exists(Path.Combine(root,"1.1.8",".launcher-content.json")),"dry-run altered or blessed legacy build");
            Console.WriteLine("PASS explicit legacy inventory, custom controls exclusion, rollback retention, no bulk promotion, live/pin/change guards.");

            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
