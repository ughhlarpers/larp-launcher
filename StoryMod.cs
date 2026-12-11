using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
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
    internal static readonly StoryMod ViseMenu=new StoryMod("VISE Menu","letilav0/VISE",@"VISE-Runner-Bundle-[\w.-]+-windows-x64\.zip","plugins/vise-menu.asi");
    const string ViseVersion="0.4.0";
    static Release ReviewedVise(string version,long size,string hash){
        string name="VISE-Runner-Bundle-"+version+"-windows-x64.zip";
        var asset=new Asset{name=name,size=size,digest="sha256:"+hash,
            browser_download_url="https://github.com/letilav0/VISE/releases/download/v"+version+"/"+name};
        return new Release{tag_name="v"+version,assets=new[]{asset},communityAsset=asset};
    }
    static Release ViseBundle(){return ReviewedVise(ViseVersion,4385860,"63ff34f61f2b126630fc43480197d867b86408a5a78d6c2753c1d1d8a7e20e6e");}
    internal static Release[] ReviewedViseBundles(){
        return new[]{ViseBundle(),ReviewedVise("0.3.2",3768827,"0041315ed9634add93ee2ebeb27105f3e9d0e62cf5c114d355ac969be8e21c42")};
    }
    internal static readonly StoryMod[] Catalog={Kerosene,Vice,ViseMenu,Gps,Merit,Editor,Account,Title,Swap};
    internal static StoryMod Find(string name){return Catalog.FirstOrDefault(m=>m.Name==name);}
    internal readonly string Name,Repository;
    readonly string pattern,entry;
    StoryMod(string name,string repo,string asset,string file){Name=name;Repository=repo;pattern=asset;entry=file;}
    public override string ToString(){return Name;}
    bool NeedsVise {get{return this==Editor || this==Account || this==Title;}}
    bool NativeDll {get{return this==Vice || this==Gps || this==Merit;}}
    string FallbackEntry {
        get{return this==Vice?"dxgi.dll":Path.Combine("plugins","dlls",Path.GetFileName(entry));}
    }
    string EntryFor(string build){
        if(!NativeDll)return entry;
        switch(CuratedCatalog.NativeModLayout(build)){
            case "package": return entry;
            case "adjacent": return Path.Combine("mods",Path.GetFileName(entry));
            default: return FallbackEntry;
        }
    }
    string InstalledEntry(string build,string bin){
        string preferred=EntryFor(build);
        if(!NativeDll)return preferred;
        // Older installs can use the bridge even on a now-reviewed native runtime.
        if((this==Gps || this==Merit) && File.Exists(Path.Combine(bin,"plugins","dll-bridge.asi")) &&
           File.Exists(Path.Combine(bin,FallbackEntry)))return FallbackEntry;
        if(File.Exists(Path.Combine(bin,preferred)))return preferred;
        if(File.Exists(Path.Combine(bin,entry)))return entry;
        return File.Exists(Path.Combine(bin,FallbackEntry))?FallbackEntry:preferred;
    }
    bool NeedsBridge(string plugin){return (this==Gps || this==Merit) && plugin==FallbackEntry;}
    string LegacyEntry(string build){
        Version version;
        return !NativeDll || (Version.TryParse(build,out version) && version>=new Version(1,3,0))?entry:FallbackEntry;
    }
    string LoaderForEntry(string plugin){
        if(NeedsBridge(plugin))return "VISE + DLL bridge";
        return NeedsVise?"VISE":"";
    }
    internal string LoaderFor(string root,string build){
        string tag=NativeDll?Installed(root,build):"";
        return LoaderForEntry(tag==""?EntryFor(build):InstalledEntry(build,Path.Combine(Folder(root,build),tag,build,"bin")));
    }
    internal static void CheckLoaders(string root,string build,string menu,string[] extras){
        if(menu!=Kerosene.Name)return;
        foreach(var name in Extras(extras)){
            if(Find(name).LoaderFor(root,build)!="")
                throw new IOException("Use "+name+" in a separate preset from Kerosene. They need different versions of xinput1_4.dll.");
        }
    }
    internal string DependencyNote(string build){
        string loader=LoaderForEntry(EntryFor(build));
        if(loader!="")return " Includes "+loader+" for this mod copy. VISE targets game version 1.0.2.1 for single-player.";
        return "";
    }
    internal static readonly StoryMod[] AddOns={Gps,Merit,Editor,Account,Title,Swap};
    internal static readonly string[] Menus={"Menyoo",Kerosene.Name,Vice.Name,ViseMenu.Name};
    internal static string Description(string name){
        switch(name){
            case "VISE Menu": return "Single-player trainer for game 1.0.2.1. Spawn vehicles, switch characters and teleport.";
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
            case "VISE Menu": return "F4 or Insert · RB + D-pad Left";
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
        CheckLoaders(root,build,primary,names);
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
            if(mod.NativeDll){
                string source=Path.Combine(mod.Folder(root,build),tag,build,"bin");
                string plugin=mod.InstalledEntry(build,source);
                if(plugin!=mod.LegacyEntry(build))fingerprint.Append('|').Append(plugin);
            }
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
                foreach(var name in extras)Find(name).Overlay(root,build,bin,primary==ViseMenu.Name);
                File.WriteAllText(Path.Combine(runtime,marker),fingerprint.ToString());
                Menyoo.Commit(stage,home,key,build,marker);
            }finally{Imports.CleanInstallDirectory(stage);}
        }
        info.FileName=Path.Combine(result,"bin",RuntimeLayout.FileName(build));
    }
    void Overlay(string root,string build,string dest,bool useMenuLoader){
        string source=Path.Combine(Folder(root,build),Installed(root,build),build,"bin");
        string plugin=InstalledEntry(build,source);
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
        bool bridge=NeedsBridge(plugin);
        if(NeedsVise || bridge){
            // The trainer owns its loader and configuration. The 0.4.0 host supports
            // the plugin ABI used by 0.3.2. Other unknown combinations retain hash checks.
            bool compatible=false;
            string host=Path.Combine(dest,"vise_core.dll"),dependency=Path.Combine(source,"vise_core.dll");
            if(useMenuLoader && File.Exists(host) && File.Exists(dependency)){
                string hostHash=Imports.Hash(host),dependencyHash=Imports.Hash(dependency);
                compatible=hostHash==dependencyHash ||
                    (hostHash=="ffe6ce2996e8a93981e0eb60d647c5e9237b1d4aab5bf16f00e7591a9ff3d23b" &&
                     dependencyHash=="d6cbfdacbc998752bf6c19d9351f4e39e14cff321d3946bafb0970704326d882");
            }
            if(!compatible)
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
        if(this==ViseMenu)return ViseBundle();
        return ModUpdate.Check(Name).SupportedPackage();
    }
    static void InstallViseFiles(string bundle,Release release,string bin,bool menu){
        if(File.Exists(Path.Combine(bin,"xinput1_4.dll")))
            throw new IOException("This runtime already has an XInput loader. Choose a clean build for VISE.");
        if(!Regex.IsMatch(release.tag_name??"", @"\Av\d+\.\d+\.\d+\z"))
            throw new InvalidDataException("Unsupported VISE release version.");
        string folder="VISE-Runner-Bundle-"+release.tag_name.Substring(1)+"-windows-x64";
        if(release.communityAsset.name!=folder+".zip")
            throw new InvalidDataException("Choose the VISE Windows x64 runner bundle for this version.");
        string prefix=folder+"/";
        string[] files={"xinput1_4.dll","vise_core.dll","vise.ini","profiles/1.0.2.1.json",
            "profiles/natives.1.0.2.1.json","licenses/VISE.txt","licenses/Luau.txt"};
        using(var zip=ZipFile.OpenRead(bundle)){
            var wanted=menu?files.Concat(new[]{"plugins/vise-menu.asi"}):files;
            if(zip.GetEntry(prefix+"profiles/natives.example.json")!=null)wanted=wanted.Concat(new[]{"profiles/natives.example.json"});
            foreach(string name in wanted){
                var entries=zip.Entries.Where(e=>String.Equals(e.FullName,prefix+name,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
                if(entries.Length!=1 || entries[0].Length<1 || entries[0].Length>64L*1024*1024)
                    throw new InvalidDataException("The VISE package has a missing, duplicated or oversized "+name+".");
                string path=Path.Combine(bin,name);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                entries[0].ExtractToFile(path);
                if(name.EndsWith(".dll") || name.EndsWith(".asi")){
                    try{Imports.CheckWindowsBinary(path);}
                    catch(IOException ex){throw new InvalidDataException("VISE component "+name+" is not a Windows x64 binary.",ex);}
                }
            }
        }
    }
    internal void Install(string root,string build,Release release,Func<bool> running,LocalModPackage local=null){
        string folder=Folder(root,build),original=Path.Combine(root,build);
        if(running())throw new IOException("close the game before installing a mod");
        if(!File.Exists(RuntimeLayout.Executable(root,build)))throw new IOException("the selected runtime is missing");
        Directory.CreateDirectory(folder);
        using(new FileStream(Path.Combine(folder,"install.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
            string old=Installed(root,build),tag=release.tag_name;
            if(old==tag)return;
            string temp=Directory.CreateDirectory(Path.Combine(folder,".stage-"+Guid.NewGuid().ToString("N"))).FullName;
            try{
                string zip=Path.Combine(temp,"download.zip"),unpack=Path.Combine(temp,"unpack"),ready=Path.Combine(temp,"ready");
                string plugin=EntryFor(build);
                ModUpdate.CopyVerifiedPayload(root,release,zip,local);
                bool archive=release.communityAsset.name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase);
                if(archive && this!=ViseMenu)Imports.Extract(zip,unpack,this==Editor?"plugins":null);
                string runtime=Path.Combine(ready,build),bin=Path.Combine(runtime,"bin");
                Menyoo.CopyFolder(original,IceAmd.IsBuild(build)?runtime:bin,File.Copy);
                if(this==ViseMenu){
                    InstallViseFiles(zip,release,bin,true);
                    string defaults=Imports.Hash(Path.Combine(bin,"vise.ini"));
                    const string configStamp=".vise-default-sha256";
                    File.WriteAllText(Path.Combine(runtime,configStamp),defaults);
                    if(old!=""){
                        string config=Path.Combine(folder,old,build,"bin","vise.ini");
                        string oldDefault=Read(Path.Combine(folder,old,build,configStamp));
                        // Prior launcher versions used the 0.3.2 default without recording its hash.
                        if(oldDefault=="" && old=="v0.3.2")oldDefault="adc50389f75a8c5065051f8d81d16e1084f9dc2cdcd319033944fb181411cc47";
                        if(File.Exists(config) && Imports.Hash(config)!=oldDefault)
                            File.Copy(config,Path.Combine(bin,"vise.ini"),true);
                    }
                }
                else if(this==Swap){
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
                        string oldBin=Path.Combine(folder,old,build,"bin");
                        string ini=Path.Combine(oldBin,Path.GetDirectoryName(InstalledEntry(build,oldBin)),"x3gps.ini");
                        File.Copy(old!="" && File.Exists(ini)?ini:Path.Combine(unpack,"x3gps.ini"),Path.Combine(mods,"x3gps.ini"));
                    }
                }
                bool bridge=NeedsBridge(plugin);
                if(NeedsVise || bridge){
                    string bundle=Path.Combine(temp,"vise.zip");
                    var dependency=ViseBundle();
                    ModUpdate.CopyVerifiedPayload(root,dependency,bundle);
                    InstallViseFiles(bundle,dependency,bin,false);
                    string plugins=Directory.CreateDirectory(Path.Combine(bin,"plugins")).FullName;
                    if(this==Editor)Menyoo.CopyFolder(Path.Combine(unpack,"plugins"),plugins,File.Copy);
                    else if(bridge){
                        string bridgeFile=Path.Combine(plugins,"dll-bridge.asi");
                        using(var client=Packages.Client())client.DownloadFile("https://raw.githubusercontent.com/zro-zro-zro-zro/Ignition/3f27a0917be9a16be9ec8f4808205b393fc6641f/bridge/dll-bridge.asi",bridgeFile);
                        if(new FileInfo(bridgeFile).Length!=105472 || !String.Equals(Imports.Hash(bridgeFile),"3226212267e97a1c0b9a9f773161a49c43a40de301fbe66ccf8745f05d7dcbf4",StringComparison.OrdinalIgnoreCase))
                            throw new IOException("VISE bridge download failed verification");
                    }else File.Copy(zip,Path.Combine(bin,plugin));
                }
                if(!File.Exists(Path.Combine(bin,plugin)))throw new IOException("the release is missing its expected mod file");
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
        string bin=Path.Combine(Folder(root,build),tag,build,"bin"),exe=Path.Combine(bin,RuntimeLayout.FileName(build));
        if(tag==""||!File.Exists(exe)||!File.Exists(Path.Combine(bin,InstalledEntry(build,bin))))
            throw new IOException("the mod runtime is incomplete. open story mods and turn it off");
        info.FileName=exe;
    }
}
