using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class Launcher {
    const int PublisherUpdatesPage=3;
    sealed class PublisherRow {
        internal CuratedBuild Latest;
        internal CuratedBuild Installed;
        internal CuratedBuild[] Reviewed;
        internal Version InstalledPublisherVersion;
        internal RuntimeFeedResult Result;
        internal bool LatestCheckFailed, PublisherInstalled;
        internal string Failure;
        internal bool ReviewedUpgrade {get{return (Installed!=null || InstalledPublisherVersion!=null) && Installed!=Latest &&
            (InstalledPublisherVersion==null || Latest.ReleaseVersion>InstalledPublisherVersion) && (Result==null || !Result.ReviewedAssetChanged);}}
        internal bool LatestPublisherIsNewer {get{return InstalledPublisherVersion==null || (Result!=null && Result.PublisherAsset!=null &&
            RuntimeFeed.PublisherVersion(Latest,Result.PublisherRelease,Result.PublisherAsset)>InstalledPublisherVersion);}}
        internal bool OffersPublisherBuild {get{return !LatestCheckFailed && Result!=null && Result.PublisherAsset!=null && !PublisherInstalled && LatestPublisherIsNewer;}}
        internal bool HasInstall {get{return OffersPublisherBuild || ReviewedUpgrade;}}
        internal bool HasNews {get{return HasInstall || Result!=null &&
            ((Result.State==RuntimeFeedState.NewVersion && !PublisherInstalled) || Result.State==RuntimeFeedState.Replaced || Result.ReviewedAssetChanged);}}
        internal string Status {
            get {
                string text=Result==null?(LatestCheckFailed?"Check failed":"Awaiting check"):Result.State==RuntimeFeedState.NewVersion?
                    (PublisherInstalled?"Installed · publisher build ":OffersPublisherBuild?"Available to try · ":"Publisher release · details only ")+Result.VersionLabel:
                    Result.State==RuntimeFeedState.Replaced?"Publisher replaced the download":
                    Result.State==RuntimeFeedState.Unavailable?"Reviewed download unconfirmed":"Matches reviewed release";
                if(ReviewedUpgrade)text=(Result==null || Result.State==RuntimeFeedState.Current)?"Ready to update to "+Latest.DisplayTag:text+" · reviewed update available";
                return LatestCheckFailed && Result!=null?text+" (last known)":text;
            }
        }
    }

    sealed class LibraryBuildRow {
        internal CuratedBuild Family, Reviewed;
        internal Release Publisher;
        internal Asset Asset;
        internal string Id, Name, Tag, Gpu, Evidence, ExpectedEngine, LocalDetails;
        internal bool Installed, Latest, Update, OnlineOnly, Withdrawn;
        internal bool CanInstall {get{return !Installed && !Withdrawn && (Reviewed!=null || Publisher!=null);}}
        internal string State {get{return Installed?(Update?"Update available":"Installed"):OnlineOnly?"Details only":Withdrawn?"Changed upstream":Latest?"Latest available":"Not installed";}}
    }
    readonly Dictionary<string,string> libraryEngineHashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    readonly TextBox buildFilter=new TextBox{Dock=DockStyle.Fill,Name="buildFilter",AccessibleName="Filter builds",BackColor=LauncherStyle.Field,ForeColor=LauncherStyle.Text};
    string buildRowsFingerprint;
    readonly Button publisherUse=Btn("Use on Home"),publisherOptions=Btn("Build options");
    readonly Button publisherNotice=Btn("Build updates available");
    readonly Button publisherInstall=Btn("Install update"),publisherRefresh=Btn("Refresh publishers"),publisherNotes=Btn("Release notes");
    readonly Label publisherSummary=new Label{AutoSize=true,Dock=DockStyle.Fill,ForeColor=LauncherStyle.Muted};
    readonly Label publisherDetail=new Label{AutoSize=true,Dock=DockStyle.Fill};
    readonly DataGridView publisherTable=new DataGridView();
    PublisherRow[] publisherRows;
    bool publisherPlaying=true;
    int publishersWithNews,publishersWithInstalls;
    DateTime nextPublisherCheck=DateTime.MinValue,lastPublisherCheck=DateTime.MinValue;
    CancellationTokenSource publisherCheck;

    internal static void LibraryTable(DataGridView table,string name){
        table.Name=name;table.Dock=DockStyle.Fill;table.Margin=Padding.Empty;table.ReadOnly=true;
        table.AllowUserToAddRows=false;table.AllowUserToDeleteRows=false;table.AllowUserToResizeRows=false;
        table.AllowUserToResizeColumns=false;table.RowHeadersVisible=false;
        table.MultiSelect=false;table.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
        table.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;table.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells;
        table.DefaultCellStyle.WrapMode=DataGridViewTriState.True;table.BackgroundColor=LauncherStyle.Canvas;
        table.BorderStyle=BorderStyle.None;table.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
        table.GridColor=LauncherStyle.Edge;table.EnableHeadersVisualStyles=false;
        table.ColumnHeadersDefaultCellStyle.BackColor=LauncherStyle.Surface;table.ColumnHeadersDefaultCellStyle.ForeColor=LauncherStyle.Text;
        table.DefaultCellStyle.BackColor=LauncherStyle.Canvas;table.DefaultCellStyle.ForeColor=LauncherStyle.Text;
        table.DefaultCellStyle.SelectionBackColor=LauncherStyle.Surface;table.DefaultCellStyle.SelectionForeColor=LauncherStyle.Text;
    }
    internal static void LibraryStatus(DataGridViewCell cell,bool installed,bool attention){
        cell.Style.ForeColor=attention?Color.FromArgb(245,196,104):installed?Color.FromArgb(123,215,163):LauncherStyle.Muted;
        cell.Style.SelectionForeColor=cell.Style.ForeColor;
    }

    Control CreatePublisherUpdatesPage(){
        var page=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(6,8,6,6),ColumnCount=1,RowCount=5,Margin=Padding.Empty};
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.Percent,100));page.RowStyles.Add(new RowStyle(SizeType.AutoSize));page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        publisherSummary.Name="publisherSummary";publisherSummary.Margin=new Padding(0,0,0,8);
        LibraryTable(publisherTable,"publisherUpdates");
        publisherTable.AccessibleName="Builds, installation state and gameplay evidence";
        foreach(var c in new[]{"Build","Version","GPU","Status","Gameplay"})publisherTable.Columns.Add(c,c);
        var weights=new[]{26,13,12,22,27};
        for(int i=0;i<weights.Length;i++){publisherTable.Columns[i].FillWeight=weights[i];publisherTable.Columns[i].SortMode=DataGridViewColumnSortMode.NotSortable;}
        publisherDetail.Name="publisherDetail";publisherDetail.Margin=new Padding(0,8,0,6);
        page.Resize+=delegate{
            int width=Math.Max(1,page.ClientSize.Width-page.Padding.Horizontal);
            publisherDetail.MaximumSize=new Size(width,0);publisherSummary.MaximumSize=new Size(width,0);
        };
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true,Margin=Padding.Empty};
        var search=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=2,Margin=new Padding(0,0,0,8)};
        search.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        search.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        search.Controls.Add(new Label{Text="Filter",AutoSize=true,Anchor=AnchorStyles.Left,ForeColor=LauncherStyle.Muted},0,0);
        search.Controls.Add(buildFilter,1,0);
        buildFilter.TextChanged+=delegate{RenderLibraryBuilds();};
        publisherRefresh.Name="refreshPublishers";publisherNotes.Name="openPublisherReleases";publisherUse.Name="libraryUseBuild";publisherOptions.Name="libraryBuildOptions";
        Describe(publisherRefresh,"Check publishers for new releases. Verified catalog entries remain available offline.");
        publisherInstall.Name="installPublisherUpdate";
        publisherInstall.Click+=async delegate{await InstallPublisherUpdate();};
        publisherOptions.Click+=delegate{if(!busy)buildSection(InstalledPage);};
        publisherUse.Click+=delegate{UseLibraryBuild();};
        vodkaRuntimes.Click+=delegate{var selected=SelectedBuildRow();if(selected!=null)ShowVodkaSetup(selected.Id);};
        var cleanup=Btn("Clean up old builds");cleanup.Name="libraryCleanUpBuilds";
        Describe(cleanup,"Review old build files and decide whether to keep their compiled pipelines.");
        cleanup.Click+=delegate{
            if(busy)return;
            var selected=SelectedBuildRow();
            ShowBuildCleanupDialog(this,selected!=null&&selected.Installed?selected.Id:null);
        };
        actions.Controls.AddRange(new Control[]{publisherInstall,publisherUse,cleanup,publisherNotes,publisherRefresh,vodkaRuntimes,publisherOptions});
        page.Controls.Add(publisherSummary,0,0);page.Controls.Add(search,0,1);page.Controls.Add(publisherTable,0,2);
        page.Controls.Add(publisherDetail,0,3);page.Controls.Add(actions,0,4);
        publisherRows=CuratedCatalog.ReviewedBuilds.GroupBy(b=>new{b.Source,b.Gpu}).Select(group=>{
            var reviewed=group.OrderByDescending(b=>b.ReleaseVersion).ToArray();
            return new PublisherRow{Latest=reviewed[0],Reviewed=reviewed};
        }).ToArray();
        publisherTable.CurrentCellChanged+=delegate{ShowPublisherDetail();};
        publisherRefresh.Click+=delegate{RequestPublisherRefresh();};
        publisherNotes.Click+=delegate{OpenPublisherRelease();};
        page.VisibleChanged+=async delegate{
            if(!page.Visible || IsDisposed)return;
            try{await RefreshLibraryEngineHashes();}catch(Exception ex){Debug.WriteLine(ex.Message);}
        };
        FormClosed+=delegate{if(publisherCheck!=null)publisherCheck.Cancel();};
        RefreshPublisherUpdatesView();return page;
    }

    LibraryBuildRow SelectedBuildRow(){
        return publisherTable.CurrentRow==null?null:publisherTable.CurrentRow.Tag as LibraryBuildRow;
    }
    IEnumerable<LibraryBuildRow> LibraryBuildRows(){
        var installed=new HashSet<string>(version.Items.Cast<string>(),StringComparer.OrdinalIgnoreCase);
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var group in publisherRows){
            var downloaded=group.Latest.Source.Id=="vodka"?VodkaSetup.PinnedPublisherUpgrade():null;
            var result=group.Result;
            Version newest=group.Latest.ReleaseVersion;
            if(downloaded!=null)newest=Version.Parse(downloaded.tag_name.Substring(1));
            var live=result==null?null:RuntimeFeed.PublisherVersion(group.Latest,result.PublisherRelease,result.PublisherAsset);
            if(live!=null && live>newest)newest=live;
            var newestReviewed=group.Reviewed.FirstOrDefault(b=>b.ReleaseVersion==newest);
            string newestId=newestReviewed==null?null:newestReviewed.Release().Folder;
            if(live==newest)newestId=PublisherRuntimeInstall.Folder(group.Latest,result.PublisherRelease,result.PublisherAsset);
            if(downloaded!=null && newest==Version.Parse(downloaded.tag_name.Substring(1)))newestId=VodkaSetup.NewBuild;
            bool haveNewest=newestId!=null&&installed.Contains(newestId);
            foreach(var build in group.Reviewed){
                var release=build.Release();string id=release.Folder;
                if(!seen.Add(id))continue;
                bool isLatest=build.ReleaseVersion==newest;
                bool have=installed.Contains(id);
                bool changed=PublisherPackageUnavailable(release);
                yield return new LibraryBuildRow{Id=id,Name=build.Source.Label,Gpu=build.Gpu,Tag=build.DisplayTag,Family=group.Latest,Reviewed=build,
                    ExpectedEngine=build.BinSha, Evidence=CuratedCatalog.GameplayTested(build)?"Confirmed, tested":"Install checked, untested",Latest=isLatest,
                    Update=have&&!isLatest&&!haveNewest,Installed=have,Withdrawn=changed};
            }
            if(downloaded!=null){
                // This independently pinned package remains selectable if GitHub API checks are rate-limited.
                string id=PublisherRuntimeInstall.Folder(group.Latest,downloaded,downloaded.assets[0]);
                if(seen.Add(id))yield return new LibraryBuildRow{Id=id,Name=group.Latest.Source.Label,Gpu=group.Latest.Gpu,Tag=downloaded.tag_name,
                    Family=group.Latest,Publisher=downloaded,Asset=downloaded.assets[0],ExpectedEngine=VodkaSetup.EngineFor(id),
                    Evidence="Untested",Latest=newest==Version.Parse(downloaded.tag_name.Substring(1)),Installed=installed.Contains(id)};
            }
            if(live!=null){
                string id=PublisherRuntimeInstall.Folder(group.Latest,result.PublisherRelease,result.PublisherAsset);
                if(seen.Add(id))yield return new LibraryBuildRow{Id=id,Name=group.Latest.Source.Label,Gpu=group.Latest.Gpu,Tag=result.VersionLabel,
                    Family=group.Latest,Publisher=result.PublisherRelease,Asset=result.PublisherAsset,Evidence="Publisher, untested",Latest=live==newest,
                    Installed=installed.Contains(id),Withdrawn=group.LatestCheckFailed && !installed.Contains(id)};
            }else if(result!=null && result.State==RuntimeFeedState.NewVersion && result.PublisherAsset==null){
                string id="news:"+group.Latest.Source.Id+":"+group.Latest.Gpu;
                if(seen.Add(id))yield return new LibraryBuildRow{Id=id,Name=group.Latest.Source.Label,Gpu=group.Latest.Gpu,Tag=result.VersionLabel,
                    Family=group.Latest,Evidence="Untested",Latest=true,OnlineOnly=true};
            }
        }
        foreach(string id in installed.Where(id=>!seen.Contains(id))){
            var group=publisherRows.FirstOrDefault(g=>PublisherRuntimeInstall.InstalledVersion(root,id,g.Latest)!=null);
            string pinned=VodkaSetup.EngineFor(id);
            string family=group==null?BuildCaption(id):group.Latest.Source.Label;
            string tag=group==null?"Local":"v"+PublisherRuntimeInstall.InstalledVersion(root,id,group.Latest);
            yield return new LibraryBuildRow{Id=id,Name=family,Gpu=group==null?"—":group.Latest.Gpu,Tag=tag,Family=group==null?null:group.Latest,
                ExpectedEngine=pinned,Evidence="Untested",Installed=true,Update=id==VodkaSetup.Build&&installed.Contains(VodkaSetup.NewBuild)==false};
        }
    }

    void RenderLibraryBuilds(){
        if(publisherRows==null || IsDisposed || Disposing)return;
        string current=SelectedBuildRow()==null?null:SelectedBuildRow().Id;
        string filter=(buildFilter.Text??"").Trim();
        var rows=LibraryBuildRows().Where(r=>filter.Length==0 ||
            (r.Name+" "+r.Tag+" "+r.Gpu+" "+r.State).IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0)
            .OrderByDescending(r=>r.Installed).ThenByDescending(r=>r.Latest).ThenBy(r=>r.Name).ThenByDescending(r=>r.Tag).ToArray();
        foreach(var row in rows){
            string sha;
            if(row.Installed && libraryEngineHashes.TryGetValue(row.Id,out sha))
            {
                var feedback=LatestFeedback(row.Id,sha);
                if(feedback!=null){
                    row.Evidence=LocalGameplay.Label(feedback);
                    row.LocalDetails="Local report: "+feedback.RecordedUtc.ToLocalTime().ToString("d")+
                        (String.IsNullOrWhiteSpace(feedback.Mods)?", no mods recorded.":", mods: "+feedback.Mods+".");
                }
                else if(row.ExpectedEngine!=null && sha!=row.ExpectedEngine)row.Evidence="Local files differ, untested";
            }
        }
        string fingerprint=String.Join("|",rows.Select(r=>r.Id+";"+r.State+";"+r.Evidence+";"+r.LocalDetails+";"+(r.Asset==null?"":r.Asset.digest)));
        if(fingerprint!=buildRowsFingerprint){
            buildRowsFingerprint=fingerprint;
            publisherTable.SuspendLayout();
            try{
                publisherTable.Rows.Clear();
                foreach(var row in rows){
                    int index=publisherTable.Rows.Add(row.Name,row.Tag,row.Gpu.ToUpperInvariant(),row.State,row.Evidence);
                    var entry=publisherTable.Rows[index];entry.Tag=row;
                    LibraryStatus(entry.Cells[3],row.Installed,row.Update||row.Withdrawn||(row.CanInstall&&row.Latest));
                    LibraryStatus(entry.Cells[4],row.Evidence=="Confirmed, tested"||row.Evidence=="Locally tested, playable",
                        row.Evidence=="Locally tested, unplayable"||row.Evidence=="Local files differ, untested");
                    if(row.Id==current)publisherTable.CurrentCell=entry.Cells[0];
                }
            }finally{publisherTable.ResumeLayout();}
        }
        ShowPublisherDetail();
    }
    void ShowPublisherDetail(){
        var row=SelectedBuildRow();
        publisherUse.Visible=row!=null&&row.Installed;
        publisherUse.Enabled=publisherUse.Visible&&!busy&&!publisherPlaying;
        publisherNotes.Enabled=row!=null&&row.Family!=null;
        vodkaRuntimes.Visible=row!=null&&row.Installed&&VodkaSetup.Supported(row.Id);
        vodkaRuntimes.Enabled=vodkaRuntimes.Visible&&!busy&&!publisherPlaying;
        publisherInstall.Visible=row!=null&&row.CanInstall;
        var pc=hardwareRead!=null&&hardwareRead.Status==TaskStatus.RanToCompletion?hardwareRead.Result:null;
        bool supports=row!=null&&row.Family!=null&&(pc==null||(pc.WindowsX64&&pc.Adapters.Any((row.Reviewed??row.Family).Supports)));
        publisherInstall.Enabled=publisherInstall.Visible&&!busy&&!publisherPlaying&&supports;
        publisherInstall.Text=row!=null&&row.Latest&&version.Items.Cast<string>().Any(id=>id!=row.Id&&
            ((row.Family!=null&&PublisherRuntimeInstall.InstalledVersion(root,id,row.Family)!=null)||
            (row.Family!=null&&CuratedCatalog.InstalledBuild(id)!=null&&CuratedCatalog.InstalledBuild(id).Source==row.Family.Source)))?"Install update":"Install";
        if(row==null){publisherDetail.Text="Choose a build to see its details.";return;}
        string label=row.Name+" "+row.Tag+". "+row.Evidence+". ";
        if(row.Installed)label+="Use on Home selects this build for your next launch. Saved presets stay unchanged.";
        else if(row.OnlineOnly)label+="No verified matching Windows package from the publisher.";
        else if(!supports)label+="This package does not match the detected GPU.";
        else if(row.Withdrawn)label+="The release cannot be verified right now. Existing installs are untouched.";
        else if(row.Asset!=null)label+=String.Format("{0:0.0} MiB package. Installed builds stay available.",row.Asset.size/1048576.0);
        else if(row.Reviewed!=null)label+=String.Format("{0:0.0} MiB package. Installed builds stay available.",row.Reviewed.Bytes/1048576.0);
        publisherDetail.Text=label+(row.LocalDetails==null?"":" "+row.LocalDetails);
    }
    void UseLibraryBuild(){
        var row=SelectedBuildRow();if(row==null||!row.Installed||busy||publisherPlaying)return;
        try{
            latestInstalled.Checked=false;Versions(row.Id);SaveProfile();
            homeLibraryBuild=row.Id;RefreshHomePresets(0);Page(home);
            status.Text="Selected "+BuildCaption(row.Id)+". Press Play to launch it.";
        }catch(Exception ex){status.Text=ex.Message;}
    }
    async Task InstallPublisherUpdate(){
        var row=SelectedBuildRow();if(row==null||!row.CanInstall||publisherPlaying||busy)return;
        busy=true;EnabledState();ShowPublisherDetail();
        try{
            var pc=await LocalHardware();
            if(!pc.WindowsX64||!pc.Adapters.Any((row.Reviewed??row.Family).Supports))
                throw new IOException("This package does not support your graphics card or operating system.");
            if(FindGameSessions(game.Text,HasPackage()?PackageExe:null).Count!=0)throw new IOException("Close the game to install a build.");
            string question="Install "+row.Name+" "+row.Tag+" alongside your current build?\n\n"+
                "Gameplay: "+row.Evidence+".\nPublisher: "+row.Family.Source.Repository+".\nYour presets and saves stay where they are.";
            if(MessageBox.Show(this,question,"Install build",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
            status.Text="Downloading and verifying "+row.Name+" "+row.Tag+".";
            string installed=row.Id;
            if(row.Publisher!=null)
                installed=await Task.Run(()=>PublisherRuntimeInstall.Install(root,row.Family,row.Publisher,row.Asset));
            else {
                var release=row.Reviewed.Release();CuratedCatalog.ConfirmLibraryChoice(release,pc);
                if(PublisherPackageUnavailable(release))throw new IOException("The reviewed package changed at the publisher.");
                await Task.Run(()=>InstallBuild(release));
            }
            Versions(version.Text);
            status.Text="Installed "+BuildCaption(installed)+". Select Use on Home or choose it in a preset."+await MaybeRecycleOlderBuildsAsync(installed);
        }catch(Exception ex){status.Text=ex.Message;}
        finally{busy=false;EnabledState();RefreshPublisherUpdatesView();}
    }
    void OpenPublisherRelease(){
        var row=SelectedBuildRow();if(row==null||row.Family==null)return;
        string url=row.Family.Source.Repository+"/releases";
        if(row.Reviewed!=null)url=row.Reviewed.Release().PageUrl;
        else if(row.Publisher!=null)url+="/tag/"+Uri.EscapeDataString(row.Publisher.tag_name);
        try{Process.Start(url);}catch(System.ComponentModel.Win32Exception ex){status.Text=ex.Message;}
    }
    internal bool PublisherPackageUnavailable(Release release){
        if(publisherRows==null || release==null || release.assets==null || release.assets.Length!=1)return false;
        return publisherRows.Any(row=>row.Result!=null && row.Result.ReviewedAssetChanged &&
            row.Latest.Source==release.source && row.Latest.Release().Folder==release.Folder && row.Latest.Name==release.assets[0].name);
    }
    void FindInstalledPublisherBuilds(){
        if(publisherRows==null)return;
        var ids=version.Items.Cast<string>().ToArray();
        foreach(var row in publisherRows)
            row.InstalledPublisherVersion=ids.Select(id=>PublisherRuntimeInstall.InstalledVersion(root,id,row.Latest))
                .Where(v=>v!=null).OrderByDescending(v=>v).FirstOrDefault();
    }
    void RefreshPublisherUpdatesView(){
        if(publisherRows==null || IsDisposed || Disposing)return;
        var installed=new HashSet<string>(version.Items.Cast<string>(),StringComparer.OrdinalIgnoreCase);
        for(int i=0;i<publisherRows.Length;i++){
            var row=publisherRows[i];row.Installed=row.Reviewed.FirstOrDefault(b=>installed.Contains(b.Release().Folder));
            row.PublisherInstalled=row.Result!=null && row.Result.PublisherAsset!=null &&
                installed.Contains(PublisherRuntimeInstall.Folder(row.Latest,row.Result.PublisherRelease,row.Result.PublisherAsset)) &&
                PublisherRuntimeInstall.MatchesInstalled(root,row.Latest,row.Result.PublisherRelease,row.Result.PublisherAsset);

        }
        publishersWithNews=publisherRows.Where(row=>row.HasNews).Select(row=>row.Latest.Source).Distinct().Count();
        publishersWithInstalls=publisherRows.Where(row=>row.HasInstall).Select(row=>row.Latest.Source).Distinct().Count();
        int errors=publisherRows.Where(row=>row.LatestCheckFailed).Select(row=>row.Latest.Source).Distinct().Count();
        publisherSummary.Text=publisherPlaying?"Publisher checks resume when the game is closed.":
            publisherCheck!=null?"Checking publisher release pages…":lastPublisherCheck==DateTime.MinValue?"Waiting to check publishers.":
            "Checked "+lastPublisherCheck.ToLocalTime().ToShortTimeString()+" · "+(publishersWithNews==0?"No updates reported":publishersWithInstalls+" with downloads available")+
            (publishersWithNews>publishersWithInstalls?" · "+(publishersWithNews-publishersWithInstalls)+" with news only":"")+
            (errors==0?"":" · "+errors+" could not be checked");
        publisherRefresh.Enabled=!publisherPlaying && publisherCheck==null;
        RenderLibraryBuilds();UpdatePublisherNotice();
    }
    void UpdatePublisherNotice(){
        publisherNotice.Visible=activePage==home && !publisherPlaying && publishersWithNews>0;
        publisherNotice.Text=publishersWithInstalls>0?"Build updates available ("+publishersWithInstalls+")":"Publisher news · view details";
    }
    void OpenPublisherNews(){
        buildSection(PublisherUpdatesPage);Page(buildsHost);
        var first=publisherTable.Rows.Cast<DataGridViewRow>().FirstOrDefault(r=>((LibraryBuildRow)r.Tag).CanInstall && ((LibraryBuildRow)r.Tag).Latest);
        if(first!=null)publisherTable.CurrentCell=first.Cells[0];
    }
    void ObservePublisherUpdates(bool playing){
        if(publisherPlaying!=playing){
            publisherPlaying=playing;
            if(playing && publisherCheck!=null)publisherCheck.Cancel();
            RefreshPublisherUpdatesView();
        }
        if(!playing && !busy && DateTime.UtcNow>=nextPublisherCheck)RequestPublisherRefresh();
    }
    async void RequestPublisherRefresh(){
        if(IsDisposed || Disposing || publisherRows==null || publisherPlaying || publisherCheck!=null)return;
        var check=new CancellationTokenSource();publisherCheck=check;RefreshPublisherUpdatesView();
        try{
            var sources=CuratedCatalog.Sources;
            var reviewed=CuratedCatalog.ReviewedBuilds.ToArray();
            var results=new RuntimeFeedResult[sources.Length][];
            await Task.Run(()=>Parallel.For(0,sources.Length,new ParallelOptions{MaxDegreeOfParallelism=3,CancellationToken=check.Token},i=>{
                results[i]=RuntimeFeed.Check(sources[i],reviewed);
            }));
            if(check.IsCancellationRequested || IsDisposed || Disposing)return;
            foreach(var result in results.SelectMany(r=>r)){
                var row=publisherRows.FirstOrDefault(r=>r.Latest.Source==result.Source && r.Latest.Gpu==result.Gpu);
                if(row==null)continue;
                row.LatestCheckFailed=result.State==RuntimeFeedState.Error;
                row.Failure=row.LatestCheckFailed?result.Detail:null;
                if(!row.LatestCheckFailed)row.Result=result;
            }
            lastPublisherCheck=DateTime.UtcNow;
            nextPublisherCheck=lastPublisherCheck.AddMinutes(publisherRows.Any(r=>r.LatestCheckFailed)?15:360);
            EnabledState();if(describePublisher!=null)describePublisher();
        }catch(OperationCanceledException){}catch(Exception ex){
            if(!check.IsCancellationRequested && !IsDisposed && !Disposing){
                Debug.WriteLine(ex.Message);lastPublisherCheck=DateTime.UtcNow;nextPublisherCheck=lastPublisherCheck.AddMinutes(15);
                foreach(var row in publisherRows){row.LatestCheckFailed=true;row.Failure="The publisher check could not finish. Try Refresh publishers again.";}
            }
        }finally{
            publisherCheck=null;check.Dispose();if(!IsDisposed && !Disposing)RefreshPublisherUpdatesView();
        }
    }
}
