using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class Launcher {
    string SetupResource(string name) {
        string folder=Directory.CreateDirectory(Path.Combine(root,"profile","setup")).FullName;
        string target=Path.Combine(folder,name);
        string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var stream=typeof(Launcher).Assembly.GetManifestResourceStream(name))
            using(var file=File.Create(temp))stream.CopyTo(file);
            if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
            return target;
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
    static bool HasRuntimeFiles(string folder) {
        folder=IceAmd.Bin(folder);
        string shaders=Path.Combine(folder,"shader-replace");
        return File.Exists(Path.Combine(folder,"larp.exe")) && File.Exists(Path.Combine(folder,"D3D12","D3D12Core.dll")) &&
            Directory.Exists(shaders) && Directory.EnumerateFiles(shaders,"*.dxil").Any();
    }
    readonly Button setup=Btn("guided setup");
    Image readyCheck;
    Action<bool> homeOptions;
    void RefreshSetupStatus(){
        bool ready=false;
        try{
            ready=File.Exists(game.Text) && String.Equals(Path.GetExtension(game.Text),".exe",StringComparison.OrdinalIgnoreCase) &&
                version.SelectedIndex>=0 && HasRuntimeFiles(Path.Combine(root,version.Text));
        }catch(IOException){}catch(UnauthorizedAccessException){}
        setup.Tag=ready;setup.Image=ready?readyCheck:null;
        bool configured=ready;
        if(homeOptions!=null)homeOptions(configured);
        else{
            play.Text=lastPlay!=null && File.Exists(game.Text)?"play again":configured?"play":"set up game";
            setup.Visible=configured;
        }
        setup.AccessibleName=ready?"guided setup, ready to launch":"guided setup";
        ApplyHelp(setup);
    }
    Task<HardwareProfile> hardwareRead;
    Task<HardwareProfile> LocalHardware() { return hardwareRead ?? (hardwareRead=Task.Run(()=>HardwareProfile.Detect())); }

    static readonly Regex LegacyGameDir=new Regex(@"^[ \t]*game_dir[ \t]*=[^\r\n]*(?:\r\n|\n|\r|$)",RegexOptions.Multiline|RegexOptions.IgnoreCase);
    static string ReadPackageOptions(string file){
        if(!File.Exists(file))return "";
        if(new FileInfo(file).Length>1048576 || (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return "";
        return Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(file));
    }
    internal static void FixPackageOptions(string file,string reviewed){
        if(!LegacyGameDir.IsMatch(reviewed)||ReadPackageOptions(file)!=reviewed)throw new IOException("package options changed. reopen guided setup and review again.");
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllBytes(temp,Encoding.GetEncoding(28591).GetBytes(LegacyGameDir.Replace(reviewed,"")));
            File.Replace(temp,file,file+"."+Guid.NewGuid().ToString("N")+".bak");
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static string GameFileIssue(string folder){
        if(!File.Exists(Path.Combine(folder,"game_scarlett_master.exe")))return "";
        var graphics=new FileInfo(Path.Combine(folder,"data","ttdb","graphics","ttdb_graphics.ttpf"));
        if(graphics.Exists && graphics.Length==34411776)return "";
        return "graphics database missing or unexpected size. Choose a complete game folder, or restore data\\ttdb\\graphics\\ttdb_graphics.ttpf from your own matching copy (upstream reference: 34,411,776 bytes).";
    }
    void ShowGuidedSetup(){OpenHardwareSetup(true);}
    void ShowHardwareMatch(){OpenHardwareSetup(false);}

    async void OpenHardwareSetup(bool configuring) {
        if(busy)return;
        busy=true;EnabledState();
        status.Text="reading graphics hardware…";
        try {
            var pc=await LocalHardware();
            if(IsDisposed || Disposing)return;
            using(var dialog=new LauncherWindow {Text=configuring?"game setup":"hardware match", Font=Font,BackColor=Color.Black,ForeColor=Color.WhiteSmoke,
                    ClientSize=new Size(620,470), StartPosition=FormStartPosition.CenterParent, AutoScaleMode=AutoScaleMode.Dpi}) {
                var content=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(12,8,12,8)};
                content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                content.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                dialog.Controls.Add(content);
                var heading=new Label{Name="setupStep",AutoSize=true,Dock=DockStyle.Fill,Padding=new Padding(0,4,0,8)};
                content.Controls.Add(heading,0,0);
                var body=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
                content.Controls.Add(body,0,1);
                var gamePage=SetupStepPage(body);var buildPage=SetupStepPage(body);var reviewPage=SetupStepPage(body);
                var folder=new TextBox{Name="setupFolder",ReadOnly=true,Text=File.Exists(game.Text)?Path.GetDirectoryName(game.Text):"",
                    BackColor=Color.FromArgb(24,24,24),ForeColor=Color.WhiteSmoke,AccessibleName="Game folder"};
                var choose=Btn("Choose game folder");choose.Name="setupChooseFolder";
                SetupStepRow(gamePage,null,SetupCaption("Choose the folder containing your own game_scarlett_master.exe and its data folder."));
                SetupStepRow(gamePage,"Game folder",folder);SetupStepRow(gamePage,null,choose);
                var adapter=List(false);adapter.AccessibleName="graphics card";
                adapter.Items.AddRange(pc.Adapters.ToArray());
                if(pc.Adapters.Count==1)adapter.SelectedIndex=0;
                SetupStepRow(buildPage,"Graphics card",adapter);
                var target=List(false);target.AccessibleName="comparison resolution";
                target.Items.AddRange(new[]{"Game setting","1920x1080","2560x1440","3840x2160"});
                if(!String.IsNullOrEmpty(resolution.Text) && !target.Items.Contains(resolution.Text))target.Items.Add(resolution.Text);
                target.SelectedItem=target.Items.Contains(resolution.Text)?resolution.Text:"Game setting";
                SetupStepRow(buildPage,"Compare at",target);
                var system=SetupCaption("");if(!configuring)SetupStepRow(buildPage,null,system);
                var summary=SetupCaption("");SetupStepRow(buildPage,null,summary);
                var options=List(false);options.Name="setupRuntime";options.AccessibleName="runtime build";
                var manual=new CheckBox{Text="Show builds with installation tests only",AutoSize=true};
                var locate=Btn("Use an existing runtime…");
                if(configuring){SetupStepRow(buildPage,"Build",options);SetupStepRow(buildPage,null,manual);SetupStepRow(buildPage,null,locate);}
                LocalRuntime local=null;
                var chosenFolder=SetupCaption("");var chosenBuild=SetupCaption("");var detail=SetupCaption("");
                SetupStepRow(reviewPage,"Game folder",chosenFolder);SetupStepRow(reviewPage,"Build",chosenBuild);
                SetupStepRow(reviewPage,null,detail);
                var optional=Btn("Optional graphics setup");optional.Name="setupOptional";
                SetupStepRow(reviewPage,null,optional);
                SetupStepRow(reviewPage,null,SetupCaption("You can finish now and review graphics setup later in Settings."));
                var fix=Btn("Repair package option");SetupStepRow(reviewPage,null,fix);
                var message=SetupCaption("");message.Name="setupMessage";message.ForeColor=Color.Wheat;
                content.Controls.Add(message,0,2);
                var buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true,Margin=Padding.Empty};
                content.Controls.Add(buttons,0,3);
                var back=Btn("Back");back.Name="setupBack";
                var next=Btn("Next");next.Name="setupNext";
                var apply=Btn("Finish setup");apply.Name="setupFinish";var close=Btn(configuring?"Cancel":"Done");close.Name="setupCancel";
                buttons.Controls.AddRange(new Control[]{back,next,apply,close});
                bool working=false;
                int step=configuring?0:1;
                string finishedBuild=null;
                string reviewedIni="",ini=Path.Combine(root,"options.ini");
                Action updateDetails=delegate{
                    gamePage.Parent.Visible=configuring && step==0;
                    buildPage.Parent.Visible=step==1;
                    reviewPage.Parent.Visible=configuring && step==2;
                    heading.Text=!configuring?"Hardware match":new[]{"Step 1 of 3 · Game files","Step 2 of 3 · Choose a build","Step 3 of 3 · Review and finish"}[step];
                    back.Visible=configuring && step>0;next.Visible=configuring && step<2;apply.Visible=configuring && step==2;
                    if(!configuring)return;
                    bool titleFound=folder.Text.Length>0 && File.Exists(Path.Combine(folder.Text,"game_scarlett_master.exe"));
                    bool folderReady=false;
                    string issue="";
                    try{
                        if(titleFound){
                            var sourceData=new FileInfo(Path.Combine(folder.Text,"data","ttdb","graphics","ttdb_graphics.ttpf"));
                            folderReady=sourceData.Exists && sourceData.Length>0;
                            issue=GameFileIssue(folder.Text);
                        }else if(folder.Text.Length>0)issue="The selected folder does not contain game_scarlett_master.exe.";
                        reviewedIni=ReadPackageOptions(ini);fix.Visible=LegacyGameDir.IsMatch(reviewedIni);
                    }catch(IOException ex){issue=ex.Message;}catch(UnauthorizedAccessException ex){issue=ex.Message;}
                    var item=options.SelectedItem as Release;
                    var existing=options.SelectedItem as LocalRuntime;
                    chosenFolder.Text=folder.Text;
                    chosenBuild.Text=options.SelectedItem==null?"":options.SelectedItem.ToString();
                    detail.Text=item!=null?CuratedCatalog.Receipt(item)+"\nDownload "+item.assets[0].name+" · "+(item.assets[0].size/1048576.0).ToString("0.0")+" MiB.":
                        existing!=null?"Finish setup copies the runtime and checks its files against the original package.":
                        "Finish setup uses your installed build.";
                    bool buildReady=options.SelectedIndex>=0 && pc.WindowsX64;
                    if(step==0)message.Text=issue.Length>0?issue:folderReady?"Game files found. Choose Next to select a build.":"";
                    else if(step==1)message.Text=!pc.WindowsX64?"The available builds require 64-bit Windows.":
                        buildReady?"Choose Next to review this build.":options.Items.Count>0?"Choose a build to continue.":
                        manual.Visible?"To see more options, select “Show builds with installation tests only,” or use an existing runtime.":
                        adapter.SelectedIndex<0 && adapter.Items.Count>0?"Select the graphics card you use for the game.":"Use an existing runtime to continue.";
                    else{
                        message.Text=issue;
                        if(LegacyGameDir.IsMatch(reviewedIni))message.Text+=(message.Text.Length==0?"":"\n")+"Package options contain an invalid game_dir setting.";
                    }
                    next.Enabled=!working && folderReady && (step==0 || buildReady);apply.Enabled=!working && folderReady && buildReady;
                };
                Action updateMatch=delegate{
                    var gpu=adapter.SelectedItem as AdapterInfo;
                    system.Text="Windows "+(pc.Os.Length>0?pc.Os:"version unknown")+" · "+(pc.Cpu.Length>0?pc.Cpu:"CPU unknown")+
                        (pc.RamGiB>0?" · "+pc.RamGiB+" GiB RAM":"")+(gpu!=null?" · driver "+gpu.Driver:"");
                    Release recommended;
                    string reason=CuratedCatalog.Recommendation(pc,gpu,target.Text,out recommended);
                    if(pc.Adapters.Count==0 && pc.WindowsX64)reason="Windows could not identify a graphics adapter. You can use an installed build.";
                    var available=CuratedCatalog.ForAdapter(pc,gpu);
                    if(pc.WindowsX64 && gpu!=null && available.Count==0)
                        reason=configuring?"No catalog build has a gameplay test for this GPU family.":reason+" No catalog download has passed gameplay testing for this GPU family.";
                    summary.Text=reason;
                    if(configuring){
                        string keep=options.SelectedItem as string;
                        var previous=options.SelectedItem as Release;
                        var selectedLocal=options.SelectedItem as LocalRuntime;
                        options.Items.Clear();
                        foreach(string id in version.Items)if(HasRuntimeFiles(Path.Combine(root,id)))options.Items.Add(id);
                        foreach(var release in available)if(!options.Items.Contains(release.Folder))options.Items.Add(release);
                        var extra=CuratedCatalog.InstallOnly(pc,gpu).Where(r=>!options.Items.Contains(r.Folder)).ToList();
                        manual.Visible=extra.Count>0;
                        if(manual.Checked)foreach(var release in extra)options.Items.Add(release);
                        if(local!=null)options.Items.Add(local);
                        if(keep!=null && options.Items.Contains(keep))options.SelectedItem=keep;
                        else if(selectedLocal!=null && selectedLocal==local)options.SelectedItem=selectedLocal;
                        else if(version.SelectedIndex>=0 && options.Items.Contains(version.Text))options.SelectedItem=version.Text;
                        else{
                            var selected=options.Items.OfType<Release>().FirstOrDefault(x=>(previous!=null && previous.Folder==x.Folder) || (recommended!=null && recommended.Folder==x.Folder));
                            if(selected!=null)options.SelectedItem=selected;
                        }
                    }
                    updateDetails();
                };
                adapter.SelectedIndexChanged+=delegate{manual.Checked=false;updateMatch();};target.SelectedIndexChanged+=delegate{updateMatch();};
                manual.CheckedChanged+=delegate{updateMatch();};
                options.SelectedIndexChanged+=delegate{updateDetails();};
                folder.TextChanged+=delegate{updateDetails();};
                back.Click+=delegate{
                    if(working || step<=0)return;
                    step--;updateDetails();
                    if(step==0)choose.Focus();else options.Focus();
                };
                next.Click+=delegate{
                    updateDetails();
                    if(working || step>=2 || !next.Enabled)return;
                    step++;updateDetails();
                    if(step==2)apply.Focus();else if(adapter.SelectedIndex<0 && adapter.Items.Count>0)adapter.Focus();else options.Focus();
                };
                locate.Click+=async delegate{
                    if(working)return;
                    using(var pick=new OpenFileDialog{Title="Choose larp.exe in a supported Windows runtime",Filter="Installed LARP runtime|larp.exe",CheckFileExists=true}){
                        if(pick.ShowDialog(dialog)!=DialogResult.OK)return;
                        try{
                            working=true;content.Enabled=false;message.Text="Checking the runtime executable…";
                            string filename=pick.FileName;
                            local=await Task.Run(()=>LocalRuntime.Locate(filename));
                            string id=local.Build.Release().Folder;
                            if(options.Items.Contains(id)){
                                var verified=local.Build;local=null;
                                string installed=Path.Combine(IceAmd.Bin(Path.Combine(root,id)),"larp.exe");
                                if(!await Task.Run(()=>Imports.Hash(installed)==verified.BinSha))
                                    throw new IOException("An existing build already uses this folder with a different executable. Its files have been preserved.");
                                updateMatch();options.SelectedItem=id;
                            }else{updateMatch();options.SelectedItem=local;}
                            working=false;updateDetails();
                        }catch(Exception ex){working=false;updateDetails();message.Text=ex.Message;}
                        finally{content.Enabled=true;}
                    }
                };
                choose.Click+=delegate{
                    using(var pick=new FolderBrowserDialog {Description="Choose the folder containing game_scarlett_master.exe",SelectedPath=folder.Text,ShowNewFolderButton=false})
                        if(pick.ShowDialog(dialog)==DialogResult.OK)folder.Text=pick.SelectedPath;
                };
                optional.Click+=delegate{var gpu=adapter.SelectedItem as AdapterInfo;OptionalSetup(dialog,gpu!=null && gpu.Vendor=="nvidia");};
                fix.Click+=delegate{
                    if(MessageBox.Show(dialog,"Remove invalid game_dir entries from package options? A backup is kept beside options.ini.","repair package options",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                    try{FixPackageOptions(ini,reviewedIni);updateDetails();}catch(Exception ex){message.Text=ex.Message;}
                };
                apply.Click+=async delegate{
                    updateDetails();
                    if(working || step!=2 || !apply.Enabled)return;
                    var release=options.SelectedItem as Release;
                    var existing=options.SelectedItem as LocalRuntime;
                    string id=release!=null?release.Folder:existing!=null?existing.Build.Release().Folder:options.SelectedItem as string;
                    string title=Path.Combine(folder.Text,"game_scarlett_master.exe");
                    try{
                        if(id==null || !File.Exists(title))throw new IOException("Choose your game folder and runtime.");
                        if(GameSession.Find(title,HasPackage()?PackageExe:null).Count!=0)throw new IOException("Close the current game before changing its setup.");
                        working=true;content.Enabled=false;
                        if(release!=null){
                            if(manual.Checked)CuratedCatalog.ConfirmInstallOnly(release,pc,adapter.SelectedItem as AdapterInfo);
                            message.Text="Downloading and checking the build…";await Task.Run(()=>InstallBuild(release));
                        }else if(existing!=null){
                            message.Text="Copying and verifying the local runtime…";await Task.Run(()=>existing.CopyInto(root));
                        }
                        if(!HasRuntimeFiles(Path.Combine(root,id)))throw new IOException("The installed runtime is incomplete.");
                        game.Text=title;
                        if(release!=null){int si=SourceIndex(release.source.Id);if(si>=0)provider.SelectedIndex=si;channel.SelectedIndex=release.amdChannel?1:0;}
                        Versions(id);
                        if(!String.Equals(version.SelectedItem as string,id,StringComparison.OrdinalIgnoreCase))throw new IOException("The selected build is no longer available. Go back and choose another build.");
                        WriteProfile(true);finishedBuild=id;
                        working=false;dialog.Close();
                    }catch(Exception ex){message.Text=ex.Message;}
                    finally{working=false;if(!dialog.IsDisposed)content.Enabled=true;}
                };
                close.Click+=delegate{dialog.Close();};
                dialog.FormClosing+=delegate(object sender,FormClosingEventArgs args){if(working)args.Cancel=true;};
                updateMatch();status.Text="";await Inline(dialog,!configuring);
                if(finishedBuild!=null && !IsDisposed && !Disposing){Page(home);status.Text="ready to play · "+BuildCaption(finishedBuild);}
            }
        }catch(Exception ex){status.Text=ex.Message;}
        finally{busy=false;if(!IsDisposed)EnabledState();}
    }

    static TableLayoutPanel SetupStepPage(Panel host){
        var viewport=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=Padding.Empty};
        var grid=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=2};
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        viewport.Controls.Add(grid);host.Controls.Add(viewport);return grid;
    }
    static Label SetupCaption(string text){
        return new Label{Text=text,AutoSize=true,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(0,3,0,5)};
    }
    static void SetupStepRow(TableLayoutPanel grid,string title,Control control){
        int row=grid.RowCount++;grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        if(title!=null)grid.Controls.Add(new Label{Text=title,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(0,4,12,4)},0,row);
        if(control is Button || control is CheckBox)control.Anchor=AnchorStyles.Left;
        control.Margin=new Padding(0,3,0,5);
        grid.Controls.Add(control,title==null?0:1,row);
        if(title==null)grid.SetColumnSpan(control,2);
        if(control is TextBox)control.Dock=DockStyle.Fill;
    }
}
