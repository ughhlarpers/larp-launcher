using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal sealed class LocalGameplayRecord {
    public string Build {get;set;}
    public string EngineSha {get;set;}
    public string Hardware {get;set;}
    public string Mods {get;set;}
    public string Outcome {get;set;}
    public DateTime RecordedUtc {get;set;}
}

static class LocalGameplay {
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    static readonly object Gate=new object();
    internal const string Playable="Playable", Unplayable="Unplayable";

    internal static string HardwareKey(HardwareProfile pc){
        if(pc==null || pc.Adapters.Count==0)return null;
        // Report the host graphics configuration, not an inferred active GPU on hybrid PCs.
        return String.Join(" | ",pc.Adapters.Select(a=>(a.Vendor??"")+"/"+(a.Name??"")+"/"+(a.Driver??"")+" / "+a.MemoryBytes)
            .Distinct().OrderBy(value=>value,StringComparer.OrdinalIgnoreCase))+" / Windows "+pc.Os;
    }

    static bool Valid(LocalGameplayRecord x) {
        return x!=null && Packages.IsVersion(x.Build) && CuratedCatalog.Hash(x.EngineSha)
            && !String.IsNullOrWhiteSpace(x.Hardware) && x.Hardware.Length<=1024 && (x.Mods??"").Length<=512
            && (x.Outcome==Playable || x.Outcome==Unplayable);
    }

    internal static LocalGameplayRecord[] Load(string path){
        if(!File.Exists(path) || new FileInfo(path).Length>524288)return new LocalGameplayRecord[0];
        try{return (Json.Deserialize<LocalGameplayRecord[]>(File.ReadAllText(path))??new LocalGameplayRecord[0]).Where(Valid).ToArray();}
        catch(IOException){return new LocalGameplayRecord[0];}
        catch(UnauthorizedAccessException){return new LocalGameplayRecord[0];}
        catch(ArgumentException){return new LocalGameplayRecord[0];}
        catch(InvalidOperationException){return new LocalGameplayRecord[0];}
    }

    internal static LocalGameplayRecord Find(IEnumerable<LocalGameplayRecord> records,string build,string hash,string hardware){
        if(!CuratedCatalog.Hash(hash) || String.IsNullOrWhiteSpace(hardware))return null;
        return records.Where(r=>r.Build==build && r.EngineSha==hash && r.Hardware==hardware)
            .OrderByDescending(r=>r.RecordedUtc).FirstOrDefault();
    }

    internal static bool Save(string path,LocalGameplayRecord next){
        // Skip / closed dialog never writes a record.
        if(!Valid(next))return false;
        lock(Gate){
            var records=Load(path).Where(r=>r.Build!=next.Build||r.EngineSha!=next.EngineSha||r.Hardware!=next.Hardware||r.Mods!=next.Mods)
                .Concat(new[]{next}).OrderByDescending(r=>r.RecordedUtc).Take(100).ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(temp,Json.Serialize(records));
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        return true;
    }

    internal static string Label(LocalGameplayRecord feedback){
        return feedback==null?null:feedback.Outcome==Playable?"Locally tested, playable":"Locally tested, unplayable";
    }
}

sealed partial class Launcher {
    string GameplayFeedbackPath {get{return Path.Combine(Path.GetDirectoryName(profile),"gameplay-feedback.json");}}
    LocalGameplayRecord[] localGameplay;
    bool reviewingRun;
    LocalGameplayRecord LatestFeedback(string build,string sha){
        if(hardwareRead==null || hardwareRead.Status!=TaskStatus.RanToCompletion)return null;
        if(localGameplay==null)localGameplay=LocalGameplay.Load(GameplayFeedbackPath);
        return LocalGameplay.Find(localGameplay,build,sha,LocalGameplay.HardwareKey(hardwareRead.Result));
    }
    string FeedbackLabel(string build,string sha){return LocalGameplay.Label(LatestFeedback(build,sha));}
    LocalGameplayRecord CaptureFeedback(string build,string file,string mod,string[] addons) {
        try{
            string mods=String.Join(", ",new[]{mod}.Concat(addons??new string[0]).Where(m=>!String.IsNullOrWhiteSpace(m)&&m!="no mod")
                .Select(m=>{var item=StoryMod.Find(m);string installed=m=="Menyoo"?Menyoo.Installed(root,build):item==null?"":item.Installed(root,build);
                    return m+(String.IsNullOrWhiteSpace(installed)?"":" "+installed);}));
            if(mods.Length>512)mods=mods.Substring(0,512);
            string sha=Imports.Hash(file);
            // A replaced or modded executable hash never becomes evidence for the base executable.
            return new LocalGameplayRecord{Build=build,EngineSha=sha,Mods=mods};
        }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
    }
    async Task RefreshLibraryEngineHashes(){
        if(localGameplay==null)localGameplay=LocalGameplay.Load(GameplayFeedbackPath);
        var candidates=version.Items.Cast<string>()
            .Select(id=>new KeyValuePair<string,string>(id,RuntimeLayout.Executable(root,id))).ToArray();
        await LocalHardware();
        var verified=await Task.Run(()=>candidates.Select(x=>{
            string sha=null;
            try{if(File.Exists(x.Value))sha=Imports.Hash(x.Value);}catch(IOException){}catch(UnauthorizedAccessException){}
            return new KeyValuePair<string,string>(x.Key,sha);
        }).ToArray());
        if(IsDisposed || Disposing)return;
        libraryEngineHashes.Clear();
        foreach(var entry in verified)if(entry.Value!=null)libraryEngineHashes[entry.Key]=entry.Value;
        RenderLibraryBuilds();
    }
    async void AskGameplayFeedback(LocalGameplayRecord run){
        if(run==null || IsDisposed || Disposing || reviewingRun || busy || !Visible || Warmup.Active)return;
        reviewingRun=true;
        try{
            run.Hardware=LocalGameplay.HardwareKey(await LocalHardware());
            if(String.IsNullOrWhiteSpace(run.Hardware) || IsDisposed || Disposing || busy || !Visible || Warmup.Active)return;
            if(LatestFeedback(run.Build,run.EngineSha)!=null &&
               LocalGameplay.Load(GameplayFeedbackPath).Any(r=>r.Build==run.Build&&r.EngineSha==run.EngineSha&&r.Hardware==run.Hardware&&r.Mods==run.Mods))return;
            using(var form=new LauncherWindow{Text="How was your gameplay?",Font=Font,BackColor=LauncherStyle.Canvas,
                ForeColor=LauncherStyle.Text,ClientSize=new Size(445,219),StartPosition=FormStartPosition.CenterParent,
                MinimizeBox=false,MaximizeBox=false}){
                var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(14)};
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(new Label{Text=BuildCaption(run.Build),Dock=DockStyle.Fill,AutoSize=true},0,0);
                layout.Controls.Add(new Label{Text=(run.Mods==""?"No enabled mods were recorded.":"Mods: "+run.Mods)+
                    "\nThis only labels the build on this PC. Nothing is sent to PortWatch.",
                    Dock=DockStyle.Fill,AutoSize=true,ForeColor=LauncherStyle.Muted,MaximumSize=new Size(410,0)},0,1);
                var choices=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true};
                var yes=new RadioButton{Text=LocalGameplay.Playable,AutoSize=true,Name="gameplayPlayable"};
                var no=new RadioButton{Text=LocalGameplay.Unplayable,AutoSize=true,Name="gameplayUnplayable"};
                choices.Controls.AddRange(new Control[]{yes,no});layout.Controls.Add(choices,0,2);
                var actions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true};
                var save=Btn("Save on this PC");save.Enabled=false;save.DialogResult=DialogResult.OK;
                var skip=Btn("Not now");skip.DialogResult=DialogResult.Cancel;
                yes.CheckedChanged+=delegate{save.Enabled=yes.Checked||no.Checked;};
                no.CheckedChanged+=delegate{save.Enabled=yes.Checked||no.Checked;};
                actions.Controls.AddRange(new Control[]{save,skip});layout.Controls.Add(actions,0,3);form.Controls.Add(layout);
                form.AcceptButton=save;form.CancelButton=skip;
                if(form.ShowDialog(this)!=DialogResult.OK || (!yes.Checked&&!no.Checked))return;
                run.Outcome=yes.Checked?LocalGameplay.Playable:LocalGameplay.Unplayable;run.RecordedUtc=DateTime.UtcNow;
                if(!LocalGameplay.Save(GameplayFeedbackPath,run))return;
                localGameplay=LocalGameplay.Load(GameplayFeedbackPath);
            }
            await RefreshLibraryEngineHashes();
            if(!IsDisposed)status.Text="Gameplay feedback saved on this PC.";
        }catch(Exception ex){if(!IsDisposed)status.Text="Could not save gameplay feedback: "+ex.Message;}
        finally{reviewingRun=false;}
    }
}