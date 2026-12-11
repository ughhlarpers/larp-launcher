using System;
using System.Drawing;
using System.Windows.Forms;

sealed partial class Launcher {
    readonly Panel settingsLanding=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Name="settingsOverview"};
    readonly Panel settingsDetail=new Panel{Dock=DockStyle.Fill,Name="moreSettingsPage"};
    readonly Label settingsActivity=SettingsDescription();
    readonly Label settingsSetup=SettingsDescription();

    static Label SettingsDescription(){
        return new Label{AutoSize=true,Margin=Padding.Empty,ForeColor=LauncherStyle.Muted};
    }
    void OpenPresetEditor(Button anchor){
        if(busy)return;
        if(homePreset.SelectedIndex>0){EditPreset(homePreset.SelectedIndex-1);return;}
        var list=new ContextMenuStrip();
        for(int i=0;i<slots.Length;i++){
            int slot=i;
            list.Items.Add(SlotName(i),null,delegate{homePreset.SelectedIndex=slot+1;EditPreset(slot);});
        }
        list.Closed+=delegate{if(!IsDisposed)BeginInvoke(new Action(list.Dispose));};
        list.Show(anchor,new Point(0,anchor.Height));
    }
    void ShowSettingsLanding(){
        settingsHost.Tag="settings";
        settingsDetail.Visible=false;settingsLanding.Visible=true;settingsLanding.BringToFront();
        RefreshSettingsOverview();
    }
    void RefreshSettingsOverview(){
        if(!settingsLanding.Visible || !settingsLanding.IsHandleCreated)return;
        settingsActivity.Text=NativeSocial.SettingsSummary(root);
        settingsSetup.Text=setup.Tag is bool && (bool)setup.Tag?
            "Ready to play · "+BuildCaption(version.Text)+".":"Review your game files and runtime.";
    }
    void SetupSettingsLanding(){
        settingsHost.Tag="settings";settingsHost.Dock=DockStyle.Fill;pages.Controls.Add(settingsHost);
        var oldSections=new Panel();
        Sections(oldSections,new Control[]{settings,savesPage,playersPage,pointerPage,settingsMore},new[]{"launch","saves","players","mouse","tools"});
        var detailFrame=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
        detailFrame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        detailFrame.RowStyles.Add(new RowStyle(SizeType.AutoSize));detailFrame.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var back=Btn("← Settings");back.Text="← Settings";back.Name="moreSettingsBack";back.AccessibleName="Back to Settings";
        back.Anchor=AnchorStyles.Left;back.Margin=new Padding(38,14,0,0);back.Click+=delegate{ChangeView(ShowSettingsLanding);};
        oldSections.Padding=new Padding(40,8,40,15);
        detailFrame.Controls.Add(back,0,0);detailFrame.Controls.Add(oldSections,0,1);settingsDetail.Controls.Add(detailFrame);
        settingsHost.Controls.Add(settingsDetail);settingsHost.Controls.Add(settingsLanding);settingsDetail.Visible=false;
        var stack=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,ColumnCount=1,Margin=Padding.Empty};
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));settingsLanding.Controls.Add(stack);
        var title=new Label{Text="Settings",Font=new Font("Segoe UI Semibold",28),ForeColor=LauncherStyle.Text,AutoSize=true,
            Margin=new Padding(0,0,0,19),Anchor=AnchorStyles.Left};
        title.Disposed+=delegate{title.Font.Dispose();};
        stack.RowCount=1;stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));stack.Controls.Add(title,0,0);
        Action<string,Label,string,Action<Button>> row=(name,desc,verb,handler)=>{
            var card=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=2,RowCount=2,
                Dock=DockStyle.Fill,Padding=new Padding(0,14,0,14),Margin=Padding.Empty};
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            card.RowStyles.Add(new RowStyle(SizeType.AutoSize));card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var strong=new Label{AutoSize=true,Text=name,Font=new Font("Segoe UI Semibold",12),ForeColor=LauncherStyle.Text,
                Anchor=AnchorStyles.Left,Margin=new Padding(0,0,0,3)};
            strong.Disposed+=delegate{strong.Font.Dispose();};
            desc.Anchor=AnchorStyles.Left;desc.Margin=Padding.Empty;
            var button=Btn(verb);button.Text=verb;button.Name="settings"+verb.Replace(" ","");
            button.Anchor=AnchorStyles.Right;button.Margin=new Padding(16,0,0,0);button.MinimumSize=new Size(0,36);
            button.Click+=delegate{handler(button);};
            card.Controls.Add(strong,0,0);card.Controls.Add(desc,0,1);card.Controls.Add(button,1,0);card.SetRowSpan(button,2);
            // Bound the caption to its actual column; the second line can wrap independently of the action.
            card.SizeChanged+=delegate{
                int width=Math.Max(80,card.ClientSize.Width-button.PreferredSize.Width-button.Margin.Horizontal-4);
                if(desc.MaximumSize.Width!=width)desc.MaximumSize=new Size(width,0);
            };
            card.Paint+=delegate(object sender,PaintEventArgs e){
                using(var edge=new Pen(Color.FromArgb(49,49,49)))e.Graphics.DrawLine(edge,0,0,card.ClientSize.Width,0);
            };
            int index=stack.RowCount++;stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));stack.Controls.Add(card,0,index);
        };
        var art=SettingsDescription();art.Text="Use a built-in scene or crop your own screenshot.";
        row("Home artwork",art,"Change artwork",async delegate{
            try{await HomeArtwork.Edit(this,root);ReloadArtwork();}catch(Exception ex){status.Text=ex.Message;}
        });
        row("Discord activity",settingsActivity,"Manage activity",delegate{NativeSocial.DiscordSettings(this,root);});
        row("Game setup",settingsSetup,"Review setup",delegate{ShowGuidedSetup();});
        var readiness=SettingsDescription();readiness.Text="Find and fix missing verified runtime files across installed builds.";
        row("Runtime setup",readiness,"Check installed builds",delegate{ShowRuntimeReadiness();});
        var launch=SettingsDescription();launch.Text="Set the build, mods and resolution for this preset.";
        row("Launch options",launch,"Edit preset",OpenPresetEditor);
        var more=Btn("More settings");more.Text="More settings";more.Name="openMoreSettings";more.AccessibleDescription="Launch defaults, saves, players, mouse and tools";
        more.Anchor=AnchorStyles.Left;more.Margin=new Padding(0,14,0,0);
        more.Click+=delegate{
            ChangeView(delegate{settingsLanding.Visible=false;settingsDetail.Visible=true;settingsDetail.BringToFront();back.Focus();});
        };
        var replay=Btn("Quick tour");replay.Name="settingsQuickTour";replay.Text="Quick tour";replay.Margin=new Padding(10,14,0,0);
        replay.Click+=delegate{StartQuickTour();};Describe(replay,"Take the three-stop tour of Home, Library and Settings.");
        var footer=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,MinimumSize=new Size(0,54),Margin=Padding.Empty};
        footer.Paint+=delegate(object sender,PaintEventArgs e){using(var edge=new Pen(Color.FromArgb(49,49,49)))e.Graphics.DrawLine(edge,0,0,footer.ClientSize.Width,0);};
        footer.Controls.AddRange(new Control[]{more,replay});
        int last=stack.RowCount++;stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));stack.Controls.Add(footer,0,last);
        settingsLanding.SizeChanged+=delegate{
            int side=(int)Math.Round(Math.Max(20*DisplayScale,Math.Min(48*DisplayScale,settingsLanding.ClientSize.Width*.044)));
            var pad=new Padding(side,Math.Min(side,40),side,12);if(settingsLanding.Padding!=pad)settingsLanding.Padding=pad;
        };
        settingsLanding.VisibleChanged+=delegate{RefreshSettingsOverview();};
        settingsHost.VisibleChanged+=delegate{RefreshSettingsOverview();};
    }
}
