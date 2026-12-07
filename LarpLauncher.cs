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
    internal bool fromCodeberg, amdChannel;
    internal string Folder { get { return tag_name.Substring(1) + (amdChannel && !tag_name.Contains("-amd") ? "-amd" : ""); } }
    internal string PageUrl { get { return Packages.Repository(fromCodeberg) + "/releases/tag/" + tag_name; } }
    public bool draft, prerelease;
    public Asset[] assets;
    public override string ToString() { return name ?? tag_name; }
}

static class Packages {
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
    public static bool IsVersion(string folder) { return Tag.IsMatch("v" + folder) || Regex.IsMatch(folder ?? "", "^import-[a-f0-9]{16}$"); }
    public static string Display(string id) {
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
        if (!amd) names.Add("larp-" + version + "-windows-FULL.zip");
        if (!amd || release.tag_name.Contains("-amd")) names.Add("larp.exe");
        foreach (string name in names) {
            var asset = release.assets.FirstOrDefault(a => a.name == name &&
                a.browser_download_url == Repository(release.fromCodeberg) + "/releases/download/" + release.tag_name + "/" + name &&
                Regex.IsMatch(Digest(release,a) ?? "", "^sha256:[a-fA-F0-9]{64}$") && a.size > 0);
            if (asset != null) return asset;
        }
        return null;
    }
    public static List<Release> Discover(bool amd, bool codeberg) {
        var found = new List<Release>();
        var json = new JavaScriptSerializer { MaxJsonLength = 16000000 };
        using (var client = Client()) {
            int pageSize = codeberg ? 20 : 100;
            string endpoint = codeberg ? "https://codeberg.org/api/v1/repos/gamingwithhomie/larp/releases?limit=" : "https://api.github.com/repos/larpcity/larp/releases?per_page=";
            for (int page = 1; ; page++) {
                var rows = json.Deserialize<Release[]>(client.DownloadString(
                    endpoint + pageSize + "&page=" + page));
                foreach (var r in rows) {
                    r.fromCodeberg = codeberg;
                    if (r.draft || !Tag.IsMatch(r.tag_name) || r.assets == null) continue;
                    bool isAmd = r.tag_name.Contains("-amd");
                    if (r.prerelease || (!amd && isAmd)) continue;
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
        if (!Tag.IsMatch(release.tag_name)) throw new IOException("Unsupported release tag.");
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
            Imports.Runtime(root,stage);
            Directory.Move(stage, dest);
        } finally { Imports.CleanInstallDirectory(temp); }
    }
    public static ProcessStartInfo LaunchInfo(string root, string ver, string file, string resolution, string mode, string input, string console) {
        if (!IsVersion(ver) || !File.Exists(file) || !String.Equals(Path.GetExtension(file), ".exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose an installed release and an existing game executable.");
        file = Path.GetFullPath(file);
        var info = new ProcessStartInfo(Path.Combine(root, ver, "larp.exe"),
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
    readonly TabControl settingsHost=new TabControl();
    TableLayoutPanel grid;
    readonly Panel home = new Panel(), pages = new Panel();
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
    static readonly Version LauncherVersion=new Version(0,5,0);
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
        return Storage.Resolve(Support.DataRoot(overrides),cwd);
    }
    string PackageData { get {return HasPackage()?Path.Combine(root,"data"):null;} }
    void ResetCrashResolution(CrashReport report) {
        if(GameSession.Find(game.Text,HasPackage()?PackageExe:null).Count>0)throw new IOException("close the game before resetting resolution settings");
        string folder=Path.GetFileName(report.FilePath).Equals("crashes.log",StringComparison.OrdinalIgnoreCase)
            ?Path.GetDirectoryName(report.FilePath):SaveImport.TitleFolder(game.Text,Support.DataRoot(overrides));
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
            warmth.Text=warming==null?"":warming.State=="ready"?"ready to play · choose show":"warming up · waiting for menu input · show game for progress";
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
                row.Controls.Add(new Label {Text="running · "+s.VersionName(root)+" · pid "+s.Id+(s.HasWindow?"":" · no window"),AutoSize=true,Anchor=AnchorStyles.Left});
                if(s.HasWindow) {var show=Btn("show");show.Click+=delegate {try{s.Act(false);}catch(Exception ex){status.Text=ex.Message;}};row.Controls.Add(show);}
                var stop=Btn("end session");stop.Click+=async delegate {
                    if(MessageBox.Show(this,"end "+s.VersionName(root)+" (pid "+s.Id+")? unsaved game progress may be lost.\n\n"+s.Executable,
                        "end session",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    try{Warmup.MarkEnding(s);s.Act(true);status.Text="ending session "+s.Id;await RefreshSessions();}catch(Exception ex){status.Text=ex.Message;}
                };row.Controls.Add(stop);sessions.Controls.Add(row);
            }
        } catch(Exception ex){if(!IsDisposed)status.Text="session check: "+ex.Message;}
        finally {checking=false;}
    }
    static ComboBox List() {
        var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat,
            DrawMode = DrawMode.OwnerDrawFixed, BackColor = Color.FromArgb(28,28,28), ForeColor = Color.White };
        box.DrawItem += delegate(object sender, DrawItemEventArgs e) {
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using(var fill = new SolidBrush(selected ? Color.FromArgb(54,54,54) : box.BackColor)) e.Graphics.FillRectangle(fill,e.Bounds);
            if(e.Index >= 0) TextRenderer.DrawText(e.Graphics,Packages.Display(box.Items[e.Index].ToString()).ToLowerInvariant(),e.Font,e.Bounds,Color.White,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            e.DrawFocusRectangle();
        };
        return box;
    }
    static Button Btn(string title) {
        var b = new Button { Text = title.ToLowerInvariant(), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.FromArgb(27,27,27), ForeColor = Color.WhiteSmoke, FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand, Padding = new Padding(10,3,10,3), UseVisualStyleBackColor = false };
        b.FlatAppearance.BorderSize = 0; return b;
    }
    void Page(Control page) {
        home.Visible = page == home; settingsHost.Visible = page == settingsHost; updates.Visible = page == updates;
        page.BringToFront();
        settingsTab.Text = page == settingsHost ? "← back" : "settings";
        updatesTab.Text = page == updates ? "← back" : "updates";
        status.Text = "";
        summary.Text = version.SelectedIndex<0?(HasPackage()?"existing package · series x":"choose guided setup to get started"):((version.Text.StartsWith("import-")?Packages.Display(version.Text):"v"+version.Text)+"  ·  "+resolution.Text.Replace("x"," × ")+"  ·  "+mode.Text).ToLowerInvariant();
        AcceptButton = page == home ? play : null;
    }
    static void Choices(ComboBox box, params string[] names) { box.Items.AddRange(names); box.SelectedIndex = 0; }
    static void SelectValue(ComboBox box, string value) { if (value != null && box.Items.Contains(value)) box.SelectedItem = value; }
    void Row(string label, Control field, Control extra = null) {
        int r = grid.RowCount++;
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(new Label { Text = label.ToLowerInvariant(), ForeColor=Color.Silver, AutoSize = true, Anchor = AnchorStyles.Left }, 0, r);
        field.Margin = new Padding(4,5,4,5);
        grid.Controls.Add(field, 1, r);
        if (extra == null) grid.SetColumnSpan(field, 2); else grid.Controls.Add(extra, 2, r);
    }
    readonly CheckBox latestInstalled=new CheckBox {Text="automatically update runtime",AutoSize=true,Checked=true};
    bool IsPrewarm(string id) {
        return File.Exists(Path.Combine(root,id,"larp-prewarm-v1.txt"));
    }
    void SelectLatestInstalled() {
        if(!latestInstalled.Checked)return;
        bool amd=channel.SelectedIndex==1;
        var candidates=version.Items.Cast<string>().Where(id=>!id.StartsWith("import-") && id.Contains("-amd")==amd);
        var latest=candidates.OrderByDescending(id=>new Version(id.Split('-')[0]))
            .ThenByDescending(id=>id.Contains("-test.")?int.Parse(id.Split('.').Last()):int.MaxValue).FirstOrDefault();
        if(latest!=null)SelectValue(version,latest);
        else if(version.SelectedIndex>=0 && !version.Text.StartsWith("import-") && version.Text.Contains("-amd")!=amd)
            version.SelectedIndex=-1;
    }
    async Task CheckRuntimeUpdate() {
        if(!latestInstalled.Checked || busy || version.SelectedIndex<0 || Warmup.Active)return;
        bool amd=channel.SelectedIndex==1, codeberg=provider.SelectedIndex==1;
        string selected=version.Text;
        bool installing=false;
        try {
            if(GameSession.Find(game.Text,HasPackage()?PackageExe:null).Count!=0)return;
            var rows=await Task.Run(()=>Packages.Discover(amd,codeberg));
            if(IsDisposed || Disposing || !latestInstalled.Checked || busy || selected!=version.Text ||
               amd!=(channel.SelectedIndex==1) || codeberg!=(provider.SelectedIndex==1) || rows.Count==0)return;
            var release=rows[0];
            string target=release.Folder;
            if(Directory.Exists(Path.Combine(root,target)) || Warmup.Active || GameSession.Find(game.Text,HasPackage()?PackageExe:null).Count!=0)return;
            if(!selected.StartsWith("import-") && new Version(selected.Split('-')[0])>new Version(target.Split('-')[0]))return;
            // A legacy executable-only update needs an installed graphics base.
            installing=busy=true;EnabledState();status.Text="updating runtime to "+release.tag_name+"…";
            await Task.Run(()=>Packages.Install(root,release));
            Versions(selected);SelectLatestInstalled();SaveProfile();Page(home);status.Text="updated runtime · play uses "+version.Text;
        } catch(Exception ex){if(!IsDisposed)status.Text="automatic update: "+ex.Message;}
        finally{if(installing && !IsDisposed){busy=false;EnabledState();}}
    }
    void Versions(string selected) {
        version.Items.Clear();
        foreach (var dir in Directory.GetDirectories(root).OrderByDescending(x => x)) {
            var v = Path.GetFileName(dir);
            if (Packages.IsVersion(v) && File.Exists(Path.Combine(dir,"larp.exe"))) version.Items.Add(v);
        }
        if (version.Items.Count > 0) version.SelectedIndex = 0;
        SelectValue(version, selected);
    }
    void EnabledState() {
        var r = releases.SelectedItem as Release;
        install.Enabled = !busy && r != null && !Directory.Exists(Path.Combine(root, r.Folder));
        notes.Enabled = !busy && r != null;
        version.Enabled=latestInstalled.Enabled=!busy;
        packagePlay.Enabled=!busy;
        warm.Enabled=play.Enabled = !busy && version.SelectedItem != null;
        gitImport.Enabled=zipImport.Enabled=provider.Enabled=channel.Enabled = releases.Enabled = check.Enabled = !busy;
    }
    public Launcher() {
        Text="larp"; ShowIcon=false; Font=LauncherStyle.Font(10); BackColor=Color.Black; ForeColor=Color.WhiteSmoke;
        AutoScaleMode=AutoScaleMode.Dpi; ClientSize=new Size(740,650); MinimumSize=new Size(690,630); StartPosition=FormStartPosition.CenterScreen;
        var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(24,12,24,12)};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout); pages.Dock=DockStyle.Fill; layout.Controls.Add(pages,0,0);
        foreach(var panel in new[]{settings,settingsMore,updates}) {
            panel.Dock=DockStyle.Fill; panel.Padding=new Padding(0,8,0,0); panel.ColumnCount=3; panel.AutoScroll=false;
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); pages.Controls.Add(panel);
        }
        foreach(var item in new[]{settings,settingsMore}){
            var tab=new TabPage(item==settings?"launch":"tools"){BackColor=Color.Black};
            tab.Controls.Add(item);settingsHost.TabPages.Add(tab);
        }
        settingsHost.Dock=DockStyle.Fill;pages.Controls.Add(settingsHost);
        home.Dock=DockStyle.Fill; pages.Controls.Add(home);
        var hero=new TableLayoutPanel {AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,RowCount=3};
        var mast=new TableLayoutPanel{ColumnCount=2,RowCount=2,AutoSize=true,Dock=DockStyle.Fill,Padding=new Padding(18,18,18,18),Margin=new Padding(4,0,4,16),BackColor=Color.FromArgb(17,18,20)};
        mast.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));mast.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var wordmark=new Label {Text="larp",Font=LauncherStyle.Font(42),AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(0)};
        summary.AutoSize=true; summary.Anchor=AnchorStyles.Left; summary.ForeColor=Color.Silver; summary.Margin=new Padding(4,0,6,4);
        LauncherStyle.Icon(play,"play_arrow",false);LauncherStyle.Icon(settingsTab,"settings",true);LauncherStyle.Icon(storage,"storage",true);LauncherStyle.Icon(updatesTab,"update",true);
        play.Text="play"; play.BackColor=Color.WhiteSmoke; play.ForeColor=Color.Black; play.AutoSize=false; play.Size=new Size(152,38);
        play.FlatAppearance.MouseOverBackColor=Color.Gainsboro; play.Anchor=AnchorStyles.None;
        mast.Controls.Add(wordmark,0,0); mast.Controls.Add(summary,0,1); var launchButtons=new FlowLayoutPanel {AutoSize=true,Anchor=AnchorStyles.None,WrapContents=false};
        launchButtons.Controls.Add(play);
        setup.Anchor=AnchorStyles.None;setup.AutoSize=false;setup.Size=new Size(152,34);
        LauncherStyle.Icon(setup,"check",true,Color.FromArgb(88,211,135));readyCheck=setup.Image;setup.Image=null;
        game.TextChanged+=delegate{RefreshSetupStatus();};version.SelectedIndexChanged+=delegate{RefreshSetupStatus();};
        setup.Click+=delegate { if(!busy)ShowGuidedSetup(); };
        if(HasPackage()){launchButtons.Controls.Add(packagePlay);packagePlay.Click+=delegate {LaunchPackage();};}
        mast.Controls.Add(launchButtons,1,0);mast.Controls.Add(setup,1,1);hero.Controls.Add(mast,0,0);home.Controls.Add(hero);
        var presets=new FlowLayoutPanel {AutoSize=true,WrapContents=false,Anchor=AnchorStyles.None,Margin=new Padding(0,0,0,0)};
        AddPresetButtons(presets);
        hero.RowCount=6;hero.Controls.Add(presets,0,1);hero.Controls.Add(new Label {Text="left click to launch, right click to edit and save your presets",Font=LauncherStyle.Font(9),Margin=new Padding(0,6,0,20),AutoSize=true,Anchor=AnchorStyles.None,ForeColor=Color.Silver},0,2);
        hero.RowCount=8;warm.Anchor=AnchorStyles.None;var warmButtons=new FlowLayoutPanel{AutoSize=true,Anchor=AnchorStyles.None,WrapContents=false};var prepare=Btn("prepare pipelines");warmButtons.Controls.Add(warm);warmButtons.Controls.Add(prepare);hero.Controls.Add(warmButtons,0,3);
        prepare.Click+=async delegate{if(busy)return;
            string prepareVersion=IsPrewarm(version.Text)?version.Text:version.Items.Cast<string>().FirstOrDefault(IsPrewarm);
            if(prepareVersion==null){Page(updates);status.Text="install the prewarm runtime to prepare recorded pipelines";return;}
            try{
                if(Storage.AnyRuntime())throw new IOException("finish the running session before preparing the shared cache");
                var info=Packages.LaunchInfo(root,prepareVersion,game.Text,resolution.Text,mode.Text,input.Text,console.Text);
                foreach(var kv in overrides)info.EnvironmentVariables[kv.Key]=kv.Value;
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
        };hero.Controls.Add(warmth,0,4);hero.Controls.Add(StatsBox(),0,5);
        EventHandler center=delegate {hero.Location=new Point(Math.Max(0,(home.ClientSize.Width-hero.Width)/2),Math.Max(0,(home.ClientSize.Height-hero.Height)/2));};
        hero.SizeChanged+=center; home.Resize+=center;
        var nav=new FlowLayoutPanel {AutoSize=true,Anchor=AnchorStyles.None,WrapContents=false,Padding=new Padding(6,4,6,4),BackColor=Color.FromArgb(17,18,20)};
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
        updatesTab.Click+=delegate {Page(updates.Visible ? (Control)home : updates);};
        grid=settings; game.BackColor=Color.FromArgb(27,27,27); game.ForeColor=Color.WhiteSmoke; game.BorderStyle=BorderStyle.FixedSingle;
        game.Dock = DockStyle.Fill;
        var browse = Btn("Browse…"); browse.Click += delegate {
            using(var dialog = new OpenFileDialog { Filter = "Game executable (*.exe)|*.exe", FileName = Path.GetFileName(game.Text) }) {
                if(File.Exists(game.Text)) dialog.InitialDirectory = Path.GetDirectoryName(game.Text);
                if(dialog.ShowDialog(this) == DialogResult.OK) game.Text = dialog.FileName;
            }
        };
        Row("Game executable",game,browse); Versions("1.0.8"); Row("Installed release",version);Row("",latestInstalled);
        Choices(resolution,"1920x1080","Game setting","1280x720","1664x936","2560x1440","3840x2160"); Row("Resolution",resolution);
        Choices(mode,"windowed","borderless","fullscreen"); Row("Display mode",mode);
        var binds=Btn("input bindings");
        Choices(input,"Automatic","Mouse and keyboard","Controller"); Row("Controls",input,binds);
        binds.Click+=delegate {try{
            if(version.SelectedIndex<0)throw new IOException("select a runtime first");
            string file;overrides.TryGetValue("LARP_CONTROLS_INI",out file);
            string saved=InputBindings.Edit(this,root,version.Text,game.Text,file);
            if(saved!=null){overrides["LARP_CONTROLS_INI"]=saved;SaveProfile();status.Text="bindings saved · applies on next launch";}
        }catch(Exception ex){status.Text=ex.Message;}};
        Choices(console,"Series X","Series S"); Row("Console",console);
        grid=settingsMore;
        var advanced=Btn("advanced settings"); var export=Btn("share crash logs");
        advanced.Click+=delegate {overrides=Support.Edit(this,overrides);};
        export.Click+=delegate {
            using(var dialog=new SaveFileDialog {Filter="zip archive (*.zip)|*.zip",FileName="larp-crashes-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".zip"}) {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                try {int count=Support.Export(dialog.FileName,Support.DataRoot(overrides),Path.GetDirectoryName(game.Text));
                    status.Text="saved "+count+" crash log(s). review the zip before sharing.";
                    Process.Start("explorer.exe","/select,\""+dialog.FileName+"\"");}
                catch(Exception ex){status.Text=ex.Message;}
            }
        };
        Row("",advanced,export);
        var titleSettings=Btn("game settings");
        titleSettings.Click+=delegate {try{
            string title=SaveImport.TitleFolder(game.Text,Support.DataRoot(overrides));
            var info=Packages.LaunchInfo(root,version.Text,game.Text,resolution.Text,mode.Text,input.Text,console.Text);
            foreach(var option in overrides)info.EnvironmentVariables[option.Key]=option.Value;
            bool known=version.Text=="1.0.10" || File.Exists(Path.Combine(root,version.Text,"larp-input-v1.txt"));
            PictureSettings.Edit(this,Path.Combine(title,"settings.ini"),known,key=>info.EnvironmentVariables[key]);
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"game settings");}};
        var previous=Btn("last crash");previous.Click+=delegate{try{ShowCrash(CrashReport.Find(CrashDirectory(),0,DateTime.MinValue,PackageData));}catch(Exception ex){status.Text=ex.Message;}};
        Row("",titleSettings,previous);
        var importSaves=Btn("import saves");var bundled=Btn("debug saves");Row("",importSaves,bundled);
        bundled.Click+=delegate{try{
            string title=SaveImport.TitleFolder(game.Text,Support.DataRoot(overrides));
            if(Path.GetFileName(title)!="7952987A")throw new IOException("these debug saves are for title 7952987A");
            if(Storage.AnyRuntime())throw new IOException("close the game before importing a debug save");
            using(var pick=new OpenFileDialog{InitialDirectory=Path.Combine(root,"saves"),Title="choose a bundled save for debugging",Filter="debug save (*.zip)|*.zip"}){
                if(pick.ShowDialog(this)!=DialogResult.OK)return;
                if(MessageBox.Show(this,"use "+Path.GetFileNameWithoutExtension(pick.FileName)+" for debugging? existing saves will be backed up first.","debug saves",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                string backup=SaveImport.InstallArchive(pick.FileName,title,Storage.AnyRuntime);
                MessageBox.Show(this,backup==null?"debug save imported":"debug save imported. previous saves are in:\n"+backup,"debug saves");
            }
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"debug saves");}};
        importSaves.Click+=delegate{
            try{
                if(Storage.AnyRuntime())throw new IOException("close the game before importing saves");
                string title=SaveImport.TitleFolder(game.Text,Support.DataRoot(overrides));
                using(var pick=new FolderBrowserDialog{Description="choose a LARP saves folder for this title",ShowNewFolderButton=false}){
                    if(pick.ShowDialog(this)!=DialogResult.OK)return;
                    if(MessageBox.Show(this,"replace the saves for title "+Path.GetFileName(title)+" with the selected folder? existing saves will be backed up first.\n\nfrom: "+pick.SelectedPath+"\nto: "+Path.Combine(title,"saves"),"import saves",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    string backup=SaveImport.Install(pick.SelectedPath,title,Storage.AnyRuntime);
                    MessageBox.Show(this,backup==null?"saves imported":"saves imported. previous saves are in:\n"+backup,"import saves");
                }
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"import saves");}
        };
        var gpus = new List<string>();
        try { using(var query = new ManagementObjectSearcher("select Name from Win32_VideoController"))
            using(var adapters = query.Get()) foreach(ManagementObject item in adapters) gpus.Add(Convert.ToString(item["Name"])); } catch(ManagementException) {}
        var real = gpus.Where(g => Regex.IsMatch(g,"NVIDIA|Radeon|Intel|AMD",RegexOptions.IgnoreCase)).ToArray();
        if(real.Any(g=>g.IndexOf("NVIDIA",StringComparison.OrdinalIgnoreCase)>=0)){
            var nv=Btn("nvidia setup guide");Row("",nv);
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
        }
        grid=updates;
        Row("gpu",new Label { Text = string.Join(" / ", real.Length > 0 ? real : gpus.ToArray()).ToLowerInvariant(), AutoSize = true });
        Choices(channel,"Windows stable (NVIDIA)","Windows stable (AMD)");
        if(real.Any(g=>Regex.IsMatch(g,"Radeon|AMD",RegexOptions.IgnoreCase)) && !real.Any(g=>g.Contains("NVIDIA"))) channel.SelectedIndex=1;
        Choices(provider,"GitHub","Codeberg"); Row("release source",provider);
        Row("Update channel",channel,check); Row("release",releases,install);
        repo.Dock=DockStyle.Fill;repo.BackColor=game.BackColor;repo.ForeColor=game.ForeColor;repo.BorderStyle=BorderStyle.FixedSingle;
        Row("source url",repo,gitImport);Row("",zipImport,notes);
        var mouseBuild=Btn("install prewarm + mouse runtime");Row("",mouseBuild);
        mouseBuild.Click+=async delegate {if(busy)return;
            await Import("https://github.com/ughhlarpers/larp-launcher/releases/download/v0.4.0/larp-1.0.10-prewarm.zip");};
        gitImport.Click+=async delegate {if(String.IsNullOrWhiteSpace(repo.Text)){status.Text="paste a GitHub, Codeberg or Fluxer ZIP link";return;}string url=repo.Text.Trim();
            Uri uri;
            if(Uri.TryCreate(url,UriKind.Absolute,out uri)){
                string page=uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
                foreach(bool codeberg in new[]{false,true}){
                    if(!String.Equals(page,Packages.Repository(codeberg)+"/releases",StringComparison.OrdinalIgnoreCase) &&
                       (codeberg || !String.Equals(page,"https://github.com/gamingwithhomie/larp/releases",StringComparison.OrdinalIgnoreCase)))continue;
                    provider.SelectedIndex=codeberg?1:0;
                    check.PerformClick();
                    return;
                }
            }
            await Import(url);};
        zipImport.Click+=async delegate {using(var file=new OpenFileDialog{Filter="zip archive (*.zip)|*.zip"}) {
            if(file.ShowDialog(this)==DialogResult.OK)await Import(file.FileName);}};
        overrides["LARP_DATA_DIR"]=Path.Combine(root,"profile","game-data");
        overrides["LARP_CACHE_DIR"]=Path.Combine(root,"profile","cache");
        LoadProfile();
        SelectLatestInstalled();
        latestInstalled.CheckedChanged+=delegate {SelectLatestInstalled();EnabledState();};
        version.SelectionChangeCommitted+=delegate {latestInstalled.Checked=false;};
        Page(home);
        provider.SelectedIndexChanged += delegate { releases.Items.Clear(); EnabledState(); SaveProfile(); };
        channel.SelectedIndexChanged += delegate { releases.Items.Clear(); SelectLatestInstalled(); EnabledState(); };
        releases.SelectedIndexChanged += delegate { EnabledState(); };
        check.Click += async delegate {
            busy=true; EnabledState(); releases.Items.Clear(); status.Text="Checking "+provider.Text+"…";
            try { bool amd=channel.SelectedIndex==1; bool codeberg=provider.SelectedIndex==1; var rows=await Task.Run(()=>Packages.Discover(amd,codeberg));
                foreach(var row in rows) releases.Items.Add(row);
                if(rows.Count>0) releases.SelectedIndex=0;
                status.Text=rows.Count==0 ? "No compatible releases with a SHA-256 digest found." : "Newest release shown first. Choose Install to download it.";
            } catch(Exception ex) { status.Text=ex.Message; } finally {busy=false; EnabledState();}
        };
        notes.Click += delegate { var r=(Release)releases.SelectedItem;
            Process.Start(r.PageUrl); };
        install.Click += async delegate {
            var r=(Release)releases.SelectedItem;
            if(Packages.WindowsAsset(r).name=="larp.exe" && !Directory.Exists(Path.Combine(root,"shader-replace")) && version.Items.Count==0){
                await Import(r.PageUrl); return;
            }
            busy=true; EnabledState(); status.Text="Downloading and verifying "+r.tag_name+"…";
            try { await Task.Run(()=>Packages.Install(root,r)); Versions(r.Folder); SelectLatestInstalled(); SaveProfile(); status.Text="Installed "+r.tag_name+". Ready to play."; }
            catch(Exception ex) {status.Text=ex.Message;} finally {busy=false; EnabledState();}
        };
        warm.Click+=delegate {Launch(true);};
        play.Click+=delegate {Launch(false);};
        storage.Click+=delegate {try{
            string cwd=File.Exists(game.Text)?Path.GetDirectoryName(Path.GetFullPath(game.Text)):root;
            string cache;if(!overrides.TryGetValue("LARP_CACHE_DIR",out cache))cache=Environment.GetEnvironmentVariable("LARP_CACHE_DIR");
            if(String.IsNullOrWhiteSpace(cache))cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"larp","cache");
            if(Storage.Dialog(this,Storage.Resolve(cache,cwd),Storage.Resolve(Support.DataRoot(overrides),cwd),game.Text,
                version.SelectedIndex<0?null:Path.Combine(root,version.Text),!busy && version.SelectedIndex>=0 && File.Exists(game.Text)))Launch(true);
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
    void Launch(bool warming, LaunchPreset preset=null) {
            try { if(latestInstalled.Checked){Versions(version.Text);SelectLatestInstalled();}
                var info=preset==null ? Packages.LaunchInfo(root,version.Text,game.Text,resolution.Text,mode.Text,
                new[]{"auto","mnk","pad"}[input.SelectedIndex],console.SelectedIndex==0?"series-x":"series-s") : PresetInfo(preset);
                if(preset==null)foreach(var option in overrides)info.EnvironmentVariables[option.Key]=option.Value;
                var active=GameSession.Find(game.Text);
                if(active.Count!=0){status.Text="already running: "+active[0].VersionName(root)+" (pid "+active[0].Id+"). see session controls.";return;}
                SaveProfile();
                DateTime launch=DateTime.UtcNow.AddSeconds(-2);
                int pid=Warmup.Start(info,warming,SessionFinished);observed[pid]=launch;details.Visible=false;
                NoticeDuringGame();
                if(warming){monitoredPid=pid;menuWasReady=false;status.Text="warm-up started · pid "+pid;}
                else status.Text="started larp "+version.Text+" · pid "+pid;
            } catch(Exception ex) {status.Text=ex.Message;}
    }
    async Task Import(string source) {
        busy=true;EnabledState();status.Text="preparing package…";
        try {
            var selected=await Task.Run(()=>Imports.Install(root,source,()=> (bool)Invoke(new Func<bool>(()=>
                MessageBox.Show(this,"build this source with cargo? build scripts from this source run with your windows account.\n\n"+source,
                "build trusted source",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes))));
            if(!IsPrewarm(selected))latestInstalled.Checked=false;
            Versions(selected);SelectLatestInstalled();SaveProfile();status.Text="import complete · play uses "+Packages.Display(version.Text);
        } catch(Exception ex){status.Text=ex.Message;}finally{busy=false;EnabledState();}
    }
    void SaveProfile() {
        var values=new[]{game.Text,version.Text,resolution.Text,mode.Text,input.Text,console.Text,channel.Text,repo.Text,new JavaScriptSerializer().Serialize(overrides),provider.Text,latestInstalled.Checked.ToString()};
        Directory.CreateDirectory(Path.GetDirectoryName(profile));
        string temp=profile+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(temp,new JavaScriptSerializer().Serialize(values));
        try { if(File.Exists(profile)) File.Replace(temp,profile,null); else File.Move(temp,profile); }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    void LoadProfile() {
        if(!File.Exists(profile)) return;
        try {var v=new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(profile)); if(v==null || v.Length<7)return;
            game.Text=v[0]; var boxes=new[]{version,resolution,mode,input,console,channel};
            for(int i=0;i<boxes.Length;i++) SelectValue(boxes[i],i==5 && v[i+1]=="AMD test releases"?"Windows stable (AMD)":v[i+1]);
            latestInstalled.Checked=v.Length>=11?String.Equals(v[10],"True",StringComparison.OrdinalIgnoreCase):
                !(v[1].StartsWith("import-") && version.Items.Contains(v[1]) && !IsPrewarm(v[1]));
            if(v.Length>=10)SelectValue(provider,v[9]);
            if(v.Length>=9){repo.Text=v[7];overrides=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(v[8])??new Dictionary<string,string>();}
        } catch(Exception) {}
    }
    [STAThread] static void Main(string[] args) {

        bool first;
        using(var activate=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,
            @"Local\Ughhlarpers.LarpLauncher.Activate",out first)){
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
