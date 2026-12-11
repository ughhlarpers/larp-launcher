using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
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

    readonly Button publisherNotice=Btn("Build updates available");
    readonly Button publisherInstall=Btn("Install update"),publisherRefresh=Btn("Refresh publishers"),publisherNotes=Btn("Publisher releases"),publisherBrowse=Btn("Browse reviewed builds");
    readonly Label publisherSummary=new Label{AutoSize=true,Dock=DockStyle.Fill,ForeColor=LauncherStyle.Muted};
    readonly Label publisherDetail=new Label{AutoSize=true,Dock=DockStyle.Fill};
    readonly DataGridView publisherTable=new DataGridView();
    PublisherRow[] publisherRows;
    bool publisherPlaying=true;
    int publishersWithNews,publishersWithInstalls;
    DateTime nextPublisherCheck=DateTime.MinValue,lastPublisherCheck=DateTime.MinValue;
    CancellationTokenSource publisherCheck;

    Control CreatePublisherUpdatesPage(){
        var page=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(6,8,6,6),ColumnCount=1,RowCount=4,Margin=Padding.Empty};
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));page.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        publisherSummary.Name="publisherSummary";publisherSummary.Margin=new Padding(0,0,0,8);
        publisherTable.Name="publisherUpdates";publisherTable.AccessibleName="Publisher release status";publisherTable.Dock=DockStyle.Fill;
        publisherTable.Margin=Padding.Empty;publisherTable.ReadOnly=true;publisherTable.AllowUserToAddRows=false;publisherTable.AllowUserToDeleteRows=false;
        publisherTable.AllowUserToResizeRows=false;publisherTable.AllowUserToResizeColumns=false;publisherTable.RowHeadersVisible=false;
        publisherTable.MultiSelect=false;publisherTable.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
        publisherTable.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;publisherTable.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells;
        publisherTable.DefaultCellStyle.WrapMode=DataGridViewTriState.True;publisherTable.BackgroundColor=LauncherStyle.Canvas;
        publisherTable.BorderStyle=BorderStyle.None;publisherTable.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
        publisherTable.GridColor=LauncherStyle.Edge;publisherTable.EnableHeadersVisualStyles=false;
        publisherTable.ColumnHeadersDefaultCellStyle.BackColor=LauncherStyle.Surface;publisherTable.ColumnHeadersDefaultCellStyle.ForeColor=LauncherStyle.Text;
        publisherTable.DefaultCellStyle.BackColor=LauncherStyle.Canvas;publisherTable.DefaultCellStyle.ForeColor=LauncherStyle.Text;
        publisherTable.DefaultCellStyle.SelectionBackColor=LauncherStyle.Surface;publisherTable.DefaultCellStyle.SelectionForeColor=LauncherStyle.Text;
        publisherTable.Columns.Add("publisher","Build family");publisherTable.Columns.Add("state","Update status");
        publisherTable.Columns[0].FillWeight=44;publisherTable.Columns[1].FillWeight=56;
        foreach(DataGridViewColumn column in publisherTable.Columns)column.SortMode=DataGridViewColumnSortMode.NotSortable;
        publisherDetail.Name="publisherDetail";publisherDetail.Margin=new Padding(0,8,0,6);
        page.Resize+=delegate{
            int width=Math.Max(1,page.ClientSize.Width-page.Padding.Horizontal);
            publisherDetail.MaximumSize=new Size(width,0);publisherSummary.MaximumSize=new Size(width,0);
        };
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true,Margin=Padding.Empty};
        publisherRefresh.Name="refreshPublishers";publisherNotes.Name="openPublisherReleases";publisherBrowse.Name="browseReviewedBuilds";
        Describe(publisherRefresh,"Check each supported publisher for new releases and changes to reviewed packages.");
        Describe(publisherNotes,"Open this publisher's release page in your browser.");
        Describe(publisherBrowse,"See this build family's reviewed downloads for your graphics card.");
        publisherInstall.Name="installPublisherUpdate";
        publisherInstall.Click+=async delegate{await InstallPublisherUpdate();};
        vodkaRuntimes.Click+=delegate{ShowVodkaSetup();};
        actions.Controls.AddRange(new Control[]{publisherInstall,publisherBrowse,publisherNotes,publisherRefresh,vodkaRuntimes});
        page.Controls.Add(publisherSummary,0,0);page.Controls.Add(publisherTable,0,1);page.Controls.Add(publisherDetail,0,2);page.Controls.Add(actions,0,3);
        publisherRows=CuratedCatalog.ReviewedBuilds.GroupBy(b=>new{b.Source,b.Gpu}).Select(group=>{
            var reviewed=group.OrderByDescending(b=>b.ReleaseVersion).ToArray();
            return new PublisherRow{Latest=reviewed[0],Reviewed=reviewed};
        }).ToArray();
        foreach(var row in publisherRows){
            string family=row.Latest.Source.Label;
            if(row.Latest.Source.HasChannels)family+=" · "+row.Latest.Gpu.ToUpperInvariant();
            int index=publisherTable.Rows.Add(family,row.Status);publisherTable.Rows[index].Tag=row;
        }
        publisherTable.CurrentCellChanged+=delegate{ShowPublisherDetail();};
        publisherRefresh.Click+=delegate{RequestPublisherRefresh();};
        publisherNotes.Click+=delegate{OpenPublisherRelease();};
        publisherBrowse.Click+=delegate{
            var row=SelectedPublisherRow();
            if(row==null || busy)return;
            provider.SelectedItem=row.Latest.Source;
            if(row.Latest.Source.HasChannels)channel.SelectedIndex=row.Latest.Gpu=="amd"?1:0;
            buildSection(DownloadPage);
        };
        FormClosed+=delegate{if(publisherCheck!=null)publisherCheck.Cancel();};
        RefreshPublisherUpdatesView();return page;
    }

    PublisherRow SelectedPublisherRow(){
        return publisherTable.CurrentRow==null?null:publisherTable.CurrentRow.Tag as PublisherRow;
    }
    void ShowPublisherDetail(){
        var row=SelectedPublisherRow();
        publisherBrowse.Enabled=row!=null && !busy;publisherNotes.Enabled=row!=null;
        vodkaRuntimes.Visible=row!=null && row.Latest.Source.Id=="vodka";
        vodkaRuntimes.Enabled=!busy && !publisherPlaying;
        publisherInstall.Visible=row!=null && row.HasInstall;
        publisherInstall.Enabled=publisherInstall.Visible && !publisherPlaying && !busy && publisherCheck==null;
        if(row!=null && row.HasInstall)publisherInstall.Text=row.OffersPublisherBuild?"Try "+row.Result.VersionLabel+" (untested)":"Update to "+row.Latest.DisplayTag;
        if(row==null){publisherDetail.Text="Select a build family for details.";return;}
        var lines=new List<string>();
        if(row.InstalledPublisherVersion!=null && (row.Installed==null || row.InstalledPublisherVersion>row.Installed.ReleaseVersion))
            lines.Add("Installed v"+row.InstalledPublisherVersion+" (publisher build).");
        else if(row.Installed!=null)lines.Add("Installed "+row.Installed.DisplayTag+".");
        lines.Add("Latest reviewed "+row.Latest.DisplayTag+".");
        if(row.Result!=null && !row.PublisherInstalled){
            if(row.Result.PublisherAsset!=null && !row.LatestPublisherIsNewer)
                lines.Add("The publisher download is the same version as, or older than, an existing publisher install.");
            else lines.Add(row.Result.Detail);
        }
        if(row.PublisherInstalled)lines.Add("Choose this version in Home → Edit preset to play it.");
        if(row.HasInstall && publisherPlaying)lines.Add("Close the game to install.");
        if(row.Result!=null && row.Result.ReviewedAssetChanged && row.Result.State!=RuntimeFeedState.Replaced)
            lines.Add("The publisher also changed the reviewed download.");
        if(row.LatestCheckFailed)lines.Add(row.Failure);
        publisherDetail.Text=String.Join(" ",lines.Where(s=>!String.IsNullOrEmpty(s)));
    }
    async Task InstallPublisherUpdate(){
        var row=SelectedPublisherRow();
        if(row==null || !row.HasInstall || publisherPlaying || publisherCheck!=null || busy)return;
        var upstream=row.OffersPublisherBuild?row.Result:null;
        busy=true;EnabledState();ShowPublisherDetail();
        try{
            var hardware=await LocalHardware();
            if(!hardware.WindowsX64 || !hardware.Adapters.Any(row.Latest.Supports))
                throw new InvalidOperationException("This package does not support your graphics card or operating system.");
            if(FindGameSessions(game.Text,HasPackage()?PackageExe:null).Count!=0)
                throw new InvalidOperationException("Close the game before installing a build update.");
            string installed;
            if(upstream!=null){
                string question=row.Latest.Source.Label+" "+upstream.VersionLabel+" has not been tested by the launcher team.\n\n"+
                    "Publisher: "+row.Latest.Source.Repository+"\nFile: "+upstream.PublisherAsset.name+"\n\n"+
                    "Install it alongside your current build? You can choose it in a preset after installation.";
                if(MessageBox.Show(this,question,"Try publisher build",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                status.Text="Downloading and verifying "+upstream.VersionLabel+"…";
                installed=await Task.Run(()=>PublisherRuntimeInstall.Install(root,row.Latest,upstream.PublisherRelease,upstream.PublisherAsset));
            }else{
                var release=row.Latest.Release();
                CuratedCatalog.ConfirmLibraryChoice(release,hardware);
                if(PublisherPackageUnavailable(release))throw new InvalidOperationException("The reviewed package changed at the publisher.");
                status.Text="Downloading and verifying "+row.Latest.DisplayTag+"…";
                await Task.Run(()=>InstallBuild(release));installed=release.Folder;
            }
            // Trying an update must preserve the currently selected build and every pinned preset.
            Versions(version.Text);
            status.Text="Installed "+BuildCaption(installed)+". Choose it in Home → Edit preset.";
        }catch(Exception ex){status.Text=ex.Message;}
        finally{busy=false;EnabledState();RefreshPublisherUpdatesView();}
    }
    void OpenPublisherRelease(){
        var row=SelectedPublisherRow();if(row==null)return;
        string rootPage=row.Latest.Source.Repository+"/releases";
        string url=row.Result==null?rootPage:row.Result.PageUrl;
        Uri destination;
        if(!Uri.TryCreate(url,UriKind.Absolute,out destination) || !destination.AbsoluteUri.StartsWith(rootPage+"/tag/",StringComparison.Ordinal))
            url=rootPage;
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
        if(publisherRows==null || publisherTable.Rows.Count!=publisherRows.Length || IsDisposed || Disposing)return;
        var installed=new HashSet<string>(version.Items.Cast<string>(),StringComparer.OrdinalIgnoreCase);
        for(int i=0;i<publisherRows.Length;i++){
            var row=publisherRows[i];row.Installed=row.Reviewed.FirstOrDefault(b=>installed.Contains(b.Release().Folder));
            row.PublisherInstalled=row.Result!=null && row.Result.PublisherAsset!=null &&
                installed.Contains(PublisherRuntimeInstall.Folder(row.Latest,row.Result.PublisherRelease,row.Result.PublisherAsset)) &&
                PublisherRuntimeInstall.MatchesInstalled(root,row.Latest,row.Result.PublisherRelease,row.Result.PublisherAsset);
            if(!Equals(publisherTable.Rows[i].Cells[1].Value,row.Status))publisherTable.Rows[i].Cells[1].Value=row.Status;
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
        ShowPublisherDetail();UpdatePublisherNotice();
    }
    void UpdatePublisherNotice(){
        publisherNotice.Visible=activePage==home && !publisherPlaying && publishersWithNews>0;
        publisherNotice.Text=publishersWithInstalls>0?"Build updates available ("+publishersWithInstalls+")":"Publisher news · view details";
    }
    void OpenPublisherNews(){
        buildSection(PublisherUpdatesPage);Page(buildsHost);
        var current=SelectedPublisherRow();
        if(current!=null && (publishersWithInstalls>0?current.HasInstall:current.HasNews))return;
        var first=publisherTable.Rows.Cast<DataGridViewRow>().FirstOrDefault(r=>publishersWithInstalls>0?((PublisherRow)r.Tag).HasInstall:((PublisherRow)r.Tag).HasNews);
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
