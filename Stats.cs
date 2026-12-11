using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

sealed class PipelineProgress {
    static readonly Regex jobs=new Regex(@"(\d+)\s*/\s*(\d+)\s+pipeline jobs finished",RegexOptions.IgnoreCase);
    static readonly Regex result=new Regex(@"(\d+) records\s*·\s*(\d+) ready or reused\s*·\s*(\d+) skipped or unsupported\s*·\s*(\d+) missing shader records");
    public string Label;
    public int Percent=-1;
    public PipelineProgress(string label){Label=label;}
    public void Read(string line){
        if(String.IsNullOrEmpty(line))return;
        var p=Regex.Match(line.Trim(),@"^(?:PROGRESS\s+(\d+)/(\d+)|programs\s+(\d+)\s+translated of\s+(\d+))\b");
        if(p.Success){
            ulong done,total;int offset=p.Groups[1].Success?1:3;
            if(ulong.TryParse(p.Groups[offset].Value,out done) && ulong.TryParse(p.Groups[offset+1].Value,out total) && total>0){
                Label=Math.Min(done,total)+" / "+total+" shader or pipeline jobs";
                Percent=(int)Math.Min(99,100.0*done/total);
            }
            return;
        }
        var m=jobs.Match(line);
        if(m.Success){
            double done=double.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture), total=double.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture);
            Label=m.Groups[1].Value+" / "+m.Groups[2].Value+" pipeline jobs finished";
            Percent=total>0?(int)Math.Min(100,100*done/total):-1;return;
        }
        m=result.Match(line);
        if(m.Success){Label=m.Groups[2].Value+" ready or reused · "+m.Groups[3].Value+" skipped · "+m.Groups[4].Value+" missing shader records";Percent=100;return;}
        if(line.Contains("no recordings yet")){Label="no recorded pipelines yet";Percent=-2;return;}
        if(line.Contains("creations in earlier runs are queued")){
            var clean=Regex.Replace(line,@"\x1B\[[0-9;]*m","");
            var queued=Regex.Match(clean,@"\bqueued=(\d+)\b");var extra=Regex.Match(clean,@"\bquad_mask_variants=(\d+)\b");
            if(queued.Success)Label=queued.Groups[1].Value+" pipelines queued"+(extra.Success?" · "+extra.Groups[1].Value+" variants queued":"");
        }
        if(Warmup.Ready(line)){
            var count=Regex.Match(Regex.Replace(line,@"\x1B\[[0-9;]*m",""),@"\bmade=(\d+)\b");
            Label=count.Success?"warm-up complete · "+count.Groups[1].Value+" pipelines made in this batch":"warm-up complete · queue drained";
            Percent=100;
        }
    }
}

public sealed class PlayRecord {
    public double LifetimeSeconds,SessionSeconds;
    public int? Low,High;
    public string Started;
    public List<string> Recent = new List<string>();
    public Dictionary<string,BuildRecord> Builds=new Dictionary<string,BuildRecord>();
}
public sealed class BuildRecord {
    public long Samples,FpsSum;
    public int Sessions;
    public double LongestSeconds;
}

static class PlayHistory {
    static readonly Icon badgeSmall=new Icon(typeof(PlayHistory),"larp.ico");
    static readonly Icon badgeLarge=new Icon(badgeSmall,SystemInformation.IconSize);
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")]
    static extern IntPtr SendIconMessage(IntPtr window,uint message,UIntPtr size,IntPtr icon,uint flags,uint milliseconds,out UIntPtr result);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr window,out int owner);
    internal static bool SetOwnedGameBadge(IntPtr window,int expectedOwner,Icon matching){
        int owner;
        if(window==IntPtr.Zero || expectedOwner<=0 || GetWindowThreadProcessId(window,out owner)==0 || owner!=expectedOwner)
            return false;
        UIntPtr result;
        IntPtr small=matching==null?badgeSmall.Handle:matching.Handle;
        IntPtr large=matching==null?badgeLarge.Handle:matching.Handle;
        return SendIconMessage(window,0x0080,UIntPtr.Zero,small,3,100,out result)!=IntPtr.Zero &&
            GetWindowThreadProcessId(window,out owner)!=0 && owner==expectedOwner &&
            SendIconMessage(window,0x0080,new UIntPtr(1),large,3,100,out result)!=IntPtr.Zero;
    }
    internal static bool GameCaption(string text){
        return text=="Americas" || text.StartsWith("Americas | LarpCity v",StringComparison.OrdinalIgnoreCase) || text.StartsWith("Grand Theft Auto VI | LarpCity v",StringComparison.OrdinalIgnoreCase) || text.StartsWith("Americas | larp ",StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("Grand Theft Auto VI | larp ",StringComparison.OrdinalIgnoreCase);
    }
    static readonly object gate=new object();
    static readonly string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profile","play-history.json");
    static readonly JavaScriptSerializer json=new JavaScriptSerializer();
    static readonly Regex fps=new Regex(@"(?<![\w.])(\d+)\s+fps\b",RegexOptions.IgnoreCase);
    static PlayRecord record=Load();
    static bool active;
    static string writeError;
    static PlayRecord Load(){
        try{if(File.Exists(path))return json.Deserialize<PlayRecord>(File.ReadAllText(path))??new PlayRecord();}catch(Exception ex){writeError=ex.Message;}
        return new PlayRecord();
    }
    static void Save(){
        string tmp=path+".tmp";
        try{Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(tmp,json.Serialize(record));
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);writeError=null;}
        catch(Exception ex){writeError=ex.Message;}
    }
    public static void Track(Process proc,string build,Icon matching=null){
        lock(gate){if(active)return;active=true;record.Started=proc.StartTime.ToUniversalTime().ToString("o");record.SessionSeconds=0;record.High=record.Low=null;}
        var clock=Stopwatch.StartNew();
        long readings=0,sum=0;
        try{
            IntPtr badgedWindow=IntPtr.Zero;
            int samples=0;
            while(!proc.WaitForExit(1000)){
                proc.Refresh();
                string caption=proc.MainWindowTitle??"";
                var window=proc.MainWindowHandle;
                if(window!=IntPtr.Zero && window!=badgedWindow && (GameCaption(caption) || caption=="Grand Theft Auto VI") && SetOwnedGameBadge(window,proc.Id,matching))
                    badgedWindow=window;
                var match=fps.Match(caption);int value;
                lock(gate){
                    UpdateTime(clock.Elapsed.TotalSeconds);
                    if(match.Success && int.TryParse(match.Groups[1].Value,out value)){
                        record.High=Math.Max(record.High??value,value);record.Low=Math.Min(record.Low??value,value);
                        readings++;sum+=value;
                    }
                    if(++samples%15==0)Save();
                }
            }
        }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        finally{lock(gate){UpdateTime(clock.Elapsed.TotalSeconds);active=false;
            if(Packages.IsVersion(build)){
                if(record.Builds==null)record.Builds=new Dictionary<string,BuildRecord>();
                BuildRecord stats;if(!record.Builds.TryGetValue(build,out stats))record.Builds[build]=stats=new BuildRecord();
                stats.Sessions++;stats.LongestSeconds=Math.Max(stats.LongestSeconds,record.SessionSeconds);
                stats.Samples+=readings;stats.FpsSum+=sum;
            }
            if(record.Recent==null)record.Recent=new List<string>();
            record.Recent.Insert(0,DateTime.Parse(record.Started,null,DateTimeStyles.RoundtripKind).ToLocalTime().ToString("g")+" · "+Time(record.SessionSeconds)+" · sampled fps low / high "+(record.Low.HasValue?record.Low+" / "+record.High:"—"));
            if(record.Recent.Count>5)record.Recent.RemoveRange(5,record.Recent.Count-5);
            Save();}}
    }
    static void UpdateTime(double seconds){record.LifetimeSeconds+=Math.Max(0,seconds-record.SessionSeconds);record.SessionSeconds=seconds;}
    static string Time(double seconds){var t=TimeSpan.FromSeconds(seconds);return t.TotalHours>=1?(int)t.TotalHours+"h "+t.Minutes+"m":t.Minutes+"m "+t.Seconds+"s";}
    public static string BuildSummary(){lock(gate){
        var builds=record.Builds??new Dictionary<string,BuildRecord>();
        var ranked=builds.Where(k=>k.Value!=null && k.Value.Samples>=60).OrderByDescending(k=>(double)k.Value.FpsSum/k.Value.Samples).ThenBy(k=>k.Key).ToList();
        string best="best average fps  ·  awaiting two builds";
        if(ranked.Count>=2){
            var first=ranked[0];
            double avg=(double)first.Value.FpsSum/first.Value.Samples;
            bool tied=ranked.Count(k=>Math.Round((double)k.Value.FpsSum/k.Value.Samples,1)==Math.Round(avg,1))>1;
            best="best average fps  ·  "+(tied?"tied builds":Launcher.BuildCaption(first.Key))+"  ·  "+avg.ToString("0.0")+" fps";
        }
        var longest=builds.Where(k=>k.Value!=null && k.Value.Sessions>0).OrderByDescending(k=>k.Value.LongestSeconds).FirstOrDefault();
        return best+Environment.NewLine+"longest session  ·  "+(longest.Value==null?"awaiting a completed session":Launcher.BuildCaption(longest.Key)+"  ·  "+Time(longest.Value.LongestSeconds));
    }}
    public static string Recent(){lock(gate){return "Regular Play sessions from this preview, including loading and menus. FPS is sampled once per second from the runtime window title."+((record.Recent==null || record.Recent.Count==0)?"":"\n\nrecent sessions\n"+String.Join("\n",record.Recent));}}
    public static string Summary(){lock(gate){
        return "tracked total  "+Time(record.LifetimeSeconds)+"    ·    "+(active?"session":"last session")+"  "+(record.Started==null?"—":Time(record.SessionSeconds))+
            "    ·    sampled fps low / high  "+(record.Low.HasValue?record.Low+" / "+record.High:"—")+(writeError==null?"":"    ·    history unavailable on disk");
    }}
}

sealed partial class Launcher {
    Icon matchingGameBadge;
    // Snapshotted per launch. Disabling matching preserves the existing default LARP badge.
    internal void SetMatchingGameBadge(Icon icon){
        var previous=matchingGameBadge;
        matchingGameBadge=icon==null?null:(Icon)icon.Clone();
        if(previous!=null)previous.Dispose();
    }

    readonly Label cacheStats=StatLabel(),playStats=StatLabel(),jobStats=StatLabel(),buildStats=StatLabel();
    readonly ProgressBar jobBar=new ProgressBar{Width=500,Height=7,Minimum=0,Maximum=100,Visible=false};
    PipelineProgress prepStats;
    bool preparing,readingCache;
    string previousCache;
    DateTime nextScan;
    static Label StatLabel(){return new Label{AutoSize=true,Anchor=AnchorStyles.Left,ForeColor=Color.Silver,Font=LauncherStyle.Font(9),Margin=new Padding(4,2,4,2)};}
    Control StatsBox(){
        var box=new TableLayoutPanel{ColumnCount=1,AutoSize=true,BackColor=Color.FromArgb(17,18,20),Padding=new Padding(14,10,14,10),Dock=DockStyle.Fill,Margin=new Padding(4,10,4,2)};
        buildStats.MaximumSize=new Size(510,0);
        box.Controls.Add(cacheStats);box.Controls.Add(playStats);box.Controls.Add(buildStats);box.Controls.Add(jobStats);box.Controls.Add(jobBar);
        buildStats.Text=PlayHistory.BuildSummary();Describe(buildStats,"Highest average of once-per-second FPS readings across completed Play sessions. Two builds need 60 readings each. Loading, menus, scenes and settings affect the result. Longest session includes loading and menus.");
        cacheStats.Text="checking shader and pipeline caches…";playStats.Text=PlayHistory.Summary();Describe(playStats,PlayHistory.Recent());
        Describe(cacheStats,"Counts of files on disk across shader and pipeline cache variants. A newer runtime or driver can require recompilation. Refreshes about once a minute.");jobStats.Visible=false;return box;
    }
    static int Entries(string root,int suffix){
        if(!Directory.Exists(root))return 0;
        int count=0;
        foreach(var shard in Directory.EnumerateDirectories(root)){
            if(!Regex.IsMatch(Path.GetFileName(shard),"^[a-fA-F0-9]{2}$"))continue;
            foreach(string file in Directory.EnumerateFiles(shard))if(Path.GetFileName(file).Length==suffix)count++;
        }
        return count;
    }
    static string CacheSummary(string root){
        var pipelines=Path.Combine(root,"pipelines");
        int blobs=Directory.Exists(pipelines)?Directory.EnumerateDirectories(pipelines,"blobs-*").Sum(dir=>Entries(dir,30)):0;
        return "cached shader files  "+Entries(Path.Combine(root,"shaders"),62).ToString("N0")+"    ·    cached pipeline blobs  "+blobs.ToString("N0");
    }
    async void RefreshStats(){
        playStats.Text=PlayHistory.Summary();Describe(playStats,PlayHistory.Recent());
        buildStats.Text=PlayHistory.BuildSummary();
        RenderProgress(preparing?prepStats:Warmup.Progress()??prepStats);
        string cache=Warmup.SessionCache()??CacheFor(version.Text);
        if(readingCache || (cache==previousCache && DateTime.UtcNow<nextScan))return;
        readingCache=true;
        try{string full=Storage.Resolve(cache,File.Exists(game.Text)?Path.GetDirectoryName(Path.GetFullPath(game.Text)):root);
            string result=await Task.Run(()=>CacheSummary(full));if(!IsDisposed)cacheStats.Text=result;
        }catch(Exception){if(!IsDisposed)cacheStats.Text="cache counts unavailable";}
        finally{previousCache=cache;nextScan=DateTime.UtcNow.AddSeconds(60);readingCache=false;}
    }
    void RenderProgress(PipelineProgress p){
        jobStats.Visible=p!=null;jobBar.Visible=p!=null && p.Percent!=-2;
        if(p==null)return;
        jobStats.Text=p.Label;jobBar.Style=p.Percent<0?ProgressBarStyle.Marquee:ProgressBarStyle.Continuous;
        if(p.Percent>=0)jobBar.Value=p.Percent;
    }
}
