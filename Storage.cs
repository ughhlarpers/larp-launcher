using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

static class Storage {
    static readonly Regex Shader=new Regex(@"^[a-f0-9]{2}\\[a-f0-9]{62}$",RegexOptions.IgnoreCase);
    static readonly Regex Pipeline=new Regex(@"^(?:(?:blobs|blobs-pix)\\[a-f0-9]{2}\\[a-f0-9]{30}|created-pipelines\.bin|created-shaders\.bin|quad-pipelines\.txt)$",RegexOptions.IgnoreCase);
    public static string Resolve(string path,string cwd) {return Path.GetFullPath(Path.IsPathRooted(path)?path:Path.Combine(cwd,path));}
    internal static void NoLinks(string path) {
        for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)
            if(d.Exists && (d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("linked directory: "+d.FullName);
    }
    static IEnumerable<FileInfo> Files(DirectoryInfo root,bool strict) {
        if(!root.Exists)yield break;
        var pending=new Stack<DirectoryInfo>();pending.Push(root);
        while(pending.Count>0)foreach(var item in pending.Pop().EnumerateFileSystemInfos()){
            if((item.Attributes&FileAttributes.ReparsePoint)!=0){if(strict)throw new IOException("linked item: "+item.FullName);continue;}
            if(item is DirectoryInfo)pending.Push((DirectoryInfo)item);else yield return (FileInfo)item;
        }
    }
    static List<FileInfo> Candidates(string cache,string data,string gameFolder,string runtime) {
        if(String.Equals(cache.TrimEnd('\\'),Path.GetPathRoot(cache).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))throw new IOException("a drive root cannot be reset");
        var files=new List<FileInfo>();
        foreach(string kind in new[]{"pipelines","shaders"}) {
            string dir=Path.Combine(cache,kind);NoLinks(dir);
            string prefix=dir.TrimEnd('\\')+"\\";
            foreach(string p in new[]{data,gameFolder,runtime})if(!String.IsNullOrWhiteSpace(p)){
                string protectedPath=Path.GetFullPath(p).TrimEnd('\\')+"\\";
                if(prefix.StartsWith(protectedPath,StringComparison.OrdinalIgnoreCase) || protectedPath.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("cache overlaps a protected folder: "+p);
            }
            foreach(var f in Files(new DirectoryInfo(dir),true)) {
                if(!(kind=="shaders"?Shader:Pipeline).IsMatch(f.FullName.Substring(prefix.Length)))throw new IOException("unrecognized cache file; reset cancelled: "+f.FullName);
                files.Add(f);
            }
        }
        return files;
    }
    internal static bool AnyRuntime() {
        if(Warmup.Active)return true;
        var processes=RuntimeLayout.EngineNames.SelectMany(name=>Process.GetProcessesByName(Path.GetFileNameWithoutExtension(name))).ToArray();
        try{return processes.Any(p=>GameSession.IsEngineRunning(p.Id));}
        finally{foreach(var p in processes)p.Dispose();}
    }
    internal static long Reset(string cache,string data,string gameFolder,string runtime,Func<bool> inUse) {
        if(inUse())throw new IOException("end running larp sessions before resetting the shared cache");
        var files=Candidates(cache,data,gameFolder,runtime);
        if(inUse())throw new IOException("a larp session started; reset cancelled");
        long total=0;
        foreach(var file in files){long size=file.Length;file.Delete();total+=size;}
        return total;
    }
    static string Size(long n){return n<1024*1024?n.ToString("N0")+" bytes":n<1024L*1024*1024?(n/1048576.0).ToString("0.0")+" MiB":(n/1073741824.0).ToString("0.00")+" GiB";}
    public static bool Dialog(Form owner,string cache,string data,string game,string runtime,bool canStart, Action<Form> manageBuilds=null){
        string gameDir=String.IsNullOrWhiteSpace(game)?null:Path.GetDirectoryName(Path.GetFullPath(game));
        using(var form=new LauncherWindow {Text="storage",ClientSize=new Size(750,350),StartPosition=FormStartPosition.CenterParent,BackColor=Color.Black,ForeColor=Color.White,Font=owner.Font}) {
            var list=new ListView {View=View.Details,Scrollable=false,ShowItemToolTips=true,Dock=DockStyle.Fill,FullRowSelect=true,BackColor=Color.FromArgb(24,24,24),ForeColor=Color.White,BorderStyle=BorderStyle.None};
            list.Columns.Add("location",125);list.Columns.Add("file size",105);list.Columns.Add("folder",490);
            foreach(string kind in new[]{"pipelines","shaders","images","dstorage"})list.Items.Add(new ListViewItem(new[]{kind,"…",Path.Combine(cache,kind)}));
            list.Items.Add(new ListViewItem(new[]{"saves / data","…",data}));
            if(runtime!=null)list.Items.Add(new ListViewItem(new[]{"selected runtime","…",runtime}));
            list.SizeChanged+=delegate{list.Columns[2].Width=Math.Max(100,list.ClientSize.Width-list.Columns[0].Width-list.Columns[1].Width-4);};
            foreach(ListViewItem item in list.Items)item.ToolTipText=item.SubItems[2].Text;
            var footer=new FlowLayoutPanel {Dock=DockStyle.Bottom,AutoSize=true};
            var reset=new LauncherButton{Text="clear + warm up",AutoSize=true,Enabled=false};
            var clear=new LauncherButton{Text="clear caches",AutoSize=true,Enabled=false};
            var open=new LauncherButton{Text="open folder",AutoSize=true};
            foreach(var b in new[]{open,clear,reset}){b.FlatStyle=FlatStyle.Flat;footer.Controls.Add(b);}
            if(manageBuilds!=null){var builds=new LauncherButton{Text="Manage older builds",AutoSize=true,FlatStyle=FlatStyle.Flat};builds.Click+=delegate{manageBuilds(form);};footer.Controls.Add(builds);}
            var msg=new Label{Text="measuring file sizes…",Dock=DockStyle.Bottom,Height=42};form.Controls.Add(list);form.Controls.Add(msg);form.Controls.Add(footer);
            open.Click+=delegate{if(list.SelectedItems.Count>0){string dir=list.SelectedItems[0].SubItems[2].Text;if(Directory.Exists(dir))Process.Start("explorer.exe","\""+dir+"\"");}};
            bool deleting=false;form.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(deleting)e.Cancel=true;};
            form.Shown+=async delegate {
                var rows=list.Items.Cast<ListViewItem>().ToArray();long shared=0;bool measured=true;
                foreach(var row in rows){string dir=row.SubItems[2].Text;try{
                    long n=await Task.Run(()=>{NoLinks(dir);return Files(new DirectoryInfo(dir),false).Sum(f=>f.Length);});
                    if(form.IsDisposed)return;row.SubItems[1].Text=Size(n);if(row.Index<2)shared+=n;
                }catch(Exception ex){if(form.IsDisposed)return;row.SubItems[1].Text="unavailable";row.ToolTipText=ex.Message;if(row.Index<2)measured=false;}}
                msg.Text="pipeline + shader caches: "+Size(shared)+". shared by titles and builds using this cache. sizes are logical file sizes.";
                clear.Enabled=measured;reset.Enabled=measured && canStart;
            };
            EventHandler remove=async delegate(object sender,EventArgs args) {
                bool start=sender==reset;
                if(MessageBox.Show(form,"delete the pipeline and shader cache files below"+(start?", then start the selected game to warm up":"")+"? this affects every title sharing this cache.\n\n"+Path.Combine(cache,"pipelines")+"\n"+Path.Combine(cache,"shaders"),
                    "fresh warm-up",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                clear.Enabled=reset.Enabled=false;deleting=true;msg.Text="checking and clearing cache files…";
                try{long n=await Task.Run(()=>Reset(cache,data,gameDir,runtime,AnyRuntime));deleting=false;
                    if(start)form.DialogResult=DialogResult.OK;else{msg.Text="cleared "+Size(n);list.Items[0].SubItems[1].Text=list.Items[1].SubItems[1].Text="0 bytes";}}
                catch(Exception ex){msg.Text=ex.Message;clear.Enabled=true;reset.Enabled=canStart;}finally{deleting=false;}
            };
            clear.Click+=remove;reset.Click+=remove;
            return form.ShowDialog(owner)==DialogResult.OK;
        }
    }
}

internal static class BuildCleanup {
    const string Marker=".launcher-content.json", Setting="auto-recycle-builds";
    static readonly StringComparer Ignore=StringComparer.OrdinalIgnoreCase;
    static readonly HashSet<string> UserData=new HashSet<string>(new[]{"cache","caches","pipelines","blobs","shader-cache","shaders","mods","profile","saves","save","data","players","logs","captures","config","settings","userfiles"},Ignore);
    static readonly Regex SourceId=new Regex(@"^[a-z0-9-]+$",RegexOptions.IgnoreCase);
    static readonly Regex ChannelId=new Regex(@"^(?:amd|nvidia|intel)(?:\+(?:amd|nvidia|intel))*$",RegexOptions.IgnoreCase);
    const int MaxFiles=32000, MaxReceipt=6*1024*1024;
    internal sealed class Entry {
        public string Path {get;set;}
        public long Bytes {get;set;}
        public string Sha256 {get;set;}
    }
    internal sealed class Receipt {
        public string Build {get;set;}
        public string Source {get;set;}
        public string Channel {get;set;}
        public string Version {get;set;}
        public string EngineSha256 {get;set;}
        public Entry[] Files {get;set;}
    }
    internal sealed class Row {
        public string Build, Folder, Reason, Family;
        public Version Version;
        public long Bytes;
        public bool Eligible {get{return String.IsNullOrEmpty(Reason);}}
        public bool Manual;
        public Entry[] Inventory;
    }
    internal sealed class Protection {
        public readonly HashSet<string> Builds=new HashSet<string>(Ignore);
        public readonly List<string> Paths=new List<string>();
        public readonly List<string> PipelinePaths=new List<string>();
    }
    static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=MaxReceipt};}
    static string Canonical(string path){return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);}
    static bool Below(string path,string folder){return path.StartsWith(folder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);}
    static void Root(string path){
        string drive=Path.GetPathRoot(path);
        if(drive==null || drive.Length!=3 || Ignore.Equals(Canonical(drive),Canonical(path)) ||
            new DriveInfo(drive).DriveType!=DriveType.Fixed || !Directory.Exists(path))
            throw new IOException("Older-build cleanup is available only in a launcher folder on a local fixed drive.");
        Storage.NoLinks(path);
    }
    static bool BuildId(string build){
        return Packages.IsVersion(build) && !build.StartsWith("import-",StringComparison.OrdinalIgnoreCase);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct FileIdentity {
        public uint Attributes,CreationLo,CreationHi,AccessLo,AccessHi,WriteLo,WriteHi,Volume,SizeHi,SizeLo,Links,IndexHi,IndexLo;
    }
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle file,out FileIdentity info);
    static FileStream OpenPlain(FileInfo file){
        if((file.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("linked file");
        var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.Read);
        FileIdentity info;
        if(!GetFileInformationByHandle(stream.SafeFileHandle,out info) || info.Links!=1){
            stream.Dispose();throw new IOException("shared or unidentifiable file");
        }
        return stream;
    }
    static Entry[] Scan(string path){
        var result=new List<Entry>();
        var pending=new Stack<DirectoryInfo>();
        var seen=new HashSet<string>(Ignore);
        pending.Push(new DirectoryInfo(path));
        using(var sha=SHA256.Create())while(pending.Count!=0){
            var dir=pending.Pop();
            Storage.NoLinks(dir.FullName);
            foreach(var child in dir.EnumerateFileSystemInfos()){
                var rel=child.FullName.Substring(path.Length+1);
                if(!seen.Add(rel) || seen.Count>MaxFiles)throw new IOException("ambiguous or oversized file tree");
                if((child.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("linked path");
                if(child is DirectoryInfo){
                    if(UserData.Contains(child.Name))throw new IOException("contains a protected data, mod or cache folder");
                    result.Add(new Entry{Path=rel,Bytes=0});pending.Push((DirectoryInfo)child);continue;
                }
                if(Ignore.Equals(rel,Marker))continue;
                var file=(FileInfo)child;
                using(var stream=OpenPlain(file)){
                    result.Add(new Entry{Path=rel,Bytes=stream.Length,Sha256=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant()});
                }
            }
        }
        return result.OrderBy(x=>x.Path,Ignore).ToArray();
    }
    static bool SafeIdentity(string build,string source,string channel,Version version,string sha){
        return BuildId(build) && version!=null && version.Build>=0 && CuratedCatalog.Hash(sha) &&
            !String.IsNullOrEmpty(source) && SourceId.IsMatch(source) && !String.IsNullOrEmpty(channel) && ChannelId.IsMatch(channel) &&
            RuntimeSource.Catalog.Any(s=>s.BuiltIn && s.Id==source && s.Adapter!="zip");
    }
    // Only successful verified install call sites may add this receipt. Never retroactively bless an existing directory.
    internal static void RecordFresh(string folder,string build,CuratedBuild reviewed,Version exactVersion,string engineSha) {
        if(reviewed==null || !SafeIdentity(build,reviewed.Source.Id,reviewed.Gpu,exactVersion,engineSha))return;
        try{
            var p=Canonical(folder);
            Storage.NoLinks(p);
            string marker=Path.Combine(p,Marker);
            if(File.Exists(marker) || Directory.Exists(marker))return;
            var files=Scan(p);
            string engine=Path.Combine(IceAmd.IsBuild(build)?"bin":"",RuntimeLayout.FileName(build));
            if(!files.Any(x=>Ignore.Equals(x.Path,engine) && Ignore.Equals(x.Sha256,engineSha)))return;
            var receipt=new Receipt{Build=build,Source=reviewed.Source.Id,Channel=reviewed.Gpu,Version=exactVersion.ToString(),EngineSha256=engineSha,Files=files};
            string manifest=Json().Serialize(receipt);
            if(System.Text.Encoding.UTF8.GetByteCount(manifest)>MaxReceipt)return;
            using(var writer=new StreamWriter(new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None)))writer.Write(manifest);
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(InvalidOperationException){}
    }
    static Receipt Read(string dir){
        var file=new FileInfo(Path.Combine(dir,Marker));
        if(!file.Exists || file.Length==0 || file.Length>MaxReceipt)return null;
        using(var reader=new StreamReader(OpenPlain(file)))return Json().Deserialize<Receipt>(reader.ReadToEnd());
    }
    static bool SameFile(Entry a,Entry b){return a!=null && Ignore.Equals(a.Path,b.Path) && a.Bytes==b.Bytes && Ignore.Equals(a.Sha256,b.Sha256);}
    static bool MatchesContent(string build,Entry[] current,Entry[] installed){
        var paths=current.ToDictionary(x=>x.Path,Ignore);
        var extras=new HashSet<string>(paths.Keys,Ignore);
        foreach(var f in installed){
            Entry found;
            if(f==null || f.Path==null || !paths.TryGetValue(f.Path,out found) || !SameFile(found,f) || !extras.Remove(f.Path))return false;
        }
        if(extras.Count==0)return true;
        // Permit only byte-identical, publisher-pinned optional VODKA files added by runtime setup.
        if(!VodkaSetup.Supported(build))return false;
        var approved=VodkaSetup.ReadManifest().ToDictionary(r=>r[5].Replace('/',Path.DirectorySeparatorChar),r=>r[6],Ignore);
        var dirs=new HashSet<string>(Ignore);
        foreach(var item in extras.Select(x=>paths[x]).Where(x=>x.Sha256!=null)){
            string hash;
            if(!approved.TryGetValue(item.Path,out hash) || !Ignore.Equals(item.Sha256,hash))return false;
            for(string dir=Path.GetDirectoryName(item.Path);!String.IsNullOrEmpty(dir);dir=Path.GetDirectoryName(dir))dirs.Add(dir);
        }
        return extras.All(x=>paths[x].Sha256!=null || dirs.Contains(x));
    }
    static Row Inspect(string dir,Protection protection){
        string build=Path.GetFileName(dir);
        var result=new Row{Build=build,Folder=dir,Reason="No verified launcher install receipt"};
        if(!BuildId(build)){result.Reason="Imported or unrecognized build";return result;}
        try{
            Storage.NoLinks(dir);
            var receipt=Read(dir);
            Version version;
            if(receipt==null)return result;
            if(!Ignore.Equals(receipt.Build,build) || !Version.TryParse(receipt.Version,out version) ||
                !SafeIdentity(build,receipt.Source,receipt.Channel,version,receipt.EngineSha256) ||
                receipt.Files==null || receipt.Files.Length==0 || receipt.Files.Length>MaxFiles)return result;
            var files=Scan(dir);
            string engine=Path.Combine(IceAmd.IsBuild(build)?"bin":"",RuntimeLayout.FileName(build));
            if(!MatchesContent(build,files,receipt.Files) ||
                !files.Any(x=>Ignore.Equals(x.Path,engine) && Ignore.Equals(x.Sha256,receipt.EngineSha256))){
                result.Reason="Build files changed after installation";return result;
            }
            result.Bytes=files.Sum(x=>x.Bytes);
            result.Family=receipt.Source+"/"+receipt.Channel;
            result.Version=version;
            result.Reason=protection.Builds.Contains(build)?"Current, last played, pinned, or rollback preset":
                protection.Paths.Any(path=>Below(dir,path) || Below(path,dir) || Ignore.Equals(dir,path))?"Overlaps a game, save, cache, or other configured path":null;
            return result;
        }catch(IOException){result.Reason="Protected files, a linked/shared path, or unreadable files";return result;}
        catch(UnauthorizedAccessException){result.Reason="Files could not be verified";return result;}
        catch(ArgumentException){result.Reason="Install receipt is not valid";return result;}
        catch(InvalidOperationException){result.Reason="Install receipt is not valid";return result;}
    }
    internal static Row[] Plan(string root,Protection protection){
        root=Canonical(root);Root(root);
        var rows=Directory.EnumerateDirectories(root).Select(Canonical)
            .Where(dir=>Packages.IsVersion(Path.GetFileName(dir))).Select(dir=>Inspect(dir,protection)).ToArray();
        foreach(var row in rows.Where(x=>x.Eligible)){
            // Two strictly newer intact builds must remain for this exact publisher and GPU channel.
            if(rows.Where(x=>x.Family==row.Family && x.Version>row.Version).Select(x=>x.Version).Distinct().Count()<2)
                row.Reason="Keep newest build and a rollback";
        }
        return rows.OrderBy(x=>!x.Eligible).ThenBy(x=>x.Build,Ignore).ToArray();
    }
    static readonly Regex LegacyName=new Regex(@"\A(?:(vodka|minixs)-)?([0-9]+\.[0-9]+(?:\.[0-9]+){0,2})(-dilih)?\z",RegexOptions.CultureInvariant);
    static readonly Regex LegacyShader=new Regex(@"\A[a-f0-9]{16}\.(?:vertex|pixel|compute|hull|domain|geometry|amplification|mesh|raygen|library|rootsig)\.(?:dxil|interface|views)\z",RegexOptions.IgnoreCase);
    static readonly HashSet<string> LegacyTop=new HashSet<string>(new[]{"configure.ps1","launch.ps1","update-from-old-folder.ps1",
        "LICENSE","LICENSE.txt","LICENSE.md","sdl3-license.txt","SDL3.dll","msvcp140.dll","vcruntime140.dll","vcruntime140_1.dll",".launcher-publisher.json"},Ignore);
    static readonly Dictionary<string,string[]> LegacyLibraries=new Dictionary<string,string[]>(Ignore){
        {"D3D12",new[]{"D3D12Core.dll","d3d12SDKLayers.dll","LICENSE.txt","LICENSE-CODE.txt"}},
        {"dlss",new[]{"nvngx_dlss.dll","nvngx_dlssd.dll","nvngx_dlssg.dll","LICENSE.txt"}},
        {"fsr",new[]{"amd_fidelityfx_framegeneration_dx12.dll","amd_fidelityfx_loader_dx12.dll","amd_fidelityfx_upscaler_dx12.dll","LICENSE.md"}},
        {"streamline",new[]{"nvngx_dlssg.dll","sl.common.dll","sl.dlss_g.dll","sl.interposer.dll","sl.pcl.dll","sl.reflex.dll","license.txt","3rd-party-licenses.md","nvngx_dlss.license.txt","reflex.license.txt"}},
        {"mfg",new[]{"MFGUnlocker.dll"}},
        {"xess",new[]{"libxess.dll","libxess_fg.dll","libxell.dll","LICENSE.txt"}}
    };
    static string ProtectReason(string folder,string build,Protection protection){
        if(protection.Builds.Contains(build))return "Current, last played, pinned, or rollback preset";
        if(protection.Paths.Any(path=>Below(folder,path) || Below(path,folder) || Ignore.Equals(path,folder)))
            return "Overlaps a game, save, cache, or other configured path";
        return null;
    }
    static bool LegacyFile(Entry file,string engine,Dictionary<string,string> pinned){
        if(file.Sha256!=null){
            string sha;
            if(pinned.TryGetValue(file.Path,out sha))return Ignore.Equals(file.Sha256,sha);
        }
        var parts=file.Path.Split(Path.DirectorySeparatorChar);
        if(parts.Length==1 && file.Sha256!=null)return Ignore.Equals(file.Path,engine) || LegacyTop.Contains(file.Path);
        if(parts[0].Equals("shader-replace",StringComparison.OrdinalIgnoreCase)){
            var dirs=file.Sha256==null?parts:parts.Take(parts.Length-1).ToArray();
            string layout=String.Join("/",dirs);
            if(!(layout=="shader-replace" || layout=="shader-replace/heap-2097152" ||
                layout=="shader-replace/nvidia-od" || layout=="shader-replace/nvidia-od/heap-2097152"))return false;
            return file.Sha256==null || LegacyShader.IsMatch(parts[parts.Length-1]);
        }
        string[] names;
        if(LegacyLibraries.TryGetValue(parts[0],out names))
            return parts.Length==1 && file.Sha256==null || parts.Length==2 && file.Sha256!=null && names.Contains(parts[1],Ignore);
        return pinned.Keys.Any(p=>Below(p,file.Path)) && file.Sha256==null;
    }
    static Row InspectLegacy(Row row,Protection protection){
        string build=row.Build,dir=row.Folder;
        try{
            Storage.NoLinks(dir);
            // A corrupt, unreadable or changed full receipt cannot fall back into the less trusted path.
            if(File.Exists(Path.Combine(dir,Marker)) || Directory.Exists(Path.Combine(dir,Marker)))return row;
            string reason=ProtectReason(dir,build,protection);
            var match=LegacyName.Match(build);
            Version version;
            if(!match.Success || !Version.TryParse(match.Groups[2].Value,out version))return row;
            string family=match.Groups[1].Value;
            if(family.Length!=0 && match.Groups[3].Success)return row;
            if(family.Length==0)family=match.Groups[3].Success?"dilih":"larpcity";
            row.Reason=reason??"Unrecognized or custom files; not eligible";
            string engine=RuntimeLayout.FileName(build);
            var files=Scan(dir);
            string[][] runtimeFiles=family=="vodka" && VodkaSetup.Supported(build)?VodkaSetup.ReadManifest():new string[0][];
            var pinned=runtimeFiles.ToDictionary(r=>r[5].Replace('/',Path.DirectorySeparatorChar),r=>r[6],Ignore);
            var binary=files.FirstOrDefault(f=>f.Sha256!=null && Ignore.Equals(f.Path,engine));
            if(binary==null || !files.Any(f=>Ignore.Equals(f.Path,@"D3D12\D3D12Core.dll") && f.Bytes>0) ||
                (family!="minixs" && !files.Any(f=>f.Bytes>0 && Below(f.Path,"shader-replace") && f.Path.EndsWith(".dxil",StringComparison.OrdinalIgnoreCase))))return row;
            // A known engine must match its published digest. Other older package-shaped folders stay explicitly unverified.
            var known=CuratedCatalog.InstalledBuild(build);
            string expected=VodkaSetup.Supported(build)?VodkaSetup.EngineFor(build):known==null?null:known.BinSha;
            if(expected!=null && !Ignore.Equals(expected,binary.Sha256))return row;
            Imports.CheckWindowsBinary(Path.Combine(dir,engine));
            var unexpected=files.Where(f=>!LegacyFile(f,engine,pinned)).ToArray();
            if(unexpected.Length!=0){
                if(reason==null)row.Reason="Contains custom or unrecognized files: "+unexpected[0].Path;
                return row;
            }
            row.Family=family+(family=="minixs"?"/nvidia+amd":"/nvidia");
            row.Version=new Version(version.Major,version.Minor,Math.Max(0,version.Build),Math.Max(0,version.Revision));
            row.Bytes=files.Sum(f=>f.Bytes);
            row.Inventory=files;
            row.Reason=reason??"Manual review required: no full receipt";
            row.Manual=reason==null;
            return row;
        }catch(IOException){row.Reason=ProtectReason(dir,build,protection)??"Protected files, a linked/shared path, or unreadable files";return row;}
        catch(UnauthorizedAccessException){row.Reason="Files could not be inspected";return row;}
    }
    internal static Row[] ManualPlan(string root,Protection protection){
        var rows=Plan(root,protection);
        foreach(var row in rows.Where(item=>item.Reason=="No verified launcher install receipt"))InspectLegacy(row,protection);
        foreach(var row in rows.Where(item=>item.Manual)){
            if(rows.Where(x=>x.Family==row.Family && x.Version>row.Version).Select(x=>x.Version).Distinct().Count()<2){
                row.Manual=false;row.Reason="Keep newest build and a rollback";
            }
        }
        return rows.OrderBy(row=>!(row.Eligible || row.Manual)).ThenBy(row=>row.Build,Ignore).ToArray();
    }
    internal static async Task<long> ApplyManual(string root,Row approved,Func<Protection> protectedNow,Func<bool> inUse,Action<string> recycle){
        if(approved==null || !approved.Manual || approved.Inventory==null)throw new IOException("Select and review one older build first.");
        if(inUse())throw new IOException("Close the game before recycling old builds.");
        var guards=protectedNow();
        var current=(await Task.Run(()=>ManualPlan(root,guards))).FirstOrDefault(row=>Ignore.Equals(row.Build,approved.Build));
        if(current==null || !current.Manual || !Ignore.Equals(current.Folder,approved.Folder) || current.Family!=approved.Family ||
            current.Version!=approved.Version || current.Inventory.Length!=approved.Inventory.Length ||
            !current.Inventory.Zip(approved.Inventory,SameFile).All(same=>same))
            throw new IOException("Build inventory or eligibility changed. Review the list again.");
        if(inUse())throw new IOException("A game started. Cleanup stopped.");
        var reason=ProtectReason(current.Folder,current.Build,protectedNow());
        if(reason!=null)throw new IOException(reason+". Review the list again.");
        Root(Canonical(root));Storage.NoLinks(current.Folder);
        recycle(current.Folder);
        return current.Bytes;
    }


    internal static Row[] Candidates(Row[] plan,string installed){
        if(String.IsNullOrWhiteSpace(installed))return plan.Where(x=>x.Eligible).ToArray();
        var anchor=plan.FirstOrDefault(x=>Ignore.Equals(x.Build,installed));
        return anchor==null || anchor.Family==null?new Row[0]:
            plan.Where(x=>x.Eligible && x.Family==anchor.Family && x.Version<anchor.Version).ToArray();
    }
    internal static async Task<long> Apply(string root,Row[] approved,Func<Protection> protectedNow,Func<bool> inUse,Action<string> recycle){
        long bytes=0;
        foreach(var old in approved.Where(x=>x.Eligible)){
            if(inUse())throw new IOException("Close the game before recycling old builds.");
            var protectedPaths=protectedNow();
            var check=await Task.Run(()=>Plan(root,protectedPaths));
            var current=check.FirstOrDefault(x=>Ignore.Equals(x.Build,old.Build));
            if(current==null || !current.Eligible || !Ignore.Equals(current.Folder,old.Folder) ||
                current.Family!=old.Family || current.Version!=old.Version || current.Bytes!=old.Bytes)
                throw new IOException("Build eligibility changed. Review the list again.");
            if(inUse())throw new IOException("A game started. Cleanup stopped.");
            var latest=protectedNow();
            if(latest.Builds.Contains(current.Build) ||
                latest.Paths.Any(path=>Below(current.Folder,path) || Below(path,current.Folder) || Ignore.Equals(path,current.Folder)))
                throw new IOException("A preset or configured path changed. Review the list again.");
            Root(Canonical(root));Storage.NoLinks(current.Folder);
            recycle(current.Folder);
            bytes+=current.Bytes;
        }
        return bytes;
    }
    static string PrivatePipelinePath(string root,string build){
        if(!BuildId(build))throw new IOException("Only recognized builds can have a separate managed pipeline cache.");
        return Path.Combine(Canonical(root),"profile","build-caches",build,"pipelines");
    }
    internal static bool HasPrivatePipelines(string root,string build){
        return BuildId(build) && Directory.Exists(PrivatePipelinePath(root,build));
    }
    internal static void CheckPipelinePath(string root,string build,Protection guards,string path){
        Root(Canonical(root));
        if(!Ignore.Equals(PrivatePipelinePath(root,build),path) || !Directory.Exists(path))
            throw new IOException("The separate pipeline cache changed. Review cleanup again.");
        string managedProfile=Canonical(Path.Combine(root,"profile"));
        if(guards.Builds.Contains(build) || guards.PipelinePaths.Any(p=>Ignore.Equals(p,path)||Below(p,path)||Below(path,p)) ||
            guards.Paths.Any(p=>!Ignore.Equals(p,managedProfile) && (Ignore.Equals(p,path)||Below(p,path)||Below(path,p))))
            throw new IOException("A preset or configured path still uses this pipeline cache.");
        Storage.NoLinks(path);
    }
    static readonly Regex KnownBlobNamespace=new Regex(@"\A(?:blobs(?:-pix)?|blobs-windows-v1-[0-9a-f]{64}-[0-9a-f]{16}-plain)\z",RegexOptions.CultureInvariant);
    static readonly Regex BlobBucket=new Regex(@"\A[0-9a-f]{2}\z",RegexOptions.CultureInvariant);
    static readonly Regex BlobFile=new Regex(@"\A[0-9a-f]{30}\z",RegexOptions.CultureInvariant);
    static readonly HashSet<string> PipelineIndexes=new HashSet<string>(new[]{"created-pipelines.bin","created-shaders.bin","quad-pipelines.txt","warm-manifest-v1.bin"},Ignore);
    internal static string PrivatePipelines(string root,string build,Protection guards,bool requireRemoved){
        string path=PrivatePipelinePath(root,build);
        CheckPipelinePath(root,build,guards,path);
        if(requireRemoved && Directory.Exists(Path.Combine(root,build)))throw new IOException("Recycle the build before its separate pipeline cache.");
        var pending=new Stack<DirectoryInfo>();pending.Push(new DirectoryInfo(path));
        int count=0;
        while(pending.Count!=0)foreach(var entry in pending.Pop().EnumerateFileSystemInfos()){
            if(++count>160000 || (entry.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Linked or oversized pipeline cache. Pipelines kept.");
            var parts=entry.FullName.Substring(path.Length+1).Split(Path.DirectorySeparatorChar);
            bool blob=KnownBlobNamespace.IsMatch(parts[0]) && (parts.Length<2 || BlobBucket.IsMatch(parts[1]));
            var dir=entry as DirectoryInfo;
            if(dir!=null && blob && parts.Length<=2){pending.Push(dir);continue;}
            var file=entry as FileInfo;
            if(file==null || !(parts.Length==1&&PipelineIndexes.Contains(file.Name) || parts.Length==3&&blob&&BlobFile.IsMatch(file.Name)))
                throw new IOException("Unrecognized file in the pipeline cache. Pipelines kept.");
            using(OpenPlain(file)){}
        }
        return path;
    }
    internal static bool Enabled(string profileDir){
        try{
            Storage.NoLinks(profileDir);
            var f=new FileInfo(Path.Combine(profileDir,Setting));
            if(!f.Exists || f.Length!=2)return false;
            using(var reader=new StreamReader(OpenPlain(f)))return reader.ReadToEnd()=="on";
        }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    internal static void Enable(string profileDir,bool enabled){
        Storage.NoLinks(profileDir);
        Directory.CreateDirectory(profileDir);
        string p=Path.Combine(profileDir,Setting);
        if(File.Exists(p))using(OpenPlain(new FileInfo(p))){}
        string tmp=p+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new StreamWriter(new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)))stream.Write(enabled?"on":"off");
            if(File.Exists(p))File.Replace(tmp,p,null);else File.Move(tmp,p);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static void ReadPresetFile(string path,Protection stops,bool recent){
        var f=new FileInfo(path);
        if(!f.Exists)return;
        if(f.Length==0 || f.Length>256*1024)throw new IOException("A preset record could not be verified.");
        Storage.NoLinks(f.DirectoryName);
        using(var reader=new StreamReader(OpenPlain(f))){
            string json=reader.ReadToEnd();
            if(recent){
                var p=Json().Deserialize<RecentLaunch>(json);
                if(p==null)throw new IOException("The last-played record could not be verified.");
                stops.Builds.Add(p.Build??"");
                if(p.Preset!=null)stops.Builds.Add(p.Preset.Build??"");
            }else{
                var slots=Json().Deserialize<LaunchPreset[]>(json);
                if(slots==null)throw new IOException("A saved preset record could not be verified.");
                foreach(var slot in slots.Where(s=>s!=null))stops.Builds.Add(slot.Build??"");
            }
        }
    }

    // Only the Shell's explicit RecycleItem method is called. There is no DeleteItem/RemoveItem fallback.
    [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
    interface ShellItem {
        [PreserveSig] int BindToHandler(IntPtr context,ref Guid handler,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out TransferSource transfer);
    }
    [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("00adb003-bde9-45c6-8e29-d09f9353e108")]
    interface TransferSource {
        // These five methods are not called; they occupy the preceding vtable slots.
        [PreserveSig] int Advise(IntPtr sink,out uint cookie);
        [PreserveSig] int Unadvise(uint cookie);
        [PreserveSig] int SetProperties(IntPtr changes);
        [PreserveSig] int OpenItem(ShellItem item,uint flags,ref Guid iid,out IntPtr result);
        [PreserveSig] int MoveItem(ShellItem item,ShellItem dest,IntPtr name,uint flags,out IntPtr result);
        [PreserveSig] int RecycleItem(ShellItem item,ShellItem recycleBin,uint flags,out ShellItem result);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=true)]
    static extern int SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,out ShellItem result);
    [DllImport("shell32.dll",PreserveSig=true)]
    static extern int SHGetKnownFolderItem(ref Guid folder,uint flags,IntPtr token,ref Guid iid,out ShellItem result);
    static void Release(object item){if(item!=null)Marshal.ReleaseComObject(item);}
    internal static void Recycle(string path){
        if(System.Threading.Thread.CurrentThread.GetApartmentState()!=System.Threading.ApartmentState.STA)
            throw new IOException("Windows recycling must run on the launcher UI thread.");
        ShellItem source=null,parent=null,bin=null,moved=null;
        TransferSource transfer=null;
        try{
            Guid itemIid=typeof(ShellItem).GUID, transferIid=typeof(TransferSource).GUID;
            Guid handler=new Guid("d5e346a1-f753-4932-b403-4574800e2498");
            Guid recycleBin=new Guid("b7534046-3ecb-4c18-be4e-64cd4cb7d6ac");
            Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(path,IntPtr.Zero,ref itemIid,out source));
            Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(Path.GetDirectoryName(path),IntPtr.Zero,ref itemIid,out parent));
            Marshal.ThrowExceptionForHR(SHGetKnownFolderItem(ref recycleBin,0,IntPtr.Zero,ref itemIid,out bin));
            Marshal.ThrowExceptionForHR(parent.BindToHandler(IntPtr.Zero,ref handler,ref transferIid,out transfer));
            int hr=transfer.RecycleItem(source,bin,0,out moved);
            Marshal.ThrowExceptionForHR(hr);
            if(hr!=0 || moved==null || Directory.Exists(path))
                throw new IOException("Windows did not confirm recycling this build. No permanent delete was attempted.");
        }catch(COMException ex){throw new IOException("Windows could not recycle this build. No permanent delete was attempted.",ex);}
        finally{Release(moved);Release(transfer);Release(bin);Release(parent);Release(source);}
    }
}

sealed partial class Launcher {
    BuildCleanup.Protection BuildCleanupProtection(){
        var result=new BuildCleanup.Protection();
        string profileDir=Path.GetDirectoryName(profile);
        foreach(string id in new[]{version.Text,HomeBuild(),lastPlay==null?null:lastPlay.Build})
            if(!String.IsNullOrWhiteSpace(id))result.Builds.Add(id);
        foreach(var item in slots)if(item!=null&&!String.IsNullOrWhiteSpace(item.Build))result.Builds.Add(item.Build);
        BuildCleanup.ReadPresetFile(PresetPath,result,false);
        BuildCleanup.ReadPresetFile(RecentPath,result,true);
        for(int i=0;i<slots.Length;i++)BuildCleanup.ReadPresetFile(PreviousSlotPath(i),result,false);
        string gameDir=String.IsNullOrWhiteSpace(game.Text)?root:Path.GetDirectoryName(Path.GetFullPath(game.Text));
        if(!String.IsNullOrWhiteSpace(game.Text))result.Paths.Add(Path.GetFullPath(gameDir).TrimEnd(Path.DirectorySeparatorChar));
        result.Paths.Add(Path.GetFullPath(profileDir).TrimEnd(Path.DirectorySeparatorChar));
        string inherited=Environment.GetEnvironmentVariable("LARP_CACHE_DIR");
        if(!String.IsNullOrWhiteSpace(inherited))result.PipelinePaths.Add(Storage.Resolve(inherited,gameDir).TrimEnd(Path.DirectorySeparatorChar));
        foreach(string path in new[]{ActiveDataRoot(),CacheFor(version.Text)})
            if(!String.IsNullOrWhiteSpace(path))result.Paths.Add(Storage.Resolve(path,gameDir).TrimEnd(Path.DirectorySeparatorChar));
        if(HasPackage())result.Paths.Add(Path.GetDirectoryName(Path.GetFullPath(PackageExe)).TrimEnd(Path.DirectorySeparatorChar));
        foreach(var pair in overrides)
            if(!String.IsNullOrWhiteSpace(pair.Value) &&
                (pair.Key.EndsWith("_DIR",StringComparison.OrdinalIgnoreCase) ||
                 pair.Key.EndsWith("_PATH",StringComparison.OrdinalIgnoreCase) ||
                 pair.Key.Equals("LARP_CONTROLS_INI",StringComparison.OrdinalIgnoreCase)))
                result.Paths.Add(Storage.Resolve(pair.Value,gameDir).TrimEnd(Path.DirectorySeparatorChar));
        return result;
    }
    bool BuildCleanupBusy(){
        return IsDisposed || Disposing || Storage.AnyRuntime() || gameWasRunning ||
               FindGameSessions(game.Text,HasPackage()?PackageExe:null).Count!=0;
    }
    internal async Task<string> MaybeRecycleOlderBuildsAsync(string installed){
        if(!BuildCleanup.Enabled(Path.GetDirectoryName(profile)))return "";
        try{
            if(BuildCleanupBusy())return " Older-build cleanup skipped while a game was active.";
            var guards=BuildCleanupProtection();
            var plan=await Task.Run(()=>BuildCleanup.Plan(root,guards));
            var ready=BuildCleanup.Candidates(plan,installed);
            if(ready.Length==0 || !BuildCleanup.Enabled(Path.GetDirectoryName(profile)))return "";
            await BuildCleanup.Apply(root,ready,BuildCleanupProtection,BuildCleanupBusy,path=>{
                PipelineCacheMigration.RememberSourceBeforeCleanup(root,Path.GetFileName(path));
                BuildCleanup.Recycle(path);
            });
            Versions(version.Text);
            return " Moved "+ready.Length+" older build"+(ready.Length==1?"":"s")+" to the Recycle Bin.";
        }catch(Exception ex){return " Older-build cleanup stopped: "+ex.Message;}
    }
    sealed class CleanupButton : LauncherButton {
        internal CleanupButton(){AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;}
        public override Size GetPreferredSize(Size proposed){
            Size best=base.GetPreferredSize(proposed);return new Size(best.Width,Math.Max(36,best.Height));
        }
    }
    bool ConfirmLegacyBuildCleanup(Form owner,BuildCleanup.Row row){
        using(var confirm=new LauncherWindow{Text="Review selected build",ClientSize=new Size(710,430),
            StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,MinimizeBox=false,Font=Font,
            BackColor=LauncherStyle.Canvas,ForeColor=LauncherStyle.Text}){
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(14)};
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,130));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var note=new Label{Dock=DockStyle.Fill,Name="legacyCleanupConfirmation",Text=
                "Move only this folder to the Windows Recycle Bin? "+row.Bytes.ToString("N0")+" bytes in "+row.Inventory.Count(f=>f.Sha256!=null)+" files.\r\n"+
                row.Folder+"\r\n\r\nNo original install receipt. Review the files below; the launcher will recheck them before moving. Separate pipelines, saves and mods are not part of this cleanup."};
            var files=new ListView{View=View.Details,Dock=DockStyle.Fill,FullRowSelect=true,HeaderStyle=ColumnHeaderStyle.Nonclickable,
                BackColor=LauncherStyle.Field,ForeColor=LauncherStyle.Text,Name="legacyCleanupFiles",ShowItemToolTips=true};
            files.Columns.Add("Item inside selected folder",465);files.Columns.Add("Bytes",150,HorizontalAlignment.Right);
            files.BeginUpdate();
            foreach(var f in row.Inventory)files.Items.Add(new ListViewItem(new[]{f.Path,f.Sha256==null?"Folder":f.Bytes.ToString("N0")}){ToolTipText=f.Path});
            files.EndUpdate();
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};
            var keep=new CleanupButton{Text="Recycle build, keep pipelines",DialogResult=DialogResult.OK,Name="recycleReviewedBuild"};
            var cancel=new CleanupButton{Text="Cancel",DialogResult=DialogResult.Cancel};
            buttons.Controls.AddRange(new Control[]{keep,cancel});
            layout.Controls.Add(note,0,0);layout.Controls.Add(files,0,1);layout.Controls.Add(buttons,0,2);confirm.Controls.Add(layout);
            confirm.AcceptButton=cancel;confirm.CancelButton=cancel;confirm.Shown+=delegate{cancel.Focus();};
            return confirm.ShowDialog(owner)==DialogResult.OK;
        }
    }
    DialogResult ConfirmOlderBuildCleanup(Form owner,BuildCleanup.Row[] rows,int privateCaches){
        using(var confirm=new LauncherWindow{Text="Clean up old build"+(rows.Length==1?"":"s"),ClientSize=new Size(520,220),
            StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,ShowInTaskbar=false,
            MinimizeBox=false,MaximizeBox=false,Font=Font,BackColor=LauncherStyle.Canvas,ForeColor=LauncherStyle.Text}){
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(14)};
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var description=new Label{Dock=DockStyle.Fill,Name="buildCleanupConfirmation",Text=
                (rows.Length==1?BuildCaption(rows[0].Build):rows.Length+" eligible build folders")+" · "+(rows.Sum(row=>row.Bytes)/1048576.0).ToString("N1")+" MiB in build files\n\n"+
                "Keep pipelines (recommended): a compatible update can reuse them and start faster. Changed pipelines may still recompile.\n\n"+
                (privateCaches==0?"No separate pipeline cache can be cleaned for this selection.":"Fresh compile: also recycle "+privateCaches+" separate pipeline cache(s) for the selected build(s).")+
                " Shared caches, shader caches, saves and mods stay. Files go to the Windows Recycle Bin."};
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};
            var keep=new CleanupButton{Text="Keep pipelines",DialogResult=DialogResult.OK,AutoSize=true,Name="keepBuildPipelines"};
            var fresh=new CleanupButton{Text="Also recycle pipelines",DialogResult=DialogResult.Yes,AutoSize=true,
                Enabled=privateCaches!=0,Name="recycleBuildPipelines"};
            var back=new CleanupButton{Text="Cancel",DialogResult=DialogResult.Cancel,AutoSize=true};
            buttons.Controls.AddRange(new Control[]{keep,fresh,back});
            layout.Controls.Add(description,0,0);layout.Controls.Add(buttons,0,1);confirm.Controls.Add(layout);
            confirm.AcceptButton=back;confirm.CancelButton=back;confirm.Shown+=delegate{back.Focus();};
            return confirm.ShowDialog(owner);
        }
    }
    void ShowBuildCleanupDialog(Form owner){ShowBuildCleanupDialog(owner,null);}
    void ShowBuildCleanupDialog(Form owner,string selectedBuild){
        using(var dialog=new LauncherWindow{Text="Manage older builds",ClientSize=new Size(690,400),StartPosition=FormStartPosition.CenterParent,
            MinimizeBox=false,MaximizeBox=false,Font=Font,BackColor=LauncherStyle.Canvas,ForeColor=LauncherStyle.Text}){
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(12),BackColor=LauncherStyle.Canvas};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dialog.Controls.Add(layout);
            var auto=new CheckBox{Text="Recycle eligible older builds after a verified update",AutoSize=true,Dock=DockStyle.Top,
                Name="autoRecycleOlderBuilds",Checked=BuildCleanup.Enabled(Path.GetDirectoryName(profile))};
            var list=new ListView{View=View.Details,FullRowSelect=true,Dock=DockStyle.Fill,Name="olderBuildReview",HeaderStyle=ColumnHeaderStyle.None,BackColor=LauncherStyle.Field,ForeColor=LauncherStyle.Text,AccessibleName="Older builds, size and cleanup plan"};
            list.MultiSelect=false;list.HideSelection=false;list.HeaderStyle=ColumnHeaderStyle.Nonclickable;
            list.Columns.Add("Build",155);list.Columns.Add("Build files",105);list.Columns.Add("Plan",375);
            var result=new Label{Text="Checking installed builds…",AutoSize=true,Dock=DockStyle.Top,Name="olderBuildResult"};
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};
            var action=new CleanupButton{Text="Clean up eligible builds…",AutoSize=true,Enabled=false,Name="recycleOlderBuilds"};
            var single=new CleanupButton{Text="Clean up selected build…",AutoSize=true,Enabled=false,Name="recycleSelectedBuild"};
            bool playing=true;
            var refresh=new CleanupButton{Text="Refresh",AutoSize=true,Name="refreshOlderBuilds"};
            var done=new CleanupButton{Text="Close",AutoSize=true,DialogResult=DialogResult.Cancel};
            buttons.Controls.AddRange(new Control[]{single,action,refresh,done});
            layout.Controls.Add(auto,0,0);layout.Controls.Add(list,0,1);layout.Controls.Add(result,0,2);layout.Controls.Add(buttons,0,3);
            dialog.CancelButton=done;
            BuildCleanup.Row[] eligible=new BuildCleanup.Row[0];
            bool working=false, setting=false, recycling=false;
            Func<Task> load=async delegate{
                working=true;playing=true;single.Enabled=action.Enabled=refresh.Enabled=false;
                try{
                    var guards=BuildCleanupProtection();
                    var rows=await Task.Run(()=>BuildCleanup.ManualPlan(root,guards));
                    if(dialog.IsDisposed)return;
                    list.Items.Clear();
                    foreach(var row in rows){
                        var entry=new ListViewItem(new[]{BuildCaption(row.Build),
                            row.Bytes==0?"-":(row.Bytes/1048576.0).ToString("N1")+" MiB",row.Eligible?"Eligible for recycling":row.Reason});
                        entry.Tag=row;list.Items.Add(entry);
                        if(String.Equals(row.Build,selectedBuild,StringComparison.OrdinalIgnoreCase)){
                            entry.Selected=true;entry.Focused=true;entry.EnsureVisible();
                        }
                    }
                    eligible=BuildCleanup.Candidates(rows,null);
                    playing=BuildCleanupBusy()||busy;
                    result.Text=playing?"Close the game and stop launcher work before recycling builds.":eligible.Length==0?
                        (rows.Any(row=>row.Manual)?"Select one older build to review its files. Automatic cleanup does not touch it.":"Nothing eligible. Protected or unrecognized builds stay untouched."):
                        eligible.Length+" eligible; "+(eligible.Sum(x=>x.Bytes)/1048576.0).ToString("N1")+" MiB. Windows frees the space after you empty its Recycle Bin.";
                    action.Enabled=!playing && eligible.Length!=0;
                }catch(Exception ex){if(!dialog.IsDisposed)result.Text="Could not check builds: "+ex.Message;}
                finally{working=false;if(!dialog.IsDisposed){
                    refresh.Enabled=true;single.Enabled=!playing && list.SelectedItems.Count==1 &&
                        (((BuildCleanup.Row)list.SelectedItems[0].Tag).Eligible || ((BuildCleanup.Row)list.SelectedItems[0].Tag).Manual);
                }}
            };
            list.SelectedIndexChanged+=delegate{
                single.Enabled=!working&&!playing&&list.SelectedItems.Count==1&&
                    (((BuildCleanup.Row)list.SelectedItems[0].Tag).Eligible || ((BuildCleanup.Row)list.SelectedItems[0].Tag).Manual);
            };
            auto.CheckedChanged+=delegate{
                if(setting)return;
                try{BuildCleanup.Enable(Path.GetDirectoryName(profile),auto.Checked);}
                catch(Exception ex){
                    setting=true;auto.Checked=BuildCleanup.Enabled(Path.GetDirectoryName(profile));setting=false;
                    result.Text="Could not save automatic cleanup: "+ex.Message;
                }
            };
            dialog.Shown+=async delegate{await load();};
            refresh.Click+=async delegate{await load();};
            dialog.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(recycling)e.Cancel=true;};
            EventHandler clean=async delegate(object sender,EventArgs e){
                if(working || busy || BuildCleanupBusy())return;
                var approved=sender==single?(list.SelectedItems.Count==1?new[]{(BuildCleanup.Row)list.SelectedItems[0].Tag}:new BuildCleanup.Row[0]):eligible;
                bool manual=sender==single && approved.Length==1 && approved[0].Manual;
                if(approved.Length==0 || !manual && approved.Any(row=>!row.Eligible))return;
                var cacheRows=manual?new BuildCleanup.Row[0]:approved.Where(row=>BuildCleanup.HasPrivatePipelines(root,row.Build)).ToArray();
                var choice=manual?(ConfirmLegacyBuildCleanup(dialog,approved[0])?DialogResult.OK:DialogResult.Cancel):
                    ConfirmOlderBuildCleanup(dialog,approved,cacheRows.Length);
                if(choice==DialogResult.Cancel)return;
                var recycleCaches=choice==DialogResult.Yes;
                recycling=working=busy=true;single.Enabled=action.Enabled=refresh.Enabled=false;EnabledState();
                result.Text="Revalidating and recycling older builds.";
                int builds=0,caches=0;
                string outcome=null;
                try{
                  try{
                    if(recycleCaches){
                        var guards=BuildCleanupProtection();
                        await Task.Run(()=>{foreach(var row in cacheRows)BuildCleanup.PrivatePipelines(root,row.Build,guards,false);});
                    }
                    Action<string> recycle=path=>{
                        if(!recycleCaches)PipelineCacheMigration.RememberSourceBeforeCleanup(root,Path.GetFileName(path));
                        BuildCleanup.Recycle(path);builds++;
                    };
                    if(manual)await BuildCleanup.ApplyManual(root,approved[0],BuildCleanupProtection,BuildCleanupBusy,recycle);
                    else await BuildCleanup.Apply(root,approved,BuildCleanupProtection,BuildCleanupBusy,recycle);
                    if(recycleCaches)foreach(var row in cacheRows){
                        var guards=BuildCleanupProtection();
                        var pipeline=await Task.Run(()=>BuildCleanup.PrivatePipelines(root,row.Build,guards,true));
                        if(BuildCleanupBusy())throw new IOException("A game started. Pipeline cleanup stopped.");
                        BuildCleanup.CheckPipelinePath(root,row.Build,BuildCleanupProtection(),pipeline);
                        BuildCleanup.Recycle(pipeline);caches++;
                    }
                    outcome="Recycled "+builds+" build(s). "+(caches==0?"Pipelines kept.":"Recycled "+caches+" separate pipeline cache(s).");
                  }catch(Exception ex){outcome="Stopped after "+builds+" build(s) and "+caches+" pipeline cache(s): "+ex.Message;}
                  Versions(version.Text);busy=false;await load();
                  if(!dialog.IsDisposed)result.Text=outcome;
                }finally{recycling=working=busy=false;EnabledState();if(!dialog.IsDisposed)refresh.Enabled=true;}
            };
            action.Click+=clean;single.Click+=clean;
            dialog.ShowDialog(owner);
        }
    }
}
