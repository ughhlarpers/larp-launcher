using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;
using System.Windows.Forms;

sealed class GlassPanel : TableLayoutPanel {
    internal bool Rounded;
    internal GlassPanel(){DoubleBuffered=true;Margin=Padding.Empty;BackColor=Color.FromArgb(24,24,24);}
    System.Drawing.Drawing2D.GraphicsPath Shape(){
        var path=new System.Drawing.Drawing2D.GraphicsPath();
        int w=ClientSize.Width-1,h=ClientSize.Height-1,d=Math.Min(22,Math.Min(w,h));
        path.AddArc(0,0,d,d,180,90);path.AddArc(w-d,0,d,d,270,90);
        path.AddArc(w-d,h-d,d,d,0,90);path.AddArc(0,h-d,d,d,90,90);path.CloseFigure();
        return path;
    }
    protected override void OnSizeChanged(EventArgs e){
        base.OnSizeChanged(e);if(!Rounded || Width<3 || Height<3)return;
        var prior=Region;using(var path=Shape())Region=new Region(path);
        if(prior!=null)prior.Dispose();
    }
    internal void PaintGlass(Graphics graphics){
        if(Width<2 || Height<2)return;
        using(var fill=new System.Drawing.Drawing2D.LinearGradientBrush(ClientRectangle,
            Rounded?Color.FromArgb(36,36,36):Color.FromArgb(22,22,22),Rounded?Color.FromArgb(24,24,24):Color.FromArgb(17,17,17),20f)){
            if(Rounded){using(var shape=Shape())graphics.FillPath(fill,shape);}else graphics.FillRectangle(fill,ClientRectangle);
        }
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        if(Rounded)base.OnPaintBackground(e);
        PaintGlass(e.Graphics);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        using(var line=new Pen(Color.FromArgb(62,62,62))){
            if(Rounded && Width>2 && Height>2){e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;using(var path=Shape())e.Graphics.DrawPath(line,path);}
            else e.Graphics.DrawLine(line,0,ClientSize.Height-1,ClientSize.Width,ClientSize.Height-1);
        }
    }

}

sealed class GameTitleLabel : Control {
    [DllImport("gdi32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateFont(int height,int width,int rotation,int orientation,int weight,uint italic,uint underline,uint strikeout,uint charset,uint output,uint clip,uint quality,uint pitch,string face);
    [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr value);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr value);
    [DllImport("gdi32.dll")]static extern int SetTextCharacterExtra(IntPtr dc,int extra);
    [DllImport("gdi32.dll")]static extern int SetBkMode(IntPtr dc,int mode);
    [DllImport("gdi32.dll")]static extern uint SetTextColor(IntPtr dc,uint color);
    [DllImport("gdi32.dll",CharSet=CharSet.Unicode)]static extern bool TextOut(IntPtr dc,int x,int y,string text,int length);
    IntPtr titleFont;
    int em;
    internal GameTitleLabel(){
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor,true);
        BackColor=Color.Transparent;Margin=Padding.Empty;AccessibleName="Grand Theft Auto VI";AccessibleRole=AccessibleRole.StaticText;
    }
    internal void SetPixels(int size){
        if(size==em)return;em=size;
        if(titleFont!=IntPtr.Zero)DeleteObject(titleFont);
        titleFont=CreateFont(-size,0,0,0,400,0,0,0,1,0,0,5,0,"Segoe UI Variable Display");
        Size=new Size((int)Math.Ceiling(size*5.7),2*size+2);Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        if(titleFont==IntPtr.Zero)return;
        var dc=e.Graphics.GetHdc();
        try{
            var old=SelectObject(dc,titleFont);int space=SetTextCharacterExtra(dc,-(int)Math.Round(em*.06));
            int oldMode=SetBkMode(dc,1);uint color=SetTextColor(dc,0xf4f4f4);
            TextOut(dc,0,-(int)(em*.14),"Grand Theft",11);TextOut(dc,0,(int)(em*.85),"Auto VI",7);
            SetTextColor(dc,color);SetBkMode(dc,oldMode);SetTextCharacterExtra(dc,space);SelectObject(dc,old);
        }finally{e.Graphics.ReleaseHdc(dc);}
    }
    protected override void Dispose(bool disposing){if(titleFont!=IntPtr.Zero){DeleteObject(titleFont);titleFont=IntPtr.Zero;}base.Dispose(disposing);}
}
sealed partial class Launcher {
    PictureBox headerBadge;
    readonly Button homeTab=Btn("Home");
    readonly ComboBox homePreset=List(false),modBuild=List();
    readonly Label homeState=new Label{AutoSize=true,Margin=new Padding(0,12,0,0),ForeColor=LauncherStyle.Muted};
    readonly TableLayoutPanel statsPage=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(24),AutoScroll=true,Tag="stats"};
    readonly Button editHomePreset=Btn("edit preset");
    internal string LibraryModBuild { get { return modBuild.Text; } }

    void ShellLayout(){
        var shell=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=8,ColumnCount=1,Margin=Padding.Empty,Padding=Padding.Empty};
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        for(int i=3;i<8;i++)shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(shell);
        var top=new GlassPanel{Dock=DockStyle.Fill,AutoSize=true,MinimumSize=new Size(0,63),ColumnCount=2,RowCount=1,Padding=new Padding(40,0,22,0)};
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var brand=new FlowLayoutPanel{AutoSize=true,Anchor=AnchorStyles.Left,WrapContents=false,Margin=Padding.Empty};
        var badge=new PictureBox{AccessibleName="LARP",Size=new Size(25,25),SizeMode=PictureBoxSizeMode.Zoom,Anchor=AnchorStyles.Left,Margin=new Padding(0,0,8,0)};
        headerBadge=badge;
        badge.Image=LauncherAppearance.Badge(LauncherAppearance.Current);
        badge.Disposed+=delegate{if(badge.Image!=null)badge.Image.Dispose();};
        var word=new Label{Text="larp",AutoSize=true,Anchor=AnchorStyles.Left,Font=new Font("Segoe UI Semibold",16),Margin=Padding.Empty};
        word.Disposed+=delegate{word.Font.Dispose();};brand.BackColor=Color.Transparent;
        brand.Controls.AddRange(new Control[]{badge,word});top.Controls.Add(brand,0,0);
        var nav=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Anchor=AnchorStyles.Right,Margin=Padding.Empty};
        homeTab.Text="Home";updatesTab.Text="Library";settingsTab.Text="Settings";
        foreach(var b in new[]{homeTab,updatesTab,settingsTab}){
            b.Name="nav"+b.Text;((LauncherButton)b).NavigationItem=true;b.AccessibleName=b.Text;b.Margin=new Padding(3,0,3,0);
            b.Padding=new Padding(2,3,2,3);b.MinimumSize=new Size(58,44);nav.Controls.Add(b);
        }
        homeTab.Click+=delegate{Page(home);};
        top.Controls.Add(nav,1,0);shell.Controls.Add(top,0,0);
        SetupQuickTour();shell.Controls.Add(quickTourBar,0,1);
        pages.Dock=DockStyle.Fill;pages.Margin=Padding.Empty;shell.Controls.Add(pages,0,2);
        sessions.Margin=Padding.Empty;shell.Controls.Add(sessions,0,3);
        status.AutoSize=true;status.Anchor=AnchorStyles.Left;status.ForeColor=LauncherStyle.Muted;
        status.Margin=new Padding(24,5,24,6);status.Visible=false;
        pages.Resize+=delegate{status.MaximumSize=new Size(Math.Max(80,pages.Width-status.Margin.Horizontal),0);};
        status.TextChanged+=delegate{status.Visible=!String.IsNullOrWhiteSpace(status.Text);};
        shell.Controls.Add(status,0,4);shell.Controls.Add(details,0,5);shell.Controls.Add(updateNotice,0,6);
        publisherNotice.Name="publisherUpdateNotice";publisherNotice.Visible=false;
        Describe(publisherNotice,"See which runtime publishers have updates and browse reviewed builds.");
        publisherNotice.Click+=delegate{OpenPublisherNews();};
        shell.Controls.Add(publisherNotice,0,7);
    }
    GameSession activeHomeSession;
    string homeLibraryBuild;
    void ReturnToSession(GameSession session){
        try{session.Act(false);}catch(Exception ex){status.Text=ex.Message;}
    }
    void UpdateSessionFooter(){
        UpdateTourVisibility();
        foreach(Control row in sessions.Controls)foreach(Control item in row.Controls){
            if(item.Name=="primarySessionLabel" || (activeHomeSession!=null && item.Name=="close-"+activeHomeSession.Id))
                item.Visible=activePage!=home;
        }
    }
    void SetNavigation(Control current){
        homeTab.FlatAppearance.BorderColor=current==home?LauncherStyle.Accent:LauncherStyle.Edge;
        settingsTab.FlatAppearance.BorderColor=current==settingsHost||current==statsPage?LauncherStyle.Accent:LauncherStyle.Edge;
        updatesTab.FlatAppearance.BorderColor=current==buildsHost?LauncherStyle.Accent:LauncherStyle.Edge;
        statsPage.Visible=current==statsPage;
        UpdatePublisherNotice();
        foreach(var b in new[]{homeTab,updatesTab,settingsTab})b.Invalidate();
    }
    void SetupNativeHome(Button prepare){
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(48,0,48,40),RowCount=2,ColumnCount=1,Margin=Padding.Empty};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var hero=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,Anchor=AnchorStyles.Left,Margin=Padding.Empty};
        var title=new GameTitleLabel();
        Action resizeHome=()=>{
            float dpi=DisplayScale;
            int side=(int)Math.Round(Math.Max(18*dpi,Math.Min(48*dpi,layout.Width*.044)));
            int bottom=(int)Math.Round(Math.Max(18*dpi,Math.Min(40*dpi,layout.Width*.038)));
            var inset=new Padding(side,0,side,bottom);if(layout.Padding!=inset)layout.Padding=inset;
            title.SetPixels((int)Math.Round(Math.Max(49*dpi,Math.Min(84*dpi,layout.Width*.076))));
        };
        layout.Resize+=delegate{resizeHome();};resizeHome();
        hero.Controls.Add(title);hero.Controls.Add(homeState);
        homeState.Font=LauncherStyle.Font(11);homeState.Disposed+=delegate{homeState.Font.Dispose();};
        play.Name="primaryLaunch";play.MinimumSize=new Size(130,46);play.Margin=new Padding(0,20,0,0);play.Font=new Font("Segoe UI Semibold",11.5f);play.Disposed+=delegate{play.Font.Dispose();};
        LauncherStyle.Icon(play,"play_arrow",true);
        var playIcon=play.Image;
        var playActions=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=Padding.Empty};
        var runtimeSetup=Btn("VODKA runtime setup");
        runtimeSetup.Name="homeRuntimeSetup";runtimeSetup.AccessibleName="VODKA runtime setup";
        runtimeSetup.Margin=new Padding(10,20,0,0);runtimeSetup.MinimumSize=new Size(166,46);
        runtimeSetup.Visible=false;
        Describe(runtimeSetup,"Set up DLSS, frame generation and other graphics runtimes for this VODKA build.");
        var readyMark=new Label{Name="homeRuntimeReadyMark",Text="✓",Visible=false,AutoSize=true,
            ForeColor=Color.FromArgb(119,196,148),Font=LauncherStyle.Font(14),Margin=new Padding(10,28,0,0)};
        readyMark.Disposed+=delegate{readyMark.Font.Dispose();};
        string checkingBuild=null;
        RuntimeReadiness.Plan selectedSetup=null;
        int setupGeneration=0;
        Action paintRuntime=()=>{
            bool known=selectedSetup!=null && selectedSetup.Checked;
            bool verified=known && selectedSetup.Ready;
            readyMark.Visible=runtimeSetup.Visible && activeHomeSession==null && verified;
            runtimeSetup.Text=selectedSetup==null?"Checking runtimes…":verified?"Runtimes ready!":
                !known?"Runtimes not checked":selectedSetup.Missing.Count>0?"Check runtime setup":"Review runtime files";
            runtimeSetup.AccessibleName=runtimeSetup.Text;
            runtimeSetup.Enabled=!busy && activeHomeSession==null && known && !verified;
            Describe(runtimeSetup,selectedSetup==null?"Checking the selected build.":selectedSetup.Detail+
                ". Optional graphics components are available in the Library where supported.");
        };
        Action<string> inspectRuntime=async chosen=>{
            int ticket=++setupGeneration;checkingBuild=chosen;selectedSetup=null;paintRuntime();
            if(chosen==null)return;
            var plan=await System.Threading.Tasks.Task.Run(()=>RuntimeReadiness.InspectBuild(root,chosen));
            if(IsDisposed || Disposing || ticket!=setupGeneration)return;
            selectedSetup=plan; if(homeOptions!=null)RefreshSetupStatus();else paintRuntime();
        };
        Activated+=delegate{if(runtimeSetup.Visible && !busy && activeHomeSession==null)inspectRuntime(HomeBuild());};
        runtimeSetup.Click+=delegate{if(!busy && activeHomeSession==null){ShowRuntimeReadiness();if(!IsDisposed)inspectRuntime(HomeBuild());}};
        playActions.Controls.AddRange(new Control[]{play,readyMark,runtimeSetup});
        var updateSetup=Btn("Update & play");
        updateSetup.Name="homeUpdatePreset";updateSetup.Margin=new Padding(0,8,10,0);
        var undoSetup=Btn("Undo preset change");
        undoSetup.Name="homeRollbackPreset";undoSetup.Margin=new Padding(0,8,0,0);
        updateSetup.Click+=async delegate{await UpgradeHomeVodka();};
        undoSetup.Click+=delegate{UndoHomePreset();};
        var presetActions=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=Padding.Empty};
        presetActions.Controls.AddRange(new Control[]{updateSetup,undoSetup});
        hero.Controls.Add(playActions);hero.Controls.Add(presetActions);
        AddFirstRunSetup(hero);
        layout.Controls.Add(hero,0,0);

        var dock=new GlassPanel{Rounded=true,BackColor=Color.Transparent,Dock=DockStyle.Fill,AutoSize=true,MinimumSize=new Size(0,68),RowCount=1,ColumnCount=4,Padding=new Padding(16,12,16,12)};
        dock.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        dock.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,142));
        dock.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        dock.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var label=new Label{Text="Preset",BackColor=Color.Transparent,AutoSize=true,Anchor=AnchorStyles.Left,ForeColor=LauncherStyle.Muted,Margin=new Padding(0,0,10,0)};
        homePreset.Name="homePreset";homePreset.AccessibleName="Preset";homePreset.Dock=DockStyle.None;
        Describe(homePreset,"Choose which saved setup Play will use.");
        var presetField=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,Size=homePreset.Size};
        presetField.Controls.Add(homePreset);
        presetField.Layout+=delegate{
            // The native dropdown can be taller than its reported preferred height.
            int height=homePreset.Height;
            if(presetField.MinimumSize.Height!=height)presetField.MinimumSize=new Size(0,height);
            homePreset.SetBounds(0,Math.Max(0,(presetField.ClientSize.Height-height)/2),presetField.ClientSize.Width,height);
        };
        editHomePreset.Name="editHomePreset";editHomePreset.Anchor=AnchorStyles.Right;editHomePreset.Margin=new Padding(10,0,0,0);
        summary.Name="homeBuildSummary";summary.BackColor=Color.Transparent;summary.Padding=new Padding(18,0,0,0);summary.AutoEllipsis=true;summary.AutoSize=false;
        summary.Height=Font.Height+7;summary.TextAlign=ContentAlignment.MiddleLeft;summary.Anchor=AnchorStyles.Left|AnchorStyles.Right;summary.Margin=new Padding(16,0,0,0);summary.ForeColor=LauncherStyle.Muted;
        dock.Controls.Add(label,0,0);dock.Controls.Add(presetField,1,0);dock.Controls.Add(summary,2,0);dock.Controls.Add(editHomePreset,3,0);
        bool dockWrapped=false;
        summary.Paint+=delegate(object sender,PaintEventArgs args){
            if(!dockWrapped)using(var pen=new Pen(Color.FromArgb(57,57,57)))args.Graphics.DrawLine(pen,0,Math.Max(0,summary.Height/2-9),0,Math.Min(summary.Height,summary.Height/2+9));
        };
        dock.Resize+=delegate{
            bool wrap=dock.Width<Font.Height*35;
            if(wrap==dockWrapped)return;
            dockWrapped=wrap;dock.SuspendLayout();
            try{
                if(wrap)dock.RowCount=2;
                dock.SetCellPosition(summary,new TableLayoutPanelCellPosition(wrap?0:2,wrap?1:0));
                dock.SetColumnSpan(summary,wrap?4:1);if(!wrap)dock.RowCount=1;
                summary.Margin=wrap?new Padding(0,6,0,0):new Padding(16,0,0,0);summary.Padding=wrap?Padding.Empty:new Padding(18,0,0,0);
            }finally{dock.ResumeLayout(true);}
        };
        layout.Controls.Add(dock,0,1);home.Controls.Add(layout);

        homePreset.SelectedIndexChanged+=delegate{RefreshSetupStatus();UpdatePlaySummary();};
        editHomePreset.Click+=delegate{OpenPresetEditor(editHomePreset);};
        homePreset.MouseUp+=delegate(object sender,MouseEventArgs e){
            if(e.Button==MouseButtons.Right && !busy)editHomePreset.PerformClick();
        };
        homePreset.KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.KeyCode==Keys.Apps || e.KeyCode==Keys.F10 && e.Shift){
                e.SuppressKeyPress=true;editHomePreset.PerformClick();
            }
        };
        RefreshHomePresets(0);
        LauncherStyle.Icon(setup,"check",true,Color.FromArgb(119,196,148));readyCheck=setup.Image;setup.Image=null;
        homeOptions=ready=>{
            setup.Visible=true;
            int slot=homePreset.SelectedIndex-1;
            editHomePreset.Text=slot>=0?"Edit preset":"Edit presets";
            play.Image=activeHomeSession==null?playIcon:null;
            play.Enabled=HomeActionEnabled();
            string chosenBuild=HomeBuild();
            updateSetup.Visible=activeHomeSession==null && File.Exists(game.Text) &&
                chosenBuild==VodkaSetup.Build && VodkaUpgradeSlot()>=0;
            updateSetup.Enabled=!busy;
            undoSetup.Visible=activeHomeSession==null && slot>=0 && File.Exists(PreviousSlotPath(slot));
            undoSetup.Enabled=!busy;
            runtimeSetup.Visible=activeHomeSession==null && Packages.IsVersion(chosenBuild) &&
                File.Exists(RuntimeLayout.Executable(root,chosenBuild));
            if(runtimeSetup.Visible && checkingBuild!=chosenBuild)inspectRuntime(chosenBuild);
            else paintRuntime();
            if(activeHomeSession!=null){
                play.Text="Close game";
                play.AccessibleName=play.Text;
                Describe(play,"Save your progress first. The launcher will ask before closing the game.");
                homeState.Text=activeHomeSession.HasWindow?"Game running":BuildCaption(activeHomeSession.VersionName(root))+" · running without a window";
                return;
            }
            bool known=slot>=0 && !String.IsNullOrEmpty(slots[slot].Build);
            bool hasGame=File.Exists(game.Text);
            bool canTry=ready || (hasGame && (known || lastPlay!=null || version.SelectedIndex>=0));
            play.Text=canTry && selectedSetup!=null && selectedSetup.Missing.Count>0?"Set up & play":canTry?"Play":"Set up game";
            play.AccessibleName=play.Text;
            Describe(play,canTry?"Launch the selected preset or last-played configuration.":"Choose your game files and a build to get started.");
            homeState.Text=canTry?(selectedSetup==null?"Checking game setup":!selectedSetup.Checked?"Build selected; runtime requirements not verified":
                selectedSetup.Ready?"Core runtimes ready":selectedSetup.Detail):"Find a tested build for your PC.";
            if(canTry && (!Packages.IsVersion(HomeBuild()) || !File.Exists(RuntimeLayout.Executable(root,HomeBuild()))))
                homeState.Text="Selected build is missing";
        };

        statsPage.ColumnCount=1;statsPage.RowCount=4;statsPage.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<4;i++)statsPage.RowStyles.Add(new RowStyle(i==3?SizeType.Percent:SizeType.AutoSize,i==3?100:0));
        var buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true};
        var back=Btn("← Settings");back.Click+=delegate{Page(settingsHost);};
        buttons.Controls.AddRange(new Control[]{back,warm,prepare});
        statsPage.Controls.Add(buttons,0,0);statsPage.Controls.Add(warmth,0,1);statsPage.Controls.Add(StatsBox(),0,2);
        pages.Controls.Add(statsPage);statsPage.Visible=false;
    }
    string SlotName(int index){var value=slots[index].Name;return String.IsNullOrWhiteSpace(value)?"preset "+(index+1):value.Trim();}
    void RefreshHomePresets(int selected){
        homePreset.BeginUpdate();
        try{
            homePreset.Items.Clear();homePreset.Items.Add(homeLibraryBuild!=null?"Selected from Library":lastPlay==null?"Launcher defaults":"Last played");
            for(int i=0;i<slots.Length;i++)homePreset.Items.Add(SlotName(i));
            homePreset.SelectedIndex=Math.Min(slots.Length,Math.Max(0,selected));
        }finally{homePreset.EndUpdate();}
    }
    string HomeBuild(){
        int slot=homePreset.SelectedIndex-1;
        return slot>=0?(String.IsNullOrEmpty(slots[slot].Build)?version.Text:slots[slot].Build):(homeLibraryBuild??PlayBuild);
    }
    async System.Threading.Tasks.Task<bool> PrepareHomeCore(string id){
        if(!Packages.IsVersion(id))return true;
        busy=true;EnabledState();
        try{
            var plan=await System.Threading.Tasks.Task.Run(()=>RuntimeReadiness.InspectBuild(root,id));
            if(!plan.Checked || plan.Ready)return true;
            if(plan.Missing.Count==0)throw new IOException(plan.Detail+". Existing files were left alone.");
            var required=String.Join(", ",plan.Missing.Select(rows=>rows[0][1]));
            if(MessageBox.Show(this,"Set up "+BuildCaption(id)+" and play?\n\nRequired: "+required+
                "\n\nLARP will reuse matching local files first and download only missing packages. Existing changed files are not replaced.",
                "Set up & play",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return false;
            if(Storage.AnyRuntime() || FindGameSessions(game.Text,HasPackage()?PackageExe:null).Count!=0)
                throw new IOException("Close the game before repairing runtime files.");
            status.Text="Setting up "+BuildCaption(id)+".";
            return await System.Threading.Tasks.Task.Run(()=>RuntimeReadiness.RepairForPlay(root,id));
        }catch(Exception ex){status.Text=ex.Message;return false;}
        finally{busy=false;EnabledState();RefreshSetupStatus();}
    }

    async void PlayHomeChoice(){
        if(activeHomeSession!=null){ReturnToSession(activeHomeSession);return;}
        if(busy)return;
        RefreshSetupStatus();int slot=homePreset.SelectedIndex-1;
        if(!File.Exists(game.Text)){ShowGuidedSetup();return;}
        if(!await PrepareHomeCore(HomeBuild()))return;
        if(slot>=0){
            if(String.IsNullOrEmpty(slots[slot].Build) && version.SelectedIndex<0){ShowGuidedSetup();return;}
            Launch(false,slots[slot]);return;
        }
        if(homeLibraryBuild!=null){
            if(!File.Exists(RuntimeLayout.Executable(root,homeLibraryBuild))){status.Text="The selected Library build is missing.";return;}
            Launch(false,null,true,homeLibraryBuild);return;
        }
        if(lastPlay!=null){
            if(!File.Exists(RuntimeLayout.Executable(root,lastPlay.Build))){status.Text="Last build is missing. Select another preset or reinstall "+BuildCaption(lastPlay.Build)+".";return;}
            Launch(false,lastPlay.Preset,true,lastPlay.Build);return;
        }
        if(Object.Equals(setup.Tag,true))Launch(false);else ShowGuidedSetup();
    }
}
