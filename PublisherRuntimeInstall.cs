using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

// Deliberate, side-by-side publisher installs. Receipts here do not enter the curated catalog.
static class PublisherRuntimeInstall {
    const string ReceiptFile=".launcher-publisher.json";
    sealed class Receipt {
        public string Source {get;set;}
        public string Channel {get;set;}
        public string Version {get;set;}
        public string ArchiveSha256 {get;set;}
        public string EngineSha256 {get;set;}
        public long EngineBytes {get;set;}
    }

    static string BuildId(CuratedBuild family,Version version,string sha){
        string v=version.ToString();
        switch(family.Source.Adapter){
            case "standalone": return family.Source.Id+"-"+v;
            case "leonida": return "leonida-"+family.Gpu+"-"+v;
            case "ice-amd": return IceAmd.Prefix+v;
            case "zip": return "import-"+sha.Substring(0,16);
            case "dilih": return v+"-dilih";
            case "larpcity": return family.Gpu=="amd"?v+"-amd":v;
            default: throw new IOException("The launcher does not support this publisher's package layout.");
        }
    }
    internal static string Folder(CuratedBuild family,Release upstream,Asset asset){
        var version=RuntimeFeed.PublisherVersion(family,upstream,asset);
        if(version==null || version<=family.ReleaseVersion)throw new IOException("Choose a newer stable Windows package for this build family.");
        string digest=Packages.Digest(upstream,asset);
        if(digest==null)throw new IOException("This package has no confirmed publisher SHA-256.");
        string folder=BuildId(family,version,digest.Substring(7).ToLowerInvariant());
        if(!Packages.IsVersion(folder))throw new IOException("The launcher cannot use this publisher's version format.");
        return folder;
    }

    static Receipt ReadReceipt(string root,string folder,CuratedBuild family){
        if(!Packages.IsVersion(folder))return null;
        var file=new FileInfo(Path.Combine(root,folder,ReceiptFile));
        if(!file.Exists || file.Length>4096)return null;
        try{
            var r=new JavaScriptSerializer().Deserialize<Receipt>(File.ReadAllText(file.FullName));
            Version version;
            if(r==null || r.Source!=family.Source.Id || r.Channel!=family.Gpu ||
                !Version.TryParse(r.Version,out version) || !CuratedCatalog.Hash(r.ArchiveSha256) ||
                !CuratedCatalog.Hash(r.EngineSha256) || BuildId(family,version,r.ArchiveSha256)!=folder)return null;
            var engine=new FileInfo(RuntimeLayout.Executable(root,folder));
            return engine.Exists && engine.Length>0 && engine.Length==r.EngineBytes?r:null;
        }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
        catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}
    }
    internal static Version InstalledVersion(string root,string folder,CuratedBuild family){
        var receipt=ReadReceipt(root,folder,family);
        return receipt==null?null:Version.Parse(receipt.Version);
    }
    internal static bool MatchesInstalled(string root,CuratedBuild family,Release upstream,Asset asset){
        var receipt=ReadReceipt(root,Folder(family,upstream,asset),family);
        return receipt!=null && String.Equals("sha256:"+receipt.ArchiveSha256,Packages.Digest(upstream,asset),StringComparison.OrdinalIgnoreCase);
    }

    static readonly HashSet<string> BinFiles=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
        "SDL3.dll","msvcp140.dll","vcruntime140.dll","vcruntime140_1.dll","bindings.ini",
        "LICENSE","LICENSE.txt","sdl3-license.txt"
    };
    static readonly HashSet<string> LibraryDirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"dlss","fsr","streamline","xess"};
    static bool AllowFile(string name,string engine,bool nv){
        if(name==engine || BinFiles.Contains(name))return true;
        var parts=name.Split('/');
        if(parts.Length!=2)return false;
        string ext=Path.GetExtension(parts[1]).ToLowerInvariant();
        if(parts[0]==(nv?"shader-replace-nv":"shader-replace"))
            return ext==".dxil" || ext==".interface" || ext==".views";
        if(parts[0]==(nv?"D3D12-nv":"D3D12"))
            return String.Equals(parts[1],"D3D12Core.dll",StringComparison.OrdinalIgnoreCase) ||
                String.Equals(parts[1],"d3d12SDKLayers.dll",StringComparison.OrdinalIgnoreCase) || ext==".txt";
        if(parts[0]=="fonts")return ext==".otf" || ext==".ttf";
        return LibraryDirs.Contains(parts[0]) && (ext==".dll" || ext==".txt");
    }

    static void CopyPackage(string file,string temp,string stage,string folder,CuratedBuild family,string[] reuse){
        string engine=RuntimeLayout.FileName(folder);
        bool ice=IceAmd.IsBuild(folder);
        string bin=ice?Path.Combine(stage,"bin"):stage;
        Directory.CreateDirectory(bin);
        if(family.Name=="MiniXS.exe"){
            File.Move(file,Path.Combine(bin,engine));
        }else{
            string unpack=Path.Combine(temp,"package");
            Imports.Extract(file,unpack);
            var images=Directory.GetFiles(unpack,engine,SearchOption.AllDirectories);
            if(images.Length!=1)throw new IOException("Expected one "+engine+" in this Windows package.");
            string source=Path.GetDirectoryName(images[0]);
            if(family.Source.Adapter=="standalone" && source!=unpack)
                throw new IOException("The publisher changed the standalone runtime layout.");
            if(ice && !Path.GetFileName(source).Equals("bin",StringComparison.OrdinalIgnoreCase))
                throw new IOException("The publisher changed the Radeon runtime layout.");
            foreach(string path in Directory.EnumerateFiles(source,"*",SearchOption.AllDirectories)){
                string rel=path.Substring(source.Length+1).Replace('\\','/');
                if(!AllowFile(rel,engine,engine=="larp-nv.exe"))continue;
                string dest=Path.Combine(bin,rel.Replace('/',Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.Move(path,dest);
            }
            if(ice){
                string packageRoot=Path.GetDirectoryName(source);
                File.Copy(Path.Combine(packageRoot,"options.ini"),Path.Combine(stage,"options.ini"));
                string bindings=Path.Combine(packageRoot,"bindings.ini");
                if(File.Exists(bindings))File.Copy(bindings,Path.Combine(stage,"bindings.ini"));
            }
        }
        Imports.CheckWindowsBinary(Path.Combine(bin,engine));
        // These are the existing, pinned per-family libraries used by the Windows installer.
        if(VodkaSetup.Supported(folder) && VodkaSetup.MatchesBuild(Path.Combine(bin,engine),folder)){
            var core=VodkaSetup.ReadManifest().Where(r=>r[0]=="D3D12" || r[0]=="SDL3").ToArray();
            foreach(var rows in RuntimeReadiness.Groups(core))
                VodkaSetup.InstallPinnedComponent(bin,engine,VodkaSetup.EngineFor(folder),rows,reuse);
        }else CuratedCatalog.InstallLibraries(family,temp,bin,true);
        if(!RuntimeLayout.Complete(bin,folder) || (family.Source.Id=="vodka" && !File.Exists(Path.Combine(bin,"SDL3.dll"))))
            throw new IOException("This publisher build is missing its required Windows graphics or controller files.");
    }

    internal static string Install(string root,CuratedBuild family,Release upstream,Asset asset){
        string folder=Folder(family,upstream,asset);
        var pc=HardwareProfile.Detect();
        if(!pc.WindowsX64 || !pc.Adapters.Any(family.Supports))throw new IOException("This Windows build is not available for the detected graphics card.");
        string dest=Path.Combine(root,folder);
        if(Directory.Exists(dest)){
            if(MatchesInstalled(root,family,upstream,asset))return folder;
            throw new IOException("A different installation already uses this build folder.");
        }
        string temp=Directory.CreateDirectory(Path.Combine(root,".install-"+Guid.NewGuid().ToString("N"))).FullName;
        try{
            string sha=Packages.Digest(upstream,asset).Substring(7).ToLowerInvariant();
            string payload=Path.Combine(temp,"payload");
            CuratedCatalog.DownloadExact(new Uri(asset.browser_download_url),payload,asset.size,sha);
            string stage=Directory.CreateDirectory(Path.Combine(temp,"runtime")).FullName;
            CopyPackage(payload,temp,stage,folder,family,VodkaSetup.ReusableBins(root,folder));
            if(family.Source.Adapter=="zip")File.WriteAllText(Path.Combine(stage,"launcher-source.txt"),asset.browser_download_url);
            string enginePath=Path.Combine(IceAmd.IsBuild(folder)?Path.Combine(stage,"bin"):stage,RuntimeLayout.FileName(folder));
            var receipt=new Receipt{Source=family.Source.Id,Channel=family.Gpu,Version=RuntimeFeed.PublisherVersion(family,upstream,asset).ToString(),
                ArchiveSha256=sha,EngineSha256=Imports.Hash(enginePath),EngineBytes=new FileInfo(enginePath).Length};
            File.WriteAllText(Path.Combine(stage,ReceiptFile),new JavaScriptSerializer().Serialize(receipt));
            BuildCleanup.RecordFresh(stage,folder,family,Version.Parse(receipt.Version),receipt.EngineSha256);
            Directory.Move(stage,dest);
            return folder;
        }finally{Imports.CleanInstallDirectory(temp);}
    }
}
