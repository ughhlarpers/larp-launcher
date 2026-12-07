using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal static class Menyoo {
    const string Repo = "joeplenty/menyoo-dx12";
    static readonly Regex Tag = new Regex(@"\Av([0-9]+\.[0-9]+\.[0-9]+)\z");
    static string Home(string root, string build) {
        if (!Packages.IsVersion(build)) throw new IOException("choose an installed build first");
        return Path.Combine(root, "profile", "menyoo", build);
    }
    internal static string Installed(string root, string build) {
        if (!Packages.IsVersion(build)) return null;
        string home = Home(root, build);
        if (!Directory.Exists(home)) return null;
        return Directory.GetDirectories(home).Select(Path.GetFileName)
            .Where(s => Tag.IsMatch(s) && File.Exists(Path.Combine(home,s,build,".menyoo-files.json")))
            .OrderByDescending(s => new Version(s.Substring(1))).FirstOrDefault();
    }
    internal static bool Enabled(string root, string build) {
        return Packages.IsVersion(build) && File.Exists(Path.Combine(Home(root,build),"enabled"));
    }
    internal static void Enable(string root, string build, bool enabled) {
        string flag = Path.Combine(Home(root,build),"enabled");
        if (enabled) {
            if (Installed(root,build)==null) throw new IOException("install Menyoo for this build first");
            File.WriteAllText(flag,"enabled");
        } else if (File.Exists(flag)) File.Delete(flag);
    }
    internal static void Apply(string root, string build, ProcessStartInfo info) {
        if (!Enabled(root,build)) return;
        string version = Installed(root,build);
        if (version==null) throw new IOException("the Menyoo installation is missing. reinstall it or turn it off");
        string bin = IceAmd.Bin(Path.Combine(Home(root,build),version,build));
        if (!File.Exists(Path.Combine(bin,"dxgi.dll")) || !File.Exists(Path.Combine(bin,"larp.exe")))
            throw new IOException("the Menyoo runtime is incomplete. turn Menyoo off to use the original build");
        info.FileName = Path.Combine(bin,"larp.exe");
        info.EnvironmentVariables["MENYOO_DX12"]="1";
    }
    internal static Release Latest() {
        using(var client=Packages.Client()) {
            var release = new JavaScriptSerializer().Deserialize<Release>(
                client.DownloadString("https://api.github.com/repos/"+Repo+"/releases/latest"));
            if (release==null || release.draft || release.prerelease || !Tag.IsMatch(release.tag_name??""))
                throw new IOException("no supported stable Menyoo release found");
            string name="Menyoo-DX12-"+release.tag_name+"-Windows-x64.zip";
            release.communityAsset=(release.assets??new Asset[0]).SingleOrDefault(a=>a.name==name &&
                a.browser_download_url=="https://github.com/"+Repo+"/releases/download/"+release.tag_name+"/"+name &&
                a.size>0 && a.size<=256L*1024*1024 && Regex.IsMatch(a.digest??"",@"\Asha256:[0-9a-fA-F]{64}\z"));
            if(release.communityAsset==null) throw new IOException("the stable release has no verified Windows x64 ZIP");
            return release;
        }
    }
    static void CopyFolder(string source,string dest,Action<string,string> copy) {
        Directory.CreateDirectory(dest);
        foreach(string item in Directory.GetFileSystemEntries(source)) {
            var attrs=File.GetAttributes(item);
            if((attrs & FileAttributes.ReparsePoint)!=0) throw new IOException("linked files or folders are unsupported in a Menyoo runtime copy");
            string target=Path.Combine(dest,Path.GetFileName(item));
            if((attrs & FileAttributes.Directory)!=0) CopyFolder(item,target,copy);
            else copy(item,target);
        }
    }
    internal static void Install(string root,string build,Release release) {
        string home=Home(root,build), prior=Installed(root,build), tag=release.tag_name;
        if(prior!=null && new Version(prior.Substring(1))>=new Version(tag.Substring(1))) return;
        if(Storage.AnyRuntime()) throw new IOException("close the game before installing Menyoo");
        string original=Path.Combine(root,build), bin=IceAmd.Bin(original);
        if(!File.Exists(Path.Combine(bin,"larp.exe"))) throw new IOException("choose an installed Windows runtime");
        if(File.Exists(Path.Combine(bin,"dxgi.dll")) || Directory.Exists(Path.Combine(bin,"menyooStuff")))
            throw new IOException("this build already includes a DXGI mod. choose a clean build for Menyoo");
        Directory.CreateDirectory(home);
        string temp=Directory.CreateDirectory(Path.Combine(home,".install-"+Guid.NewGuid().ToString("N"))).FullName;
        try {
            string zip=Path.Combine(temp,"release.zip"), unpack=Path.Combine(temp,"package");
            Asset asset=release.communityAsset;
            using(var client=Packages.Client()) client.DownloadFile(asset.browser_download_url,zip);
            if(new FileInfo(zip).Length!=asset.size || !asset.digest.Equals("sha256:"+Imports.Hash(zip),StringComparison.OrdinalIgnoreCase))
                throw new IOException("Menyoo download verification failed");
            Imports.Extract(zip,unpack);
            string package=Path.Combine(unpack,Path.GetFileNameWithoutExtension(asset.name));
            string stage=Path.Combine(temp,"ready"), clone=Path.Combine(stage,build), target=IceAmd.Bin(clone);
            CopyFolder(original,clone,(a,b)=>File.Copy(a,b));
            File.Copy(Path.Combine(package,"LICENSE"),Path.Combine(clone,".menyoo-license.txt"));
            File.Copy(Path.Combine(package,"dxgi.dll"),Path.Combine(target,"dxgi.dll"));
            string data=Path.Combine(target,"menyooStuff");
            var hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            CopyFolder(Path.Combine(package,"menyooStuff"),data,(a,b)=>{
                File.Copy(a,b); hashes[b.Substring(data.Length+1)]=Imports.Hash(a);
            });
            var json=new JavaScriptSerializer();
            const string manifest=".menyoo-files.json";
            if(prior!=null) {
                string old=Path.Combine(home,prior,build), oldData=Path.Combine(IceAmd.Bin(old),"menyooStuff");
                var defaults=json.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(old,manifest)));
                if(Directory.Exists(oldData))CopyFolder(oldData,data,(a,b)=>{
                    string hash;
                    if(!defaults.TryGetValue(a.Substring(oldData.Length+1),out hash) || Imports.Hash(a)!=hash) File.Copy(a,b,true);
                });
            }
            File.WriteAllText(Path.Combine(clone,manifest),json.Serialize(hashes));
            if(Storage.AnyRuntime())throw new IOException("close the game before finishing the update");
            Directory.Move(stage,Path.Combine(home,tag));
        } finally { Imports.CleanInstallDirectory(temp); }
    }
}
