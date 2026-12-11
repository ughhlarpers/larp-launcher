using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class SettingsActionCard : LauncherButton {
    readonly Font titleFont=new Font("Segoe UI Semibold",13f);
    string explanation="";
    internal string Explanation{
        get{return explanation;}
        set{explanation=value;AccessibleDescription=value;Invalidate();}
    }
    internal SettingsActionCard(string key,string title,string description){
        Name=key;Text=AccessibleName=title;Explanation=description;
        AutoSize=false;MinimumSize=new Size(1,1);TabStop=true;UseMnemonic=false;
    }
    protected override void OnPaint(PaintEventArgs e){
        if(ClientSize.Width<48 || ClientSize.Height<24)return;
        PaintButtonSurface(e.Graphics);
        float scale=e.Graphics.DpiX/96f;
        int x=(int)Math.Round(17*scale), y=(int)Math.Round(12*scale), arrow=(int)Math.Round(29*scale);
        int available=Math.Max(1,ClientSize.Width-x-arrow);
        const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis;
        bool twoLines=TextRenderer.MeasureText(e.Graphics,Text,titleFont,Size.Empty,flags|TextFormatFlags.SingleLine).Width>available;
        var titleBox=new Rectangle(x,y,available,(twoLines?2:1)*titleFont.Height+4);
        TextRenderer.DrawText(e.Graphics,Text,titleFont,titleBox,Enabled?LauncherStyle.Text:LauncherStyle.Muted,
            flags|(twoLines?TextFormatFlags.WordBreak:TextFormatFlags.SingleLine));
        int lineY=titleBox.Bottom+2, lineHeight=Font.Height+1;
        int lines=Math.Min(2,Math.Max(1,(ClientSize.Height-lineY-5)/lineHeight));
        string remaining=explanation;
        for(int line=0;line<lines && remaining.Length!=0;line++){
            string value=remaining;
            if(line+1<lines && TextRenderer.MeasureText(e.Graphics,value,Font,Size.Empty,flags|TextFormatFlags.SingleLine).Width>available){
                int split=value.LastIndexOf(' ');
                while(split>0 && TextRenderer.MeasureText(e.Graphics,value.Substring(0,split),Font,Size.Empty,flags|TextFormatFlags.SingleLine).Width>available)
                    split=value.LastIndexOf(' ',split-1);
                if(split>0)value=value.Substring(0,split);
            }
            TextRenderer.DrawText(e.Graphics,value,Font,new Rectangle(x,lineY+lineHeight*line,available,lineHeight),
                LauncherStyle.Muted,flags|TextFormatFlags.SingleLine);
            remaining=remaining.Substring(value.Length).TrimStart();
        }
        using(var pen=new Pen(LauncherStyle.Muted,Math.Max(1f,1.4f*scale))){
            float cx=ClientSize.Width-15*scale,cy=ClientSize.Height*.5f;
            e.Graphics.DrawLines(pen,new[]{new PointF(cx-3*scale,cy-4*scale),new PointF(cx+1*scale,cy),new PointF(cx-3*scale,cy+4*scale)});
        }
        if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-6,-6),LauncherStyle.Text,LauncherStyle.Canvas);
    }
    protected override void Dispose(bool disposing){if(disposing)titleFont.Dispose();base.Dispose(disposing);}
}

sealed partial class Launcher {
    readonly Panel settingsLanding=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Name="settingsOverview"};
    readonly Panel settingsDetail=new Panel{Dock=DockStyle.Fill,Name="settingsSection"};
    readonly Panel settingsSectionBody=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
    readonly Panel settingsAppearance=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Name="settingsAppearanceSection"};
    readonly Label settingsSectionTitle=new Label{AutoSize=true,UseMnemonic=false,Name="settingsSectionHeading",Margin=new Padding(0,8,0,7)};
    readonly Label settingsSectionDescription=new Label{AutoSize=true,ForeColor=LauncherStyle.Muted,Margin=new Padding(0,0,0,15)};
    SettingsActionCard settingsActivityCard, settingsLastCard, settingsSavesCard;
    Button settingsBack;
    int settingsActivityRefresh;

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
    void BackToSettingsCards(){
        if(playersPage.Visible&&settingsSavesCard!=null){OpenSavesSettings(settingsSavesCard);return;}
        ChangeView(ShowSettingsLanding);
        if(settingsLastCard!=null && settingsLastCard.CanFocus)settingsLastCard.Focus();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys data){
        if(data==Keys.Escape && activePage==settingsHost && settingsDetail.Visible){BackToSettingsCards();return true;}
        return base.ProcessCmdKey(ref msg,data);
    }
    async void RefreshSettingsOverview(){
        if(settingsActivityCard==null || !settingsLanding.Visible)return;
        int request=++settingsActivityRefresh;
        string summary=await Task.Run(()=>NativeSocial.SettingsSummary(root));
        if(!IsDisposed && settingsLanding.Visible && request==settingsActivityRefresh){
            settingsActivityCard.Explanation=summary.StartsWith("Unavailable",StringComparison.Ordinal)?"Not configured in this build.":
                summary.StartsWith("On",StringComparison.Ordinal)?"On · choose what to share.":
                summary.StartsWith("Off",StringComparison.Ordinal)?"Off · choose what to share.":"Choose what Discord shows.";
        }
    }
    void OpenSettingsSection(SettingsActionCard card,string description,Control content){
        settingsLastCard=card;
        ChangeView(delegate{
            settingsSectionTitle.Text=card.Text;settingsSectionDescription.Text=description;
            foreach(Control page in settingsSectionBody.Controls)page.Visible=page==content;
            settingsLanding.Visible=false;settingsDetail.Visible=true;settingsDetail.BringToFront();
            content.BringToFront();settingsBack.Focus();status.Text="";
        });
    }
    Control[] legacyProfileActions;
    bool HasLegacySaveProfiles(){
        try{
            if(!Directory.Exists(PlayersFolder))return false;
            if(File.Exists(Path.Combine(PlayersFolder,"original-name.txt"))||File.Exists(Path.Combine(PlayersFolder,"original.png")))return true;
            foreach(string folder in new[]{PlayersFolder,Path.Combine(PlayersFolder,"backups")}){
                if(!Directory.Exists(folder))continue;
                foreach(string child in Directory.EnumerateDirectories(folder)){
                    Guid id;
                    if(folder!=PlayersFolder || Guid.TryParseExact(Path.GetFileName(child),"N",out id))return true;
                }
            }
        }catch(IOException){return true;}catch(UnauthorizedAccessException){return true;}
        return false;
    }
    void OpenSavesSettings(SettingsActionCard card){
        OpenSettingsSection(card,"Save and close the game before copying or restoring progress.",savesPage);
        if(legacyProfileActions!=null){
            bool show=HasLegacySaveProfiles();
            foreach(var action in legacyProfileActions)action.Visible=show;
        }
    }
    void OpenStorageSettings(){
        if(busy)return;
        try{
            string cwd=File.Exists(game.Text)?Path.GetDirectoryName(Path.GetFullPath(game.Text)):root;
            string cache=CacheFor(version.Text);
            if(Storage.Dialog(this,Storage.Resolve(cache,cwd),Storage.Resolve(ActiveDataRoot(),cwd),game.Text,
                version.SelectedIndex<0?null:Path.Combine(root,version.Text),version.SelectedIndex>=0 && File.Exists(game.Text),ShowBuildCleanupDialog))
                Launch(true,null,true);
        }catch(Exception ex){status.Text=ex.Message;}
    }
    void RefreshMatchingGameBadge(){
        using(var badge=LauncherAppearance.MatchGameBadge?LauncherAppearance.BadgeIcon(LauncherAppearance.Current):null)
            SetMatchingGameBadge(badge);
    }
    string ApplyLauncherAppearance(Color accent,bool matchGameBadge){
        Color previous=LauncherStyle.Accent;
        LauncherAppearance.Save(root,accent,matchGameBadge);
        if(headerBadge!=null && !headerBadge.IsDisposed){
            var old=headerBadge.Image;headerBadge.Image=LauncherAppearance.Badge(accent);if(old!=null)old.Dispose();
        }
        RefreshCaptionBadge();
        RefreshAccentWidgets(previous);
        RefreshMatchingGameBadge();
        try{
            var shortcut=Support.MatchingDesktopShortcut(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Application.ExecutablePath,accent,false);
            if(shortcut!=null)return "Updated appearance and your matching desktop shortcut.";
        }catch(Exception ex){return "Appearance updated. Shortcut not updated: "+ex.Message;}
        return "Appearance updated.";
    }
    void ChooseAccent(){
        using(var dialog=new LauncherWindow{Text="Accent and badge",Name="accentPicker",Font=Font,ClientSize=new Size(545,368),
            StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,AutoScaleMode=AutoScaleMode.Dpi}){
            string[] labels={"Amber","Ocean","Mint","Lavender","Rose","Lime"};
            Color[] colors={LauncherAppearance.Default,Color.FromArgb(91,169,255),Color.FromArgb(73,213,190),
                Color.FromArgb(180,161,255),Color.FromArgb(245,135,171),Color.FromArgb(186,228,108)};
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(20,14,20,11)};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            for(int row=0;row<6;row++)layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dialog.Controls.Add(layout);
            var intro=new Label{Text="Pick a color for highlights and the LARP badge.",Dock=DockStyle.Top,AutoSize=true,Margin=new Padding(0,0,0,9)};
            var chips=new FlowLayoutPanel{WrapContents=true,AutoSize=true,Dock=DockStyle.Top,Margin=Padding.Empty};
            layout.Controls.Add(intro,0,0);layout.Controls.Add(chips,0,1);
            var preview=new PictureBox{Name="accentBadgePreview",AccessibleName="Badge preview",Size=new Size(58,58),SizeMode=PictureBoxSizeMode.Zoom,Margin=new Padding(0,0,10,0)};
            preview.Disposed+=delegate{if(preview.Image!=null)preview.Image.Dispose();};
            var selectedLabel=new Label{Name="accentPreviewValue",AutoSize=true,Anchor=AnchorStyles.Left};
            var sample=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Dock=DockStyle.Top,Margin=new Padding(0,9,0,8)};
            sample.Controls.Add(preview);sample.Controls.Add(selectedLabel);layout.Controls.Add(sample,0,2);
            var match=new CheckBox{Text="Match the game window badge",Name="accentMatchGameBadge",Checked=LauncherAppearance.MatchGameBadge,
                AutoSize=true,Margin=new Padding(0,4,0,5)};
            Describe(match,"Applies the next time you start a game through this launcher. It does not change game files.");
            layout.Controls.Add(match,0,3);
            var notice=new Label{Name="accentNotice",Text="Game badge changes apply on the next launch. Game files are not changed.",
                AutoSize=true,MaximumSize=new Size(475,0),ForeColor=LauncherStyle.Muted,Margin=new Padding(0,0,0,8)};
            layout.Controls.Add(notice,0,4);
            Color candidate=LauncherAppearance.Current;
            var swatches=new Button[colors.Length];
            Action<Color> select=color=>{
                candidate=color;
                int index=Array.FindIndex(colors,c=>c.ToArgb()==color.ToArgb());
                selectedLabel.Text=(index>=0?labels[index]:"Custom")+"  "+LauncherAppearance.Hex(color);
                var old=preview.Image;preview.Image=LauncherAppearance.Badge(color);if(old!=null)old.Dispose();
                for(int i=0;i<swatches.Length;i++){
                    if(swatches[i]==null)continue;
                    swatches[i].Text=(i==index?"✓ ":"")+labels[i];
                    swatches[i].FlatAppearance.BorderColor=i==index?LauncherStyle.Accent:LauncherStyle.Edge;
                    swatches[i].AccessibleDescription=(i==index?"Selected. ":"")+LauncherAppearance.Hex(colors[i]);
                    swatches[i].Invalidate();
                }
            };
            for(int i=0;i<colors.Length;i++){
                int index=i;var chip=Btn(labels[i]);chip.Name="accent"+labels[i];chip.Text=labels[i];chip.AccessibleName=labels[i];
                chip.MinimumSize=new Size(97,35);chip.Margin=new Padding(0,0,6,6);
                var tile=new Bitmap(13,13);
                using(var graphics=Graphics.FromImage(tile))graphics.Clear(colors[i]);
                chip.Image=tile;chip.Disposed+=delegate{tile.Dispose();};
                chip.Click+=delegate{select(colors[index]);};
                swatches[i]=chip;chips.Controls.Add(chip);
            }
            var custom=Btn("Custom…");custom.Text="Custom…";custom.Name="accentCustom";custom.MinimumSize=new Size(97,35);
            custom.Margin=new Padding(0,0,6,6);chips.Controls.Add(custom);
            custom.Click+=delegate{
                using(var palette=new ColorDialog{Color=candidate,FullOpen=true}){
                    if(palette.ShowDialog(dialog)!=DialogResult.OK)return;
                    if(!LauncherAppearance.Allowed(palette.Color)){
                        notice.Text="That color is too dark for the badge and selection highlights. Pick a lighter shade.";
                        return;
                    }
                    notice.Text="Game badge changes apply on the next launch. Game files are not changed.";
                    select(palette.Color);
                }
            };
            var actions=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Dock=DockStyle.Top,Margin=Padding.Empty};
            var apply=Btn("Save appearance");apply.Text="Save appearance";apply.Name="saveAccent";apply.MinimumSize=new Size(125,39);
            var cancel=Btn("Cancel");cancel.Text="Cancel";cancel.Name="cancelAccent";cancel.DialogResult=DialogResult.Cancel;cancel.MinimumSize=new Size(90,39);
            actions.Controls.AddRange(new Control[]{apply,cancel});layout.Controls.Add(actions,0,5);
            dialog.AcceptButton=apply;dialog.CancelButton=cancel;
            string completion="";
            apply.Click+=delegate{
                try{completion=ApplyLauncherAppearance(candidate,match.Checked);dialog.DialogResult=DialogResult.OK;}
                catch(Exception ex){notice.Text=ex.Message;}
            };
            select(candidate);
            if(dialog.ShowDialog(this)==DialogResult.OK)status.Text=completion;
        }
    }
    void SetupAppearanceSettings(){
        var stack=new FlowLayoutPanel{Name="appearanceActions",FlowDirection=FlowDirection.TopDown,WrapContents=false,Dock=DockStyle.Top,AutoSize=true,Margin=Padding.Empty};
        var art=Btn("Change Home artwork");art.Name="settingsChangeArtwork";art.Text="Change Home artwork";art.MinimumSize=new Size(220,42);
        Describe(art,"Choose a built-in scene or crop your own screenshot for Home.");
        art.Click+=async delegate{
            if(busy)return;
            try{await HomeArtwork.Edit(this,root);ReloadArtwork();}catch(Exception ex){status.Text=ex.Message;}
        };
        var shortcut=Btn("Desktop & taskbar shortcut");shortcut.Text="Desktop & taskbar shortcut";shortcut.Name="settingsDesktopShortcut";shortcut.MinimumSize=new Size(250,42);
        Describe(shortcut,"Create a matching desktop shortcut for this launcher. You can pin that shortcut to the Windows taskbar.");
        shortcut.Click+=delegate{
            if(busy)return;
            if(MessageBox.Show(this,"Create or refresh a desktop shortcut for this launcher using the selected badge?"+Environment.NewLine+Environment.NewLine+
                "Other shortcuts and existing pins stay unchanged. To use the matching icon when pinned, pin the new desktop shortcut.",
                "Matching desktop shortcut",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            try{
                Support.MatchingDesktopShortcut(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    Application.ExecutablePath,LauncherAppearance.Current,true);
                status.Text="Matching shortcut is on your Desktop. Pin that shortcut to use its badge on the taskbar.";
            }catch(Exception ex){status.Text=ex.Message;}
        };
        var accent=Btn("Accent & badge");accent.Text="Accent & badge";accent.Name="settingsAccent";accent.MinimumSize=new Size(220,42);
        Describe(accent,"Change the accent color and recolor the LARP badge.");
        accent.Click+=delegate{if(!busy)ChooseAccent();};
        stack.Controls.AddRange(new Control[]{accent,art,shortcut});settingsAppearance.Controls.Add(stack);
    }
    void SetupSettingsLanding(){
        settingsHost.Tag="settings";settingsHost.Dock=DockStyle.Fill;pages.Controls.Add(settingsHost);
        settingsHost.Controls.Add(settingsDetail);settingsHost.Controls.Add(settingsLanding);settingsDetail.Visible=false;

        var detailFrame=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Margin=Padding.Empty};
        detailFrame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int row=0;row<3;row++)detailFrame.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        detailFrame.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        settingsBack=Btn("Back to Settings");settingsBack.Text="← Settings";settingsBack.Name="settingsBack";
        settingsBack.AccessibleName="Back to Settings";settingsBack.Anchor=AnchorStyles.Left;settingsBack.Margin=Padding.Empty;
        settingsBack.MinimumSize=new Size(104,36);settingsBack.Click+=delegate{BackToSettingsCards();};
        settingsSectionTitle.Font=LauncherStyle.Font(24);settingsSectionTitle.Disposed+=delegate{settingsSectionTitle.Font.Dispose();};
        detailFrame.Controls.Add(settingsBack,0,0);detailFrame.Controls.Add(settingsSectionTitle,0,1);
        detailFrame.Controls.Add(settingsSectionDescription,0,2);detailFrame.Controls.Add(settingsSectionBody,0,3);
        settingsDetail.Controls.Add(detailFrame);
        foreach(Control page in new Control[]{settings,settingsMore,savesPage,playersPage,pointerPage,settingsAppearance}){
            page.Visible=false;settingsSectionBody.Controls.Add(page);
        }
        settings.Name="settingsPlayDefaultsSection";settingsMore.Name="settingsToolsSection";
        savesPage.Name="settingsSavesSection";playersPage.Name="settingsPlayersSection";pointerPage.Name="settingsMouseSection";
        SetupAppearanceSettings();

        var stack=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,ColumnCount=1,RowCount=3,Margin=Padding.Empty};
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int row=0;row<3;row++)stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        settingsLanding.Controls.Add(stack);
        var title=new Label{Text="Settings",Font=LauncherStyle.Font(28),ForeColor=LauncherStyle.Text,AutoSize=true,Margin=new Padding(0,0,0,4)};
        title.Disposed+=delegate{title.Font.Dispose();};
        var intro=new Label{Text="Manage this launcher and the files it uses.",ForeColor=LauncherStyle.Muted,AutoSize=true,Margin=new Padding(0,0,0,14)};
        stack.Controls.Add(title,0,0);stack.Controls.Add(intro,0,1);
        var cards=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true,Margin=Padding.Empty,
            Padding=Padding.Empty,Name="settingsCards"};
        stack.Controls.Add(cards,0,2);
        Func<string,string,string,Action<SettingsActionCard>,SettingsActionCard> add=(name,label,description,activate)=>{
            var card=new SettingsActionCard(name,label,description);
            card.Click+=delegate{activate(card);};cards.Controls.Add(card);return card;
        };
        add("settingsStorage","Storage","Disk use, caches, and older builds.",delegate{OpenStorageSettings();});
        settingsActivityCard=add("settingsDiscord","Discord Activity","Choose what Discord shows.",delegate{
            if(!busy){NativeSocial.DiscordSettings(this,root);RefreshSettingsOverview();}
        });
        add("settingsAppearance","Appearance","Accent, artwork, and shortcuts.",
            card=>OpenSettingsSection(card,"Customize how the launcher looks and where you open it.",settingsAppearance));
        settingsSavesCard=add("settingsSaves","Saves","Import, export, and restore progress.",OpenSavesSettings);
        add("settingsMouse","Keybinds, Mouse & Hotkeys","Controller prompts, pointer lock, and shortcuts.",
            card=>OpenSettingsSection(card,"Change in-game keybindings, controller icons, and launcher shortcuts.",pointerPage));
        add("settingsDefaults","Play defaults","Default controls and display.",
            card=>OpenSettingsSection(card,"Named presets keep their own settings. Edit them from Home.",settings));
        add("settingsTools","Tools & diagnostics","Shaders, logs, and advanced options.",
            card=>OpenSettingsSection(card,"Use these tools when you want to inspect or tune a build.",settingsMore));
        add("settingsQuickTour","Quick tour","A short guide to the launcher.",delegate{StartQuickTour();});
        bool sizing=false;
        Action reflow=delegate{
            if(sizing)return;
            sizing=true;
            try{
                float scale=DisplayScale;
                Func<int,int> px=n=>Math.Max(1,(int)Math.Round(n*scale));
                int h=settingsLanding.ClientSize.Width;
                int side=Math.Max(px(18),Math.Min(px(38),h/23));
                var outer=new Padding(side,px(19),side,px(12));
                if(settingsLanding.Padding!=outer)settingsLanding.Padding=outer;
                var inner=new Padding(side,px(14),side,px(12));
                if(settingsDetail.Padding!=inner)settingsDetail.Padding=inner;
                settingsSectionDescription.MaximumSize=new Size(Math.Max(px(120),settingsDetail.ClientSize.Width-inner.Horizontal),0);
                int width=Math.Max(px(120),settingsLanding.ClientSize.Width-outer.Horizontal);
                int columns=width>=px(850)?3:width>=px(480)?2:1, gap=px(10);
                cards.SuspendLayout();
                foreach(Control card in cards.Controls){
                    card.Margin=new Padding(0,0,gap,gap);
                    card.Size=new Size(Math.Max(px(110),(width-(gap*columns))/columns),px(84));
                }
                cards.ResumeLayout(true);
                intro.MaximumSize=new Size(width,0);
            }finally{sizing=false;}
        };
        settingsLanding.ClientSizeChanged+=delegate{reflow();};
        settingsDetail.SizeChanged+=delegate{reflow();};
        settingsDetail.VisibleChanged+=delegate{reflow();};
        settingsHost.VisibleChanged+=delegate{reflow();RefreshSettingsOverview();};
        settingsLanding.VisibleChanged+=delegate{reflow();RefreshSettingsOverview();};
        reflow();
    }
}
