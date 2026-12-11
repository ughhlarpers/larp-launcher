using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class PipelineCacheMigration {
    const long MaxBytes=8L*1024*1024*1024, ReserveBytes=2L*1024*1024*1024, MaxBlob=32L*1024*1024;
    const int MaxEntries=120000, HeaderBytes=32;
    static readonly byte[] BlobTag=System.Text.Encoding.ASCII.GetBytes("VICBLOB1");
    static readonly Regex WindowsNamespace=new Regex(@"\Ablobs-windows-v1-[0-9a-f]{64}-[0-9a-f]{16}-plain\z",RegexOptions.CultureInvariant);
    static readonly Regex Bucket=new Regex(@"\A[0-9a-f]{2}\z",RegexOptions.CultureInvariant);
    static readonly Regex Blob=new Regex(@"\A[0-9a-f]{30}\z",RegexOptions.CultureInvariant);

    internal sealed class Rule {
        internal readonly string Family,Channel,Format,From,To,Engine,OldSha,NewSha;
        internal readonly bool Scoped;
        internal Rule(string family,string channel,string format,string from,string to,string engine,string oldSha,string newSha,bool scoped=false){
            Family=family;Channel=channel;Format=format;From=from;To=to;Engine=engine;OldSha=oldSha;NewSha=newSha;Scoped=scoped;
        }
    }
    // Exact pair profiles only. Each added pair needs upstream format evidence and separate offline/live validation.
    static readonly Rule[] Approved={
        new Rule("MiniXS","Windows native","VICBLOB1","minixs-2.1.1","minixs-2.1.2","MiniXS.exe",
            "ffb6a637bdef91749eb652102bb7139f3980273d09d776fb7982e8a8ee50a39e","d8bd77189c3ff87c620523120db5b9bf2748b9b304709493afd6a24d280f91e6",true),
        new Rule("VODKA","Windows native","VICBLOB1","vodka-0.5.3",VodkaSetup.Build,"vodka.exe",
            "57906D2B2E0B84F3C9EB47DBFB9F2CC95FDBC97C545B5390516186C0AEE8A215",VodkaSetup.EngineSha256),
        new Rule("VODKA","Windows native","VICBLOB1",VodkaSetup.Build,VodkaSetup.NewBuild,"vodka.exe",
            VodkaSetup.EngineSha256,VodkaSetup.NewEngineSha256)
    };
    internal static Rule ForBuild(string build){
        foreach(var rule in Approved)if(String.Equals(build,rule.To,StringComparison.Ordinal))return rule;
        return null;
    }

    internal sealed class Result {
        public readonly int Copied,Skipped;
        public readonly long Bytes;
        public readonly string Message;
        internal Result(string message,int copied=0,long bytes=0,int skipped=0){Message=message;Copied=copied;Bytes=bytes;Skipped=skipped;}
    }
    sealed class Entry {
        internal readonly string Path,Namespace,Prefix,Name;
        internal readonly long Length;
        internal Entry(FileInfo file,string scope,string prefix){Path=file.FullName;Length=file.Length;Name=file.Name;Namespace=scope;Prefix=prefix;}
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr module,string name);
    static bool IsNativeWindows(){
        if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return false;
        var ntdll=GetModuleHandle("ntdll.dll");
        return ntdll!=IntPtr.Zero && GetProcAddress(ntdll,"wine_get_version")==IntPtr.Zero;
    }
    static FileAttributes Attributes(string path){
        try{return File.GetAttributes(path);}
        catch(FileNotFoundException){return 0;}
        catch(DirectoryNotFoundException){return 0;}
    }
    static void RejectLinkedPath(string path){
        for(string value=Path.GetFullPath(path);!String.IsNullOrEmpty(value);value=Path.GetDirectoryName(value))
            if((Attributes(value)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked cache paths are not eligible for reuse.");
    }
    static bool SamePath(string a,string b){
        if(String.IsNullOrWhiteSpace(a)||String.IsNullOrWhiteSpace(b))return false;
        try{return String.Equals(Path.GetFullPath(a).TrimEnd('\\','/'),Path.GetFullPath(b).TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase);}
        catch(ArgumentException){return false;}catch(NotSupportedException){return false;}
    }
    static bool IsStandardSharedDefault(string value,string defaultCache){
        return String.IsNullOrWhiteSpace(value)||SamePath(value,defaultCache);
    }
    static string CacheRoot(string root){return Path.Combine(root,"profile","build-caches");}
    internal static bool EligiblePath(string root,Rule rule,string effectiveCache,string configuredCache,string inheritedCache){
        string defaultCache=Path.Combine(root,"profile","cache");
        return rule!=null && RuntimeLayout.RequiresOwnCache(rule.From) && RuntimeLayout.RequiresOwnCache(rule.To) &&
            SamePath(effectiveCache,Path.Combine(CacheRoot(root),rule.To)) &&
            IsStandardSharedDefault(configuredCache,defaultCache) && IsStandardSharedDefault(inheritedCache,defaultCache);
    }
    static bool EngineMatches(string path,string name,string sha){
        RejectLinkedPath(path);
        return File.Exists(path) && String.Equals(Path.GetFileName(path),name,StringComparison.OrdinalIgnoreCase) &&
            String.Equals(sha,Imports.Hash(path),StringComparison.OrdinalIgnoreCase);
    }
    static IEnumerable<DirectoryInfo> Namespaces(string pipeline,Rule rule){
        if(!Directory.Exists(pipeline))yield break;
        foreach(var candidate in new DirectoryInfo(pipeline).EnumerateDirectories()){
            if((rule.Scoped?WindowsNamespace.IsMatch(candidate.Name):candidate.Name=="blobs") &&
                (candidate.Attributes&FileAttributes.ReparsePoint)==0)yield return candidate;
        }
    }
    static string RetainedSource(string root,Rule rule){
        return Path.Combine(CacheRoot(root),rule.From,".launcher-pipeline-source-v1");
    }
    // Local provenance for a source checked before build-only cleanup. This does not authorize any new engine pair
    // and is never copied into a destination cache. The runtime still validates every seeded blob.
    internal static void RememberSourceBeforeCleanup(string root,string build){
        foreach(var rule in Approved){
            if(rule.From!=build)continue;
            string marker=RetainedSource(root,rule);
            if(!Directory.Exists(Path.Combine(CacheRoot(root),build,"pipelines")))continue;
            if(!EngineMatches(RuntimeLayout.Executable(root,build),rule.Engine,rule.OldSha))continue;
            RejectLinkedPath(marker);
            if(File.Exists(marker))continue;
            using(var stream=new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                var bytes=System.Text.Encoding.ASCII.GetBytes(rule.OldSha.ToLowerInvariant());
                stream.Write(bytes,0,bytes.Length);
            }
        }
    }
    static bool SourceMatches(string root,Rule rule){
        string engine=RuntimeLayout.Executable(root,rule.From);
        RejectLinkedPath(engine);
        if(Directory.Exists(Path.Combine(root,rule.From)))return EngineMatches(engine,rule.Engine,rule.OldSha);
        string marker=RetainedSource(root,rule);
        RejectLinkedPath(marker);
        var file=new FileInfo(marker);
        return file.Exists && file.Length==64 && String.Equals(File.ReadAllText(marker),rule.OldSha,StringComparison.OrdinalIgnoreCase);
    }
    internal static bool Candidate(string root,Rule rule){
        string caches=CacheRoot(root);
        string source=Path.Combine(caches,rule.From,"pipelines");
        string target=Path.Combine(caches,rule.To);
        return IsNativeWindows() && !Directory.Exists(target) && !File.Exists(target) && Directory.Exists(source) &&
            (File.Exists(RuntimeLayout.Executable(root,rule.From)) ||
             !Directory.Exists(Path.Combine(root,rule.From)) && File.Exists(RetainedSource(root,rule)));
    }
    internal static Result Prepare(string root,Rule rule,string actualEngine,string effectiveCache,string configuredCache,
        string inheritedCache,Func<bool> inUse,CancellationToken cancellation,IProgress<int> progress){
        if(rule==null || rule.Channel!="Windows native" || rule.Format!="VICBLOB1" ||
            !EligiblePath(root,rule,effectiveCache,configuredCache,inheritedCache) || !Candidate(root,rule))
            return new Result("Cache reuse not applicable; existing cache was left alone.");
        if(inUse())return new Result("Cache reuse skipped while another session is running.");
        if(!SourceMatches(root,rule) ||
           !EngineMatches(RuntimeLayout.Executable(root,rule.To),rule.Engine,rule.NewSha) ||
           !EngineMatches(actualEngine,rule.Engine,rule.NewSha))
            return new Result("Cache reuse skipped: the exact engine pair was not verified.");
        return Seed(CacheRoot(root),rule,()=>new DriveInfo(Path.GetPathRoot(CacheRoot(root))).AvailableFreeSpace,inUse,cancellation,progress);
    }
    // Only publish a complete new directory. A cancelled/failed stage has no effect on either build.
    internal static Result Seed(string managedRoot,Rule rule,Func<long> free,Func<bool> inUse,
        CancellationToken cancellation,IProgress<int> progress){
        if(rule==null || rule.Channel!="Windows native" || rule.Format!="VICBLOB1")
            return new Result("Cache format is not approved for reuse.");
        string source=Path.Combine(managedRoot,rule.From,"pipelines");
        string target=Path.Combine(managedRoot,rule.To);
        RejectLinkedPath(source);RejectLinkedPath(target);
        if(Directory.Exists(target)||File.Exists(target))return new Result("Existing destination cache was left alone.");
        if(!Directory.Exists(source))return new Result("No reusable local pipeline cache was found.");
        if(inUse())return new Result("Cache reuse skipped while another session is running.");
        var entries=new List<Entry>();long estimate=0;int skipped=0,inspected=0;
        foreach(var scope in Namespaces(source,rule))
        foreach(var bucket in scope.EnumerateDirectories()){
            cancellation.ThrowIfCancellationRequested();
            if(!Bucket.IsMatch(bucket.Name) || (bucket.Attributes&FileAttributes.ReparsePoint)!=0)continue;
            foreach(var file in bucket.EnumerateFiles()){
                cancellation.ThrowIfCancellationRequested();
                if(++inspected>MaxEntries+20000)return new Result("Cache reuse skipped: source has too many entries.");
                if(!Blob.IsMatch(file.Name) || (file.Attributes&FileAttributes.ReparsePoint)!=0){skipped++;continue;}
                long length=file.Length;
                if(length<=HeaderBytes || length>MaxBlob){skipped++;continue;}
                estimate+=length;
                if(entries.Count>=MaxEntries || estimate>MaxBytes)return new Result("Cache reuse skipped: source exceeds the workspace limit.");
                entries.Add(new Entry(file,scope.Name,bucket.Name));
            }
        }
        if(entries.Count==0)return new Result("No reusable local pipeline blobs were found.",0,0,skipped);
        if(free()<ReserveBytes+estimate+entries.Count*4096L)
            return new Result("Cache reuse skipped: not enough free disk space to keep both versions.");
        var stage=Path.Combine(managedRoot,".pipeline-seed-"+Guid.NewGuid().ToString("N"));
        bool published=false;int copied=0,attempted=0;long bytes=0;var created=new List<string>();var folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var scopes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var buffer=new byte[65536];string checkedPrefix=null;
        try{
            foreach(var entry in entries){
                cancellation.ThrowIfCancellationRequested();
                if((attempted++ & 2047)==0){
                    if(inUse())return new Result("Cache reuse stopped because another session started.");
                    if(free()<ReserveBytes+estimate-bytes)return new Result("Cache reuse stopped to preserve free disk space.");
                }
                string scopeKey=entry.Namespace+"/"+entry.Prefix;
                if(checkedPrefix!=scopeKey){RejectLinkedPath(Path.Combine(source,entry.Namespace,entry.Prefix));checkedPrefix=scopeKey;}
                if((Attributes(entry.Path)&FileAttributes.ReparsePoint)!=0){skipped++;continue;}
                using(var input=new FileStream(entry.Path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    if(input.Length!=entry.Length || !IsBlob(input)){skipped++;continue;}
                    input.Position=0;
                    string scope=Path.Combine(stage,"pipelines",entry.Namespace);scopes.Add(scope);
                    string prefix=Path.Combine(scope,entry.Prefix);
                    if(folders.Add(prefix)){RejectLinkedPath(prefix);Directory.CreateDirectory(prefix);}
                    string dest=Path.Combine(prefix,entry.Name);
                    using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        created.Add(dest);
                        int count;while((count=input.Read(buffer,0,buffer.Length))>0){cancellation.ThrowIfCancellationRequested();output.Write(buffer,0,count);}
                    }
                }
                copied++;bytes+=entry.Length;
                if(progress!=null && (copied&1023)==0)progress.Report(copied);
            }
            if(copied==0)return new Result("No valid local pipeline blobs were found.",0,0,skipped);
            cancellation.ThrowIfCancellationRequested();
            if(inUse())return new Result("Cache reuse stopped because another session started.");
            RejectLinkedPath(target);
            if(Directory.Exists(target)||File.Exists(target))return new Result("Existing destination cache was left alone.");
            try{Directory.Move(stage,target);}
            catch(IOException){if(Directory.Exists(target)||File.Exists(target))return new Result("Existing destination cache was left alone.");throw;}
            published=true;
            return new Result("Reused "+copied.ToString("N0")+" cached pipelines. "+rule.Family+" will still compile changes.",copied,bytes,skipped);
        }finally{
            if(!published){
                foreach(var file in created)RemoveStageItem(file,false);
                foreach(var folder in folders)RemoveStageItem(folder,true);
                foreach(var scope in scopes)RemoveStageItem(scope,true);
                RemoveStageItem(Path.Combine(stage,"pipelines"),true);
                RemoveStageItem(stage,true);
            }
        }
    }
    static bool IsBlob(Stream input){
        var header=new byte[HeaderBytes];
        int at=0;
        while(at<header.Length){int read=input.Read(header,at,header.Length-at);if(read==0)return false;at+=read;}
        for(int i=0;i<BlobTag.Length;i++)if(header[i]!=BlobTag[i])return false;
        // The runtime validates content BLAKE3 and checks D3D12 acceptance again. The launcher checks framing only.
        return BitConverter.ToUInt64(header,8)==(ulong)(input.Length-HeaderBytes);
    }
    static void RemoveStageItem(string path,bool directory){
        try{
            RejectLinkedPath(path);
            if(directory){if(Directory.Exists(path))Directory.Delete(path,false);}
            else if(File.Exists(path))File.Delete(path);
        }catch(IOException ex){Trace.WriteLine(ex.Message);}
        catch(UnauthorizedAccessException ex){Trace.WriteLine(ex.Message);}
    }
}

sealed partial class Launcher {
    string MaybeReusePipelineCache(string build,ProcessStartInfo info,string gamePath,bool warming){
        if(warming)return null;
        var rule=PipelineCacheMigration.ForBuild(build);
        if(rule==null){
            // Be explicit when this is a known separate-cache upgrade, not on every cold launch.
            if(lastPlay!=null && lastPlay.Build!=build && RuntimeLayout.RequiresOwnCache(build) &&
                RuntimeLayout.RequiresOwnCache(lastPlay.Build) && !Directory.Exists(CacheFor(build)))
                return "This build has no verified cache upgrade path. It may compile on first use.";
            return null;
        }
        string effective=info.EnvironmentVariables["LARP_CACHE_DIR"],configured;
        overrides.TryGetValue("LARP_CACHE_DIR",out configured);
        string inherited=Environment.GetEnvironmentVariable("LARP_CACHE_DIR");
        if(!PipelineCacheMigration.EligiblePath(root,rule,effective,configured,inherited) || !PipelineCacheMigration.Candidate(root,rule))return null;
        string package=HasPackage()?PackageExe:null;
        Func<bool> running=()=>Storage.AnyRuntime() || FindGameSessions(gamePath,package).Count!=0;
        if(running())return null;
        PipelineCacheMigration.Result result=null;string message=null;
        using(var cancel=new CancellationTokenSource())
        using(var sheet=new LauncherWindow{Text="Reusing local pipelines",ClientSize=new Size(445,110),StartPosition=FormStartPosition.CenterParent,
            FormBorderStyle=FormBorderStyle.FixedDialog,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false}){
            var body=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12)};
            var note=new Label{AutoSize=true,MaximumSize=new Size(408,0),Text="Checking cached pipelines. Existing saves and the older cache stay untouched."};
            var stop=Btn("Skip cache reuse");
            Action requestCancel=()=>{cancel.Cancel();stop.Enabled=false;note.Text="Stopping cache reuse; no staged files will be used.";};
            stop.Click+=delegate{requestCancel();};
            body.Controls.Add(note);body.Controls.Add(stop);sheet.Controls.Add(body);
            bool finished=false;
            sheet.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(!finished){e.Cancel=true;requestCancel();}};
            sheet.Shown+=async delegate{
                var progress=new Progress<int>(count=>{if(!sheet.IsDisposed&&!cancel.IsCancellationRequested)note.Text="Copying cached pipelines: "+count.ToString("N0")+" so far.";});
                try{result=await Task.Run(()=>PipelineCacheMigration.Prepare(root,rule,info.FileName,effective,configured,inherited,running,cancel.Token,progress));}
                catch(OperationCanceledException){message="Cache reuse skipped. The older cache was left alone.";}
                catch(Exception ex){message="Cache reuse skipped: "+ex.Message;}
                finally{finished=true;if(!sheet.IsDisposed)sheet.Close();}
            };
            sheet.ShowDialog(this);
        }
        return result==null?message:result.Message;
    }
}
