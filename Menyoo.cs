using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal static class Menyoo {
    const string Repo = "joeplenty/menyoo-dx12";
    const string Manifest = ".menyoo-files.json";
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
            .Where(s => Tag.IsMatch(s) && File.Exists(Path.Combine(home,s,build,Manifest)))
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
        // The caller resolves the build setting or explicit preset choice.
        string version = Installed(root,build);
        if (version==null) throw new IOException("the Menyoo installation is missing. reinstall it or turn it off");
        string bin = IceAmd.Bin(Path.Combine(Home(root,build),version,build));
        if (!File.Exists(Path.Combine(bin,"dxgi.dll")) || !File.Exists(Path.Combine(bin,RuntimeLayout.FileName(build))))
            throw new IOException("the Menyoo runtime is incomplete. turn Menyoo off to use the original build");
        info.FileName = Path.Combine(bin,RuntimeLayout.FileName(build));
        info.EnvironmentVariables["MENYOO_DX12"]="1";
    }
    internal static bool NeedsUpdate(string installed,string latest) {
        return installed==null || new Version(installed.Substring(1))<new Version(latest.Substring(1));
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
    internal static void CopyFolder(string source,string dest,Action<string,string> copy) {
        Directory.CreateDirectory(dest);
        foreach(string item in Directory.GetFileSystemEntries(source)) {
            var attrs=File.GetAttributes(item);
            if((attrs & FileAttributes.ReparsePoint)!=0) throw new IOException("linked files or folders are unsupported in a Menyoo runtime copy");
            string target=Path.Combine(dest,Path.GetFileName(item));
            if((attrs & FileAttributes.Directory)!=0) CopyFolder(item,target,copy);
            else copy(item,target);
        }
    }
    static void CopyVerified(string source,string dest) {
        File.Copy(source,dest);
        if(Imports.Hash(source)!=Imports.Hash(dest))
            throw new IOException("mod file verification failed: "+Path.GetFileName(source));
    }
    internal static void Commit(string stage,string home,string tag,string build,string manifestName=Manifest) {
        string dest=Path.Combine(home,tag);
        string marker=Path.Combine(build,manifestName);
        string journal=Path.Combine(home,".copying-"+tag);
        // Serialize publication across launcher instances. Closing the handle also releases the lock after a crash.
        using(new FileStream(Path.Combine(home,".install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            if(File.Exists(Path.Combine(dest,marker))) return;
            if(File.Exists(journal)) {
                // Only discard a partial directory created by this installer.
                if(Directory.Exists(dest)) Directory.Delete(dest,true);
                File.Delete(journal);
            }
            if(Directory.Exists(dest) || File.Exists(dest))
                throw new IOException("the mod destination already exists and could not be identified");
            try {
                Directory.Move(stage,dest);
                return;
            } catch(UnauthorizedAccessException) {
                // Some Windows installations allow creating files but deny a directory rename.
            } catch(IOException ex) {
                if(ex.HResult!=unchecked((int)0x80070005)) throw;
            }
            string sourceManifest=Path.Combine(stage,marker);
            string pending=Path.Combine(dest,build,manifestName+"."+Guid.NewGuid().ToString("N"));
            using(File.Create(journal)) {}
            try {
                CopyFolder(stage,dest,(source,target)=>{
                    if(!String.Equals(source,sourceManifest,StringComparison.OrdinalIgnoreCase))
                        CopyVerified(source,target);
                });
                CopyVerified(sourceManifest,pending);
                // Installed() can see the new version only once every file passes verification.
                File.Move(pending,Path.Combine(dest,marker));
            } catch {
                Imports.CleanInstallDirectory(dest);
                throw;
            }
            try { File.Delete(journal); }
            catch(IOException ex) { Trace.WriteLine(ex.Message); }
            catch(UnauthorizedAccessException ex) { Trace.WriteLine(ex.Message); }
        }
    }
    internal static void Install(string root,string build,Release release,LocalModPackage local=null) {
        string home=Home(root,build), prior=Installed(root,build), tag=release.tag_name;
        if(!NeedsUpdate(prior,tag)) return;
        if(Storage.AnyRuntime()) throw new IOException("close the game before installing Menyoo");
        string original=Path.Combine(root,build), bin=IceAmd.Bin(original);
        if(!File.Exists(Path.Combine(bin,RuntimeLayout.FileName(build)))) throw new IOException("choose an installed Windows runtime");
        if(File.Exists(Path.Combine(bin,"dxgi.dll")) || Directory.Exists(Path.Combine(bin,"menyooStuff")))
            throw new IOException("this build already includes a DXGI mod. choose a clean build for Menyoo");
        Directory.CreateDirectory(home);
        string temp=Directory.CreateDirectory(Path.Combine(home,".install-"+Guid.NewGuid().ToString("N"))).FullName;
        try {
            string zip=Path.Combine(temp,"release.zip"), unpack=Path.Combine(temp,"package");
            Asset asset=release.communityAsset;
            if(local!=null)local.CopyPayload(zip);
            else using(var client=Packages.Client()) client.DownloadFile(asset.browser_download_url,zip);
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
            if(prior!=null) {
                string old=Path.Combine(home,prior,build), oldData=Path.Combine(IceAmd.Bin(old),"menyooStuff");
                var defaults=json.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(old,Manifest)));
                if(Directory.Exists(oldData))CopyFolder(oldData,data,(a,b)=>{
                    string hash;
                    if(!defaults.TryGetValue(a.Substring(oldData.Length+1),out hash) || Imports.Hash(a)!=hash) File.Copy(a,b,true);
                });
            }
            File.WriteAllText(Path.Combine(clone,Manifest),json.Serialize(hashes));
            if(Storage.AnyRuntime())throw new IOException("close the game before finishing the update");
            Commit(stage,home,tag,build);
        } finally { Imports.CleanInstallDirectory(temp); }
    }
}
