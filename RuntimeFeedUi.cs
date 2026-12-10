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
        internal RuntimeFeedResult Result;
        internal bool LatestCheckFailed;
        internal string Failure;
        internal bool ReviewedUpgrade {get{return Installed!=null && Installed!=Latest && (Result==null || !Result.ReviewedAssetChanged);}}
        internal bool HasNews {get{return ReviewedUpgrade || Result!=null &&
            (Result.State==RuntimeFeedState.NewVersion || Result.State==RuntimeFeedState.Replaced || Result.ReviewedAssetChanged);}}
        internal string Status {
            get {
                string text=Result==null?(LatestCheckFailed?"Check failed":"Awaiting check"):Result.State==RuntimeFeedState.NewVersion?"New upstream release "+Result.VersionLabel:
                    Result.State==RuntimeFeedState.Replaced?"Publisher replaced the download":
                    Result.State==RuntimeFeedState.Unavailable?"Reviewed download unconfirmed":"Matches reviewed release";
                if(ReviewedUpgrade)text=(Result==null || Result.State==RuntimeFeedState.Current)?"Reviewed upgrade "+Latest.DisplayTag:text+" · reviewed upgrade";
                return LatestCheckFailed && Result!=null?text+" (last known)":text;
            }
        }
    }

    readonly Button publisherNotice=Btn("Build updates available");
    readonly Button publisherRefresh=Btn("Refresh publishers"),publisherNotes=Btn("Publisher releases"),publisherBrowse=Btn("Browse reviewed builds");
    readonly Label publisherSummary=new Label{AutoSize=true,Dock=DockStyle.Fill,ForeColor=LauncherStyle.Muted};
    readonly Label publisherDetail=new Label{AutoSize=true,Dock=DockStyle.Fill};
    readonly DataGridView publisherTable=new DataGridView();
    PublisherRow[] publisherRows;
    bool publisherPlaying=true;
    int publishersWithNews;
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
        actions.Controls.AddRange(new Control[]{publisherBrowse,publisherNotes,publisherRefresh});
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
        if(row==null){publisherDetail.Text="Select a build family for details.";return;}
        var lines=new List<string>();
        if(row.Installed!=null)lines.Add("Installed "+row.Installed.DisplayTag+".");
        lines.Add("Latest reviewed "+row.Latest.DisplayTag+".");
        if(row.Result!=null)lines.Add(row.Result.Detail);
        if(row.Result!=null && row.Result.ReviewedAssetChanged && row.Result.State!=RuntimeFeedState.Replaced)
            lines.Add("The publisher also changed the reviewed download.");
        if(row.LatestCheckFailed)lines.Add(row.Failure);
        publisherDetail.Text=String.Join(" ",lines.Where(s=>!String.IsNullOrEmpty(s)));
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
    void RefreshPublisherUpdatesView(){
        if(publisherRows==null || publisherTable.Rows.Count!=publisherRows.Length || IsDisposed || Disposing)return;
        var installed=new HashSet<string>(version.Items.Cast<string>(),StringComparer.OrdinalIgnoreCase);
        for(int i=0;i<publisherRows.Length;i++){
            var row=publisherRows[i];row.Installed=row.Reviewed.FirstOrDefault(b=>installed.Contains(b.Release().Folder));
            if(!Equals(publisherTable.Rows[i].Cells[1].Value,row.Status))publisherTable.Rows[i].Cells[1].Value=row.Status;
        }
        publishersWithNews=publisherRows.Where(row=>row.HasNews).Select(row=>row.Latest.Source).Distinct().Count();
        int errors=publisherRows.Where(row=>row.LatestCheckFailed).Select(row=>row.Latest.Source).Distinct().Count();
        publisherSummary.Text=publisherPlaying?"Publisher checks resume when the game is closed.":
            publisherCheck!=null?"Checking publisher release pages…":lastPublisherCheck==DateTime.MinValue?"Waiting to check publishers.":
            "Checked "+lastPublisherCheck.ToLocalTime().ToShortTimeString()+" · "+(publishersWithNews==0?"No updates reported":publishersWithNews+" with updates")+
            (errors==0?"":" · "+errors+" could not be checked");
        publisherRefresh.Enabled=!publisherPlaying && publisherCheck==null;
        ShowPublisherDetail();UpdatePublisherNotice();
    }
    void UpdatePublisherNotice(){
        publisherNotice.Visible=activePage==home && !publisherPlaying && publishersWithNews>0;
        publisherNotice.Text=publishersWithNews==1?"Build update available · view details":"Build updates available ("+publishersWithNews+") · view details";
    }
    void OpenPublisherNews(){
        buildSection(PublisherUpdatesPage);Page(buildsHost);
        var current=SelectedPublisherRow();
        if(current!=null && current.HasNews)return;
        foreach(DataGridViewRow row in publisherTable.Rows){
            if(!((PublisherRow)row.Tag).HasNews)continue;
            publisherTable.CurrentCell=row.Cells[0];break;
        }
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
