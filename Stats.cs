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
}

static class PlayHistory {
    static readonly object gate=new object();
    static readonly string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profile","play-history.json");
    static readonly JavaScriptSerializer json=new JavaScriptSerializer();
    static readonly Regex fps=new Regex(@"\blarp\s+(\d+)\s+fps\b",RegexOptions.IgnoreCase);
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
    public static void Track(Process proc){
        lock(gate){if(active)return;active=true;record.Started=proc.StartTime.ToUniversalTime().ToString("o");record.SessionSeconds=0;record.High=record.Low=null;}
        var clock=Stopwatch.StartNew();
        try{
            int samples=0;
            while(!proc.WaitForExit(1000)){
                proc.Refresh();
                var match=fps.Match(proc.MainWindowTitle??"");int value;
                lock(gate){
                    UpdateTime(clock.Elapsed.TotalSeconds);
                    if(match.Success && int.TryParse(match.Groups[1].Value,out value)){
                        record.High=Math.Max(record.High??value,value);record.Low=Math.Min(record.Low??value,value);
                    }
                    if(++samples%15==0)Save();
                }
            }
        }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        finally{lock(gate){UpdateTime(clock.Elapsed.TotalSeconds);active=false;
            if(record.Recent==null)record.Recent=new List<string>();
            record.Recent.Insert(0,DateTime.Parse(record.Started,null,DateTimeStyles.RoundtripKind).ToLocalTime().ToString("g")+" · "+Time(record.SessionSeconds)+" · sampled fps low / high "+(record.Low.HasValue?record.Low+" / "+record.High:"—"));
            if(record.Recent.Count>5)record.Recent.RemoveRange(5,record.Recent.Count-5);
            Save();}}
    }
    static void UpdateTime(double seconds){record.LifetimeSeconds+=Math.Max(0,seconds-record.SessionSeconds);record.SessionSeconds=seconds;}
    static string Time(double seconds){var t=TimeSpan.FromSeconds(seconds);return t.TotalHours>=1?(int)t.TotalHours+"h "+t.Minutes+"m":t.Minutes+"m "+t.Seconds+"s";}
    public static string Recent(){lock(gate){return "Regular Play sessions from this preview, including loading and menus. FPS is sampled once per second from the runtime window title."+((record.Recent==null || record.Recent.Count==0)?"":"\n\nrecent sessions\n"+String.Join("\n",record.Recent));}}
    public static string Summary(){lock(gate){
        return "tracked total  "+Time(record.LifetimeSeconds)+"    ·    "+(active?"session":"last session")+"  "+(record.Started==null?"—":Time(record.SessionSeconds))+
            "    ·    sampled fps low / high  "+(record.Low.HasValue?record.Low+" / "+record.High:"—")+(writeError==null?"":"    ·    history unavailable on disk");
    }}
}

sealed partial class Launcher {
    readonly Label cacheStats=StatLabel(),playStats=StatLabel(),jobStats=StatLabel();
    readonly ProgressBar jobBar=new ProgressBar{Width=500,Height=7,Minimum=0,Maximum=100,Visible=false};
    PipelineProgress prepStats;
    bool preparing,readingCache;
    string previousCache;
    DateTime nextScan;
    static Label StatLabel(){return new Label{AutoSize=true,Anchor=AnchorStyles.Left,ForeColor=Color.Silver,Font=LauncherStyle.Font(9),Margin=new Padding(4,2,4,2)};}
    Control StatsBox(){
        var box=new TableLayoutPanel{ColumnCount=1,AutoSize=true,BackColor=Color.FromArgb(17,18,20),Padding=new Padding(14,10,14,10),Dock=DockStyle.Fill,Margin=new Padding(4,10,4,2)};
        box.Controls.Add(cacheStats);box.Controls.Add(playStats);box.Controls.Add(jobStats);box.Controls.Add(jobBar);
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
        RenderProgress(preparing?prepStats:Warmup.Progress()??prepStats);
        string cache;if(!overrides.TryGetValue("LARP_CACHE_DIR",out cache))cache=Environment.GetEnvironmentVariable("LARP_CACHE_DIR");
        if(String.IsNullOrWhiteSpace(cache))cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"larp","cache");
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
