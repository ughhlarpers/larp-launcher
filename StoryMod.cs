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
    internal static readonly StoryMod[] AddOns={Gps,Merit,Editor,Account,Title,Swap};
    internal static readonly string[] Menus={"Menyoo",Kerosene.Name,Vice.Name};
    internal static string Description(string name){
        switch(name){
            case "Menyoo": return "Spawn vehicles and arrange objects in the world.";
            case "kerosene": return "Change outfits, characters and vehicles in game.";
            case "x3Vice": return "Teleport, change weapons and manage NPC squads.";
            case "x3GPS": return "Change how GPS routes to your waypoint.";
            case "Meritline": return "Track achievements with an in-game overlay.";
            case "Modmee Character Editor": return "Edit body shape and clothing fit.";
            case "Account Name": return "Show your launcher player name in game.";
            case "Window Title": return "Keep the game window titled Grand Theft Auto VI.";
            case "protagonist swap": return "Replace Jason or Lucia with a side character.";
            case "no mod": return "Launch without a trainer menu.";
            default: return "Follow the selection saved for this build.";
        }
    }
    internal static string Shortcut(string name){
        switch(name){
            case "Menyoo": return "F7 · RB / R1 + D-pad Down";
            case "kerosene": return "F5 on LARP · RB / R1 + D-pad Left";
            case "x3Vice": return "Page Down";
            case "x3GPS": return "Home";
            case "Meritline": return "Ctrl + Shift + F8 · Xbox Guide";
            case "Modmee Character Editor": return "F5";
            case "protagonist swap": return "F5 · RB + D-pad Right";
            case "Account Name":
            case "Window Title": return "Automatic · no shortcut";
            default: return "";
        }
    }
    internal static string Guide(string name){
        string key=Shortcut(name);
        return Description(name)+(key==""?"":Environment.NewLine+"Default: "+key);
    }
    internal static string[] Extras(string[] names){
        names=names??new string[0];
        if(names.Any(n=>!AddOns.Any(m=>m.Name==n)))throw new IOException("unknown add-on in preset");
        return AddOns.Select(m=>m.Name).Where(names.Contains).ToArray();
    }
    internal static void Combine(string root,string build,ProcessStartInfo info,string primary,string[] names){
        var extras=Extras(names).Where(n=>n!=primary).ToArray();
        if(extras.Length==0)return;
        // A lone add-on already has a complete, independently installed runtime.
        if(primary=="no mod" && extras.Length==1){Find(extras[0]).Apply(root,build,info);return;}
        string primaryBin=Path.GetDirectoryName(info.FileName);
        bool flat=primary=="Menyoo" || primary=="no mod";
        flat=flat && !IceAmd.IsBuild(build);
        string primaryRoot=flat?primaryBin:Path.GetDirectoryName(primaryBin);
        var fingerprint=new System.Text.StringBuilder(primaryRoot);
        foreach(var name in extras){
            var mod=Find(name);string tag=mod.Installed(root,build);
            if(tag=="")throw new IOException("download "+name+" for "+build+" in the preset editor first");
            fingerprint.Append('|').Append(name).Append('|').Append(tag);
        }
        string key;
        using(var sha=System.Security.Cryptography.SHA256.Create())
            key=BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(fingerprint.ToString()))).Replace("-","").Substring(0,24);
        string home=Directory.CreateDirectory(Path.Combine(root,"profile","mod-sets")).FullName;
        const string marker=".preset-ready";
        string result=Path.Combine(home,key,build);
        if(!File.Exists(Path.Combine(result,marker))){
            string stage=Directory.CreateDirectory(Path.Combine(home,".stage-"+Guid.NewGuid().ToString("N"))).FullName;
            try{
                string runtime=Path.Combine(stage,build),bin=Path.Combine(runtime,"bin");
                Menyoo.CopyFolder(primaryRoot,flat?bin:runtime,File.Copy);
                foreach(var name in extras)Find(name).Overlay(root,build,bin);
                File.WriteAllText(Path.Combine(runtime,marker),fingerprint.ToString());
                Menyoo.Commit(stage,home,key,build,marker);
            }finally{Imports.CleanInstallDirectory(stage);}
        }
        info.FileName=Path.Combine(result,"bin","larp.exe");
    }
    void Overlay(string root,string build,string dest){
        string source=Path.Combine(Folder(root,build),Installed(root,build),build,"bin");
        string plugin=EntryFor(build);
        Action<string,string> merge=(from,to)=>{
            if(File.Exists(to)){
                if(Imports.Hash(from)!=Imports.Hash(to))throw new IOException(Name+" needs a different "+Path.GetFileName(to)+". Choose another combination.");
            }else File.Copy(from,to);
        };
        Action<string> copy=relative=>{
            string from=Path.Combine(source,relative),to=Path.Combine(dest,relative);
            if(Directory.Exists(from)){Menyoo.CopyFolder(from,to,merge);return;}
            Directory.CreateDirectory(Path.GetDirectoryName(to));merge(from,to);
        };
        copy(plugin);
        if(this==Gps)copy(Path.Combine(Path.GetDirectoryName(plugin),"x3gps.ini"));
        if(this==Swap && File.Exists(Path.Combine(source,"protagonist-swap.ini")))copy("protagonist-swap.ini");
        bool bridge=!NativeMods(build) && (this==Gps || this==Merit);
        if(NeedsVise || bridge){
            foreach(var part in new[]{"xinput1_4.dll","vise_core.dll","vise.ini","profiles","licenses"})copy(part);
            if(bridge)copy("plugins/dll-bridge.asi");
            if(this==Editor)copy("plugins");
        }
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
    internal bool Recognizes(string file){return Regex.IsMatch(file??"", @"\A(?:"+pattern+@")\z");}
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
    internal void Install(string root,string build,Release release,Func<bool> running,LocalModPackage local=null){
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
                if(local!=null)local.CopyPayload(zip);else Download(release,zip);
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
