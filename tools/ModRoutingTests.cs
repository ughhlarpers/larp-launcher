using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;

static partial class NativeIntegrationTests {
    static void Put(string path,string value){
        Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,value);
    }

    static void ModFolderRouting(string root){
        var gps=Call("StoryMod","Find",null,"x3GPS");
        var merit=Call("StoryMod","Find",null,"Meritline");
        var vice=Call("StoryMod","Find",null,"x3Vice");
        const string dilih="1.2.4.2-dilih";
        string[] gpsOnly={"x3GPS"};
        foreach(string build in new[]{"1.3.0","1.3.0-amd",dilih,"1.3-dilih","1.3.1-dilih","iceboerg-4.6.1","minixs-2.1.1","leonida-amd-1.3","import-8b7a60abf27c12cc"}){
            Check((string)Call("StoryMod","EntryFor",merit,build)=="../mods/Achievements.dll","package mods on "+build);
            Check((string)Call("StoryMod","LoaderFor",gps,root,build)=="","native x3GPS on "+build);
            Check((string)Call("StoryMod","EntryFor",vice,build)=="../mods/x3Vice.dll","native menu on "+build);
        }
        foreach(string build in new[]{"1.0.10","leonida-nvidia-1.3","1.99.0","import-1234567812345678"}){
            Check((string)Call("StoryMod","LoaderFor",gps,root,build)=="VISE + DLL bridge","bridge on unverified runtime "+build);
            Check((string)Call("StoryMod","EntryFor",vice,build)=="dxgi.dll","proxy on unverified runtime "+build);
        }
        Check((string)Call("StoryMod","EntryFor",merit,"vodka-0.5.2")==Path.Combine("mods","Achievements.dll"),"VODKA uses executable-adjacent mods");
        Call("StoryMod","CheckLoaders",null,root,dilih,"kerosene",gpsOnly);

        string folder=Path.Combine(root,"profile","story-mods",dilih,"x3GPS");
        Put(Path.Combine(folder,"installed"),"v0.0.9");
        string oldBin=Path.Combine(folder,"v0.0.9",dilih,"bin");
        foreach(string file in new[]{"larp.exe","plugins/dlls/x3GPS.dll","plugins/dll-bridge.asi","xinput1_4.dll","vise_core.dll","vise.ini","profiles/fixture","licenses/fixture"})
            Put(Path.Combine(oldBin,file),"fixture: "+file);
        Put(Path.Combine(oldBin,"plugins/dlls/x3gps.ini"),"preserve my waypoint settings");
        Check((string)Call("StoryMod","LoaderFor",gps,root,dilih)=="VISE + DLL bridge","installed legacy DILIH loader still visible");
        Rejected(()=>Call("StoryMod","CheckLoaders",null,root,dilih,"kerosene",gpsOnly),"legacy DILIH bridge conflicts with Kerosene");
        var play=new ProcessStartInfo();
        Call("StoryMod","Combine",null,root,dilih,play,"no mod",gpsOnly);
        Check(play.FileName==Path.Combine(oldBin,"larp.exe"),"existing preset opens its legacy runtime");
        string baseExe=Path.Combine(root,dilih,"larp.exe");
        Put(baseExe,"inert engine");play.FileName=baseExe;
        Call("StoryMod","Combine",null,root,dilih,play,"Menyoo",gpsOnly);
        string combined=Path.GetDirectoryName(play.FileName);
        Check(File.Exists(Path.Combine(combined,"xinput1_4.dll")) && File.Exists(Path.Combine(combined,"plugins/dlls/x3GPS.dll")),"legacy combined preset retains its loader");

        InstallGpsFixture(root,dilih,gps);
        string native=Path.Combine(folder,"v0.1.0",dilih,"mods","x3gps.ini");
        Check(File.ReadAllText(native)=="preserve my waypoint settings","native update preserves legacy GPS settings");
        Check(File.Exists(Path.Combine(oldBin,"plugins/dlls/x3GPS.dll")),"legacy DILIH bytes preserved");
        Call("StoryMod","CheckLoaders",null,root,dilih,"kerosene",gpsOnly);
        string kero=Path.Combine(root,"kerosene-fixture",dilih,"bin");
        Put(Path.Combine(kero,"xinput1_4.dll"),"Kerosene fixture");Put(Path.Combine(kero,"larp.exe"),"inert engine");
        play.FileName=Path.Combine(kero,"larp.exe");
        Call("StoryMod","Combine",null,root,dilih,play,"kerosene",gpsOnly);
        combined=Path.GetDirectoryName(play.FileName);
        Check(File.ReadAllText(Path.Combine(combined,"xinput1_4.dll"))=="Kerosene fixture" && File.Exists(Path.Combine(combined,"..","mods","x3GPS.dll")) &&
            !File.Exists(Path.Combine(combined,"plugins","dll-bridge.asi")),"Kerosene plus native GPS preserves its own proxy");

        Put(Path.Combine(root,"vodka-0.5.2","vodka.exe"),"inert engine");
        InstallGpsFixture(root,"vodka-0.5.2",gps);
        Call("StoryMod","Apply",gps,root,"vodka-0.5.2",play);
        combined=Path.GetDirectoryName(play.FileName);
        Check(Path.GetFileName(play.FileName)=="vodka.exe" && File.Exists(Path.Combine(combined,"mods","x3GPS.dll")) &&
            !File.Exists(Path.Combine(combined,"..","mods","x3GPS.dll")),"VODKA uses original engine and correct mod folder");
        Console.WriteLine("PASS: reviewed native mod layouts, unverified fallbacks, legacy DILIH bridge upgrade, retained GPS settings, Kerosene combination and VODKA adjacent mods.");
    }

    // An inert local release exercises the real ZIP checking, installer and preset copy paths.
    static void InstallGpsFixture(string root,string build,object gps){
        const string name="x3GPS-v0.1.0.zip",tag="v0.1.0",repo="https://github.com/Alexr03/x3GPS";
        string zip=Path.Combine(root,name);
        if(!File.Exists(zip))using(var archive=ZipFile.Open(zip,ZipArchiveMode.Create)){
            foreach(var file in new[]{"x3GPS.dll","x3gps.ini"})using(var writer=new StreamWriter(archive.CreateEntry(file).Open()))writer.Write("inert fixture");
        }
        var asset=Activator.CreateInstance(T("Asset"));var release=Activator.CreateInstance(T("Release"));
        T("Asset").GetField("name").SetValue(asset,name);T("Asset").GetField("size").SetValue(asset,new FileInfo(zip).Length);
        T("Asset").GetField("digest").SetValue(asset,"sha256:"+Hash(zip));T("Asset").GetField("browser_download_url").SetValue(asset,repo+"/releases/download/"+tag+"/"+name);
        T("Release").GetField("tag_name").SetValue(release,tag);T("Release").GetField("assets").SetValue(release,One(T("Asset"),asset));
        var source=Call("RuntimeSource","Parse",null,repo,null);
        var package=Call("LocalModPackage","Match",null,zip,gps,source,One(T("Release"),release));
        Call("StoryMod","Install",gps,root,build,release,new Func<bool>(()=>false),package);
    }
}
