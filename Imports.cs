using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

static class Imports {
    internal static void CleanInstallDirectory(string path) {
        // Cleanup must preserve both a committed installation and the original install error.
        try { if(Directory.Exists(path)) Directory.Delete(path,true); }
        catch(UnauthorizedAccessException ex) { Trace.WriteLine(ex.Message); }
        catch(IOException ex) { Trace.WriteLine(ex.Message); }
    }
    internal static string Hash(string path) {
        using (var stream=File.OpenRead(path))
        using (var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
    }
    internal static void Extract(string file,string dest,string folderPrefix=null) {
        long total=0;
        using(var zip=ZipFile.OpenRead(file)) {
            if(zip.Entries.Count>50000) throw new IOException("too many files in zip");
            foreach(var entry in zip.Entries) {
                string name=entry.FullName.Replace('\\','/');
                if(folderPrefix!=null && !name.StartsWith(folderPrefix+"/",StringComparison.Ordinal))continue;
                var parts=name.TrimEnd('/').Split('/');
                if(parts.Any(s=>s.Length==0 || s.EndsWith(".") || s.EndsWith(" ") || s.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                    Regex.IsMatch(s,@"^(con|prn|aux|nul|com[1-9]|lpt[1-9])(?:\.|$)",RegexOptions.IgnoreCase)))
                    throw new IOException("invalid zip path");
                string target=Path.GetFullPath(Path.Combine(dest,String.Join(Path.DirectorySeparatorChar.ToString(),parts)));
                if(!target.StartsWith(dest+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) throw new IOException("invalid zip path");
                if(name.EndsWith("/")) { Directory.CreateDirectory(target); continue; }
                total=checked(total+entry.Length);
                if(total>4L*1024*1024*1024) throw new IOException("package exceeds 4 gib");
                Directory.CreateDirectory(Path.GetDirectoryName(target)); entry.ExtractToFile(target);
            }
        }
    }
    static string Fetch(string url,string temp) {
        Uri uri;
        if(!Uri.TryCreate(url.Trim(),UriKind.Absolute,out uri) || uri.Scheme!="https" || (!RuntimeSource.KnownHost(uri.Host) && uri.Host!="fluxerusercontent.com") || !uri.IsDefaultPort || uri.UserInfo!="")
            throw new IOException("enter a supported HTTPS repository URL or a Fluxer attachment ZIP link");
        if(uri.Host=="fluxerusercontent.com"){
            if(!Regex.IsMatch(uri.AbsolutePath,@"\A/attachments/[0-9]+/[0-9]+/[^/]+\.zip\z",RegexOptions.IgnoreCase))
                throw new IOException("paste the full Fluxer attachment ZIP link");
            string zipPath=Path.Combine(temp,"download.zip");
            try{using(var client=Packages.Client())client.DownloadFile(uri,zipPath);}
            catch(WebException ex){
                var response=ex.Response as HttpWebResponse;
                if(response!=null && (response.StatusCode==HttpStatusCode.Forbidden || response.StatusCode==HttpStatusCode.NotFound))
                    throw new IOException("attachment unavailable. copy a fresh Fluxer link or use import zip.");
                throw;
            }
            return zipPath;
        }
        var p=uri.AbsolutePath.Trim('/').Split('/');
        if(p.Length<2)throw new IOException("invalid repository");
        string ignored;
        var source=RuntimeSource.Parse(uri.GetLeftPart(UriPartial.Authority)+"/"+p[0]+"/"+p[1],out ignored);
        if(source==null)throw new IOException("unsupported repository");
        bool forgejo=!source.IsGitHub;
        string api=source.Api;
        string archive=source.Repository+"/archive/";
        long expectedSize=0;
        string download=api+"/zipball", expected=null;
        if(forgejo && p.Length==2) {
            using(var client=Packages.Client()) {
                var meta=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(client.DownloadString(api));
                download=archive+Uri.EscapeDataString((string)meta["default_branch"])+".zip";
            }
        }
        if(p.Length>2) {
            if(p[2]=="archive" && p.Last().EndsWith(".zip",StringComparison.OrdinalIgnoreCase)) download=source.Repository+"/"+String.Join("/",p.Skip(2));
            else if(p[2]=="releases" && p.Length>=5 && p[3]=="download" && p.Last().EndsWith(".zip",StringComparison.OrdinalIgnoreCase)) {
                string tag=String.Join("/",p.Skip(4).Take(p.Length-5));
                using(var client=Packages.Client()) {
                    var release=new JavaScriptSerializer().Deserialize<Release>(client.DownloadString(api+"/releases/tags/"+tag));
                    if(release==null || release.draft || release.assets==null || release.tag_name!=Uri.UnescapeDataString(tag))
                        throw new IOException("repository could not verify the release tag");
                    release.source=source;
                    string filename=Uri.UnescapeDataString(p.Last());
                    var asset=release.assets.SingleOrDefault(a=>a!=null && a.name==filename && source.OwnsAsset(release,a));
                    if(asset==null)throw new IOException("repository could not verify the release asset");
                    expected=Packages.Digest(release,asset);
                    if(expected==null)throw new IOException("no matching SHA-256 published for this release asset");
                    expectedSize=asset.size;
                    download=asset.browser_download_url;
                }
            } else {
                int offset=forgejo && p.Length>=5 && p[2]=="src" && (p[3]=="branch" || p[3]=="tag" || p[3]=="commit")?4:p[2]=="tree" || p[2]=="commit"?3:p.Length>=4 && p[2]=="releases" && p[3]=="tag"?4:0;
                if(offset==0 || offset>=p.Length) throw new IOException("use a repository, branch, commit, release tag or zip link");
                string revision=String.Join("/",p.Skip(offset));
                download=forgejo?archive+revision+".zip":download+"/"+revision;
            }
        }
        string zip=Path.Combine(temp,"download.zip");
        using(var client=Packages.Client()) client.DownloadFile(download,zip);
        if(expected!=null && (new FileInfo(zip).Length!=expectedSize || !String.Equals("sha256:"+Hash(zip),expected,StringComparison.OrdinalIgnoreCase)))
            throw new IOException("release package checksum mismatch");
        return zip;
    }
    static void Agility(string stage,string temp) {
        const string url="https://api.nuget.org/v3-flatcontainer/microsoft.direct3d.d3d12/1.620.2/microsoft.direct3d.d3d12.1.620.2.nupkg";
        string pkg=Path.Combine(temp,"agility.nupkg");
        using(var client=Packages.Client()) client.DownloadFile(url,pkg);
        if(Hash(pkg)!="70489669c2bbeaf318b62d72b0ac3e753d521387bfc848c9763791c4e920bfcc") throw new IOException("direct3d package checksum mismatch");
        string dir=Path.Combine(stage,"D3D12");Directory.CreateDirectory(dir);
        using(var zip=ZipFile.OpenRead(pkg))
            foreach(string name in new[]{"build/native/bin/x64/D3D12Core.dll","build/native/bin/x64/d3d12SDKLayers.dll","LICENSE.txt","LICENSE-CODE.txt"})
                zip.GetEntry(name).ExtractToFile(Path.Combine(dir,Path.GetFileName(name)));
    }
    public static void Runtime(string root,string stage) {
        var options=new[]{Path.Combine(root,"1.0.8"),root}.Concat(Directory.GetDirectories(root).Where(d=>Packages.IsVersion(Path.GetFileName(d))));
        foreach(string part in new[]{"D3D12","shader-replace"}) {
            string dest=Path.Combine(stage,part);
            if(Directory.Exists(dest)) continue;
            var src=options.Select(d=>Path.Combine(d,part)).FirstOrDefault(Directory.Exists);
            if(src==null) throw new IOException("first import a complete runtime zip or build a source repository to supply "+part);
            Packages.CopyTree(src,dest);
        }
        if(!File.Exists(Path.Combine(stage,"D3D12","D3D12Core.dll")) || !Directory.EnumerateFiles(Path.Combine(stage,"shader-replace"),"*.dxil").Any())
            throw new IOException("incomplete graphics runtime");
    }
    static string Cargo() {
        var paths=new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".cargo","bin")}.Concat((Environment.GetEnvironmentVariable("PATH")??"").Split(';'));
        return paths.Where(Path.IsPathRooted).Select(p=>Path.Combine(p.Trim('"'),"cargo.exe")).FirstOrDefault(File.Exists);
    }
    internal static void CheckWindowsBinary(string path) {
        using(var reader=new BinaryReader(File.OpenRead(path))){
            var stream=reader.BaseStream;
            if(stream.Length>=64 && reader.ReadUInt16()==0x5a4d){
                stream.Position=60;
                int header=reader.ReadInt32();
                if(header>=64 && header<=stream.Length-24){
                    stream.Position=header;
                    if(reader.ReadUInt32()==0x4550 && reader.ReadUInt16()==0x8664)return;
                }
            }
            throw new IOException("larp.exe is not a Windows x64 runtime. Choose the Windows x64 package.");
        }
    }
    static readonly HashSet<string> RuntimeStateFolders = new HashSet<string>(
        new[]{"cache","logs","backups","data"}, StringComparer.OrdinalIgnoreCase);

    static IEnumerable<string> RuntimeCandidates(string root) {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0) {
            string folder = pending.Pop();
            string runtime = Path.Combine(folder,"larp.exe");
            if (File.Exists(runtime)) yield return runtime;
            foreach (string child in Directory.EnumerateDirectories(folder))
                if (!RuntimeStateFolders.Contains(Path.GetFileName(child))) pending.Push(child);
        }
    }

    public static string Install(string root,string source,Func<bool> approveBuild,Asset reviewed=null) {
        string temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"larp-import-"+Guid.NewGuid().ToString("N"))).FullName;
        string stage=Path.Combine(root,".install-"+Guid.NewGuid().ToString("N"));
        try {
            string zip;
            if(reviewed==null)zip=File.Exists(source)?source:Fetch(source,temp);
            else{
                zip=Path.Combine(temp,"download.zip");
                using(var client=Packages.Client())client.DownloadFile(reviewed.browser_download_url,zip);
                if(new FileInfo(zip).Length!=reviewed.size)throw new IOException("download size differs from the reviewed release");
            }
            string digest=Hash(zip);
            if(reviewed!=null && !String.Equals("sha256:"+digest,reviewed.digest,StringComparison.OrdinalIgnoreCase))
                throw new IOException("download checksum differs from the reviewed release");
            string key="import-"+digest.Substring(0,16);
            if(File.Exists(Path.Combine(root,key,"larp.exe"))) return key;
            string unpack=Directory.CreateDirectory(Path.Combine(temp,"package")).FullName;
            Extract(zip,unpack);
            var bins=RuntimeCandidates(unpack).Take(2).ToArray();
            if(bins.Length>1) throw new IOException("zip contains multiple runtimes; import the desired runtime separately");
            if(bins.Length==1) {CheckWindowsBinary(bins[0]);Packages.CopyTree(Path.GetDirectoryName(bins[0]),stage);}
            else {
                var manifests=Directory.GetFiles(unpack,"Cargo.toml",SearchOption.AllDirectories)
                    .Select(Path.GetDirectoryName).Where(d=>File.Exists(Path.Combine(d,"apps","larp","Cargo.toml")) && File.Exists(Path.Combine(d,"Cargo.lock"))).ToArray();
                if(manifests.Length!=1) throw new IOException("expected a larp.exe runtime or one larp cargo workspace");
                if(!approveBuild()) throw new OperationCanceledException("source build cancelled");
                string cargo=Cargo(); if(cargo==null) throw new IOException("source builds require rust, visual c++ build tools and windows sdk with dxc");
                string src=manifests[0], target=Path.Combine(temp,"target");
                var info=new ProcessStartInfo(cargo,"build --locked --release -p larp") {WorkingDirectory=src,UseShellExecute=false};
                info.EnvironmentVariables["CARGO_TARGET_DIR"]=target;
                using(var process=Process.Start(info)){process.WaitForExit(); if(process.ExitCode!=0) throw new IOException("cargo build failed (exit "+process.ExitCode+")");}
                Directory.CreateDirectory(stage);File.Copy(Path.Combine(target,"release","larp.exe"),Path.Combine(stage,"larp.exe"));
                Packages.CopyTree(Path.Combine(src,"target","shader-replace"),Path.Combine(stage,"shader-replace"));
                string license=Path.Combine(src,"LICENSE"); if(File.Exists(license)) File.Copy(license,Path.Combine(stage,"LICENSE"));
                string inputMarker=Path.Combine(src,"larp-input-v1.txt");if(File.Exists(inputMarker))File.Copy(inputMarker,Path.Combine(stage,"larp-input-v1.txt"));
                string warmMarker=Path.Combine(src,"larp-prewarm-v1.txt");if(File.Exists(warmMarker))File.Copy(warmMarker,Path.Combine(stage,"larp-prewarm-v1.txt"));
                string agility=Path.Combine(src,"apps","larp","src","agility.rs");
                if(File.Exists(agility) && Regex.IsMatch(File.ReadAllText(agility),@"D3D12SDKVersion\s*:\s*u32\s*=\s*620\s*;")) Agility(stage,temp);
            }
            Runtime(root,stage);
            string provenance=File.Exists(source)?Path.GetFileName(source):new Uri(source).GetLeftPart(UriPartial.Path);
            File.WriteAllText(Path.Combine(stage,"launcher-source.txt"),provenance);
            Directory.Move(stage,Path.Combine(root,key)); return key;
        } finally { CleanInstallDirectory(stage); CleanInstallDirectory(temp); }
    }
}
