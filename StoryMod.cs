using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

using System.Web.Script.Serialization;



sealed class StoryMod {
    internal static readonly StoryMod Swap=new StoryMod("protagonist swap","Sweet-Victory/protagonist-swap-mod",@"ProtagonistSwapMod-[\w.-]+\.zip","winmm.dll");
    internal static readonly StoryMod Kerosene=new StoryMod("kerosene","ACDevkit/Kerosene",@"Kerosene-[\w.-]+-larp\.zip","xinput1_4.dll");
    static readonly StoryMod Vice=new StoryMod("x3Vice","Alexr03/x3Vice",@"x3Vice-v[\w.-]+\.zip","../mods/x3Vice.dll");
    static readonly StoryMod Gps=new StoryMod("x3GPS","Alexr03/x3GPS",@"x3GPS-v[\w.-]+\.zip","../mods/x3GPS.dll");
    static readonly StoryMod Merit=new StoryMod("Meritline","iamdopamine/Meritline",@"Achievements\.dll","../mods/Achievements.dll");
    static readonly StoryMod Editor=new StoryMod("Modmee Character Editor","Modmee/modmee-character-editor",@"ModmeeCharacterEditor-[\w.-]+\.zip","plugins/modmee.asi");
    static readonly StoryMod Account=new StoryMod("Account Name","zro-zro-zro-zro/Account-Name",@"account-name\.asi","plugins/account-name.asi");
    static readonly StoryMod Title=new StoryMod("Window Title","zro-zro-zro-zro/Window-Title",@"window-title\.asi","plugins/window-title.asi");
    static readonly StoryMod Vise=new StoryMod("VISE","letilav0/VISE",@"VISE-Runner-Bundle-[\w.-]+-windows-x64\.zip","vise_core.dll");
    internal static readonly StoryMod[] Catalog={Kerosene,Vice,Gps,Merit,Editor,Account,Title,Swap};
    internal static StoryMod Find(string name){return Catalog.FirstOrDefault(m=>m.Name==name);}
    internal readonly string Name,Repository;
    readonly string pattern,entry;
    StoryMod(string name,string repo,string asset,string file){Name=name;Repository=repo;pattern=asset;entry=file;}
    public override string ToString(){return Name;}
    bool NeedsVise {get{return this==Editor || this==Account || this==Title;}}
    bool NativeMods(string build){
        Version v;return Version.TryParse(build,out v) && v>=new Version(1,3,0);
    }
    string EntryFor(string build){
        if(NativeMods(build))return entry;
        if(this==Vice)return "dxgi.dll";
        if(this==Gps || this==Merit)return Path.Combine("plugins","dlls",Path.GetFileName(entry));
        return entry;
    }
    internal string DependencyNote(string build){
        bool bridge=!NativeMods(build) && (this==Gps || this==Merit);
        if(bridge)return " It also downloads VISE and Ignition's pinned DLL bridge for this runtime.";
        if(NeedsVise)return " It also downloads the VISE loader from letilav0/VISE.";
        if(this==Merit)return " Meritline v1.0.0 is an upstream prerelease.";
        return "";
    }
    static string Home(string root,string build){
        if(!Packages.IsVersion(build))throw new IOException("choose an installed build first");
        return Path.Combine(root,"profile","story-mods",build);
    }
    string Folder(string root,string build){return Path.Combine(Home(root,build),Name);}
    static string Read(string path){return File.Exists(path)?File.ReadAllText(path).Trim():"";}
    static void Write(string path,string value){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+"."+Guid.NewGuid().ToString("N");
        try{File.WriteAllText(temp,value);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static StoryMod Selected(string root,string build){
        if(!Packages.IsVersion(build))return null;
        string name=Read(Path.Combine(Home(root,build),"selected"));
        return Find(name);
    }
    internal string Installed(string root,string build){
        string tag=Read(Path.Combine(Folder(root,build),"installed"));
        return ValidTag(tag)?tag:"";
    }
    static bool ValidTag(string tag){return Regex.IsMatch(tag??"",@"\A[a-zA-Z0-9][a-zA-Z0-9._-]{0,60}\z");}
    internal void Select(string root,string build,bool enabled){
        if(enabled && Installed(root,build)=="")throw new IOException("install the mod first");
        Write(Path.Combine(Home(root,build),"selected"),enabled?Name:"");
    }
    internal Release Latest(){
        using(var client=Packages.Client()){
            var r=new JavaScriptSerializer().Deserialize<Release>(client.DownloadString("https://api.github.com/repos/"+Repository+(this==Merit?"/releases/tags/v1.0.0":"/releases/latest")));
            if(r==null || r.draft || !ValidTag(r.tag_name))throw new IOException("no supported release found");
            r.communityAsset=(r.assets??new Asset[0]).SingleOrDefault(a=>Regex.IsMatch(a.name??"",@"\A(?:"+pattern+@")\z") &&
                a.browser_download_url=="https://github.com/"+Repository+"/releases/download/"+r.tag_name+"/"+a.name &&
                a.size>0 && a.size<256L*1024*1024 && Regex.IsMatch(a.digest??"",@"\Asha256:[0-9a-fA-F]{64}\z"));
            if(r.communityAsset==null)throw new IOException("no verified CNF package found");
            return r;
        }
    }
    internal void Install(string root,string build,Release release,Func<bool> running){
        string folder=Folder(root,build),original=Path.Combine(root,build);
        if(running())throw new IOException("close the game before installing a mod");
        if(!File.Exists(Path.Combine(IceAmd.Bin(original),"larp.exe")))throw new IOException("the selected runtime is missing");
        Directory.CreateDirectory(folder);
        using(new FileStream(Path.Combine(folder,"install.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
            string old=Installed(root,build),tag=release.tag_name;
            if(old==tag)return;
            string temp=Directory.CreateDirectory(Path.Combine(folder,".stage-"+Guid.NewGuid().ToString("N"))).FullName;
            try{
                string zip=Path.Combine(temp,"download.zip"),unpack=Path.Combine(temp,"unpack"),ready=Path.Combine(temp,"ready");
                string plugin=EntryFor(build);
                Download(release,zip);
                bool archive=release.communityAsset.name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase);
                if(archive)Imports.Extract(zip,unpack,this==Editor?"plugins":null);
                string runtime=Path.Combine(ready,build),bin=Path.Combine(runtime,"bin");
                Menyoo.CopyFolder(original,IceAmd.IsBuild(build)?runtime:bin,File.Copy);
                if(this==Swap){
                    File.Copy(Path.Combine(unpack,"for-CNF","winmm.dll"),Path.Combine(bin,"winmm.dll"));
                    if(old!=""){
                        string ini=Path.Combine(folder,old,build,"bin","protagonist-swap.ini");
                        if(File.Exists(ini))File.Copy(ini,Path.Combine(bin,"protagonist-swap.ini"),true);
                    }
                }else if(this==Kerosene){
                    string mods=Path.Combine(runtime,"mods"),payload=Path.Combine(unpack,"mods");
                    if(Directory.Exists(mods) || !File.Exists(Path.Combine(payload,"ViceHook.dll")) || !File.Exists(Path.Combine(payload,"Kerosene.asi")) || !Directory.Exists(Path.Combine(payload,"Kerosene")))
                        throw new IOException("incompatible mods folder or incomplete Kerosene package");
                    File.Copy(Path.Combine(unpack,"bin","xinput1_4.dll"),Path.Combine(bin,"xinput1_4.dll"));
                    Menyoo.CopyFolder(payload,mods,File.Copy);
                    if(old!=""){
                        string settings=Path.Combine(folder,old,build,"mods","Kerosene","settings.ini");
                        if(File.Exists(settings))File.Copy(settings,Path.Combine(mods,"Kerosene","settings.ini"),true);
                    }
                }
                if(this==Vice || this==Gps || this==Merit){
                    string mods=Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(bin,plugin))).FullName;
                    File.Copy(archive?Path.Combine(unpack,Path.GetFileName(entry)):zip,Path.Combine(bin,plugin));
                    if(this==Vice)Menyoo.CopyFolder(Path.Combine(unpack,"x3viceStuff"),Path.Combine(mods,"x3viceStuff"),File.Copy);
                    if(this==Gps){
                        string ini=Path.Combine(folder,old,build,"bin",Path.GetDirectoryName(plugin),"x3gps.ini");
                        File.Copy(old!="" && File.Exists(ini)?ini:Path.Combine(unpack,"x3gps.ini"),Path.Combine(mods,"x3gps.ini"));
                    }
                }
                bool bridge=!NativeMods(build) && (this==Gps || this==Merit);
                if(NeedsVise || bridge){
                    string bundle=Path.Combine(temp,"vise.zip"),files=Path.Combine(Path.GetTempPath(),"lv-"+Guid.NewGuid().ToString("N"));
                    try{
                        var dep=Vise.Latest();Download(dep,bundle);Imports.Extract(bundle,files);
                        string source=Path.Combine(files,Path.GetFileNameWithoutExtension(dep.communityAsset.name));
                        foreach(string name in new[]{"xinput1_4.dll","vise_core.dll","vise.ini"})File.Copy(Path.Combine(source,name),Path.Combine(bin,name));
                        foreach(string name in new[]{"profiles","licenses"})Menyoo.CopyFolder(Path.Combine(source,name),Path.Combine(bin,name),File.Copy);
                        string plugins=Directory.CreateDirectory(Path.Combine(bin,"plugins")).FullName;
                        if(this==Editor)Menyoo.CopyFolder(Path.Combine(unpack,"plugins"),plugins,File.Copy);
                        else if(bridge){
                            string bridgeFile=Path.Combine(plugins,"dll-bridge.asi");
                            using(var client=Packages.Client())client.DownloadFile("https://raw.githubusercontent.com/zro-zro-zro-zro/Ignition/3f27a0917be9a16be9ec8f4808205b393fc6641f/bridge/dll-bridge.asi",bridgeFile);
                            if(new FileInfo(bridgeFile).Length!=105472 || !String.Equals(Imports.Hash(bridgeFile),"3226212267e97a1c0b9a9f773161a49c43a40de301fbe66ccf8745f05d7dcbf4",StringComparison.OrdinalIgnoreCase))
                                throw new IOException("VISE bridge download failed verification");
                        }else File.Copy(zip,Path.Combine(bin,plugin));
                    }finally{Imports.CleanInstallDirectory(files);}
                }
                if(!File.Exists(Path.Combine(bin,EntryFor(build))))throw new IOException("the release is missing its expected mod file");
                if(running())throw new IOException("close the game before finishing installation");
                const string marker=".story-mod-complete";
                File.WriteAllText(Path.Combine(runtime,marker),tag);
                Menyoo.Commit(ready,folder,tag,build,marker);
                Write(Path.Combine(folder,"installed"),tag);
            }finally{Imports.CleanInstallDirectory(temp);}
        }
    }
    static void Download(Release release,string file){
        var asset=release.communityAsset;
        using(var client=Packages.Client())client.DownloadFile(asset.browser_download_url,file);
        if(new FileInfo(file).Length!=asset.size || !asset.digest.Equals("sha256:"+Imports.Hash(file),StringComparison.OrdinalIgnoreCase))
            throw new IOException("mod download failed verification");
    }
    internal void Apply(string root,string build,ProcessStartInfo info){
        string tag=Installed(root,build);
        string bin=Path.Combine(Folder(root,build),tag,build,"bin"),exe=Path.Combine(bin,"larp.exe");
        if(tag==""||!File.Exists(exe)||!File.Exists(Path.Combine(bin,EntryFor(build))))
            throw new IOException("the mod runtime is incomplete. open story mods and turn it off");
        info.FileName=exe;
    }
}
