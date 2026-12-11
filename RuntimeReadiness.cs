using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

static class RuntimeReadiness {
    internal static bool FirstReviewDue(string marker) {return !File.Exists(marker);}
    internal sealed class Plan {
        internal string Id,Bin,Engine,ExpectedSha,Problem;
        internal string[][] Rows;
        internal readonly List<string[][]> Missing=new List<string[][]>();
        internal bool Ready, Checked;
        internal string Detail;
        public override string ToString(){return Launcher.BuildCaption(Id)+" | "+Detail;}
    }
    internal static Plan[] Inspect(string root){
        return Directory.GetDirectories(root).Select(Path.GetFileName).Where(Packages.IsVersion)
            .Where(id=>File.Exists(RuntimeLayout.Executable(root,id))).OrderBy(id=>id,StringComparer.OrdinalIgnoreCase)
            .Select(id=>InspectBuild(root,id)).ToArray();
    }
    static string[][] BundledCore(CuratedBuild build,string root,string bin,string id){
        var result=new List<string[]>();
        string baseDir=Path.Combine(root,id);
        string prefix=String.Equals(baseDir,bin,StringComparison.OrdinalIgnoreCase)?"":"bin/";
        using(var resource=typeof(RuntimeReadiness).Assembly.GetManifestResourceStream("RuntimeFiles.gz"))
        using(var gzip=new System.IO.Compression.GZipStream(resource,System.IO.Compression.CompressionMode.Decompress))
        using(var reader=new StreamReader(gzip)){
            string line;
            while((line=reader.ReadLine())!=null){
                var v=line.Split('\t');
                if(v.Length!=4 || v[0]!=build.ReceiptKey || !v[1].StartsWith(prefix,StringComparison.OrdinalIgnoreCase))continue;
                string path=v[1].Substring(prefix.Length).ToLowerInvariant();
                if(path=="d3d12/d3d12core.dll" || path=="d3d12-nv/d3d12core.dll" || path=="sdl3.dll" ||
                   path=="msvcp140.dll" || path=="vcruntime140.dll" || path=="vcruntime140_1.dll")
                    result.Add(new[]{"bundled","Bundled core runtimes","","","",v[1].Substring(prefix.Length),v[3]});
            }
        }
        return result.Any(v=>v[5].EndsWith("/D3D12Core.dll",StringComparison.OrdinalIgnoreCase))?result.ToArray():new string[0][];
    }
    internal static Plan InspectBuild(string root,string id){
        var plan=new Plan{Id=id};
        try{
            if(!Packages.IsVersion(id))throw new IOException("Unsupported build name.");
            plan.Engine=RuntimeLayout.Executable(root,id);
            plan.Bin=Path.GetDirectoryName(plan.Engine);
            var curated=CuratedCatalog.InstalledBuild(id);
            if(VodkaSetup.Supported(id)){
                plan.ExpectedSha=VodkaSetup.EngineFor(id);
                plan.Rows=VodkaSetup.ReadManifest().Where(r=>r[0]=="D3D12" || r[0]=="SDL3").ToArray();
            }else if(curated!=null){
                plan.ExpectedSha=curated.BinSha;
                plan.Rows=CuratedCatalog.Libraries(curated).Select(r=>new[]{
                    r[1],r[1],r[2],r[4],r[5],r[6],r[8]
                }).ToArray();
            }
            bool bundled=curated!=null && plan.Rows!=null && plan.Rows.Length==0;
            if(bundled)plan.Rows=BundledCore(curated,root,plan.Bin,id);
            if(plan.Rows==null || plan.Rows.Length==0){plan.Detail="No verified repair recipe; left alone";return plan;}
            if(!VodkaSetup.MatchesEngine(plan.Bin,Path.GetFileName(plan.Engine),plan.ExpectedSha)){
                plan.Detail="Different engine; left alone";return plan;
            }
            plan.Checked=true;
            int conflicts=0, absent=0;
            foreach(var g in Groups(plan.Rows)){
                string status=VodkaSetup.Status(plan.Bin,g);
                if(status=="Missing"){if(bundled)absent++;else plan.Missing.Add(g);}
                else if(status!="Verified")conflicts++;
            }
            plan.Ready=plan.Missing.Count==0 && conflicts==0 && absent==0;
            plan.Detail=plan.Missing.Count>0?plan.Missing.Count+" component(s) can be repaired":"Pinned core files verified";
            if(absent>0)plan.Detail="Bundled runtime files missing; use the original package";
            if(conflicts>0)
                plan.Detail=(plan.Missing.Count>0?plan.Detail+"; ":"")+conflicts+" component(s) contain different files; left alone";
        }catch(Exception ex){plan.Problem=ex.Message;plan.Detail="Could not check; left alone";plan.Missing.Clear();}
        return plan;
    }
    internal static IEnumerable<string[][]> Groups(string[][] rows){
        return rows.GroupBy(r=>r[0],StringComparer.OrdinalIgnoreCase).Select(g=>g.ToArray());
    }
    internal static bool RepairForPlay(string root,string id){
        var p=InspectBuild(root,id);
        if(!p.Checked)return false;
        string[] reusable=VodkaSetup.ReusableBins(root,id);
        foreach(var rows in p.Missing)VodkaSetup.InstallPinnedComponent(p.Bin,Path.GetFileName(p.Engine),p.ExpectedSha,rows,reusable);
        var result=InspectBuild(root,id);
        if(!result.Ready)throw new IOException(result.Detail);
        return true;
    }
    internal static string[] Repair(string root,string id){
        var p=InspectBuild(root,id);var results=new List<string>();
        if(p.Problem!=null)return new[]{Launcher.BuildCaption(id)+": "+p.Problem};
        foreach(var rows in p.Missing){
            try{
                VodkaSetup.InstallPinnedComponent(p.Bin,Path.GetFileName(p.Engine),p.ExpectedSha,rows);
                results.Add(Launcher.BuildCaption(id)+": "+rows[0][1]+" verified");
            }catch(Exception ex){results.Add(Launcher.BuildCaption(id)+": "+ex.Message);}
        }
        if(results.Count==0)results.Add(p.ToString());
        return results.ToArray();
    }
}

sealed partial class Launcher {
    FlowLayoutPanel firstSetupBar;
    string ReadinessMarker {get{return Path.Combine(Path.GetDirectoryName(profile),"runtime-setup-v1.seen");}}
    void RememberSetupReview(){
        if(firstSetupBar!=null)firstSetupBar.Visible=false;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(ReadinessMarker));
            using(File.Open(ReadinessMarker,FileMode.OpenOrCreate,FileAccess.Write,FileShare.Read)){}
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void AddFirstRunSetup(FlowLayoutPanel parent){
        firstSetupBar=new FlowLayoutPanel{Name="firstRuntimeSetup",AutoSize=true,WrapContents=false,Margin=new Padding(0,8,0,0)};
        var review=Btn("Check game setup");review.Name="firstRuntimeReview";
        var later=Btn("Not now");later.Name="skipRuntimeReview";
        review.Click+=delegate{if(!busy){if(version.Items.Count==0)ShowGuidedSetup();else ShowRuntimeReadiness();}};
        later.Click+=delegate{RememberSetupReview();};
        firstSetupBar.Controls.AddRange(new Control[]{review,later});parent.Controls.Add(firstSetupBar);
        firstSetupBar.Visible=RuntimeReadiness.FirstReviewDue(ReadinessMarker);
        homeTab.EnabledChanged+=delegate{firstSetupBar.Enabled=homeTab.Enabled;};
    }
    void ShowRuntimeReadiness(){
        if(busy)return;
        if(version.Items.Count==0){ShowGuidedSetup();return;}
        bool advanced=false;
        string advancedBuild=null;
        busy=true;EnabledState();
        try{
            using(var d=new Form{Text="Check game setup",ClientSize=new Size(720,390),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false}){
                var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(12)};
                grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var help=new Label{Dock=DockStyle.Fill,AutoSize=true,Text="Checks installed builds. Apply only adds missing files from each build’s verified recipe.\nExisting DLLs, mods, presets, and Windows settings are not changed."};
                var list=new ListView{Dock=DockStyle.Fill,View=View.Details,CheckBoxes=true,FullRowSelect=true,HeaderStyle=ColumnHeaderStyle.Nonclickable,Name="buildReadinessList"};
                list.Columns.Add("Build",190);list.Columns.Add("Required runtimes",475);
                var statusLine=new TextBox{Dock=DockStyle.Fill,Height=55,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical};
                var apply=new Button{AutoSize=true,Text="Apply selected fixes",Name="repairSelectedRuntimes"};
                var runtimes=new Button{AutoSize=true,Text="VODKA graphics runtimes",Name="reviewOptionalVodkaRuntimes"};
                var cancel=new Button{AutoSize=true,Text="Done"};
                var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};buttons.Controls.AddRange(new Control[]{apply,runtimes,cancel});
                grid.Controls.Add(help,0,0);grid.Controls.Add(list,0,1);grid.Controls.Add(statusLine,0,2);grid.Controls.Add(buttons,0,3);d.Controls.Add(grid);
                bool working=false;
                Action syncAction=()=>{
                    bool actionable=list.CheckedItems.Cast<ListViewItem>().Any(i=>((RuntimeReadiness.Plan)i.Tag).Missing.Count>0);
                    bool allReady=list.Items.Count>0 && list.Items.Cast<ListViewItem>().All(i=>((RuntimeReadiness.Plan)i.Tag).Ready);
                    bool selectedReady=list.SelectedItems.Cast<ListViewItem>().Any(i=>((RuntimeReadiness.Plan)i.Tag).Ready);
                    apply.Enabled=!working && actionable;
                    apply.Text=working?"Checking runtimes…":actionable?"Apply selected fixes":(allReady || selectedReady)?"Runtimes ready":"No fixes selected";
                };
                list.SelectedIndexChanged+=delegate{syncAction();};
                list.ItemCheck+=delegate(object sender,ItemCheckEventArgs args){
                    var p=(RuntimeReadiness.Plan)list.Items[args.Index].Tag;
                    if(p.Missing.Count==0)args.NewValue=CheckState.Unchecked;
                    if(d.IsHandleCreated && !d.IsDisposed)d.BeginInvoke(syncAction);
                };
                Func<Task> refresh=async ()=>{
                    var plans=await Task.Run(()=>RuntimeReadiness.Inspect(root));
                    list.BeginUpdate();
                    try{
                        list.Items.Clear();
                        foreach(var plan in plans){
                            var item=new ListViewItem(BuildCaption(plan.Id)){Tag=plan};
                            item.SubItems.Add(plan.Ready?"✓ Runtimes ready":plan.Detail);
                            if(plan.Ready)item.ForeColor=Color.FromArgb(30,115,61);
                            list.Items.Add(item);item.Checked=plan.Missing.Count!=0;
                        }
                    }finally{list.EndUpdate();}
                    runtimes.Visible=plans.Any(p=>VodkaSetup.Supported(p.Id));
                };
                Func<Func<Task>,Task> execute=async action=>{
                    if(working)return;
                    working=true;runtimes.Enabled=cancel.Enabled=list.Enabled=false;syncAction();
                    try{await action();}catch(Exception ex){statusLine.Text=ex.Message;}
                    finally{working=false;runtimes.Enabled=cancel.Enabled=list.Enabled=true;syncAction();}
                };
                d.Shown+=async delegate{await execute(refresh);};
                d.FormClosing+=delegate(object sender,FormClosingEventArgs e){e.Cancel=working;};
                cancel.Click+=delegate{d.Close();};
                runtimes.Click+=delegate{advanced=true;var chosen=list.SelectedItems.Cast<ListViewItem>().Select(i=>(RuntimeReadiness.Plan)i.Tag).FirstOrDefault();
                    advancedBuild=chosen==null?null:chosen.Id;d.Close();};
                apply.Click+=async delegate{
                    var chosen=list.CheckedItems.Cast<ListViewItem>().Select(i=>(RuntimeReadiness.Plan)i.Tag).Where(p=>p.Missing.Count>0).Select(p=>p.Id).ToArray();
                    if(chosen.Length==0){statusLine.Text="No matching missing core files selected.";return;}
                    if(MessageBox.Show(d,"Download and verify missing files for "+String.Join(", ",chosen.Select(BuildCaption))+"? Other installs and Windows settings will stay as they are.",
                        "Confirm runtime repairs",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    await execute(async ()=>{
                        if(Storage.AnyRuntime() || FindGameSessions(game.Text,HasPackage()?PackageExe:null).Count!=0)
                            throw new IOException("Close the game before repairing runtime files.");
                        var results=new List<string>();
                        foreach(string id in chosen){
                            statusLine.Text="Checking and fixing "+BuildCaption(id)+".";
                            results.AddRange(await Task.Run(()=>RuntimeReadiness.Repair(root,id)));
                        }
                        await refresh();statusLine.Lines=results.ToArray();
                    });
                };
                d.ShowDialog(this);
            }
            RememberSetupReview();
        }finally{busy=false;EnabledState();}
        if(advanced && !IsDisposed)ShowVodkaSetup(advancedBuild);
    }
}
