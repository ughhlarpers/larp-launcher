using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

sealed class BuildTrial {
    internal string Sha, Stage, Gpu, Driver, OS, Cpu, Resolution, Scenario, Report, Date;
    internal int Vram, Ram, Runs, Completed;
    internal decimal P99, LongFrames;
    internal bool IsComparison { get {return Stage=="compared";} }
    internal bool Matches(HardwareProfile pc,AdapterInfo gpu,string resolution) {
        return pc.WindowsX64 && gpu!=null && String.Equals(gpu.Name,Gpu,StringComparison.OrdinalIgnoreCase) &&
            gpu.MemoryBytes>0 && (int)Math.Round(gpu.MemoryBytes/1073741824.0)==Vram &&
            String.Equals(pc.Cpu,Cpu,StringComparison.OrdinalIgnoreCase) && pc.RamGiB==Ram &&
            gpu.Driver==Driver && pc.Os==OS && Resolution==resolution;
    }
    internal static BuildTrial Parse(string[] v) {
        var result=new BuildTrial();DateTime date;
        if(v.Length!=16 || !CuratedCatalog.Hash(v[0]) || !(new[]{"gameplay","compared"}.Contains(v[1])) ||
            !DateTime.TryParseExact(v[2],"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date) ||
            !Int32.TryParse(v[4],out result.Vram) || result.Vram<1 || !Int32.TryParse(v[8],out result.Ram) || result.Ram<1 ||
            !Int32.TryParse(v[11],out result.Runs) || !Int32.TryParse(v[12],out result.Completed) ||
            result.Completed<1 || result.Runs<result.Completed || v[15].Length==0 || v[3].Length==0 || v[5].Length==0 ||
            v[6].Length==0 || v[7].Length==0 || v[10].Length==0) throw new InvalidDataException("Invalid gameplay receipt.");
        result.Sha=v[0];result.Stage=v[1];result.Date=v[2];result.Gpu=v[3];result.Driver=v[5];result.OS=v[6];result.Cpu=v[7];
        result.Resolution=v[9];result.Scenario=v[10];result.Report=v[15];
        if(result.IsComparison && (result.Runs<3 || !Regex.IsMatch(v[9],@"\A[1-9]\d{2,4}x[1-9]\d{2,4}\z") ||
            !Decimal.TryParse(v[13],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out result.P99) || result.P99<=0 ||
            !Decimal.TryParse(v[14],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out result.LongFrames) || result.LongFrames<0))
            throw new InvalidDataException("Comparison receipts need repeated runs and frame-time measurements.");
        return result;
    }
}
sealed class CuratedBuild {
    internal RuntimeSource Source;
    internal string Tag,Gpu,Name,Sha,BinSha,NativeMods;
    internal long Bytes;
    // Separate gameplay and file receipts when multiple engines share one archive.
    internal string ReceiptKey {get{return Source.Adapter=="leonida"?BinSha:Sha;}}
    internal string DisplayTag {get{return Source.Adapter=="leonida"?"v"+LeonidaRuntime.Version(Name):Tag;}}
    internal Version ReleaseVersion {get{return Version.Parse(DisplayTag.TrimStart('v').Replace("amd-",""));}}
    internal bool Supports(AdapterInfo gpu) {
        return gpu!=null && Gpu.Split('+').Contains(gpu.Vendor) &&
            (Source.Id!="vodka" || Regex.IsMatch(gpu.Name??"", @"\bGeForce\s+RTX\b",RegexOptions.IgnoreCase));
    }
    internal Release Release() {
        var asset=new Asset{name=Name,size=Bytes,digest="sha256:"+Sha,
            browser_download_url=Source.Repository+"/releases/download/"+Tag+"/"+Uri.EscapeDataString(Name)};
        var release=new Release{source=Source,tag_name=Tag,assets=new[]{asset},name=Source.Label+" "+DisplayTag+" · "+Gpu.ToUpperInvariant(),
            dilih=Source.Adapter=="dilih",amdChannel=Gpu=="amd"};
        if(Source.Adapter=="ice-amd"){release.iceBuild=IceAmd.Prefix+Tag.Substring("amd-".Length);release.communityAsset=asset;}
        if(Source.Adapter=="zip")release.communityAsset=asset;
        return release;
    }
}

sealed class LocalRuntime {
    internal CuratedBuild Build;
    internal string Source;
    internal static LocalRuntime Locate(string exe) {
        if(!HardwareProfile.SupportedOS || !RuntimeLayout.KnownFile(Path.GetFileName(exe)))
            throw new IOException("Choose an installed Windows x64 LARP engine.");
        exe=Path.GetFullPath(exe);
        CheckPath(exe);
        Imports.CheckWindowsBinary(exe);
        var build=CuratedCatalog.FromExecutable(Imports.Hash(exe));
        if(build==null || !Path.GetFileName(exe).Equals(RuntimeLayout.FileName(build.Release().Folder),StringComparison.OrdinalIgnoreCase))throw new IOException("That executable does not match a reviewed runtime. You can keep using it in its original launcher.");
        string bin=Path.GetDirectoryName(exe);
        if(build.Source.Adapter=="ice-amd"){
            if(!String.Equals(Path.GetFileName(bin),"bin",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose larp.exe from the Radeon package's bin folder.");
            bin=Path.GetDirectoryName(bin);
        }
        return new LocalRuntime{Build=build,Source=bin};
    }
    static void CheckPath(string path) {
        for(string p=path;p!=null;p=Path.GetDirectoryName(p))
            if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose a regular folder without links.");
    }
    internal string CopyInto(string root) {
        string id=Build.Release().Folder, dest=Path.Combine(root,id);
        if(Directory.Exists(dest) || File.Exists(dest))throw new IOException("This build already has a folder here. Choose its installed entry in setup.");
        CheckPath(Path.GetFullPath(root));
        string temp=Directory.CreateDirectory(Path.Combine(root,".install-"+Guid.NewGuid().ToString("N"))).FullName;
        try{
            int count=0;bool executable=false;
            using(var resource=typeof(LocalRuntime).Assembly.GetManifestResourceStream("RuntimeFiles.gz"))
            using(var zip=new GZipStream(resource,CompressionMode.Decompress))
            using(var reader=new StreamReader(zip)){
                string row;
                while((row=reader.ReadLine())!=null){
                    var v=row.Split('\t');if(v.Length!=4 || v[0]!=Build.ReceiptKey)continue;
                    var parts=v[1].Split('/');long size;
                    if(parts.Any(p=>p.Length==0 || p=="." || p==".." || p.IndexOfAny(Path.GetInvalidFileNameChars())>=0) ||
                       !Int64.TryParse(v[2],out size) || size<0 || !CuratedCatalog.Hash(v[3]))throw new InvalidDataException("Invalid runtime file receipt.");
                    string relative=Path.Combine(parts),source=Path.Combine(Source,relative),target=Path.Combine(temp,relative);
                    CheckPath(source);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read)){
                        if(input.Length!=size)throw new IOException("File differs from the reviewed package: "+v[1]);
                        using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);
                    }
                    if(Imports.Hash(target)!=v[3])throw new IOException("File differs from the reviewed package: "+v[1]);
                    if(v[1]==(Build.Source.Adapter=="ice-amd"?"bin/larp.exe":RuntimeLayout.FileName(id)) && v[3]==Build.BinSha)executable=true;
                    count++;
                }
            }
            string binaries=Build.Source.Adapter=="ice-amd"?Path.Combine(temp,"bin"):temp;
            if(count<3 || !executable || !RuntimeLayout.Complete(binaries,id))throw new IOException("The package file list is incomplete.");
            if(Build.Source.Adapter=="zip")File.WriteAllText(Path.Combine(temp,"launcher-source.txt"),Build.Release().assets[0].browser_download_url);
            Directory.Move(temp,dest);
            return id;
        }finally{Imports.CleanInstallDirectory(temp);}
    }
    public override string ToString(){return "Local copy · "+Build.Release().name;}
}

static class CuratedCatalog {
    static readonly List<CuratedBuild> builds=ReadBuilds();
    static readonly List<BuildTrial> trials=ReadTrials();
    static IEnumerable<string[]> Rows(string name) {
        using(var input=typeof(CuratedCatalog).Assembly.GetManifestResourceStream(name))
        using(var reader=new StreamReader(input)) {
            reader.ReadLine();string line;
            while((line=reader.ReadLine())!=null)if(!String.IsNullOrWhiteSpace(line) && !line.StartsWith("#")) yield return line.Split('\t');
        }
    }
    internal static bool Hash(string value) {return Regex.IsMatch(value??"",@"\A[a-f0-9]{64}\z");}
    static List<CuratedBuild> ReadBuilds() {
        var rows=new List<CuratedBuild>();
        foreach(var v in Rows("TestedBuilds.tsv")){
            long size;
            if(v.Length!=7 && v.Length!=8)throw new InvalidDataException("Invalid reviewed package record.");
            string nativeMods=v.Length==8?v[7]:"unverified";
            if(nativeMods!="package" && nativeMods!="adjacent" && nativeMods!="unverified")throw new InvalidDataException("Invalid native mod folder.");
            bool tagOk=v[0]=="dilih" || v[0]=="leonida" ? Packages.DilihTag.IsMatch(v[1]) :
                Regex.IsMatch(v[1],@"\A(?:v|amd-)[0-9]+(?:\.[0-9]+){2,3}\z");
            bool assetOk=v[0]=="minixs" ? v[3]=="MiniXS.exe" : Regex.IsMatch(v[3],@"\A[A-Za-z0-9][A-Za-z0-9._-]*\.zip\z");
            if(!tagOk || !assetOk || !new[]{"nvidia","amd","nvidia+amd"}.Contains(v[2]) ||
                !Int64.TryParse(v[4],out size) || size<=0 || size>4L*1024*1024*1024 || !Hash(v[5]) || !Hash(v[6]))
                throw new InvalidDataException("Invalid reviewed package record.");
            var source=RuntimeSource.Catalog.Single(s=>s.Id==v[0]);
            if(source.Adapter!="larpcity" && source.Adapter!="dilih" && source.Adapter!="ice-amd" && source.Adapter!="zip" && source.Adapter!="leonida" && source.Adapter!="standalone")throw new InvalidDataException("Unsupported package layout.");
            var row=new CuratedBuild{Source=source,Tag=v[1],Gpu=v[2],Name=v[3],Bytes=size,Sha=v[5],BinSha=v[6],NativeMods=nativeMods};
            if(rows.Any(b=>b.ReceiptKey==row.ReceiptKey || b.Release().Folder==row.Release().Folder))throw new InvalidDataException("Duplicate reviewed package.");
            rows.Add(row);
        }
        return rows;
    }
    static List<BuildTrial> ReadTrials() {
        var list=Rows("RuntimeTrials.tsv").Select(BuildTrial.Parse).ToList();
        if(list.Any(t=>!builds.Any(b=>b.ReceiptKey==t.Sha)))throw new InvalidDataException("Unknown archive in gameplay receipt.");
        return list;
    }
    internal static bool GameplayTested(CuratedBuild b){return Eligible(b);}
    static bool Eligible(CuratedBuild b){return trials.Any(t=>t.Sha==b.ReceiptKey);}
    internal static RuntimeSource[] Sources {get{return builds.Select(b=>b.Source).Distinct().ToArray();}}
    internal static CuratedBuild[] ReviewedBuilds {get{return builds.ToArray();}}
    internal static string Receipt(Release release) {
        var b=Reviewed(release);var item=trials.Where(t=>t.Sha==b.ReceiptKey).OrderByDescending(t=>t.Date).FirstOrDefault();
        if(item==null) {
            var libraries=Libraries(b).GroupBy(v=>v[2]).Select(g=>g.First()).ToList();
            long extra=libraries.Sum(v=>Int64.Parse(v[3],CultureInfo.InvariantCulture));
            return "Installation checked. Gameplay is unverified. Available for manual installation only."+
                (extra==0?"":" Additional runtime libraries: "+(extra/1048576.0).ToString("0.0")+" MiB.");
        }
        return "Gameplay checked on "+item.Gpu+" · "+item.Date+". "+item.Report;
    }
    static IEnumerable<CuratedBuild> PackagesForSource(RuntimeSource source,bool amd,bool preview) {
        if(source==null || !HardwareProfile.SupportedOS || preview)return Enumerable.Empty<CuratedBuild>();
        return builds.Where(b=>b.Source==source && (!source.HasChannels || b.Gpu==(amd?"amd":"nvidia")))
            .OrderByDescending(b=>b.ReleaseVersion);
    }
    internal static List<Release> Available(RuntimeSource source,bool amd,bool preview) {
        // Automatic updates require a gameplay record for these exact archive bytes.
        return PackagesForSource(source,amd,preview).Where(Eligible).Select(b=>b.Release()).ToList();
    }
    internal static CuratedBuild InstalledBuild(string folder) {return builds.FirstOrDefault(b=>b.Release().Folder==folder);}
    internal static List<Release> AutomaticUpgrades(CuratedBuild installed) {
        if(installed==null)return new List<Release>();
        return PackagesForSource(installed.Source,installed.Gpu=="amd",false)
            .Where(b=>b.Gpu==installed.Gpu && b.ReleaseVersion>installed.ReleaseVersion && Eligible(b))
            .Select(b=>b.Release()).ToList();
    }
    internal static List<Release> LibraryPackages(RuntimeSource source,bool amd,bool preview,HardwareProfile pc) {
        if(!pc.WindowsX64)return new List<Release>();
        return PackagesForSource(source,amd,preview).Where(b=>pc.Adapters.Any(g=>b.Supports(g))).Select(b=>{
            var r=b.Release();
            r.name=b.DisplayTag+" · "+b.Gpu.ToUpperInvariant()+(Eligible(b)?" · gameplay tested":" · install tested only");
            return r;
        }).ToList();
    }
    static CuratedBuild Reviewed(Release r) {
        if(!HardwareProfile.SupportedOS)throw new IOException("This catalog currently supports Windows x64 only.");
        var a=r==null || r.assets==null || r.assets.Length!=1?null:r.assets[0];
        var b=builds.SingleOrDefault(x=>r!=null && x.Source==r.source && x.Tag==r.tag_name && a!=null && x.Name==a.name &&
            (x.Source.Adapter!="leonida" || (x.Gpu=="amd")==r.amdChannel) && x.Bytes==a.size && a.digest=="sha256:"+x.Sha);
        if(b==null || r.draft || r.prerelease || !b.Source.OwnsAsset(r,a) ||
            !String.Equals(a.browser_download_url,b.Release().assets[0].browser_download_url,StringComparison.Ordinal) ||
            r.Folder!=b.Release().Folder || (r.communityAsset!=null && r.communityAsset!=a))throw new IOException("This package is outside the tested build catalog.");
        return b;
    }
    internal static CuratedBuild Verify(Release r) {
        var b=Reviewed(r);
        if(!Eligible(b) && !r.manualInstallConfirmed)throw new IOException("Choose this install-tested build in Library or Guided Setup.");
        return b;
    }
    internal static void ConfirmLibraryChoice(Release r,HardwareProfile pc) {
        var build=Reviewed(r);
        ConfirmInstallOnly(r,pc,pc.Adapters.FirstOrDefault(g=>build.Supports(g)));
    }
    internal static void ConfirmInstallOnly(Release r,HardwareProfile pc,AdapterInfo gpu) {
        var b=Reviewed(r);
        if(!pc.WindowsX64 || gpu==null || !b.Supports(gpu))throw new IOException("Choose a build packaged for the selected graphics card.");
        r.manualInstallConfirmed=true;
    }
    internal static IEnumerable<Release> InstallOnly(HardwareProfile pc,AdapterInfo gpu) {
        if(!pc.WindowsX64 || gpu==null)return Enumerable.Empty<Release>();
        return builds.Where(b=>!Eligible(b) && b.Supports(gpu)).Select(b=>{
            var release=b.Release();release.name+=" · install tested only";return release;
        });
    }
    internal static CuratedBuild FromExecutable(string sha) {return builds.SingleOrDefault(b=>b.BinSha==sha);}
    internal static string NativeModLayout(string id) {
        var row=InstalledBuild(id);
        return row==null?"unverified":row.NativeMods;
    }
    internal static bool SameInstalledBinary(string root,Release release){
        var b=Reviewed(release);
        string path=RuntimeLayout.Executable(root,release.Folder);
        return File.Exists(path) && String.Equals(Imports.Hash(path),b.BinSha,StringComparison.OrdinalIgnoreCase);
    }
    internal static List<Release> ForAdapter(HardwareProfile pc,AdapterInfo gpu) {
        if(!pc.WindowsX64 || gpu==null)return new List<Release>();
        return builds.Where(b=>Eligible(b) && b.Supports(gpu)).Select(b=>b.Release()).ToList();
    }
    internal static string Recommendation(HardwareProfile pc,AdapterInfo gpu,string resolution,out Release suggested) {
        suggested=null;
        if(!pc.WindowsX64)return "This catalog currently covers Windows x64.";
        if(gpu==null)return "Select the graphics card the game uses to check its test records.";
        var matching=trials.Where(t=>t.Matches(pc,gpu,resolution) && builds.Any(b=>b.ReceiptKey==t.Sha && b.Supports(gpu))).ToList();
        if(matching.Count==0)return "No gameplay comparison matches this GPU, driver, system and resolution. Your current build can stay selected.";
        // A scenario is a reviewed test protocol: checkpoint, title, settings, mods, cache state and sampling method.
        var comparable=matching.Where(t=>t.IsComparison).GroupBy(t=>t.Scenario).ToList();
        if(comparable.Count==1 && comparable[0].Select(t=>t.Sha).Distinct().Count()==matching.Select(t=>t.Sha).Distinct().Count() &&
            comparable[0].Count()>=2 && comparable[0].Select(t=>t.Sha).Distinct().Count()==comparable[0].Count()){
            var rows=comparable[0].OrderByDescending(t=>(decimal)t.Completed/t.Runs).ThenBy(t=>t.LongFrames).ThenBy(t=>t.P99).ToList();
            var first=rows[0];var second=rows[1];
            if((decimal)first.Completed/first.Runs!=(decimal)second.Completed/second.Runs || first.LongFrames!=second.LongFrames || first.P99!=second.P99){
                suggested=builds.Single(b=>b.ReceiptKey==first.Sha).Release();
                return "Best tested match: "+suggested.name+" · "+first.Completed+"/"+first.Runs+" runs completed, "+first.LongFrames+
                    " long frames/min, p99 "+first.P99+" ms. "+first.Date+" · "+first.Report;
            }
        }
        if(matching.Select(t=>t.Sha).Distinct().Count()==1){
            var receipt=matching.OrderByDescending(t=>t.Date).First();suggested=builds.Single(b=>b.ReceiptKey==receipt.Sha).Release();
            return "Tested on this setup: "+suggested.name+". No head-to-head comparison. "+receipt.Date+" · "+receipt.Report;
        }
        return "More than one build reached gameplay on this setup. Results are tied or the test conditions differ.";
    }
    internal static void Download(Release release,string file) {
        var b=Verify(release);
        try {
            DownloadExact(new Uri(release.assets[0].browser_download_url),file,b.Bytes,b.Sha);
        } catch(WebException ex) {
            var response=ex.Response as HttpWebResponse;
            if(response==null || (response.StatusCode!=HttpStatusCode.NotFound && response.StatusCode!=HttpStatusCode.Gone))throw;
            response.Dispose();
            throw new IOException("The publisher no longer serves this reviewed file ("+b.Name+"). Check for a launcher update or choose another build.",ex);
        }
    }
    internal static IEnumerable<string[]> Libraries(CuratedBuild b){return Rows("RuntimeLibraries.tsv").Where(v=>v.Length==9 && v[0]==b.Sha);}
    internal static void InstallLibraries(CuratedBuild b,string temp,string bin,bool onlyMissing=false){
        foreach(var group in Libraries(b).GroupBy(v=>v[2])){
            // A newer publisher package may bundle its own SDK. Never mix versions within an SDK.
            if(onlyMissing && group.Any(v=>v[6].EndsWith(".dll",StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(bin,v[6]))))continue;
            var receipt=group.First();var url=new Uri(receipt[2]);long size;
            if(url.Scheme!="https" || !url.IsDefaultPort || url.UserInfo!="" || url.Query!="" || url.Fragment!="" ||
                !(url.Host=="api.nuget.org" && url.AbsolutePath.StartsWith("/v3-flatcontainer/microsoft.direct3d.d3d12/") ||
                url.Host=="github.com" && url.AbsolutePath.StartsWith("/libsdl-org/SDL/releases/download/")) ||
                !Hash(receipt[4]) || !Int64.TryParse(receipt[3],out size) || size<=0 || size>104857600)
                throw new InvalidDataException("Invalid runtime library package receipt.");
            string download=Path.Combine(temp,receipt[4]+".zip");
            DownloadExact(url,download,size,receipt[4]);
            using(var package=ZipFile.OpenRead(download)){
                foreach(var member in group){
                    string[] parts=member[6].Split('/');
                    if(parts.Any(p=>p.Length==0 || p=="." || p==".." || p.IndexOfAny(Path.GetInvalidFileNameChars())>=0) ||
                        !Hash(member[8]) || !Int64.TryParse(member[7],out size) || size<=0 || size>52428800)
                        throw new InvalidDataException("Invalid runtime library file receipt.");
                    var entry=package.GetEntry(member[5]);
                    if(entry==null || entry.Length!=size)throw new InvalidDataException("Missing reviewed library file.");
                    string target=Path.Combine(bin,Path.Combine(parts));Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using(var input=entry.Open())using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);
                    if(Imports.Hash(target)!=member[8])throw new IOException("Runtime library differs from the reviewed file: "+member[6]);
                }
            }
        }
    }
    internal static void DownloadExact(Uri origin,string file,long bytes,string sha) {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        Uri url=origin;
        for(int redirects=0;redirects<=5;redirects++){
            var request=(HttpWebRequest)WebRequest.Create(url);request.AllowAutoRedirect=false;request.UserAgent="LARP-Launcher curated packages";
            request.Timeout=45000;request.ReadWriteTimeout=45000;
            using(var response=(HttpWebResponse)request.GetResponse()){
                int status=(int)response.StatusCode;
                if(status>=300 && status<400){
                    Uri next;
                    if(!Uri.TryCreate(url,response.Headers["Location"],out next) || !next.IsDefaultPort || next.Scheme!="https" ||
                        next.UserInfo!="" || !(next.Host==origin.Host || (origin.Host=="github.com" && next.Host=="release-assets.githubusercontent.com") ||
                        ForgeAssetRedirect(origin,next)))
                        throw new IOException("Unexpected redirect while downloading this package.");
                    url=next;continue;
                }
                if(status!=200 || (response.ContentLength>=0 && response.ContentLength!=bytes))throw new IOException("The download size changed.");
                long total=0;
                using(var input=response.GetResponseStream())
                using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    byte[] buffer=new byte[65536];int read;
                    while((read=input.Read(buffer,0,buffer.Length))!=0){
                        total+=read;if(total>bytes)throw new IOException("Download exceeds the expected size.");
                        output.Write(buffer,0,read);
                    }
                }
                if(total!=bytes || !String.Equals(Imports.Hash(file),sha,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("The download did not match the expected package size or SHA-256.");
                return;
            }
        }
        throw new IOException("Too many redirects while downloading this build.");
    }
    internal static bool ForgeAssetRedirect(Uri origin,Uri next) {
        if(origin.Host!="git.gtahub.st" || next.Scheme!="https" || next.Host!="lucia.best" || !next.IsDefaultPort ||
            next.UserInfo!="" || next.Query!="" || next.Fragment!="")return false;
        var parts=origin.AbsolutePath.Split('/');
        var cdn=next.AbsolutePath.Split('/');
        return parts.Length==7 && parts[3]=="releases" && parts[4]=="download" &&
            cdn.Length==7 && cdn[1]=="git" && cdn[2]==parts[1] && cdn[3]==parts[2] &&
            cdn[4]==parts[5] && Regex.IsMatch(cdn[5],@"\A[1-9][0-9]*\z") && cdn[6]==parts[6];
    }
}
