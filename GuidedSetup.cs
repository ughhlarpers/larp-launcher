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
        string shaders=Path.Combine(folder,"shader-replace");
        folder=IceAmd.Bin(folder);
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
        play.Text=configured || (lastPlay!=null && File.Exists(game.Text))?"play":"set up game";setup.Visible=configured;
        if(homeOptions!=null)homeOptions(configured);
        setup.AccessibleName=ready?"guided setup, ready to launch":"guided setup";
        ApplyHelp(setup);
    }
    internal async Task<Release> FindSetupRelease(string title, bool amd) {
        if (!File.Exists(title) || !String.Equals(Path.GetFileName(title), "game_scarlett_master.exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("choose the folder containing game_scarlett_master.exe");
        var rows = await Task.Run(() => Packages.Discover(amd, false));
        var release = rows.FirstOrDefault();
        if (release == null) throw new IOException("no verified Windows release found for this graphics card");
        return release;
    }

    internal async Task ApplySetup(string title, Release release) {
        if (!File.Exists(title)) throw new IOException("the game file is no longer available");
        string folder = Path.Combine(root, release.Folder);
        if (!Directory.Exists(folder)) await Task.Run(() => Packages.Install(root, release));
        if (!HasRuntimeFiles(folder))
            throw new IOException("the installed runtime is incomplete; check the version folder before retrying");
        game.Text = title;
        channel.SelectedIndex = release.amdChannel ? 1 : 0;
        provider.SelectedIndex = 0;
        Versions(release.Folder);
        SaveProfile();
        Page(home);
        EnabledState();
        status.Text = "ready to play · " + release.Folder;
    }

    async void OptionalSetup(Form owner, bool nvidia) {
        using(var dialog=new LauncherWindow {Text="optional setup",Font=Font,BackColor=Color.Black,ForeColor=Color.WhiteSmoke,
                ClientSize=new Size(570,460),StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false}) {
            var panel=new FlowLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(16),FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=false};
            dialog.Controls.Add(panel);
            Action<string> explain=text=>panel.Controls.Add(new Label {Text=text,AutoSize=true,MaximumSize=new Size(510,0)});
            var result=new Label {AutoSize=true,MaximumSize=new Size(510,0)};
            bool installing=false;
            Action<string,string> addInstaller=(label,arguments)=>{
                var button=Btn(label); panel.Controls.Add(button);
                button.Click+=async delegate {
                    string winget=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WindowsApps","winget.exe");
                    if(!File.Exists(winget)){result.Text="Windows Package Manager is missing. Use the publisher links in the guide.";return;}
                    if(MessageBox.Show(dialog,"Install "+label+" on this PC using Windows Package Manager? The installer may ask for administrator permission.",
                        "optional install",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                    installing=true;panel.Enabled=false;
                    try {
                        using(var proc=Process.Start(new ProcessStartInfo(winget,"install --source winget --exact --id "+arguments){UseShellExecute=false})){
                            result.Text="waiting for the installer…";
                            await Task.Run(()=>proc.WaitForExit());
                            result.Text=proc.ExitCode==0?"installer finished": "installer exit code "+proc.ExitCode+". Check the installer output or open the guide.";
                        }
                    }catch(Exception ex){result.Text=ex.Message;}
                    finally{installing=false;panel.Enabled=true;}
                };
            };
            Action<string,Action> action=(label,run)=>{var b=Btn(label);panel.Controls.Add(b);b.Click+=delegate{try{run();}catch(Exception ex){result.Text=ex.Message;}};};
            if(nvidia){
                explain("optional NVIDIA driver profile · applies to all copies named larp.exe and game_scarlett_master.exe. Export existing custom profiles in Inspector first.");
                addInstaller("nvidia profile inspector","Orbmu2k.nvidiaProfileInspector");
                action("open cnf profile in inspector",delegate{
                    string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WinGet","Links","nvidiaProfileInspector.exe");
                    if(!File.Exists(exe))using(var pick=new OpenFileDialog{Title="select NVIDIA Profile Inspector",Filter="NVIDIA Profile Inspector|nvidiaProfileInspector.exe"}){
                        if(pick.ShowDialog(dialog)!=DialogResult.OK)return;
                        exe=pick.FileName;
                    }
                    if(MessageBox.Show(dialog,"Import cnf into the NVIDIA driver? This sets 0x001ABC0F to 0x80000000 for both executable names.",
                        "apply optional driver profile",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                    Process.Start(new ProcessStartInfo(exe,"-mergeImport \""+SetupResource("cnf.nip")+"\""){UseShellExecute=true});
                });
                action("profile instructions and undo",()=>Process.Start("notepad.exe","\""+SetupResource("nvidia-guide.txt")+"\""));
            }
            action("windows graphics preferences",()=>Process.Start("ms-settings:display-advancedgraphics"));
            explain("source builds only · prebuilt runtimes can skip these tools. The C++ workload includes the Windows SDK with the x64 shader compiler.");
            addInstaller("rustup","Rustlang.Rustup");
            addInstaller("visual studio 2022 c++ build tools","Microsoft.VisualStudio.2022.BuildTools --override \"--wait --passive --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended\"");
            action("source build instructions",()=>Process.Start(SetupResource("source-build-tools.html")));
            panel.Controls.Add(result);
            dialog.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(installing)e.Cancel=true;};
            await Inline(dialog);
        }
    }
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
    async void ShowGuidedSetup() {
        using (var dialog = new LauncherWindow { Text="guided setup", Font=Font, BackColor=Color.Black, ForeColor=Color.WhiteSmoke,
                ClientSize=new Size(530,330), FormBorderStyle=FormBorderStyle.FixedDialog, MaximizeBox=false, MinimizeBox=false,
                StartPosition=FormStartPosition.CenterParent, AutoScaleMode=AutoScaleMode.Dpi }) {
            var list = new FlowLayoutPanel { Dock=DockStyle.Fill, FlowDirection=FlowDirection.TopDown, WrapContents=false,
                Padding=new Padding(18), AutoScroll=false };
            dialog.Controls.Add(list);
            var path = new TextBox { Width=465, ReadOnly=true, Text=File.Exists(game.Text)?Path.GetDirectoryName(game.Text):"" };
            var browse = Btn("choose game folder");
            var gpu = List(); gpu.Width=220; Choices(gpu,"nvidia","amd"); gpu.SelectedIndex=channel.SelectedIndex>0?1:0;
            var message = new Label { AutoSize=true, MaximumSize=new Size(460,0), Text="choose the folder that contains game_scarlett_master.exe. we’ll find the matching build." };
            var next = Btn("check setup");
            var tools=Btn("optional tools and driver setup");tools.Click+=delegate {OptionalSetup(dialog,gpu.SelectedIndex==0);};
            foreach (var item in new Control[]{new Label{Text="game folder",AutoSize=true},path,browse,
                    new Label{Text="graphics card",AutoSize=true},gpu,message,next,tools}) list.Controls.Add(item);
            var issue=new Label{AutoSize=true,MaximumSize=new Size(470,0),ForeColor=Color.Wheat};
            var fix=Btn("remove invalid game_dir option");list.Controls.Add(issue);list.Controls.Add(fix);
            string ini=Path.Combine(root,"options.ini"),original="";
            Action inspect=delegate{
                try{
                    original=ReadPackageOptions(ini);fix.Visible=LegacyGameDir.IsMatch(original);
                    var findings=GameFileIssue(path.Text);
                    issue.Text=findings+(fix.Visible?"\npackage options.ini contains game_dir, which upstream rejects.":"");
                    issue.Visible=issue.Text.Length>0;
                }catch(Exception ex){fix.Visible=false;issue.Visible=true;issue.Text="file check unavailable: "+ex.Message;}
            };
            fix.Click+=delegate{
                if(MessageBox.Show(dialog,"Remove game_dir entries from the package options.ini? A backup is kept beside the file. Your game files stay in place.","repair package options",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                try{FixPackageOptions(ini,original);inspect();message.Text="package options repaired; backup saved beside options.ini";}catch(Exception ex){message.Text=ex.Message;}
            };
            path.TextChanged+=delegate{inspect();};inspect();
            Release reviewed=null;
            bool working=false;
            Action reset=delegate {reviewed=null;next.Text="check setup";message.Text="check the release for this folder and graphics card.";};
            gpu.SelectedIndexChanged+=delegate { reset(); };
            browse.Click+=delegate {
                using(var pick=new FolderBrowserDialog {Description="choose the folder containing game_scarlett_master.exe",ShowNewFolderButton=false,SelectedPath=path.Text}) {
                    if(pick.ShowDialog(dialog)==DialogResult.OK){path.Text=pick.SelectedPath;reset();}
                }
            };
            next.Click+=async delegate {
                if(working)return;
                working=true; busy=true;
                tools.Enabled=next.Enabled=browse.Enabled=gpu.Enabled=false;
                try {
                    string title=Path.Combine(path.Text,"game_scarlett_master.exe");
                    if(path.Text.Length==0)throw new IOException("choose your game folder first");
                    if(reviewed==null){
                        message.Text="checking official releases…";
                        reviewed=await FindSetupRelease(title,gpu.SelectedIndex==1);
                        var asset=Packages.WindowsAsset(reviewed);
                        bool exists=Directory.Exists(Path.Combine(root,reviewed.Folder));
                        message.Text=(exists ? "use installed runtime " : "download and verify ") + asset.name +
                            (exists ? "" : " (" + (asset.size/1048576.0).ToString("0.0") + " MiB)") +
                            Environment.NewLine + Path.Combine(root,reviewed.Folder);
                        next.Text="finish setup";
                    }else{
                        message.Text="preparing the runtime…";
                        await ApplySetup(title,reviewed);
                        working=false;
                        dialog.Close();
                    }
                }catch(Exception ex){reviewed=null;next.Text="check setup";message.Text=ex.Message;}
                finally {working=false;busy=false;tools.Enabled=next.Enabled=browse.Enabled=gpu.Enabled=true;EnabledState();}
            };
            dialog.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(working)e.Cancel=true;};
            await Inline(dialog);
        }
    }
}
