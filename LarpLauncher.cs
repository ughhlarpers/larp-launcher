using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

public class Asset {
    public string name, digest, browser_download_url;
    public long size;
}
public class Release {
    public string tag_name, name, html_url, body;
    internal bool fromCodeberg, amdChannel, dilih;
    internal Asset communityAsset;
    internal string communityRepo,iceBuild;
    internal string RepositoryUrl {get{return dilih?Packages.DilihRepository:Packages.Repository(fromCodeberg);}}
    internal string Folder { get { return iceBuild!=null?iceBuild:communityAsset!=null?"import-"+communityAsset.digest.Substring(7,16).ToLowerInvariant():tag_name.Substring(1) + (prerelease && amdChannel ? "-preview" : "") + (dilih?"-dilih":amdChannel && !tag_name.Contains("-amd") ? "-amd" : ""); } }
    internal string PageUrl { get { return communityAsset!=null?"https://github.com/"+communityRepo+"/releases/tag/"+Uri.EscapeDataString(tag_name):RepositoryUrl + "/releases/tag/" + tag_name; } }
    public bool draft, prerelease;
    public Asset[] assets;
    public override string ToString() { return name ?? tag_name; }
}

static class Packages {
        internal const string DelusionRepo="DelusionalWizard/DelusionFix";
    internal static readonly Regex DilihTag=new Regex(@"\Av[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?\z");
    internal const string DilihRepository="https://github.com/RicerBoy/DropItLikeItsHot";
    internal static string CommunityRepo(string url) {
        var m=Regex.Match((url??"").Trim(),@"\Ahttps://github\.com/([a-z0-9-]+)/([a-z0-9_.-]+?)(?:\.git)?(?:/releases(?:/tag/[^?#]+)?)?/?(?:#[^\s]*)?\z",RegexOptions.IgnoreCase);
        if(!m.Success || m.Groups[2].Value=="." || m.Groups[2].Value=="..")throw new IOException("enter a public github repository or release page URL");
        return m.Groups[1].Value+"/"+m.Groups[2].Value;
    }
    internal static List<Release> CommunityReleases(string repo) {
        repo=CommunityRepo("https://github.com/"+repo);
        var found=new List<Release>();
        var json=new JavaScriptSerializer{MaxJsonLength=16000000};
        using(var client=Client()){
            for(int page=1;;page++){
                var rows=json.Deserialize<Release[]>(client.DownloadString("https://api.github.com/repos/"+repo+"/releases?per_page=100&page="+page));
                foreach(var row in rows.Where(r=>!r.draft && !r.prerelease && !String.IsNullOrEmpty(r.tag_name))){
                    foreach(var asset in row.assets??new Asset[0]){
                        if(String.IsNullOrEmpty(asset.name) || !asset.name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase) ||
                           asset.size<=0 || asset.size>4L*1024*1024*1024 || !Regex.IsMatch(asset.digest??"",@"\Asha256:[a-fA-F0-9]{64}\z"))continue;
                        Uri uri;
                        if(!Uri.TryCreate(asset.browser_download_url,UriKind.Absolute,out uri) || uri.GetLeftPart(UriPartial.Authority)!="https://github.com" ||
                           !String.Equals(Uri.UnescapeDataString(uri.AbsolutePath),"/"+repo+"/releases/download/"+row.tag_name+"/"+asset.name,StringComparison.OrdinalIgnoreCase))continue;
                        found.Add(new Release{tag_name=row.tag_name,name=row.tag_name+" · "+asset.name,communityRepo=repo,communityAsset=asset});
                    }
                }
                if(rows.Length<100)break;
            }
        }
        return found;
    }
    internal static string Repository(bool codeberg) {
        return codeberg ? "https://codeberg.org/gamingwithhomie/larp" : "https://github.com/larpcity/larp";
    }
    internal static string Digest(Release release, Asset asset) {
        if (!String.IsNullOrEmpty(asset.digest) || !release.fromCodeberg) return asset.digest;
        // Match the ZIP's own checksum. A release can also list hashes for its contents.
        string afterName = @"`\**[ \t]*(?:\([`0-9, .]+bytes\)[ \t]*[^\w\r\n`]*[ \t]*)?SHA-256:?[ \t]*`([A-Fa-f0-9]{64})`";
        var match = Regex.Match(release.body ?? "", "`" + Regex.Escape(asset.name) + afterName, RegexOptions.IgnoreCase);
        if(match.Success)return "sha256:" + match.Groups[1].Value;
        // Some Codeberg releases identify the full archive by platform in their notes.
        string version=release.tag_name.Split('-')[0];
        bool amd=release.amdChannel || release.tag_name.Contains("-amd");
        string gpu=amd?"amd":"nvidia";
        if(asset.name!="larp-"+version+"-windows-"+gpu+"-FULL.zip")return null;
        string label=amd?"AMD FULL":"NVIDIA FULL";
        if(amd && release.assets.Count(a=>a.name.EndsWith("-FULL.zip",StringComparison.OrdinalIgnoreCase))==1)
            label="(?:AMD FULL|Verify: FULL)";
        var hashes=Regex.Matches(release.body??"", @"(?im)^[ \t]*(?:-[ \t]+)?"+label+@"[ \t]+SHA-256:?[ \t]+`([a-f0-9]{64})`");
        if(hashes.Count==0){
            string platform=amd?"AMD":"NVIDIA";
            hashes=Regex.Matches(release.body??"", @"(?im)^[ \t]*SHA-256[ \t]+\(FULL\):[ \t]+"+platform+@"(?:[ \t]+FULL)?[ \t]+`([a-f0-9]{64})`");
        }
        return hashes.Count==1?"sha256:"+hashes[0].Groups[1].Value:null;
    }
    static readonly Regex Tag = new Regex(@"^v[0-9]+\.[0-9]+\.[0-9]+(?:-amd(?:-test\.[0-9]+)?)?$");
    public static bool IsVersion(string folder) { return IceAmd.IsBuild(folder) || Tag.IsMatch("v" + folder) || Regex.IsMatch(folder ?? "", @"\A(?:[0-9]+\.[0-9]+\.[0-9]+-amd(?:-test\.[0-9]+)?-preview|import-[a-f0-9]{16}|[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?-dilih)\z"); }
    public static string Display(string id) {
        if(IceAmd.IsBuild(id))return Launcher.BuildCaption(id);
        if(id==null || !id.StartsWith("import-") || !IsVersion(id))return id;
        if(File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,id,"larp-prewarm-v1.txt")))return "1.0.10 · offline warm-up";
        if(File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,id,"larp-input-v1.txt")))return "1.0.10 · mouse bindings";
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,id,"launcher-source.txt");
        return File.Exists(path)?File.ReadAllText(path).Replace("https://github.com/","")+" · "+id.Substring(7,6):id;
    }
    internal static WebClient Client() {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var client = new WebClient();
        client.Encoding = System.Text.Encoding.UTF8;
        client.Headers["User-Agent"] = "Larp-Windows-Launcher/1";
        client.Headers["Accept"] = "application/json";
        return client;
    }
    internal static Asset WindowsAsset(Release release) {
        string version = release.tag_name.Split('-')[0];
        bool amd = release.amdChannel || release.tag_name.Contains("-amd");
        string gpu = amd ? "amd" : "nvidia";
        string prefix = "larp-" + version + "-windows-" + gpu;
        var names = new List<string> { prefix + "-FULL.zip", prefix + ".zip" };
        if (amd && release.tag_name.Contains("-amd")) names.Insert(0,"larp-"+release.tag_name+"-windows-amd-FULL.zip");
        if(amd && !release.tag_name.Contains("-amd"))names.Add("larp-"+version+"-amd-windows-amd-FULL.zip");
        if (!amd) names.Add("larp-" + version + "-windows-FULL.zip");
        if (!amd || release.tag_name.Contains("-amd")) names.Add("larp.exe");
        if(release.dilih)names=new List<string>{"Larp-dilih-"+release.tag_name.Substring(1)+".zip"};
        foreach (string name in names) {
            var asset = release.assets.FirstOrDefault(a => a.name == name &&
                a.browser_download_url == release.RepositoryUrl + "/releases/download/" + release.tag_name + "/" + name &&
                Regex.IsMatch(Digest(release,a) ?? "", "^sha256:[a-fA-F0-9]{64}$") && a.size > 0);
            if (asset != null) return asset;
        }
        return null;
    }
    public static List<Release> Discover(bool amd, bool codeberg, bool dilih=false, bool amdTest=false) {
        var found = new List<Release>();
        var json = new JavaScriptSerializer { MaxJsonLength = 16000000 };
        using (var client = Client()) {
            int pageSize = codeberg ? 20 : 100;
            string endpoint = codeberg ? "https://codeberg.org/api/v1/repos/gamingwithhomie/larp/releases?limit=" : "https://api.github.com/repos/larpcity/larp/releases?per_page=";
            if(dilih)endpoint="https://api.github.com/repos/RicerBoy/DropItLikeItsHot/releases?per_page=";
            for (int page = 1; ; page++) {
                var rows = json.Deserialize<Release[]>(client.DownloadString(
                    endpoint + pageSize + "&page=" + page));
                foreach (var r in rows) {
                    r.fromCodeberg = codeberg;
                    r.dilih=dilih;
                    if (r.draft || !(dilih?DilihTag:Tag).IsMatch(r.tag_name) || r.assets == null) continue;
                    bool isAmd = r.tag_name.Contains("-amd");
                    if (r.prerelease != (amdTest && amd && !dilih) || (r.prerelease && !isAmd) || (!amd && isAmd)) continue;
                    r.amdChannel = amd;
                    if (WindowsAsset(r) != null) found.Add(r);
                }
                if (rows.Length < pageSize) break;
            }
        }
        return found.OrderByDescending(r => new Version(r.tag_name.Substring(1).Split('-')[0]))
            .ThenByDescending(r => r.tag_name.Contains("-test.") ? int.Parse(r.tag_name.Split('.').Last()) : int.MaxValue).ToList();
    }
    internal static void CopyTree(string source, string dest) {
        Directory.CreateDirectory(dest);
        foreach (string file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(dest, Path.GetFileName(file)));
        foreach (string dir in Directory.GetDirectories(source)) CopyTree(dir, Path.Combine(dest, Path.GetFileName(dir)));
    }
    public static void Install(string root, Release release) {
        if (!(release.dilih?DilihTag:Tag).IsMatch(release.tag_name)) throw new IOException("Unsupported release tag.");
        string dest = Path.Combine(root, release.Folder);
        if (Directory.Exists(dest)) throw new IOException("This version is already installed.");
        Asset asset = WindowsAsset(release);
        if (asset == null) throw new IOException("No verified Windows package for this release.");
        string temp = Directory.CreateDirectory(Path.Combine(root, ".install-" + Guid.NewGuid().ToString("N"))).FullName;
        try {
            string file = Path.Combine(temp, asset.name);
            using (var client = Client()) client.DownloadFile(asset.browser_download_url, file);
            if (new FileInfo(file).Length != asset.size || !Digest(release,asset).Equals("sha256:" + Imports.Hash(file), StringComparison.OrdinalIgnoreCase))
                throw new IOException("Download verification failed. Check releases and try again.");
            string stage = Directory.CreateDirectory(Path.Combine(temp, "runtime")).FullName;
            if (asset.name == "larp.exe") File.Move(file, Path.Combine(stage, "larp.exe"));
            else {
                Imports.Extract(file, stage);
                var bins = Directory.GetFiles(stage, "larp.exe", SearchOption.AllDirectories);
                if (bins.Length != 1) throw new IOException("Expected one larp.exe in the Windows package.");
                stage = Path.GetDirectoryName(bins[0]);
            }
            if(release.dilih && (!File.Exists(Path.Combine(stage,"D3D12","D3D12Core.dll")) ||
               !Directory.Exists(Path.Combine(stage,"shader-replace")) || !Directory.EnumerateFiles(Path.Combine(stage,"shader-replace"),"*.dxil").Any()))
                throw new IOException("The community package is missing its graphics runtime or replacement shaders.");
            Imports.Runtime(root,stage);
            Directory.Move(stage, dest);
        } finally { Imports.CleanInstallDirectory(temp); }
    }
    public static ProcessStartInfo LaunchInfo(string root, string ver, string file, string resolution, string mode, string input, string console) {
        if (!IsVersion(ver) || !File.Exists(file) || !String.Equals(Path.GetExtension(file), ".exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose an installed release and an existing game executable.");
        file = Path.GetFullPath(file);
        var info = new ProcessStartInfo(Path.Combine(IceAmd.Bin(Path.Combine(root,ver)),"larp.exe"),
            "run \"" + file + "\" --console " + console + " --execute") {
            WorkingDirectory = Path.GetDirectoryName(file), UseShellExecute = false
        };
        info.EnvironmentVariables["LARP_GAME_DIR"] = info.WorkingDirectory;
        if (resolution == "Game setting") info.EnvironmentVariables.Remove("LARP_RESOLUTION");
        else info.EnvironmentVariables["LARP_RESOLUTION"] = resolution;
        info.EnvironmentVariables["LARP_DISPLAY_MODE"] = mode;
        info.EnvironmentVariables["LARP_CONTROLS"] = input;
        return info;
    }
}

sealed partial class Launcher : LauncherWindow {
    readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    readonly string profile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "profile", "settings.json");
    readonly TableLayoutPanel settings = new TableLayoutPanel(), updates = new TableLayoutPanel();
    readonly TableLayoutPanel settingsMore=new TableLayoutPanel();
    readonly Panel settingsHost=new Panel(),buildsHost=new Panel();
    readonly TableLayoutPanel importPage=new TableLayoutPanel();
    readonly TableLayoutPanel installedPage=new TableLayoutPanel(), savesPage=new TableLayoutPanel(),playersPage=new TableLayoutPanel(),pointerPage=new TableLayoutPanel();
    Action<int> buildSection;
    const int InstalledPage=0, DownloadPage=1, ImportPage=2;
    TableLayoutPanel grid;
    readonly Panel home = new Panel{BackColor=Color.Transparent}, pages = new Panel{BackColor=Color.Transparent};
    readonly Label summary = new Label();
    readonly Button settingsTab = Btn("settings"), updatesTab = Btn("updates");
    readonly Button zipImport=Btn("import zip"), gitImport=Btn("import url");
    readonly TextBox repo=new TextBox();
    Dictionary<string,string> overrides=new Dictionary<string,string>();
    readonly TextBox game = new TextBox();
    readonly ComboBox version = List(), resolution = List(), mode = List(), input = List(), console = List(), channel = List(), provider = List(), releases = List();
    readonly Label status = new Label();
    readonly Button warm=Btn("warm up"),storage=Btn("storage");
    readonly Label warmth=new Label {AutoSize=true,Anchor=AnchorStyles.None,ForeColor=Color.Silver};
    readonly Button check = Btn("check releases"), install = Btn("Install"), play = Btn("Play game"), notes = Btn("Release notes");
    bool busy;
    const string LauncherReleasePage="https://github.com/ughhlarpers/larp-launcher/releases/latest";
    static readonly Version LauncherVersion=new Version(0,7,0);
    readonly Button updateNotice=Btn("launcher update available · view release");
    Version availableLauncher;
    DateTime checkLauncherAfter=DateTime.MinValue;
    bool gameWasRunning;
    static Version NewLauncherVersion(){
        using(var client=Packages.Client()){
            var release=new JavaScriptSerializer().Deserialize<Release>(client.DownloadString(
                "https://api.github.com/repos/ughhlarpers/larp-launcher/releases/latest"));
            Version version;
            if(release==null || release.draft || release.prerelease ||
               !Regex.IsMatch(release.tag_name??"", @"^v\d+\.\d+\.\d+$") ||
               !Version.TryParse(release.tag_name.Substring(1),out version))return null;
            return version>LauncherVersion?version:null;
        }
    }
    void NoticeDuringGame(){
        gameWasRunning=true;updateNotice.Visible=false;
    }
    async Task RefreshUpdateNotice(bool gameRunning){
        if(gameRunning){NoticeDuringGame();return;}
        if(gameWasRunning){checkLauncherAfter=DateTime.MinValue;gameWasRunning=false;}
        if(DateTime.UtcNow>=checkLauncherAfter){
            checkLauncherAfter=DateTime.UtcNow.AddHours(1);
            try{availableLauncher=await Task.Run(()=>NewLauncherVersion());}
            catch(Exception ex){Debug.WriteLine(ex.Message);checkLauncherAfter=DateTime.UtcNow.AddMinutes(10);}
        }
        if(IsDisposed || Disposing || gameWasRunning || Warmup.Active)return;
        if(availableLauncher!=null)updateNotice.Text="launcher v"+availableLauncher+" available · view release";
        updateNotice.Visible=availableLauncher!=null;
    }
    readonly FlowLayoutPanel sessions=new FlowLayoutPanel {AutoSize=true,Anchor=AnchorStyles.None,FlowDirection=FlowDirection.TopDown,WrapContents=false};
    readonly Timer sessionTimer=new Timer {Interval=3000};
    bool checking;
    string sessionKey;
    int monitoredPid;
    bool menuWasReady;
    readonly Button details=Btn("crash details");
    readonly Dictionary<int,DateTime> observed=new Dictionary<int,DateTime>();
    CrashReport lastCrash;
    readonly Button packagePlay=Btn("play existing series x");
    Process packageWindow;
    string PackageExe { get { return Path.Combine(root,"bin","larp.exe"); } }
    string PackageCommand { get { return Path.Combine(root,"series-x.cmd"); } }
    bool HasPackage() {
        return File.Exists(PackageExe) && File.Exists(PackageCommand) && File.Exists(Path.Combine(root,"bin","launch.ps1"));
    }
    void LaunchPackage() {
        try {
            if(playerId.Length!=0)throw new IOException("the package script uses its own saves; use managed play for this player");
            if(!HasPackage())throw new IOException("existing package missing: check series-x.cmd and the bin folder");
            if(packageWindow!=null && !packageWindow.HasExited)throw new IOException("the series x command window is already open");
            string config=Path.Combine(root,"game-dir.txt");
            if(!File.Exists(config))throw new IOException("run configure.cmd in the existing package first");
            string folder=(File.ReadLines(config).FirstOrDefault()??"").Trim();
            if(folder.Length==0)throw new IOException("choose a game folder with configure.cmd first");
            string title=Path.GetFullPath(Path.Combine(root,folder,"game_scarlett_master.exe"));
            if(!File.Exists(title))throw new IOException("game-dir.txt points to a missing game; run configure.cmd");
            if(GameSession.Find(title,PackageExe).Count!=0)throw new IOException("a game session is already running");
            if(packageWindow!=null)packageWindow.Dispose();
            packageWindow=Process.Start(new ProcessStartInfo(PackageCommand){WorkingDirectory=root,UseShellExecute=true,Verb="open"});
            NoticeDuringGame();
            status.Text="started existing series x package · log: logs\\play.log";
        }catch(Exception ex){status.Text=ex.Message;}
    }
    string CrashDirectory() {
        string cwd=File.Exists(game.Text)?Path.GetDirectoryName(Path.GetFullPath(game.Text)):root;
        return Storage.Resolve(ActiveDataRoot(),cwd);
    }
    string PackageData { get {return HasPackage()?Path.Combine(root,"data"):null;} }
    void ResetCrashResolution(CrashReport report) {
        if(GameSession.Find(game.Text,HasPackage()?PackageExe:null).Count>0)throw new IOException("close the game before resetting resolution settings");
        string folder=Path.GetFileName(report.FilePath).Equals("crashes.log",StringComparison.OrdinalIgnoreCase)
            ?Path.GetDirectoryName(report.FilePath):SaveImport.TitleFolder(game.Text,ActiveDataRoot());
        ClearResolution(folder);
        SaveProfile();
    }
    void ClearResolution(string folder) {
        PictureSettings.ResetResolution(Path.Combine(folder,"settings.ini"));
        SelectValue(resolution,"Game setting");
        foreach(string key in overrides.Keys.Where(k=>k.Equals("LARP_RESOLUTION",StringComparison.OrdinalIgnoreCase)).ToArray())overrides.Remove(key);
    }
    void ShowCrash(CrashReport report) {
        if(report==null){status.Text="no crash report found";return;}
        if(report.Show(this,report.ResetResolution || (report.Resolution!=null && resolution.Items.Contains(report.Resolution)))){
            if(report.ResetResolution){
                try{ResetCrashResolution(report);Page(home);status.Text="resolution reset · press play to use the console default";}
                catch(Exception ex){status.Text="reset incomplete: "+ex.Message;}
                return;
            }
            SelectValue(resolution,report.Resolution);SaveProfile();Page(home);status.Text="next launch uses "+report.Resolution;
        }
    }
    async Task RefreshSessions() {
        if(checking || IsDisposed)return;
        RefreshSetupStatus();RefreshStats();checking=true;string path=game.Text;
        try {
            var found=await Task.Run(()=>GameSession.Find(path,HasPackage()?PackageExe:null));
            if(IsDisposed || path!=game.Text)return;
            bool playing=found.Count!=0 || Warmup.Active || (packageWindow!=null && !packageWindow.HasExited &&
                DateTime.Now-packageWindow.StartTime<TimeSpan.FromSeconds(5));
            await RefreshUpdateNotice(playing);
            if(IsDisposed || path!=game.Text)return;
            if(!Visible && !gameWasRunning && !Warmup.Active){
                if(availableLauncher!=null)RestoreWindow();else Close();
                if(IsDisposed)return;
            }
            foreach(var s in found)observed[s.Id]=s.Start.ToUniversalTime().AddSeconds(-2);
            var warming=found.Select(s=>new {Session=s,State=Warmup.State(s)}).FirstOrDefault(x=>x.State=="ready" || x.State=="warming");
            warmth.Text=warming==null?"":warming.State=="ready"?"ready to play · choose return to game":"warming up · waiting for the game menu";
            if(warming!=null){monitoredPid=warming.Session.Id;menuWasReady=warming.State=="ready";}
            else if(monitoredPid!=0 && !found.Any(s=>s.Id==monitoredPid)){
                status.Text=menuWasReady?"warm-up session ended":"warm-up ended before readiness was confirmed · check crash logs in settings";
                monitoredPid=0;menuWasReady=false;
            }
            foreach(int id in observed.Keys.Where(id=>!found.Any(s=>s.Id==id)).ToArray()) {
                DateTime start=observed[id];observed.Remove(id);string dir=CrashDirectory();
                var report=await Task.Run(()=>CrashReport.Find(dir,id,start,PackageData));
                if(IsDisposed)return;
                if(report!=null){lastCrash=report;details.Visible=true;status.Text=report.Explanation;}
            }
            string key=String.Join("|",found.Select(s=>s.Id+"-"+s.Start.Ticks+"-"+s.HasWindow));
            if(sessionKey==key)return;
            sessionKey=key;
            while(sessions.Controls.Count>0)sessions.Controls[0].Dispose();
            foreach(var s in found) {
                var row=new FlowLayoutPanel {AutoSize=true,WrapContents=false};
                row.Controls.Add(new Label {Text="game running",AutoSize=true,Anchor=AnchorStyles.Left});
                Describe(row,"Build: "+s.VersionName(root)+" · process "+s.Id);
                if(s.HasWindow) {var show=Btn("return to game");show.Click+=delegate {try{s.Act(false);}catch(Exception ex){status.Text=ex.Message;}};row.Controls.Add(show);}
                var stop=Btn("close game");stop.Name="close-"+s.Id;stop.Click+=async delegate {
                    if(MessageBox.Show(this,"Have you saved your progress? Choose Yes to close the game.","close game",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    if(!closingGames.Add(s.Id))return;
                    stop.Enabled=false;
                    try{
                        status.Text="asking the game to close…";
                        if(await Task.Run(()=>s.RequestClose(8000)))status.Text="game closed";
                        else if(MessageBox.Show(this,"The game is still open. Force it to close? Unsaved progress can be lost. Choose No to leave it running.","force close game",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
                            Warmup.MarkEnding(s);
                            status.Text="closing game…";
                            await Task.Run(()=>s.Act(true));
                            if(status.Text=="closing game…")status.Text="game closed";
                        }else status.Text="game is still open";
                        await RefreshSessions();
                    }catch(Exception ex){status.Text=ex.Message;}
                    finally{closingGames.Remove(s.Id);if(!stop.IsDisposed)stop.Enabled=true;}
                };row.Controls.Add(stop);sessions.Controls.Add(row);
            }
        } catch(Exception ex){if(!IsDisposed)status.Text="session check: "+ex.Message;}
        finally {checking=false;}
    }
    readonly HashSet<int> closingGames=new HashSet<int>();
    static ComboBox List(bool formatBuild=true) {
        var box = new LauncherDropdown { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat,
            DrawMode = DrawMode.OwnerDrawFixed, BackColor = Color.FromArgb(28,28,28), ForeColor = Color.White };
        box.DisplayLabel=item=>formatBuild?Packages.Display(item.ToString()).ToLowerInvariant():item.ToString();
        box.DropDown+=delegate{
            int width=box.Width;
            foreach(object item in box.Items)width=Math.Max(width,TextRenderer.MeasureText(box.DisplayLabel(item),box.Font).Width+36);
            box.DropDownWidth=Math.Min(width,Screen.FromControl(box).WorkingArea.Width-32);
        };
        return box;
    }
    static Button Btn(string title) {
        var b = new LauncherButton { Text = title.ToLowerInvariant(), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.FromArgb(27,27,27), ForeColor = Color.WhiteSmoke, FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand, Padding = new Padding(10,3,10,3), UseMnemonic=false, UseVisualStyleBackColor = false };
        b.FlatAppearance.BorderSize = 0; return b;
    }
    Control activePage;
    void Page(Control page) {
        ChangeView(delegate{
        activePage=page;
        SelectArtwork(page.Tag as string ?? "home");
        home.Visible = page == home; settingsHost.Visible = page == settingsHost; buildsHost.Visible = page == buildsHost;
        page.BringToFront();
        settingsTab.Text = page == settingsHost ? "← back" : "settings";
        updatesTab.Text = page == buildsHost ? "← back" : "builds";
        status.Text = "";
        UpdatePlaySummary();
        AcceptButton = page == home ? play : null;
        });
    }
    Action<int> Sections(Panel host,Control[] content,string[] titles){
        host.Dock=DockStyle.Fill;pages.Controls.Add(host);
        var frame=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));frame.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var body=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
        body.Controls.AddRange(content);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true};
        var buttons=titles.Select(t=>Btn(PlayerLabels.Get(t))).ToArray();bar.Controls.AddRange(buttons);
        frame.Controls.Add(bar,0,0);frame.Controls.Add(body,0,1);host.Controls.Add(frame);
        Action<int> show=index=>ChangeView(delegate{
            host.Tag=titles[index];
            if(activePage==host)SelectArtwork(titles[index]);
            for(int i=0;i<content.Length;i++){
                content[i].Visible=i==index;
                buttons[i].FlatAppearance.BorderColor=i==index?LauncherStyle.Accent:LauncherStyle.Edge;
            }
            status.Text="";
        });
        for(int i=0;i<buttons.Length;i++){
            int index=i;
            buttons[i].Click+=async delegate{
                show(index);
                if(host==buildsHost && index==DownloadPage && !busy && releases.Items.Count==0)await CheckReleases("");
            };
        }
        show(0);return show;
    }
    void Actions(string label,params Button[] buttons){
        var actions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true,Margin=Padding.Empty};
        actions.Controls.AddRange(buttons);Row(label,actions);
    }
    static void Choices(ComboBox box, params string[] names) { box.Items.AddRange(names); box.SelectedIndex = 0; }
    const string CustomSize = "custom size…";
    internal static bool ValidSize(string size) {
        var match=Regex.Match(size??"",@"\A([1-9][0-9]{0,4})x([1-9][0-9]{0,4})\z");
        return match.Success && int.Parse(match.Groups[1].Value)<=16384 && int.Parse(match.Groups[2].Value)<=16384;
    }
    static void SelectValue(ComboBox box, string value) {
        if(box.Items.Contains(CustomSize) && ValidSize(value) && !box.Items.Contains(value))
            box.Items.Insert(box.Items.IndexOf(CustomSize),value);
        if(value!=null && box.Items.Contains(value))box.SelectedItem=value;
    }
    static void CustomSizes(ComboBox box) {
        if(!box.Items.Contains(CustomSize))box.Items.Add(CustomSize);
        string previous=box.Text;
        box.DropDown+=delegate{previous=box.Text;};
        box.SelectionChangeCommitted+=delegate{
            if(!Equals(box.SelectedItem,CustomSize)){previous=Convert.ToString(box.SelectedItem);return;}
            using(var dialog=new LauncherWindow{Text="custom resolution",AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
                StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false}){
                var panel=new FlowLayoutPanel{AutoSize=true,Padding=new Padding(12)};
                string[] parts=(ValidSize(previous)?previous:"3440x1440").Split('x');
                var width=new NumericUpDown{AccessibleName="width",Minimum=1,Maximum=16384,Value=int.Parse(parts[0]),Width=80};
                var height=new NumericUpDown{AccessibleName="height",Minimum=1,Maximum=16384,Value=int.Parse(parts[1]),Width=80};
                var ok=Btn("use size");ok.DialogResult=DialogResult.OK;
                panel.Controls.AddRange(new Control[]{width,new Label{Text="×",AutoSize=true},height,ok});
                dialog.Controls.Add(panel);dialog.AcceptButton=ok;
                string selected=dialog.ShowDialog(box.FindForm())==DialogResult.OK?width.Value+"x"+height.Value:previous;
                box.BeginInvoke(new Action(delegate{SelectValue(box,selected);box.Text=selected;}));
            }
        };
    }
    void Row(string label, Control field, Control extra = null) {
        int r = grid.RowCount++;
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(new Label { Text = label.ToLowerInvariant(), ForeColor=Color.Silver, AutoSize = true, Anchor = AnchorStyles.Left }, 0, r);
        field.Margin = new Padding(4,5,4,5);
        grid.Controls.Add(field, 1, r);
        if (extra == null) grid.SetColumnSpan(field, 2); else grid.Controls.Add(extra, 2, r);
    }
    readonly CheckBox latestInstalled=new CheckBox {Text="automatically update runtime",AutoSize=true,Checked=true};
    readonly CheckBox privateCache=new CheckBox{Text="separate cache for this build",AutoSize=true};
    readonly CheckBox titleDetails=new CheckBox{Text="show runtime details in game title",AutoSize=true};
    readonly HashSet<string> separateCaches=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string CacheFor(string build){
        if(Packages.IsVersion(build) && separateCaches.Contains(build))
            return Path.Combine(Path.GetDirectoryName(profile),"build-caches",build);
        string shared;if(!overrides.TryGetValue("LARP_CACHE_DIR",out shared))shared=Environment.GetEnvironmentVariable("LARP_CACHE_DIR");
        return String.IsNullOrWhiteSpace(shared)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"larp","cache"):shared;
    }
    void ApplyCache(ProcessStartInfo info,string build){
        if(playerId.Length!=0)info.EnvironmentVariables["LARP_DATA_DIR"]=ActiveDataRoot();
        if(separateCaches.Contains(build))info.EnvironmentVariables["LARP_CACHE_DIR"]=CacheFor(build);
    }
    bool IsPrewarm(string id) {
        return File.Exists(Path.Combine(root,id,"larp-prewarm-v1.txt"));
    }
    void SelectLatestInstalled() {
        if(!latestInstalled.Checked || provider.SelectedIndex>=4 || version.Text.StartsWith("import-"))return;
        if(IceAmd.IsBuild(version.Text)){
            if(provider.SelectedIndex==3)SelectValue(version,version.Items.Cast<string>().Where(IceAmd.IsBuild)
                .OrderByDescending(id=>new Version(id.Substring(IceAmd.Prefix.Length))).FirstOrDefault());
            return;
        }
        if(provider.SelectedIndex==3)return;
        bool amd=channel.SelectedIndex>0;
        bool fork=version.Text.EndsWith("-dilih",StringComparison.Ordinal);
        var candidates=version.Items.Cast<string>().Where(id=>!IceAmd.IsBuild(id) && !id.StartsWith("import-") && id.EndsWith("-dilih",StringComparison.Ordinal)==fork && (fork || (id.Contains("-amd")==amd && id.EndsWith("-preview")== (channel.SelectedIndex==2))));
        var latest=candidates.OrderByDescending(id=>new Version(id.Split('-')[0]))
            .ThenByDescending(id=>id.Contains("-test.")?int.Parse(id.Replace("-preview","").Split('.').Last()):int.MaxValue).FirstOrDefault();
        if(latest!=null)SelectValue(version,latest);
        else if(version.SelectedIndex>=0 && !version.Text.StartsWith("import-") && version.Text.Contains("-amd")!=amd)
            version.SelectedIndex=-1;
    }
    async Task CheckRuntimeUpdate() {
        if(!latestInstalled.Checked || busy || version.SelectedIndex<0 || provider.SelectedIndex>=4 || Warmup.Active)return;
        bool test=channel.SelectedIndex==2;
        bool amd=channel.SelectedIndex>0 && provider.SelectedIndex!=2, codeberg=provider.SelectedIndex==1;
        string selected=version.Text;
        bool ice=provider.SelectedIndex==3;
        if(selected.StartsWith("import-") || ice!=IceAmd.IsBuild(selected))return;
        bool fork=provider.SelectedIndex==2;
        if(fork!=selected.EndsWith("-dilih",StringComparison.Ordinal))return;
        bool installing=false;
        try {
            if(GameSession.Find(game.Text,HasPackage()?PackageExe:null).Count!=0)return;
            var rows=await Task.Run(()=>ice?IceAmd.Releases():Packages.Discover(amd,codeberg,fork,test));
            if(IsDisposed || Disposing || !latestInstalled.Checked || busy || selected!=version.Text ||
               provider.SelectedIndex>=4 || ice!=(provider.SelectedIndex==3) || test!=(channel.SelectedIndex==2) || amd!=(channel.SelectedIndex>0 && provider.SelectedIndex!=2) || codeberg!=(provider.SelectedIndex==1) || fork!=(provider.SelectedIndex==2) || rows.Count==0)return;
            var release=rows[0];
            string target=release.Folder;
            if(Directory.Exists(Path.Combine(root,target)) || Warmup.Active || GameSession.Find(game.Text,HasPackage()?PackageExe:null).Count!=0)return;
            if(ice?new Version(selected.Substring(IceAmd.Prefix.Length))>=new Version(target.Substring(IceAmd.Prefix.Length)):
                new Version(selected.Split('-')[0])>new Version(target.Split('-')[0]))return;
            // A legacy executable-only update needs an installed graphics base.
            installing=busy=true;EnabledState();status.Text="updating runtime to "+release.tag_name+"…";
            await Task.Run(()=>InstallBuild(release));
            Versions(target);SelectLatestInstalled();SaveProfile();status.Text="updated runtime · available in builds";
        } catch(Exception ex){if(!IsDisposed)status.Text="automatic update: "+ex.Message;}
        finally{if(installing && !IsDisposed){busy=false;EnabledState();}}
    }
    void InstallBuild(Release r){if(r.iceBuild!=null)IceAmd.Install(root,r);else Packages.Install(root,r);}
    void Versions(string selected) {
        version.Items.Clear();
        foreach (var dir in Directory.GetDirectories(root).OrderByDescending(x => x)) {
            var v = Path.GetFileName(dir);
            if (Packages.IsVersion(v) && File.Exists(Path.Combine(IceAmd.Bin(dir),"larp.exe"))) version.Items.Add(v);
        }
        if (version.Items.Count > 0) version.SelectedIndex = 0;
        SelectValue(version, selected);
    }
    void EnabledState() {
        var r = releases.SelectedItem as Release;
        bool installed=r!=null && File.Exists(Path.Combine(IceAmd.Bin(Path.Combine(root,r.Folder)),"larp.exe"));
        install.Text=installed?(version.Text==r.Folder?"in use":"use this build"):"install build";
        install.Enabled = !busy && r != null && !(installed && version.Text==r.Folder);
        notes.Enabled = !busy && r != null;
        version.Enabled=latestInstalled.Enabled=!busy;
        packagePlay.Enabled=!busy;
        play.Enabled=!busy;warm.Enabled=!busy && version.SelectedItem!=null && File.Exists(game.Text);
        gitImport.Enabled=zipImport.Enabled=provider.Enabled=releases.Enabled=check.Enabled=!busy;
        channel.Enabled=!busy && provider.SelectedIndex<2;
        saveSource.Enabled=!busy;removeSource.Enabled=!busy && provider.SelectedIndex>=5;
        removeSource.Visible=provider.SelectedIndex>=5;
    }
    public Launcher() {
        Text="larp"; Font=LauncherStyle.Font(10); BackColor=Color.Black; ForeColor=Color.WhiteSmoke;
        AutoScaleMode=AutoScaleMode.Dpi; ClientSize=new Size(740,650); MinimumSize=new Size(690,630); StartPosition=FormStartPosition.CenterScreen;
        var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(24,12,24,12)};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout); pages.Dock=DockStyle.Fill; layout.Controls.Add(pages,0,0);
        foreach(var panel in new[]{settings,settingsMore,savesPage,playersPage,pointerPage,installedPage,updates,importPage}) {
            panel.Dock=DockStyle.Fill; panel.Padding=new Padding(0,8,0,0); panel.ColumnCount=3; panel.AutoScroll=false;
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        }
        Sections(settingsHost,new Control[]{settings,savesPage,playersPage,pointerPage,settingsMore},new[]{"launch","saves","players","mouse","tools"});
        buildSection=Sections(buildsHost,new Control[]{installedPage,updates,importPage},new[]{"installed","download a build","import & sources"});
        LoadRecentPlay();
        home.Dock=DockStyle.Fill; pages.Controls.Add(home);
        var hero=new TableLayoutPanel {BackColor=Color.Transparent,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,RowCount=3};
        var mast=new TableLayoutPanel{ColumnCount=2,RowCount=2,AutoSize=true,Dock=DockStyle.Fill,Padding=new Padding(0),Margin=new Padding(5,0,5,20),BackColor=LauncherStyle.Surface};
        mast.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));mast.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var wordmark=new PictureBox {AccessibleName="larp launcher",Size=new Size(76,76),SizeMode=PictureBoxSizeMode.Zoom,Anchor=AnchorStyles.Left,Margin=new Padding(0)};
        using(var stream=typeof(Launcher).Assembly.GetManifestResourceStream("larp-badge.png"))
        using(var badge=new Bitmap(stream))wordmark.Image=new Bitmap(badge);
        wordmark.Disposed+=delegate{wordmark.Image.Dispose();};
        summary.AutoSize=true; summary.MaximumSize=new Size(308,0); summary.Anchor=AnchorStyles.Left; summary.ForeColor=Color.Silver; summary.Margin=new Padding(0,8,6,0);
        LauncherStyle.Icon(play,"play_arrow",true,LauncherStyle.Accent);LauncherStyle.Icon(settingsTab,"settings",true);LauncherStyle.Icon(storage,"storage",true);LauncherStyle.Icon(updatesTab,"update",true);
        play.Name="primaryLaunch"; play.Text="play"; play.BackColor=LauncherStyle.Accent; play.ForeColor=LauncherStyle.Ink; play.AutoSize=false; play.Size=new Size(160,40);
        play.FlatAppearance.MouseOverBackColor=Color.Gainsboro; play.Anchor=AnchorStyles.None;
        var brand=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Anchor=AnchorStyles.Left,Margin=Padding.Empty};
        brand.Controls.Add(wordmark);mast.Controls.Add(brand,0,0);mast.SetRowSpan(brand,3); var launchButtons=new FlowLayoutPanel {AutoSize=true,Anchor=AnchorStyles.None,WrapContents=false};
        launchButtons.Margin=Padding.Empty;play.Margin=Padding.Empty;setup.Margin=new Padding(0,8,0,0);
        launchButtons.Controls.Add(play);
        setup.Anchor=AnchorStyles.None;setup.AutoSize=false;setup.Size=new Size(160,40);
        LauncherStyle.Icon(setup,"check",true,Color.FromArgb(88,211,135));readyCheck=setup.Image;setup.Image=null;
        game.TextChanged+=delegate{RefreshSetupStatus();};version.SelectedIndexChanged+=delegate{RefreshSetupStatus();};
        setup.Click+=delegate { if(!busy)ShowGuidedSetup(); };
        if(HasPackage()){launchButtons.Controls.Add(packagePlay);packagePlay.Click+=delegate {LaunchPackage();};}
        mast.Controls.Add(launchButtons,1,0);summary.TextAlign=ContentAlignment.MiddleCenter;summary.Anchor=AnchorStyles.None;
        summary.MaximumSize=Size.Empty;summary.AutoSize=false;summary.AutoEllipsis=true;
        summary.Size=new Size(225,summary.Font.Height+5);summary.Margin=new Padding(0,4,0,3);
        mast.Controls.Add(summary,1,1);mast.Controls.Add(setup,1,2);hero.Controls.Add(mast,0,0);home.Controls.Add(hero);
        var presets=new FlowLayoutPanel {AutoSize=true,WrapContents=false,Anchor=AnchorStyles.None,Margin=new Padding(0,0,0,0)};
        AddPresetButtons(presets);
        hero.RowCount=6;hero.Controls.Add(presets,0,1);hero.Controls.Add(new Label {Text="left-click to play · right-click to edit a preset",Font=LauncherStyle.Font(10),Margin=new Padding(5,8,0,16),AutoSize=true,Anchor=AnchorStyles.Left,ForeColor=Color.Silver},0,2);
        hero.RowCount=8;warm.Anchor=AnchorStyles.None;var warmButtons=new FlowLayoutPanel{AutoSize=true,Anchor=AnchorStyles.Left,WrapContents=false};var prepare=Btn("prepare pipelines");warmButtons.Controls.Add(warm);warmButtons.Controls.Add(prepare);hero.Controls.Add(warmButtons,0,3);
        prepare.Click+=async delegate{if(busy)return;
            string prepareVersion=IsPrewarm(version.Text)?version.Text:version.Items.Cast<string>().FirstOrDefault(IsPrewarm);
            if(prepareVersion==null){Page(buildsHost);buildSection(ImportPage);status.Text="install the prewarm runtime to prepare recorded pipelines";return;}
            try{
                if(Storage.AnyRuntime())throw new IOException("finish the running session before preparing the shared cache");
                var info=Packages.LaunchInfo(root,prepareVersion,game.Text,resolution.Text,mode.Text,input.Text,console.Text);
                foreach(var kv in overrides)info.EnvironmentVariables[kv.Key]=kv.Value;
                ApplyCache(info,version.Text);
                info.Arguments="prepare-pipelines";info.CreateNoWindow=true;info.RedirectStandardOutput=true;info.RedirectStandardError=true;
                info.StandardOutputEncoding=System.Text.Encoding.UTF8;info.StandardErrorEncoding=System.Text.Encoding.UTF8;
                busy=true;EnabledState();prepare.Enabled=false;status.Text="reading recorded pipelines…";
                preparing=true;prepStats=new PipelineProgress("reading recorded pipelines…");RenderProgress(prepStats);
                using(var proc=Process.Start(info)){
                    var errors=proc.StandardError.ReadToEndAsync();string line;
                    while((line=await proc.StandardOutput.ReadLineAsync())!=null){prepStats.Read(line);RenderProgress(prepStats);status.Text=line;}
                    await Task.Run(()=>proc.WaitForExit());string error=await errors;
                    if(proc.ExitCode!=0)throw new IOException(error.Split(new[]{(char)10},StringSplitOptions.RemoveEmptyEntries).LastOrDefault()??"pipeline preparation failed");
                }
                if(prepStats.Percent!=-2 && prepStats.Percent!=100){prepStats.Label="pipeline preparation finished";prepStats.Percent=100;}
            }catch(Exception ex){status.Text=ex.Message;prepStats=new PipelineProgress("pipeline preparation stopped"){Percent=-2};}finally{preparing=false;RenderProgress(prepStats);busy=false;EnabledState();prepare.Enabled=true;nextScan=DateTime.MinValue;}
        };hero.Controls.Add(warmth,0,4);
        var statsBox=StatsBox();hero.Controls.Add(statsBox,0,5);
        var more=Btn("show stats and warm-up");more.Anchor=AnchorStyles.Left;more.Margin=new Padding(5,0,5,0);hero.Controls.Add(more,0,6);
        bool expanded=false;warmButtons.Visible=statsBox.Visible=false;
        hero.Controls.Add(new Label{Text="save your progress before choosing close game.",AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(5,14,0,4),ForeColor=Color.Silver},0,7);
        var presetHint=hero.GetControlFromPosition(0,2);var exitHint=hero.GetControlFromPosition(0,7);
        homeOptions=configured=>{
            if(!configured)expanded=false;
            home.Tag=expanded?"stats":"home";
            if(activePage==home)SelectArtwork((string)home.Tag);
            mast.Visible=!expanded;
            presets.Visible=presetHint.Visible=exitHint.Visible=configured && !expanded;
            more.Visible=configured;
            warmButtons.Visible=warmth.Visible=statsBox.Visible=configured && expanded;
            more.Text=expanded?"← back to play":"show stats and warm-up";
        };
        more.Click+=delegate{ChangeView(delegate{expanded=!expanded;RefreshSetupStatus();});};
        RefreshSetupStatus();
        EventHandler center=delegate {hero.Location=new Point(Math.Max(0,(home.ClientSize.Width-hero.Width)/2),Math.Max(0,(home.ClientSize.Height-hero.Height)/2));};
        hero.SizeChanged+=center; home.Resize+=center;
        var nav=new FlowLayoutPanel {AutoSize=true,Anchor=AnchorStyles.None,WrapContents=false,Padding=new Padding(6,4,6,4),BackColor=LauncherStyle.Surface};
        foreach(var b in new[]{settingsTab,storage,updatesTab}) {b.BackColor=nav.BackColor; b.ForeColor=Color.Gainsboro; nav.Controls.Add(b);}
        details.Visible=false;nav.Controls.Add(details);details.Click+=delegate{ShowCrash(lastCrash);};
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.Controls.Add(nav,0,3);layout.Controls.Add(sessions,0,1);
        updateNotice.Visible=false;
        updateNotice.Click+=delegate {
            try{Process.Start(LauncherReleasePage);}
            catch(Exception ex){status.Text="could not open the release page: "+ex.Message;}
        };
        layout.RowCount=5;layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.Controls.Add(updateNotice,0,4);
        status.AutoSize=true; status.ForeColor=Color.Silver; status.Anchor=AnchorStyles.None; status.MaximumSize=new Size(470,0);
        status.TextChanged+=delegate {string lower=status.Text.ToLowerInvariant(); if(status.Text!=lower) status.Text=lower;};
        layout.Controls.Add(status,0,2);
        settingsTab.Click+=delegate {Page(settingsHost.Visible ? (Control)home : settingsHost);};
        updatesTab.Click+=delegate{
            if(buildsHost.Visible){Page(home);return;}
            buildSection(InstalledPage);Page(buildsHost);
        };
        grid=settings; game.BackColor=Color.FromArgb(27,27,27); game.ForeColor=Color.WhiteSmoke; game.BorderStyle=BorderStyle.FixedSingle;
        game.Dock = DockStyle.Fill;
        var browse = Btn("Browse…"); browse.Click += delegate {
            using(var dialog = new OpenFileDialog { Filter = "Game executable (*.exe)|*.exe", FileName = Path.GetFileName(game.Text) }) {
                if(File.Exists(game.Text)) dialog.InitialDirectory = Path.GetDirectoryName(game.Text);
                if(dialog.ShowDialog(this) == DialogResult.OK) game.Text = dialog.FileName;
            }
        };
        Row("Game executable",game,browse); grid=installedPage;Versions("1.0.8"); var amdTools=Btn("AMD tools");Row("current build",version,amdTools);
        var playSelected=Btn("play this build");
        Actions("",playSelected);
        playSelected.Click+=delegate{if(!busy && version.SelectedIndex>=0)Launch(false,null,true,version.Text);};
        Action refreshAmdTools=()=>{amdTools.Visible=IceAmd.IsBuild(version.Text);};
        version.SelectedIndexChanged+=delegate{refreshAmdTools();};refreshAmdTools();
        Describe(amdTools,"Edit Radeon runtime options or open the complete upstream graphics, controls and troubleshooting panel.");
        amdTools.Click+=delegate{try{IceAmd.Edit(this,root,version.Text,game.Text);}catch(Exception ex){status.Text=ex.Message;}};Row("",latestInstalled);
        var modSwitch=List();modSwitch.Items.AddRange(modNames);
        var modUpdate=Btn("install Menyoo");
        var modCatalog=List(false);modCatalog.Items.AddRange(StoryMod.Catalog);modCatalog.SelectedIndex=0;var keroseneButton=Btn("install");
        Release knownMenyoo=null;
        DateTime nextMenyooCheck=DateTime.MinValue;
        bool checkingMenyoo=false;
        Action refreshMod=()=>{
            string installed=Menyoo.Installed(root,version.Text);
            var story=StoryMod.Selected(root,version.Text);
            modSwitch.Enabled=!busy && version.SelectedIndex>=0;
            modSwitch.SelectedItem=story!=null?story.Name:Menyoo.Enabled(root,version.Text)?"Menyoo":"no mod";
            playSelected.Enabled=modUpdate.Enabled=keroseneButton.Enabled=!busy && version.SelectedIndex>=0;
            var item=(StoryMod)modCatalog.SelectedItem;

            keroseneButton.Text=version.SelectedIndex>=0 && Packages.IsVersion(version.Text) && item.Installed(root,version.Text)!=""?PlayerLabels.Get("update"):PlayerLabels.Get("install");
            bool newer=installed!=null && knownMenyoo!=null && Menyoo.NeedsUpdate(installed,knownMenyoo.tag_name);
            modUpdate.Text=newer?"update Menyoo to "+knownMenyoo.tag_name:installed==null?"install Menyoo":"update Menyoo";
            Describe(modUpdate,"Check the latest stable Menyoo release for this build and choose whether to install it.");
            Describe(modSwitch,"Choose the installed mod for play. Each preset can override this choice.");
        };
        Action checkVisibleMod=async ()=>{
            if(!modUpdate.Visible || checkingMenyoo || busy || DateTime.UtcNow<nextMenyooCheck ||
                Menyoo.Installed(root,version.Text)==null)return;
            checkingMenyoo=true;
            try{
                knownMenyoo=await Task.Run(()=>Menyoo.Latest());
                nextMenyooCheck=DateTime.UtcNow.AddMinutes(15);
            }catch(Exception ex){
                Trace.WriteLine(ex.Message);
                nextMenyooCheck=DateTime.UtcNow.AddMinutes(1);
            }finally{
                checkingMenyoo=false;
                if(!IsDisposed && !Disposing)refreshMod();
            }
        };
        modUpdate.VisibleChanged+=delegate{checkVisibleMod();};
        version.SelectedIndexChanged+=delegate{refreshMod();checkVisibleMod();};
        modSwitch.SelectionChangeCommitted+=delegate{
            string choice=(string)modSwitch.SelectedItem;
            try{
                if(StoryMod.Find(choice)!=null){
                    var story=StoryMod.Find(choice);
                    if(story.Installed(root,version.Text)=="")throw new IOException("choose "+choice+" below to install it first");
                    story.Select(root,version.Text,true);
                }else{
                    Menyoo.Enable(root,version.Text,choice=="Menyoo");
                    var old=StoryMod.Selected(root,version.Text);
                    if(old!=null)old.Select(root,version.Text,false);
                }
            }catch(Exception ex){status.Text=ex.Message;}
            refreshMod();
        };
        modUpdate.Click+=async delegate{
            if(busy)return;
            string build=version.Text;
            try {
                busy=true;EnabledState();keroseneButton.Enabled=modUpdate.Enabled=false;
                status.Text="checking Menyoo releases…";
                var release=await Task.Run(()=>Menyoo.Latest());
                string installed=Menyoo.Installed(root,build);
                knownMenyoo=release;
                if(!Menyoo.NeedsUpdate(installed,release.tag_name)){
                    status.Text="Menyoo "+installed+" is up to date for "+BuildCaption(build);return;
                }
                if(Storage.AnyRuntime()){status.Text="close the game before installing Menyoo";return;}
                string action=installed==null?"Install Menyoo ":"Update Menyoo from "+installed+" to ";
                if(MessageBox.Show(this,action+release.tag_name+" from joeplenty/menyoo-dx12 for "+BuildCaption(build)+"? This creates a separate copy of the runtime. Menyoo runs third-party code when you play with it enabled.","optional Menyoo download",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){status.Text="download cancelled";return;}
                status.Text="downloading and verifying Menyoo…";
                await Task.Run(()=>Menyoo.Install(root,build,release));
                status.Text="Menyoo "+release.tag_name+" ready · right-click a preset to choose its mod";
            }catch(Exception ex){status.Text=ex.Message;}
            finally{busy=false;EnabledState();refreshMod();}
        };
        refreshMod();
        keroseneButton.Click+=async delegate{
            if(busy || !Packages.IsVersion(version.Text))return;
            string build=version.Text;
            var mod=(StoryMod)modCatalog.SelectedItem;
            try{
                busy=true;EnabledState();keroseneButton.Enabled=modUpdate.Enabled=false;
                status.Text="checking "+mod.Name+" releases…";
                var release=await Task.Run(()=>mod.Latest());
                if(mod.Installed(root,build)==release.tag_name){status.Text=mod.Name+" is up to date for "+BuildCaption(build);return;}
                if(Storage.AnyRuntime()){status.Text="close the game before installing "+mod.Name;return;}
                if(MessageBox.Show(this,"Install "+mod.Name+" "+release.tag_name+" from "+mod.Repository+" for "+BuildCaption(build)+"? This downloads third-party code into a separate runtime copy."+mod.DependencyNote(build),"optional mod download",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){status.Text="download cancelled";return;}
                status.Text="downloading and verifying "+mod.Name+"…";
                await Task.Run(()=>mod.Install(root,build,release,Storage.AnyRuntime));
                status.Text=mod.Name+" ready · right-click a preset to choose its mod";
            }catch(Exception ex){status.Text=ex.Message;}
            finally{busy=false;EnabledState();refreshMod();}
        };
        Actions("Menyoo",modUpdate);Row(PlayerLabels.Get("more mods"),modCatalog,keroseneButton);modCatalog.SelectedIndexChanged+=delegate{refreshMod();};
        Row("shader cache",privateCache);
        Describe(privateCache,"Applies to the selected build, including presets pinned to it. Starts an empty cache on first use. Uncheck to use the existing shared cache again. Saves use the same location.");
        version.SelectedIndexChanged+=delegate{privateCache.Enabled=version.SelectedIndex>=0;privateCache.Checked=separateCaches.Contains(version.Text);};
        privateCache.Click+=delegate{
            string id=version.Text;if(!Packages.IsVersion(id))return;
            bool wasSeparate=separateCaches.Contains(id);
            if(privateCache.Checked)separateCaches.Add(id);else separateCaches.Remove(id);
            try{SaveProfile();nextScan=DateTime.MinValue;RefreshStats();status.Text="cache preference saved for "+BuildCaption(id)+" · applies next launch";}
            catch(Exception ex){if(wasSeparate)separateCaches.Add(id);else separateCaches.Remove(id);privateCache.Checked=wasSeparate;status.Text=ex.Message;}
        };
        grid=settings;
        var playDefaults=Btn("show play defaults");
        Actions("",playDefaults);
        Describe(playDefaults,"Show or hide the settings used by the main Play button. Right-click a home preset to edit that slot.");
        int firstDefaultRow=grid.RowCount;
        Row("mod",modSwitch);
        Choices(resolution,"1920x1080","Game setting","1280x720","1664x936","2560x1440","3440x1440","3840x2160"); CustomSizes(resolution);Row("Resolution",resolution);
        Choices(mode,"windowed","borderless","fullscreen"); Row("Display mode",mode);
        var binds=Btn("input bindings");
        Choices(input,"Automatic","Mouse and keyboard","Controller"); Row("Controls",input,binds);
        binds.Click+=delegate {try{
            if(version.SelectedIndex<0)throw new IOException("choose a build under builds → installed first");
            string file;overrides.TryGetValue("LARP_CONTROLS_INI",out file);
            if(version.Text.EndsWith("-dilih",StringComparison.OrdinalIgnoreCase)){
                InputBindings.EditForkBindings(root,version.Text,file,game.Text);
                status.Text="editing DILIH controls · save the file before your next launch";return;
            }
            string data=ActiveDataRoot();
            string saved=InputBindings.Edit(this,root,version.Text,game.Text,file,data);
            if(saved!=null){overrides["LARP_CONTROLS_INI"]=saved;SaveProfile();status.Text="bindings saved · applies on next launch";}
        }catch(Exception ex){status.Text=ex.Message;}};
        Choices(console,"Series X","Series S"); Row("Console",console);
        int endDefaultRow=grid.RowCount;
        bool defaultsOpen=false;
        Action refreshDefaults=()=>{
            settings.SuspendLayout();
            try{
                foreach(Control c in settings.Controls){
                    int row=settings.GetRow(c);
                    if(row>=firstDefaultRow && row<endDefaultRow)c.Visible=defaultsOpen;
                }
                for(int row=firstDefaultRow;row<endDefaultRow;row++){
                    var style=settings.RowStyles[row];
                    style.SizeType=defaultsOpen?SizeType.AutoSize:SizeType.Absolute;
                    if(!defaultsOpen)style.Height=0;
                }
                playDefaults.Text=defaultsOpen?"hide play defaults":"show play defaults";
            }finally{settings.ResumeLayout(true);}
        };
        playDefaults.Click+=delegate{ChangeView(delegate{defaultsOpen=!defaultsOpen;refreshDefaults();});};
        refreshDefaults();
        grid=settingsMore;
        var advanced=Btn("advanced settings"); var export=Btn("share crash logs");
        advanced.Click+=delegate {overrides=Support.Edit(this,overrides);};
        export.Click+=delegate {
            using(var dialog=new SaveFileDialog {Filter="zip archive (*.zip)|*.zip",FileName="larp-crashes-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".zip"}) {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                try {int count=Support.Export(dialog.FileName,ActiveDataRoot(),Path.GetDirectoryName(game.Text));
                    status.Text="saved "+count+" crash log(s). review the zip before sharing.";
                    Process.Start("explorer.exe","/select,\""+dialog.FileName+"\"");}
                catch(Exception ex){status.Text=ex.Message;}
            }
        };
        var titleSettings=Btn("game settings");
        titleSettings.Click+=delegate {try{
            string title=SaveImport.TitleFolder(game.Text,ActiveDataRoot());
            var info=Packages.LaunchInfo(root,version.Text,game.Text,resolution.Text,mode.Text,input.Text,console.Text);
            foreach(var option in overrides)info.EnvironmentVariables[option.Key]=option.Value;
            bool known=version.Text=="1.0.10" || File.Exists(Path.Combine(root,version.Text,"larp-input-v1.txt"));
            PictureSettings.Edit(this,Path.Combine(title,"settings.ini"),known,key=>info.EnvironmentVariables[key]);
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"game settings");}};
        var previous=Btn("last crash");previous.Click+=delegate{try{ShowCrash(CrashReport.Find(CrashDirectory(),0,DateTime.MinValue,PackageData));}catch(Exception ex){status.Text=ex.Message;}};
        Actions("configuration",titleSettings,advanced);

        Actions("crash reports",previous,export);
        var shortcut=Btn("create desktop shortcut");
        shortcut.Click+=delegate{
            try {
                bool created=Support.CreateLauncherShortcut(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Application.ExecutablePath);
                shortcut.Text=created?"desktop shortcut created":"shortcut already exists";
                Describe(shortcut,created?"Open LARP Launcher from your desktop.":"Your desktop already contains LARP Launcher.lnk. Rename the existing shortcut to create another.");
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"desktop shortcut");}
        };
        var importSaves=Btn("import saves");var bundled=Btn("debug saves");var exportSaves=Btn("export saves");
        var restore=Btn("restore previous saves");
        grid=playersPage;PlayerControls();grid=savesPage;Row(PlayerLabels.Get("active player"),savePlayerName);
        Actions("your saves",importSaves,exportSaves);
        Actions("debug saves",bundled,restore);
        Describe(restore,"Return to the progress you had before trying debug saves.");
        restore.Click+=delegate{try{
            if(Storage.AnyRuntime())throw new IOException("save and close the game first");
            string title=SaveImport.TitleFolder(game.Text,ActiveDataRoot());
            if(!SaveImport.HasPrevious(title))throw new IOException("no progress was set aside by this feature for this game yet. for an older backup, choose import saves.");
            if(MessageBox.Show(this,"Return to your progress from before the first debug checkpoint? Your current saves will be backed up.","restore previous saves",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            SaveImport.RestorePrevious(title,Storage.AnyRuntime);
            status.Text="previous saves restored · ready to play";
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"restore previous saves");}};
        bundled.Click+=async delegate{try{await ChooseSave(true);}catch(Exception ex){MessageBox.Show(this,ex.Message,"debug saves");}};
        importSaves.Click+=async delegate{try{await ChooseSave(false);}catch(Exception ex){MessageBox.Show(this,ex.Message,"import saves");}};
        exportSaves.Click+=delegate{try{
            if(Storage.AnyRuntime())throw new IOException("save and close the game before exporting");
            string title=SaveImport.TitleFolder(game.Text,ActiveDataRoot());
            if(!Directory.Exists(Path.Combine(title,"saves")))throw new IOException("no saves found for this game yet");
            using(var pick=new SaveFileDialog{Title="export your saves",Filter="save backup (*.zip)|*.zip",DefaultExt="zip",FileName="larp-saves-"+Path.GetFileName(title)+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip"}){
                if(pick.ShowDialog(this)!=DialogResult.OK)return;
                SaveImport.Export(title,pick.FileName,Storage.AnyRuntime);status.Text="backup saved · "+Path.GetFileName(pick.FileName);
            }
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"export saves");}};
        grid=settingsMore;
        var gpus = new List<string>();
        try { using(var query = new ManagementObjectSearcher("select Name from Win32_VideoController"))
            using(var adapters = query.Get()) foreach(ManagementObject item in adapters) gpus.Add(Convert.ToString(item["Name"])); } catch(ManagementException) {}
        var real = gpus.Where(g => Regex.IsMatch(g,"NVIDIA|Radeon|Intel|AMD",RegexOptions.IgnoreCase)).ToArray();
        if(real.Any(g=>g.IndexOf("NVIDIA",StringComparison.OrdinalIgnoreCase)>=0)){
            var nv=Btn("nvidia setup guide");Actions("utilities",shortcut,nv);
            nv.Click+=delegate {
                var choice=MessageBox.Show(this,
                    "optional for runtimes that call for cnf. download nvidia-profile.zip, extract it, then import cnf.nip in NVIDIA Profile Inspector. " +
                    "the included guide covers backup, verification, windows graphics preferences and removal.\n\nopen the profile download in your browser?",
                    "nvidia setup guide",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2);
                if(choice==DialogResult.Yes){
                    try{Process.Start("https://github.com/ughhlarpers/larp-launcher/releases/download/v0.4.15/nvidia-profile.zip");}
                    catch(System.ComponentModel.Win32Exception){status.Text="open the optional profile link in the readme";}
                }
            };
        }else Actions("utilities",shortcut);
        var history=Btn("release history");
        Describe(history,"Open the launcher's release notes on GitHub.");
        history.Click+=delegate{
            try{Process.Start("https://github.com/ughhlarpers/larp-launcher/releases");}
            catch(System.ComponentModel.Win32Exception ex){status.Text=ex.Message;}
        };
        Row("launcher "+LauncherVersion,titleDetails,history);grid=pointerPage;AddPointerControls();
        Describe(titleDetails,"Keep the game's original window title and FPS counter. Applies to games started here.");
        titleDetails.CheckedChanged+=delegate{PlayHistory.ShowTitleDetails=titleDetails.Checked;};
        grid=updates;
        Row("gpu",new Label { Text = string.Join(" / ", real.Length > 0 ? real : gpus.ToArray()).ToLowerInvariant(), AutoSize = true });
        Choices(channel,"Windows stable (NVIDIA)","Windows stable (AMD)","Windows test (AMD)");
        if(real.Any(g=>Regex.IsMatch(g,"Radeon|AMD",RegexOptions.IgnoreCase)) && !real.Any(g=>g.Contains("NVIDIA"))) channel.SelectedIndex=1;
        Choices(provider,"GitHub","Codeberg","GitHub · RicerBoy / DropItLikeItsHot",IceAmd.Repo,Packages.DelusionRepo); Row("release source",provider,removeSource);
        var reason=new Label{AutoSize=true,MaximumSize=new Size(460,0),ForeColor=Color.WhiteSmoke};
        Row("why choose it",reason);Describe(reason,"Project-listed sources are selected by the launcher project. Windows ZIP downloads are checked against the size and SHA-256 published by the source.");
        Action describeSource=delegate{
            switch(provider.SelectedIndex){
                case 0:case 1:reason.Text="LarpCity · start here for NVIDIA or AMD. Version 1.3.0 reuses shaders across compatible updates.";break;
                case 2:reason.Text="DILIH · try 1.2.4.2 for DualSense reconnects, keyboard and mouse fixes, or Skodar on supported RTX 20/30 setups.";break;
                case 3:reason.Text="larp-amd · try 4.6.1 on Radeon for the FSR frame-generation flicker fix and Series S ultrawide support.";break;
                case 4:reason.Text="DelusionFix · try 1.7.2 for 8 GB memory pressure. For the upstream 8 GB setup, select Series S and 1080p in a preset.";break;
                default:reason.Text="Custom source · check the publisher and release notes before choosing a Windows ZIP.";break;
            }
        };
        provider.SelectedIndexChanged+=delegate{describeSource();};describeSource();
        Describe(provider,"GitHub uses larpcity/larp. Choose a community repository here or add one under import & sources.");
        removeSource.Click+=delegate{int i=provider.SelectedIndex;if(i<5)return;provider.SelectedIndex=0;provider.Items.RemoveAt(i);SaveProfile();status.Text="source removed · installed builds kept";};
        Row("gpu channel",channel);Row("release",releases);Actions("",install,notes,check);
        grid=importPage;
        repo.Dock=DockStyle.Fill;repo.BackColor=game.BackColor;repo.ForeColor=game.ForeColor;repo.BorderStyle=BorderStyle.FixedSingle;
        Actions("local package",zipImport);Row("repository or zip url",repo);Actions("",saveSource,gitImport);
        saveSource.Click+=async delegate{
            try{
                string id=Packages.CommunityRepo(repo.Text);
                int i=SourceIndex(id);
                if(i<0)i=provider.Items.Add(id);
                provider.SelectedIndex=i;SaveProfile();buildSection(DownloadPage);await CheckReleases("");
            }catch(Exception ex){status.Text=ex.Message;}
        };
        var mouseBuild=Btn("install prewarm + mouse runtime");Actions("optional runtime",mouseBuild);
        foreach(var table in new[]{settings,settingsMore,savesPage,playersPage,pointerPage,installedPage,updates,importPage}){
            table.RowCount++;table.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        }
        mouseBuild.Click+=async delegate {if(busy)return;
            await Import("https://github.com/ughhlarpers/larp-launcher/releases/download/v0.4.0/larp-1.0.10-prewarm.zip");};
        gitImport.Click+=async delegate {if(String.IsNullOrWhiteSpace(repo.Text)){status.Text="paste a GitHub, Codeberg or Fluxer ZIP link";return;}string url=repo.Text.Trim();
            Uri uri;
            if(Uri.TryCreate(url,UriKind.Absolute,out uri)){
                string page=uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
                var icePage=Regex.Match(page,@"^https://github\.com/iceboerg00/larp-amd(?:/releases(?:/tag/([^/]+))?)?$",RegexOptions.IgnoreCase);
                if(icePage.Success){provider.SelectedIndex=3;buildSection(DownloadPage);await CheckReleases(icePage.Groups[1].Value);return;}
                var forkPage=Regex.Match(page,"^"+Regex.Escape(Packages.DilihRepository)+@"(?:/releases(?:/tag/(v[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?))?)?$",RegexOptions.IgnoreCase);
                if(forkPage.Success){
                    provider.SelectedIndex=2;
                    buildSection(DownloadPage);
                    await CheckReleases(forkPage.Groups[1].Value);
                    return;
                }
                foreach(bool codeberg in new[]{false,true}){
                    if(!String.Equals(page,Packages.Repository(codeberg)+"/releases",StringComparison.OrdinalIgnoreCase) &&
                       (codeberg || !String.Equals(page,"https://github.com/gamingwithhomie/larp/releases",StringComparison.OrdinalIgnoreCase)))continue;
                    provider.SelectedIndex=codeberg?1:0;
                    buildSection(DownloadPage);
                    check.PerformClick();
                    return;
                }
            }
            await Import(url);};
        zipImport.Click+=async delegate {using(var file=new OpenFileDialog{Filter="zip archive (*.zip)|*.zip"}) {
            if(file.ShowDialog(this)==DialogResult.OK)await Import(file.FileName);}};
        overrides["LARP_DATA_DIR"]=Path.Combine(root,"profile","game-data");
        overrides["LARP_CACHE_DIR"]=Path.Combine(root,"profile","cache");
        LoadProfile();RefreshPlayers();
        SelectLatestInstalled();
        privateCache.Enabled=version.SelectedIndex>=0;privateCache.Checked=separateCaches.Contains(version.Text);
        latestInstalled.CheckedChanged+=delegate {SelectLatestInstalled();EnabledState();};
        version.SelectionChangeCommitted+=delegate {latestInstalled.Checked=false;SaveProfile();EnabledState();};
        Page(home);
        provider.SelectedIndexChanged += delegate { releases.Items.Clear(); EnabledState(); SaveProfile(); };
        channel.SelectedIndexChanged += delegate { releases.Items.Clear(); SelectLatestInstalled(); EnabledState(); };
        provider.SelectionChangeCommitted+=async delegate{await Task.Yield();if(!busy)await CheckReleases("");};
        channel.SelectionChangeCommitted+=async delegate{SaveProfile();await Task.Yield();if(!busy)await CheckReleases("");};
        releases.SelectedIndexChanged += delegate { EnabledState(); };
        check.Click += async delegate {await CheckReleases("");};
        notes.Click += delegate { var r=(Release)releases.SelectedItem;
            Process.Start(r.PageUrl); };
        install.Click += async delegate {
            var r=(Release)releases.SelectedItem;
            if(File.Exists(Path.Combine(IceAmd.Bin(Path.Combine(root,r.Folder)),"larp.exe"))){latestInstalled.Checked=false;Versions(r.Folder);SaveProfile();buildSection(InstalledPage);status.Text="selected "+BuildCaption(r.Folder);return;}
            if(r.communityAsset!=null && r.iceBuild==null){await Import(r.communityAsset.browser_download_url,r.communityAsset);return;}
            if(r.iceBuild==null && Packages.WindowsAsset(r).name=="larp.exe" && !Directory.Exists(Path.Combine(root,"shader-replace")) && version.Items.Count==0){
                await Import(r.PageUrl); return;
            }
            busy=true; EnabledState(); status.Text="Downloading and verifying "+r.tag_name+"…";
            try { await Task.Run(()=>InstallBuild(r)); Versions(r.Folder); SelectLatestInstalled(); SaveProfile(); buildSection(InstalledPage);status.Text="installed "+r.tag_name; }
            catch(Exception ex) {status.Text=ex.Message;} finally {busy=false; EnabledState();}
        };
        warm.Click+=delegate {Launch(true);};
        play.Click+=delegate {RefreshSetupStatus();if(lastPlay!=null && File.Exists(game.Text)){
            if(!File.Exists(Path.Combine(IceAmd.Bin(Path.Combine(root,lastPlay.Build)),"larp.exe"))){status.Text="last build is missing · choose a preset or reinstall "+BuildCaption(lastPlay.Build);return;}
            Launch(false,lastPlay.Preset,true,lastPlay.Build);
        }else if(Object.Equals(setup.Tag,true))Launch(false);else ShowGuidedSetup();};
        storage.Click+=delegate {try{
            string cwd=File.Exists(game.Text)?Path.GetDirectoryName(Path.GetFullPath(game.Text)):root;
            string cache=CacheFor(version.Text);
            if(Storage.Dialog(this,Storage.Resolve(cache,cwd),Storage.Resolve(ActiveDataRoot(),cwd),game.Text,
                version.SelectedIndex<0?null:Path.Combine(root,version.Text),!busy && version.SelectedIndex>=0 && File.Exists(game.Text)))Launch(true,null,true);
        }catch(Exception ex){status.Text=ex.Message;}};
        FormClosing += delegate(object sender,FormClosingEventArgs e) { if(busy){e.Cancel=true; return;} try {SaveProfile();} catch(IOException) {} catch(UnauthorizedAccessException) {}
            if(e.CloseReason==CloseReason.UserClosing && (Warmup.Active || gameWasRunning)){e.Cancel=true;Hide();}
        };
        EnabledState();
        Shown+=async delegate {sessionTimer.Start();await RefreshSessions();if(!IsDisposed)await CheckRuntimeUpdate();};
        sessionTimer.Tick+=async delegate {await RefreshSessions();};
        FormClosed+=delegate {sessionTimer.Dispose();if(packageWindow!=null)packageWindow.Dispose();};
    }
    internal void RestoreWindow(){if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Show();Activate();}
    void SessionFinished(int pid,DateTime start,string error){
        if(IsDisposed || !IsHandleCreated)return;
        try{BeginInvoke(new Action(delegate{
            if(error!=null)status.Text="session monitor: "+error;
            ReadFinalReport(pid,start);
        }));}catch(InvalidOperationException){}
    }
    async void ReadFinalReport(int pid,DateTime start){
        try{
            string dir=CrashDirectory();
            var report=await Task.Run(()=>CrashReport.Find(dir,pid,start.ToUniversalTime().AddSeconds(-2),PackageData));
            if(!IsDisposed && report!=null){lastCrash=report;details.Visible=true;status.Text=report.Explanation;}
            if(!IsDisposed)await RefreshSessions();
        }catch(Exception ex){if(!IsDisposed)status.Text=ex.Message;}
    }
    void Launch(bool warming, LaunchPreset preset=null,bool keepSelection=false,string repeatBuild=null) {
            try { if(!keepSelection && latestInstalled.Checked && (preset==null || String.IsNullOrEmpty(preset.Build))){Versions(version.Text);SelectLatestInstalled();}
                var info=preset==null ? Packages.LaunchInfo(root,repeatBuild??version.Text,game.Text,resolution.Text,mode.Text,
                new[]{"auto","mnk","pad"}[input.SelectedIndex],console.SelectedIndex==0?"series-x":"series-s") : PresetInfo(preset);
                if(IceAmd.IsBuild(IceAmd.BuildId(info.FileName)))IceAmd.ApplyOptions(info);
                if(preset==null)foreach(var option in overrides)info.EnvironmentVariables[option.Key]=option.Value;
                ApplyCache(info,IceAmd.BuildId(info.FileName));
                var active=GameSession.Find(game.Text);
                if(active.Count!=0){status.Text="already running: "+active[0].VersionName(root)+" (pid "+active[0].Id+"). see session controls.";return;}
                string build=IceAmd.BuildId(info.FileName);
                InputBindings.ApplyForkBindings(root,build,info);
                string notice=Path.Combine(root,"profile","cache-notice-"+build+".txt");
                bool firstRebuild=(build=="1.2.4" || build=="1.2.4-amd-preview" || build=="1.2.4-amd") && !File.Exists(notice);
                if(firstRebuild && MessageBox.Show(this,"LarpCity 1.2.4 rebuilds shaders on first use. This can take several minutes. To keep the older build’s cache separate, choose Cancel and enable ‘separate cache for this build’ in settings. Choose OK to continue.","first launch · shader cache",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
                SaveProfile();
                DateTime launch=DateTime.UtcNow.AddSeconds(-2);
                string launchMod=warming?null:(preset==null?null:preset.Mod)??BuildMod(root,build);
                if(!warming)ApplyLaunchMod(root,build,info,launchMod);
                if(launchMod=="Account Name")info.EnvironmentVariables["IGNITION_ACCOUNT_NAME"]=PlayerName(playerId);
                int pid=Warmup.Start(info,warming,SessionFinished);observed[pid]=launch;details.Visible=false;if(!warming)WatchPointer(pid);
                if(firstRebuild){try{File.WriteAllText(notice,"shown");}catch(IOException){}catch(UnauthorizedAccessException){}}
                NoticeDuringGame();
                if(warming){monitoredPid=pid;menuWasReady=false;status.Text="warm-up started · pid "+pid;}
                else{
                    status.Text="started larp "+build+" · pid "+pid;
                    try{RememberPlay(build,preset,launchMod);}catch(IOException ex){status.Text+=" · could not save last play: "+ex.Message;}catch(UnauthorizedAccessException ex){status.Text+=" · could not save last play: "+ex.Message;}
                }
            } catch(Exception ex) {status.Text=ex.Message;}
    }
    readonly Button saveSource=Btn("save source"),removeSource=Btn("remove source");
    async Task Import(string source,Asset reviewed=null) {
        busy=true;EnabledState();status.Text="preparing package…";
        try {
            var selected=await Task.Run(()=>Imports.Install(root,source,()=> (bool)Invoke(new Func<bool>(()=>
                MessageBox.Show(this,"build this source with cargo? build scripts from this source run with your windows account.\n\n"+source,
                "build trusted source",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)),reviewed));
            if(!IsPrewarm(selected))latestInstalled.Checked=false;
            Versions(selected);SelectLatestInstalled();SaveProfile();buildSection(InstalledPage);status.Text="import complete · selected "+BuildCaption(version.Text);
        } catch(Exception ex){status.Text=ex.Message;}finally{busy=false;EnabledState();}
    }
    async Task CheckReleases(string tag) {
        busy=true; EnabledState(); releases.Items.Clear(); status.Text="Checking "+provider.Text+"…";
        try {
            bool test=channel.SelectedIndex==2;
            bool amd=channel.SelectedIndex>0 && provider.SelectedIndex!=2, codeberg=provider.SelectedIndex==1, fork=provider.SelectedIndex==2;
            string custom=provider.SelectedIndex>=3?provider.Text:null;
            var rows=await Task.Run(()=>custom==IceAmd.Repo?IceAmd.Releases():custom==null?Packages.Discover(amd,codeberg,fork,test):Packages.CommunityReleases(custom));
            foreach(var row in rows)if(String.IsNullOrEmpty(tag) || String.Equals(row.tag_name,tag,StringComparison.OrdinalIgnoreCase))releases.Items.Add(row);
            if(releases.Items.Count>0)releases.SelectedIndex=0;
            status.Text=releases.Items.Count==0?"No matching release with a verified Windows download was found.":custom!=null?"Choose the Windows runtime ZIP. Compatibility is checked during import.":fork?"Community Windows runtime from RicerBoy. Review release notes before installing.":"Newest release shown first. Choose Install to download it.";
        } catch(Exception ex){status.Text=ex.Message;} finally{busy=false;EnabledState();}
    }
    void SaveProfile() {
        var values=new[]{game.Text,version.Text,resolution.Text,mode.Text,input.Text,console.Text,channel.Text,repo.Text,new JavaScriptSerializer().Serialize(overrides),provider.Text,latestInstalled.Checked.ToString(),new JavaScriptSerializer().Serialize(provider.Items.Cast<string>().Skip(5).ToArray()),new JavaScriptSerializer().Serialize(separateCaches.OrderBy(s=>s).ToArray()),titleDetails.Checked.ToString(),playerId,lockPointer.Checked.ToString(),quitKey.Text,hideKey.Text};
        Directory.CreateDirectory(Path.GetDirectoryName(profile));
        string temp=profile+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(temp,new JavaScriptSerializer().Serialize(values));
        try { if(File.Exists(profile)) File.Replace(temp,profile,null); else File.Move(temp,profile); }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    int SourceIndex(string id){
        if(String.Equals(id,"larpcity/larp",StringComparison.OrdinalIgnoreCase) || String.Equals(id,"gamingwithhomie/larp",StringComparison.OrdinalIgnoreCase))return 0;
        if(String.Equals(id,"RicerBoy/DropItLikeItsHot",StringComparison.OrdinalIgnoreCase))return 2;
        return provider.FindStringExact(id);
    }
    void LoadProfile() {
        if(!File.Exists(profile)) return;
        try {var v=new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(profile)); if(v==null || v.Length<7)return;
            game.Text=v[0]; var boxes=new[]{version,resolution,mode,input,console,channel};
            for(int i=0;i<boxes.Length;i++) SelectValue(boxes[i],i==5 && v[i+1]=="AMD test releases"?"Windows stable (AMD)":v[i+1]);
            latestInstalled.Checked=v.Length>=11?String.Equals(v[10],"True",StringComparison.OrdinalIgnoreCase):
                !(v[1].StartsWith("import-") && version.Items.Contains(v[1]) && !IsPrewarm(v[1]));
            if(v.Length>=12){foreach(string id in new JavaScriptSerializer().Deserialize<string[]>(v[11])??new string[0]){
                if(SourceIndex(id)<0 && Packages.CommunityRepo("https://github.com/"+id)==id)provider.Items.Add(id);
            }}
            if(v.Length>=18){lockPointer.Checked=v[15]=="True";SelectValue(quitKey,v[16]);SelectValue(hideKey,v[17]);}
            Guid savedId;if(v.Length>=15 && Guid.TryParseExact(v[14],"N",out savedId) && Directory.Exists(PlayerFolder(v[14])))playerId=v[14];
            if(v.Length>=14)titleDetails.Checked=String.Equals(v[13],"True",StringComparison.OrdinalIgnoreCase);
            if(v.Length>=10){int source=SourceIndex(v[9]);if(source>=0)provider.SelectedIndex=source;}
            if(v.Length>=9){repo.Text=v[7];overrides=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(v[8])??new Dictionary<string,string>();}
            if(v.Length>=13)foreach(string id in new JavaScriptSerializer().Deserialize<string[]>(v[12])??new string[0])if(Packages.IsVersion(id))separateCaches.Add(id);
        } catch(Exception) {}
    }
    [STAThread] static void Main(string[] args) {

        bool first;
        using(var activate=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,
            #if DEV_PREVIEW
            @"Local\Ughhlarpers.LarpLauncher.SingleFilePreview",out first)
#else
            @"Local\Ughhlarpers.LarpLauncher.Activate",out first)
#endif
            ){
            if(!first){activate.Set();return;}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(var form=new Launcher()){
                var timer=new Timer {Interval=250};
                timer.Tick+=delegate{if(activate.WaitOne(0)){form.RestoreWindow();}};
                timer.Start();try{Application.Run(form);}finally{timer.Dispose();}
            }
        }
    }
}
