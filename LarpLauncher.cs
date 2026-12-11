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

[assembly: System.Reflection.AssemblyVersion(LauncherIdentity.Number + ".0")]
[assembly: System.Reflection.AssemblyFileVersion(LauncherIdentity.Number + ".0")]
[assembly: System.Reflection.AssemblyInformationalVersion(LauncherIdentity.Display)]

internal static class LauncherIdentity {
    internal const string Number = "0.8.10";
#if DEV_PREVIEW
    internal const string Suffix = "-preview.12";
#else
    internal const string Suffix = "";
#endif
    internal const string Display = Number + Suffix;

    internal static bool IsNewerStable(Version released) {
        var current = new Version(Number);
        return released > current || (released == current && !String.IsNullOrEmpty(Suffix));
    }
}

public class Asset {
    public string name, digest, browser_download_url;
    public long size;
}
public class Release {
    public string tag_name, name, html_url, body;
    internal bool amdChannel, dilih, manualInstallConfirmed;
    internal RuntimeSource source;
    internal Asset communityAsset;
    internal string iceBuild;
    internal string RepositoryUrl {get{return (source??RuntimeSource.Official).Repository;}}
    internal string DisplayTag {get{return source!=null && source.Adapter=="leonida"?"v"+LeonidaRuntime.Version(assets[0].name):tag_name;}}
    internal string Folder {
        get {
            if(source!=null && source.Adapter=="leonida")return LeonidaRuntime.Folder(this);
            if(source!=null && source.Adapter=="standalone")return source.Id+"-"+tag_name.Substring(1);
            if(iceBuild!=null)return iceBuild;
            if(communityAsset!=null)return "import-"+communityAsset.digest.Substring(7,16).ToLowerInvariant();
            string version=tag_name.Substring(1);
            if(prerelease && amdChannel)version+="-preview";
            if(dilih)return version+"-dilih";
            if(amdChannel && !tag_name.Contains("-amd"))return version+"-amd";
            return version;
        }
    }
    internal string PageUrl { get { return RepositoryUrl + "/releases/tag/" + Uri.EscapeDataString(tag_name); } }
    public bool draft, prerelease;
    public Asset[] assets;
    public override string ToString() { return name ?? tag_name; }
}

static class Packages {
    internal static readonly Regex DilihTag=new Regex(@"\Av[0-9]+(?:\.[0-9]+){1,3}\z");
    internal static List<Release> CommunityReleases(RuntimeSource source) {
        var found=new List<Release>();
        foreach(var row in source.PublishedReleases()){
            if(row.prerelease)continue;
            row.source=source;
            foreach(var asset in row.assets){
                if(!source.OwnsAsset(row,asset) || !asset.name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))continue;
                var digest=Digest(row,asset);
                if(digest==null)continue;
                asset.digest=digest;
                found.Add(new Release{tag_name=row.tag_name,name=row.tag_name+" · "+asset.name,source=source,communityAsset=asset});
            }
        }
        return found;
    }
    internal static string Digest(Release release, Asset asset) {
        var pins=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(!String.IsNullOrEmpty(asset.digest)){
            if(!Regex.IsMatch(asset.digest,@"\Asha256:[a-f0-9]{64}\z",RegexOptions.IgnoreCase))return null;
            pins.Add(asset.digest);
        }
        string file=Regex.Escape(asset.name);
        foreach(Match line in Regex.Matches(release.body??"", @"(?im)^[ \t]*(?:"+file+@"[ \t]+([a-f0-9]{64})|([a-f0-9]{64})[ \t]+\*?"+file+@")[ \t]*\r?$"))
            pins.Add("sha256:"+(line.Groups[1].Success?line.Groups[1].Value:line.Groups[2].Value));
        // Historic Forgejo release notes sometimes put the filename and digest inline.
        string afterName = @"`\**[ \t]*(?:\([`0-9, .]+bytes\)[ \t]*[^\w\r\n`]*[ \t]*)?SHA-256:?[ \t]*`([A-Fa-f0-9]{64})`";
        foreach(Match match in Regex.Matches(release.body??"", "`"+file+afterName, RegexOptions.IgnoreCase))
            pins.Add("sha256:"+match.Groups[1].Value);
        if(pins.Count>1)return null;
        if(pins.Count==1)return pins.First();
        if(release.source==null || release.source.Adapter!="legacy")return null;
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
    static readonly Regex Tag = new Regex(@"^v[0-9]+\.[0-9]+\.[0-9]+(?:-amd(?:-(?:test|rc)\.[0-9]+)?)?$");
    public static bool IsVersion(string folder) { return RuntimeLayout.IsStandalone(folder) || IceAmd.IsBuild(folder) || LeonidaRuntime.IsBuild(folder) || Tag.IsMatch("v" + folder) || Regex.IsMatch(folder ?? "", @"\A(?:[0-9]+\.[0-9]+\.[0-9]+-amd(?:-(?:test|rc)\.[0-9]+)?-preview|import-[a-f0-9]{16}|[0-9]+(?:\.[0-9]+){1,3}-dilih)\z"); }
    public static string Display(string id) {
        if(IceAmd.IsBuild(id) || RuntimeLayout.RequiresOwnCache(id))return Launcher.BuildCaption(id);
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
            var asset = release.assets.FirstOrDefault(a => a != null && a.name == name &&
                (release.source??RuntimeSource.Official).OwnsAsset(release,a) &&
                Regex.IsMatch(Digest(release,a) ?? "", "^sha256:[a-fA-F0-9]{64}$") && a.size > 0);
            if (asset != null) return asset;
        }
        return null;
    }
    internal static int PreviewNumber(string name) {
        var m=Regex.Match(name,@"-(?:test|rc)\.([0-9]+)(?:-preview)?\z");
        int n;return m.Success && Int32.TryParse(m.Groups[1].Value,out n)?n:Int32.MaxValue;
    }
    internal static List<Release> Discover(RuntimeSource source,bool amd=false,bool amdTest=false) {
        if(source.Adapter=="ice-amd")return IceAmd.Releases();
        if(source.Adapter=="zip")return CommunityReleases(source);
        bool dilih=source.Adapter=="dilih";
        var found=new List<Release>();
        foreach(var r in source.PublishedReleases()){
            if(!(dilih?DilihTag:Tag).IsMatch(r.tag_name))continue;
            bool isAmd=r.tag_name.Contains("-amd");
            if(r.prerelease!=(amdTest && amd && !dilih) || (r.prerelease && !isAmd) || (!amd && isAmd))continue;
            if(!r.prerelease && PreviewNumber(r.tag_name)!=Int32.MaxValue)continue;
            r.source=source;r.dilih=dilih;r.amdChannel=amd && !dilih;
            if(WindowsAsset(r)!=null)found.Add(r);
        }
        return found.OrderByDescending(r=>new Version(r.tag_name.Substring(1).Split('-')[0]))
            .ThenByDescending(r=>PreviewNumber(r.tag_name)).ToList();
    }
    internal static void CopyTree(string source, string dest) {
        Directory.CreateDirectory(dest);
        foreach (string file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(dest, Path.GetFileName(file)));
        foreach (string dir in Directory.GetDirectories(source)) CopyTree(dir, Path.Combine(dest, Path.GetFileName(dir)));
    }
    public static void Install(string root, Release release) {
        var reviewed=CuratedCatalog.Verify(release);
        if(release.source.Adapter=="standalone"){RuntimeLayout.InstallStandalone(root,reviewed,release);return;}
        if (!(release.dilih || release.source.Adapter=="leonida"?DilihTag:Tag).IsMatch(release.tag_name)) throw new IOException("Unsupported release tag.");
        string dest = Path.Combine(root, release.Folder);
        if (Directory.Exists(dest)) throw new IOException("This version is already installed.");
        Asset asset = release.source.Adapter=="zip" || release.source.Adapter=="leonida"?release.assets[0]:WindowsAsset(release);
        if (asset == null) throw new IOException("No verified Windows package for this release.");
        string temp = Directory.CreateDirectory(Path.Combine(root, ".install-" + Guid.NewGuid().ToString("N"))).FullName;
        try {
            string file = Path.Combine(temp, asset.name);
            CuratedCatalog.Download(release,file);
            string stage = Directory.CreateDirectory(Path.Combine(temp, "runtime")).FullName;
            if(release.source.Adapter=="leonida"){
                LeonidaRuntime.Extract(reviewed,file,stage);
                Directory.Move(stage,dest);return;
            }
            if (asset.name == "larp.exe") File.Move(file, Path.Combine(stage, "larp.exe"));
            else {
                Imports.Extract(file, stage);
                var bins = Directory.GetFiles(stage, "larp.exe", SearchOption.AllDirectories);
                if (bins.Length != 1) throw new IOException("Expected one larp.exe in the Windows package.");
                stage = Path.GetDirectoryName(bins[0]);
            }
            CuratedCatalog.InstallLibraries(reviewed,temp,stage);
            bool complete=release.dilih || release.source.Adapter=="zip" || asset.name.EndsWith("-FULL.zip",StringComparison.OrdinalIgnoreCase);
            if(complete && (!File.Exists(Path.Combine(stage,"D3D12","D3D12Core.dll")) ||
               !Directory.Exists(Path.Combine(stage,"shader-replace")) || !Directory.EnumerateFiles(Path.Combine(stage,"shader-replace"),"*.dxil").Any()))
                throw new IOException("The full runtime package is missing its graphics runtime or replacement shaders.");
            Imports.CheckWindowsBinary(Path.Combine(stage,"larp.exe"));
            if (!String.Equals(Imports.Hash(Path.Combine(stage,"larp.exe")),reviewed.BinSha,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Runtime executable does not match the reviewed build.");
            Imports.Runtime(root,stage);
            if(release.source.Adapter=="zip")File.WriteAllText(Path.Combine(stage,"launcher-source.txt"),asset.browser_download_url);
            Directory.Move(stage, dest);
        } finally { Imports.CleanInstallDirectory(temp); }
    }
    public static ProcessStartInfo LaunchInfo(string root, string ver, string file, string resolution, string mode, string input, string console) {
        if (!IsVersion(ver) || !File.Exists(file) || !String.Equals(Path.GetExtension(file), ".exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose an installed release and an existing game executable.");
        file = Path.GetFullPath(file);
        var info = new ProcessStartInfo(RuntimeLayout.Executable(root,ver),
            "run \"" + file + "\" --console " + console + " --execute") {
            WorkingDirectory = Path.GetDirectoryName(file), UseShellExecute = false
        };
        info.EnvironmentVariables["LARP_GAME_DIR"] = info.WorkingDirectory;
        if (Launcher.ValidSize(resolution)) SetExplicitResolution(info, resolution);
        else info.EnvironmentVariables.Remove("LARP_RESOLUTION");
        info.EnvironmentVariables["LARP_DISPLAY_MODE"] = mode;
        info.EnvironmentVariables["LARP_CONTROLS"] = input;
        VodkaSetup.SetEnvironment(info,ver);
        return info;
    }
    internal static void SetExplicitResolution(ProcessStartInfo info, string size) {
        // LarpCity reads these legacy names before LARP_RESOLUTION.
        info.EnvironmentVariables.Remove("LARP_NATIVE_OUTPUT");
        info.EnvironmentVariables.Remove("LARP_NATIVE_SIZE");
        info.EnvironmentVariables["LARP_RESOLUTION"] = size;
    }
}

sealed partial class Launcher : LauncherWindow {
    readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    readonly string profile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "profile", "settings.json");
    readonly TableLayoutPanel settings = new TableLayoutPanel(), updates = new TableLayoutPanel();
    readonly TableLayoutPanel settingsMore=new TableLayoutPanel();
    readonly Panel settingsHost=new Panel(),buildsHost=new Panel();
    readonly TableLayoutPanel modPage=new TableLayoutPanel();
    readonly TableLayoutPanel installedPage=new TableLayoutPanel(), savesPage=new TableLayoutPanel(),playersPage=new TableLayoutPanel(),pointerPage=new TableLayoutPanel();
    Action<int> buildSection;
    Action describePublisher;
    const int InstalledPage=0, DownloadPage=1, ModsPage=2;
    TableLayoutPanel grid;
    readonly Panel home = new Panel{BackColor=Color.Transparent}, pages = new Panel{BackColor=Color.Transparent};
    readonly Label summary = new Label();
    readonly Button settingsTab = Btn("settings"), updatesTab = Btn("updates");
    readonly TextBox repo=new TextBox();
    Dictionary<string,string> overrides=new Dictionary<string,string>();
    readonly TextBox game = new TextBox();
    readonly ComboBox version = List(), resolution = List(), mode = List(), input = List(), console = List(), channel = List(), provider = List(), releases = List();
    readonly Label status = new Label();
    readonly Button warm=Btn("warm up");
    readonly Label warmth=new Label {AutoSize=true,Anchor=AnchorStyles.None,ForeColor=Color.Silver};
    readonly Button check = Btn("check releases"), install = Btn("Install"), play = Btn("Play game"), notes = Btn("Release notes");
    bool busy;
    const string LauncherReleasePage="https://github.com/ughhlarpers/larp-launcher/releases/latest";
    readonly Button updateNotice=Btn("launcher update available · view release");
    Version availableLauncher;
    DateTime checkLauncherAfter=DateTime.MinValue;
    bool gameWasRunning;
    static Version NewLauncherVersion(){
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var request=(HttpWebRequest)WebRequest.Create(LauncherReleasePage);
        request.Method="HEAD";
        request.AllowAutoRedirect=false;
        request.UserAgent="Larp-Windows-Launcher/1";
        request.Timeout=10000;
        using(var response=(HttpWebResponse)request.GetResponse()){
            int status=(int)response.StatusCode;
            if(status<300 || status>=400)throw new IOException("GitHub did not return a latest release link.");
            return NewerVersionAtReleaseLink(response.Headers["Location"]);
        }
    }
    static Version NewerVersionAtReleaseLink(string location){
        var tag=Regex.Match(location??"",
            @"\A(?:https://github\.com)?/ughhlarpers/larp-launcher/releases/tag/v([0-9]+\.[0-9]+\.[0-9]+)\z");
        Version version;
        if(!tag.Success || !Version.TryParse(tag.Groups[1].Value,out version))return null;
        return LauncherIdentity.IsNewerStable(version)?version:null;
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
            if(!CanStartGame(title,PackageExe))return;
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
        if(FindGameSessions(game.Text,HasPackage()?PackageExe:null).Count>0)throw new IOException("close the game before resetting resolution settings");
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
    static List<GameSession> FindGameSessions(string gamePath,string packageExe=null){
        List<GameSession> found;
        try{found=GameSession.Find(gamePath,packageExe);}
        catch(Exception ex){
            if(!(ex is ManagementException || ex is System.Runtime.InteropServices.COMException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception))throw;
            found=new List<GameSession>();
            Warmup.IncludeManaged(found,gamePath);
            if(found.Count==0)throw;
            return found;
        }
        Warmup.IncludeManaged(found,gamePath);
        return found;
    }
    bool CanStartGame(string gamePath,string packageExe){
        var found=FindGameSessions(gamePath,packageExe);
        if(found.Count==0)return true;
        activeHomeSession=found.FirstOrDefault(s=>s.HasWindow)??found[0];
        Page(home);RenderSessions(found);RefreshSetupStatus();
        status.Text="Close the existing "+activeHomeSession.VersionName(root)+" session before starting another.";
        return false;
    }
    async Task RefreshSessions() {
        if(checking || IsDisposed)return;
        RefreshSetupStatus();RefreshStats();checking=true;string path=game.Text;
        try {
            var found=await Task.Run(()=>FindGameSessions(path,HasPackage()?PackageExe:null));
            if(IsDisposed || path!=game.Text)return;
            activeHomeSession=found.FirstOrDefault(s=>s.HasWindow)??found.FirstOrDefault();
            RefreshSetupStatus();
            RenderSessions(found);
            ObservePackageActivity(found);
            bool playing=found.Count!=0 || Warmup.Active || (packageWindow!=null && !packageWindow.HasExited &&
                DateTime.Now-packageWindow.StartTime<TimeSpan.FromSeconds(5));
            ObservePublisherUpdates(playing);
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

        } catch(Exception ex){if(!IsDisposed)status.Text="session check: "+ex.Message;}
        finally {checking=false;}
    }
    void RenderSessions(List<GameSession> found){
        string key=String.Join("|",found.Select(s=>s.Id+"-"+s.Start.Ticks+"-"+s.HasWindow));
        if(sessionKey==key)return;
        sessionKey=key;
        while(sessions.Controls.Count>0)sessions.Controls[0].Dispose();
        foreach(var s in found) {
            var row=new FlowLayoutPanel {AutoSize=true,WrapContents=false};
            var sessionLabel=new Label {Text=BuildCaption(s.VersionName(root))+(s.HasWindow?" · running":" · no game window"),AutoSize=true,Anchor=AnchorStyles.Left};
            if(activeHomeSession!=null && s.Id==activeHomeSession.Id)sessionLabel.Name="primarySessionLabel";
            row.Controls.Add(sessionLabel);
            Describe(row,"Build: "+s.VersionName(root)+" · process "+s.Id);
            if(s.HasWindow) {
                var show=Btn("return to game");
                show.Click+=delegate{ReturnToSession(s);};row.Controls.Add(show);
            }
            var stop=Btn("close game");stop.Name="close-"+s.Id;stop.Tag=s;
            stop.Enabled=!closingGames.Contains(s.Id);
            stop.Click+=delegate{CloseGame(s);};
            row.Controls.Add(stop);sessions.Controls.Add(row);
        }
        UpdateSessionFooter();
    }
    readonly HashSet<int> closingGames=new HashSet<int>();
    bool HomeActionEnabled(){
        return activeHomeSession==null?!busy:!closingGames.Contains(activeHomeSession.Id);
    }
    void UpdateCloseButtons(GameSession session){
        play.Enabled=HomeActionEnabled();
        foreach(var button in sessions.Controls.Find("close-"+session.Id,true))
            button.Enabled=!closingGames.Contains(session.Id);
    }
    async void CloseGame(GameSession session){
        if(!closingGames.Add(session.Id))return;
        try{
            UpdateCloseButtons(session);
            if(MessageBox.Show(this,"Have you saved your progress? Choose Yes to close the game.","close game",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            status.Text="asking the game to close…";
            bool closed=await Task.Run(()=>session.RequestClose(8000));
            if(IsDisposed)return;
            if(closed)status.Text="game closed";
            else if(MessageBox.Show(this,"The game is still open. Force it to close? Unsaved progress can be lost. Choose No to leave it running.","force close game",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
                Warmup.MarkEnding(session);
                status.Text="closing game…";
                await Task.Run(()=>session.Act(true));
                if(!IsDisposed && status.Text=="closing game…")status.Text="game closed";
            }else status.Text="game is still open";
            await RefreshSessions();
        }catch(Exception ex){if(!IsDisposed)status.Text=ex.Message;}
        finally{closingGames.Remove(session.Id);if(!IsDisposed)UpdateCloseButtons(session);}
    }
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
        if(page==settingsHost)ShowSettingsLanding();
        SelectArtwork(page.Tag as string ?? "home");
        home.Visible = page == home; settingsHost.Visible = page == settingsHost; buildsHost.Visible = page == buildsHost;
        page.BringToFront();
        SetNavigation(page);UpdateSessionFooter();
        status.Text = "";
        UpdatePlaySummary();
        UpdateTourPage();
        AcceptButton = page == home ? play : null;
        });
    }
    Action<int> Sections(Panel host,Control[] content,string[] titles){
        host.Dock=DockStyle.Fill;host.Padding=new Padding(40,20,40,18);pages.Controls.Add(host);
        var frame=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty};
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));frame.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var body=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
        body.Controls.AddRange(content);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true,Padding=new Padding(0,0,0,6)};
        var buttons=titles.Select(t=>Btn(PlayerLabels.Get(t))).ToArray();bar.Controls.AddRange(buttons);
        var heading=new Label{Text="Library",AutoSize=true,Font=LauncherStyle.Font(25),Margin=new Padding(0,0,0,10)};
        heading.Disposed+=delegate{heading.Font.Dispose();};
        frame.Controls.Add(heading,0,0);frame.Controls.Add(bar,0,1);frame.Controls.Add(body,0,2);host.Controls.Add(frame);
        Action<int> show=index=>ChangeView(delegate{
            host.Tag=titles[index];
            if(activePage==host)SelectArtwork(titles[index]);
            for(int i=0;i<content.Length;i++){
                content[i].Visible=i==index;
                buttons[i].FlatAppearance.BorderColor=i==index?LauncherStyle.Accent:LauncherStyle.Edge;
            }
            status.Text="";
        });
        if(host==buildsHost){buttons[InstalledPage].Visible=false;buttons[DownloadPage].Visible=false;bar.Controls.SetChildIndex(buttons[PublisherUpdatesPage],0);}
        for(int i=0;i<buttons.Length;i++){
            int index=i;
            buttons[i].Click+=delegate{show(index);};
        }
        show(host==buildsHost?PublisherUpdatesPage:0);return show;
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
    readonly HashSet<string> separateCaches=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string CacheFor(string build){
        if(Packages.IsVersion(build) && (separateCaches.Contains(build) || RuntimeLayout.RequiresOwnCache(build)))
            return Path.Combine(Path.GetDirectoryName(profile),"build-caches",build);
        string shared;if(!overrides.TryGetValue("LARP_CACHE_DIR",out shared))shared=Environment.GetEnvironmentVariable("LARP_CACHE_DIR");
        return String.IsNullOrWhiteSpace(shared)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"larp","cache"):shared;
    }
    void ApplyCache(ProcessStartInfo info,string build){
        if(playerId.Length!=0)info.EnvironmentVariables["LARP_DATA_DIR"]=ActiveDataRoot();
        if(separateCaches.Contains(build) || RuntimeLayout.RequiresOwnCache(build))info.EnvironmentVariables["LARP_CACHE_DIR"]=CacheFor(build);
        LeonidaRuntime.Configure(info,root,build);
    }
    bool IsPrewarm(string id) {
        return File.Exists(Path.Combine(root,id,"larp-prewarm-v1.txt"));
    }
    RuntimeSource SelectedSource {get{return provider.SelectedItem as RuntimeSource??RuntimeSource.Official;}}
    void SelectLatestInstalled() {
        if(!latestInstalled.Checked || version.SelectedIndex<0)return;
        var from=CuratedCatalog.InstalledBuild(version.Text);
        var target=CuratedCatalog.AutomaticUpgrades(from).FirstOrDefault(r=>version.Items.Contains(r.Folder));
        if(target==null)return;
        try{if(CuratedCatalog.SameInstalledBinary(root,from.Release()) && CuratedCatalog.SameInstalledBinary(root,target))SelectValue(version,target.Folder);}
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    async Task CheckRuntimeUpdate() {
        if(!latestInstalled.Checked || busy || version.SelectedIndex<0 || Warmup.Active)return;
        string selected=version.Text;
        bool installing=false;
        try {
            if(GameSession.Find(game.Text,HasPackage()?PackageExe:null).Count!=0)return;
            var from=CuratedCatalog.InstalledBuild(selected);
            var release=CuratedCatalog.AutomaticUpgrades(from).FirstOrDefault();
            if(release==null || !await Task.Run(()=>CuratedCatalog.SameInstalledBinary(root,from.Release())))return;
            if(IsDisposed || Disposing || !latestInstalled.Checked || busy || selected!=version.Text || PublisherPackageUnavailable(release))return;
            string target=release.Folder;
            if(Directory.Exists(Path.Combine(root,target)) || Warmup.Active || GameSession.Find(game.Text,HasPackage()?PackageExe:null).Count!=0)return;
            installing=busy=true;EnabledState();status.Text="updating runtime to "+release.DisplayTag+"…";
            await Task.Run(()=>InstallBuild(release));
            Versions(target);SelectLatestInstalled();SaveProfile();status.Text="Updated runtime. Available in Builds."+await MaybeRecycleOlderBuildsAsync(target);
        } catch(Exception ex){if(!IsDisposed)status.Text="automatic update: "+ex.Message;}
        finally{if(installing && !IsDisposed){busy=false;EnabledState();}}
    }
    void InstallBuild(Release r){
        var reviewed=CuratedCatalog.Verify(r);
        if(r.iceBuild!=null)IceAmd.Install(root,r);else Packages.Install(root,r);
        BuildCleanup.RecordFresh(Path.Combine(root,r.Folder),r.Folder,reviewed,reviewed.ReleaseVersion,reviewed.BinSha);
    }
    void Versions(string selected) {
        version.Items.Clear();
        foreach (var dir in Directory.GetDirectories(root).OrderByDescending(x => x)) {
            var v = Path.GetFileName(dir);
            if (Packages.IsVersion(v) && File.Exists(RuntimeLayout.Executable(root,v))) version.Items.Add(v);
        }
        if (version.Items.Count > 0) version.SelectedIndex = 0;
        SelectValue(version, selected);
        FindInstalledPublisherBuilds();
        RefreshPublisherUpdatesView();
    }
    void EnabledState() {
        var r = releases.SelectedItem as Release;
        bool installed=r!=null && File.Exists(RuntimeLayout.Executable(root,r.Folder));
        bool unavailable=!installed && r!=null && PublisherPackageUnavailable(r);
        install.Text=installed?(version.Text==r.Folder?"in use":"use this build"):unavailable?"unavailable":"install build";
        install.Enabled = !busy && r != null && !unavailable && !(installed && version.Text==r.Folder);
        notes.Enabled = !busy && r != null;
        version.Enabled=latestInstalled.Enabled=!busy;
        packagePlay.Enabled=!busy;
        homePreset.Enabled=editHomePreset.Enabled=!busy;modBuild.Enabled=!busy;
        play.Enabled=HomeActionEnabled();warm.Enabled=!busy && version.SelectedItem!=null && File.Exists(game.Text);
        provider.Enabled=releases.Enabled=check.Enabled=!busy;
        channel.Enabled=!busy && SelectedSource.HasChannels;
    }
    public Launcher() {
        Text="LARP Launcher"; Font=LauncherStyle.Font(10); BackColor=LauncherStyle.Canvas; ForeColor=LauncherStyle.Text;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi; ClientSize=new Size(1080,583); MinimumSize=SizeFromClientSize(new Size(620,478)); StartPosition=FormStartPosition.CenterScreen;
        ShellLayout();
        RefreshMatchingGameBadge();
        foreach(var panel in new[]{settings,settingsMore,savesPage,playersPage,pointerPage,installedPage,updates,modPage}) {
            panel.Dock=DockStyle.Fill; panel.Padding=new Padding(6,8,6,6); panel.ColumnCount=3; panel.AutoScroll=true;
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        }
        SetupSettingsLanding();
        buildSection=Sections(buildsHost,new Control[]{installedPage,updates,modPage,CreatePublisherUpdatesPage()},new[]{"Build options","Find builds","Mods","Builds"});
        LoadRecentPlay();
        LoadPresetSlots();
        home.Dock=DockStyle.Fill; pages.Controls.Add(home);
        var prepare=Btn("Prepare shaders");
        SetupNativeHome(prepare);
        settingsTab.Click+=delegate{Page(settingsHost);};
        updatesTab.Click+=delegate{
            if(activePage==buildsHost)return;
            buildSection(PublisherUpdatesPage);
            Page(buildsHost);
        };
        details.Visible=false;details.Click+=delegate{ShowCrash(lastCrash);};
        updateNotice.Visible=false;updateNotice.Click+=delegate{
            try{Process.Start(LauncherReleasePage);}catch(Exception ex){status.Text="could not open the release page: "+ex.Message;}
        };
        setup.Click+=delegate{if(!busy)ShowGuidedSetup();};
        game.TextChanged+=delegate{RefreshSetupStatus();};version.SelectedIndexChanged+=delegate{RefreshSetupStatus();};
        if(HasPackage())packagePlay.Click+=delegate{LaunchPackage();};
        System.Threading.CancellationTokenSource shaderPrepCancel=null;
        prepare.Click+=async delegate{
            if(shaderPrepCancel!=null){shaderPrepCancel.Cancel();prepare.Enabled=false;return;}
            if(busy)return;
            string selected=version.Text;
            bool vodka=String.Equals(selected,VodkaSetup.Build,StringComparison.OrdinalIgnoreCase);
            if(!vodka && (RuntimeLayout.RequiresOwnCache(selected) || !IsPrewarm(selected))){
                status.Text="Offline shader preparation is not verified for this build. Use Warm up instead.";return;
            }
            if(vodka && MessageBox.Show(this,"Prepare shaders for "+BuildCaption(selected)+" in its own gameplay cache? This can use substantial CPU, memory and disk. It does not open the game.",
                "Prepare shaders",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            try{
                if(Storage.AnyRuntime() || FindGameSessions(game.Text,HasPackage()?PackageExe:null).Count!=0)
                    throw new IOException("Close the running game before preparing shaders.");
                var info=Packages.LaunchInfo(root,selected,game.Text,resolution.Text,mode.Text,input.Text,console.Text);
                ApplyDefaultOverrides(info);
                ApplyCache(info,selected);
                busy=true;EnabledState();prepare.Enabled=false;
                if(vodka){
                    string title=game.Text;
                    if(!await Task.Run(()=>VodkaSetup.IsShaderPrepEngine(info.FileName)))throw new IOException("Shader prep is verified only for the unmodified VODKA 0.5.4 engine.");
                    if(!RuntimeLayout.Complete(Path.GetDirectoryName(info.FileName),selected))throw new IOException("VODKA needs its Direct3D runtime and replacement shaders first.");
                    VodkaSetup.ShaderPrepInfo(info,title,CacheFor(selected));
                    shaderPrepCancel=new System.Threading.CancellationTokenSource();prepare.Text="Stop shader prep";prepare.Enabled=true;
                }else info.Arguments="prepare-pipelines";
                info.CreateNoWindow=true;info.RedirectStandardOutput=true;info.RedirectStandardError=true;
                info.StandardOutputEncoding=System.Text.Encoding.UTF8;info.StandardErrorEncoding=System.Text.Encoding.UTF8;
                status.Text=vodka?"Preparing shaders for "+BuildCaption(selected)+".":"Reading recorded pipelines.";
                preparing=true;prepStats=new PipelineProgress(status.Text);RenderProgress(prepStats);
                await Warmup.PrepareRecorded(info,line=>{prepStats.Read(line);RenderProgress(prepStats);},
                    shaderPrepCancel==null?System.Threading.CancellationToken.None:shaderPrepCancel.Token);
                if(prepStats.Percent!=-2){prepStats.Label=vodka?"Offline shader prep finished.":"Pipeline preparation finished.";prepStats.Percent=100;}
                status.Text=prepStats.Label;
            }catch(OperationCanceledException){status.Text="Shader preparation stopped. Existing cache files were not cleared.";prepStats=new PipelineProgress(status.Text){Percent=-2};}
            catch(Exception ex){status.Text=ex.Message;prepStats=new PipelineProgress("Preparation failed: "+ex.Message){Percent=-2};}
            finally{
                if(shaderPrepCancel!=null){shaderPrepCancel.Dispose();shaderPrepCancel=null;}
                preparing=false;RenderProgress(prepStats);busy=false;EnabledState();prepare.Text="Prepare shaders";prepare.Enabled=true;nextScan=DateTime.MinValue;
            }
        };
        RefreshSetupStatus();
        grid=installedPage;Versions("1.0.8"); var amdTools=Btn("AMD tools");Row("current build",version,amdTools);
        var playSelected=Btn("play this build");
        var backToBuilds=Btn("Back to Builds");backToBuilds.Click+=delegate{buildSection(PublisherUpdatesPage);};
        var gameSetup=Btn("Game setup");gameSetup.Name="libraryGameSetup";gameSetup.Click+=delegate{ShowGuidedSetup();};
        Actions("",playSelected,gameSetup,backToBuilds);
        playSelected.Click+=delegate{if(!busy && version.SelectedIndex>=0)Launch(false,null,true,version.Text);};
        Action refreshAmdTools=()=>{amdTools.Visible=IceAmd.IsBuild(version.Text);};
        version.SelectedIndexChanged+=delegate{refreshAmdTools();};refreshAmdTools();
        Describe(amdTools,"Edit Radeon runtime options or open the complete upstream graphics, controls and troubleshooting panel.");
        amdTools.Click+=delegate{try{IceAmd.Edit(this,root,version.Text,game.Text);}catch(Exception ex){status.Text=ex.Message;}};Row("",latestInstalled);
        grid=modPage;
        modBuild.AccessibleName="Build for mods";Row("build for mods",modBuild);

        var localMods=Btn("import mod ZIP…");localMods.Name="importModZip";
        var modSwitch=List();modSwitch.Items.AddRange(modNames);
        var modGroup=List(false);Choices(modGroup,"All mods","Trainer menus","Add-ons");
        var modCatalog=List(false);var modDownload=Btn("download");var catalogDescription=new Label{AutoSize=true};
        modGroup.Name="modCategory";modCatalog.Name="modSelection";
        var modCheck=Btn("Check for updates");var modReviewed=Btn("Install reviewed version");
        var modUpdateAll=Btn("Update installed copies");modUpdateAll.Name="updateCompatibleModCopies";
        var modCards=new DataGridView{Height=182};LibraryTable(modCards,"modCards");
        modCards.AccessibleName="Browse mods with descriptions";
        foreach(var name in new[]{"Mod","What it does","Installed","Status"})modCards.Columns.Add(name,name);
        int[] widths={24,39,15,22};
        for(int i=0;i<widths.Length;i++){modCards.Columns[i].FillWeight=widths[i];modCards.Columns[i].SortMode=DataGridViewColumnSortMode.NotSortable;}
        modDownload.Name="installModVersion";modCheck.Name="checkModVersion";modReviewed.Name="installReviewedMod";
        catalogDescription.Name="modReleaseDetails";catalogDescription.Dock=DockStyle.Fill;
        var showModUpdates=ConfigureModUpdates(modCatalog,modDownload,modCheck,modReviewed,modUpdateAll,catalogDescription,modCards);
        Action refreshMod=()=>{
            modSwitch.Enabled=playSelected.Enabled=!busy && version.SelectedIndex>=0;
            modSwitch.SelectedItem=version.SelectedIndex>=0?BuildMod(root,version.Text):"no mod";
            localMods.Enabled=!busy && Packages.IsVersion(LibraryModBuild);
            showModUpdates();
        };
        Action filterMods=()=>{
            var names=modGroup.SelectedIndex==1?StoryMod.Menus:modGroup.SelectedIndex==2?
                StoryMod.AddOns.Select(m=>m.Name).ToArray():StoryMod.Menus.Concat(StoryMod.AddOns.Select(m=>m.Name)).ToArray();
            modCards.SuspendLayout();modCatalog.BeginUpdate();
            try{
                modCards.Rows.Clear();modCatalog.Items.Clear();modCatalog.Items.AddRange(names);
                foreach(string name in names)modCards.Rows.Add(name,StoryMod.Description(name),"—","Choose a build");
                modCatalog.SelectedIndex=0;
                if(modCards.Rows.Count>0)modCards.CurrentCell=modCards.Rows[0].Cells[0];
            }finally{modCatalog.EndUpdate();modCards.ResumeLayout();}
        };
        modCards.CurrentCellChanged+=delegate{
            if(modCards.CurrentRow!=null && modCards.CurrentRow.Index<modCatalog.Items.Count)
                modCatalog.SelectedIndex=modCards.CurrentRow.Index;
        };
        modGroup.SelectedIndexChanged+=delegate{filterMods();};modCatalog.SelectedIndexChanged+=delegate{refreshMod();};
        bool choseModBuild=false;
        modBuild.SelectionChangeCommitted+=delegate{choseModBuild=true;};
        Action syncModBuilds=()=>{
            string priorModBuild=modBuild.Text;
            string[] ids=version.Items.Cast<string>().ToArray();
            if(!ids.SequenceEqual(modBuild.Items.Cast<string>())){modBuild.Items.Clear();modBuild.Items.AddRange(ids);}
            string choice=choseModBuild && ids.Contains(priorModBuild)?priorModBuild:version.Text;
            if(ids.Contains(choice))modBuild.SelectedItem=choice;
        };
        modBuild.SelectedIndexChanged+=delegate{refreshMod();};
        version.SelectedIndexChanged+=delegate{syncModBuilds();refreshMod();};
        modPage.VisibleChanged+=delegate{if(modPage.Visible){syncModBuilds();refreshMod();}};
        filterMods();syncModBuilds();
        localMods.Click+=async delegate{if(!busy){await ImportModZip(modCatalog.Text);refreshMod();}};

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
        Row("Browse",modGroup);Row("",modCards);Row("",catalogDescription);
        Actions("",modDownload,modCheck,modReviewed,modUpdateAll);
        Actions("your package",localMods);grid=installedPage;Row("shader cache",privateCache);
        Describe(privateCache,"Applies to the selected build, including presets pinned to it. Starts an empty cache on first use. Uncheck to use the existing shared cache again. Saves use the same location.");
        version.SelectedIndexChanged+=delegate{privateCache.Enabled=version.SelectedIndex>=0 && !RuntimeLayout.RequiresOwnCache(version.Text);privateCache.Checked=separateCaches.Contains(version.Text) || RuntimeLayout.RequiresOwnCache(version.Text);};
        privateCache.Click+=delegate{
            string id=version.Text;if(!Packages.IsVersion(id))return;
            bool wasSeparate=separateCaches.Contains(id);
            if(privateCache.Checked)separateCaches.Add(id);else separateCaches.Remove(id);
            try{SaveProfile();nextScan=DateTime.MinValue;RefreshStats();status.Text="cache preference saved for "+BuildCaption(id)+" · applies next launch";}
            catch(Exception ex){if(wasSeparate)separateCaches.Add(id);else separateCaches.Remove(id);privateCache.Checked=wasSeparate;status.Text=ex.Message;}
        };
        grid=settings;
        Row("mod",modSwitch);
        Choices(resolution,"1920x1080","Game setting","1280x720","1664x936","2560x1440","3440x1440","3840x2160"); CustomSizes(resolution);Row("Resolution",resolution);
        Choices(mode,"windowed","borderless","fullscreen"); Row("Display mode",mode);
        var binds=Btn("input bindings");
        Choices(input,"Automatic","Mouse and keyboard","Controller"); Row("Controls",input,binds);
        binds.Click+=async delegate {try{
            if(version.SelectedIndex<0)throw new IOException("choose a build under builds → installed first");
            string file;overrides.TryGetValue("LARP_CONTROLS_INI",out file);
            if(version.Text.EndsWith("-dilih",StringComparison.OrdinalIgnoreCase)){
                if(await InputBindings.EditForkBindings(this,root,version.Text,file,game.Text))status.Text="DILIH bindings saved · applies next launch";
                return;
            }
            string data=ActiveDataRoot();
            string saved=InputBindings.Edit(this,root,version.Text,game.Text,file,data);
            if(saved!=null){overrides["LARP_CONTROLS_INI"]=saved;SaveProfile();status.Text="bindings saved · applies on next launch";}
        }catch(Exception ex){status.Text=ex.Message;}};
        Choices(console,"Series X","Series S"); Row("Console",console);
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
            ApplyDefaultOverrides(info);
            bool known=version.Text=="1.0.10" || File.Exists(Path.Combine(root,version.Text,"larp-input-v1.txt"));
            PictureSettings.Edit(this,Path.Combine(title,"settings.ini"),known,key=>key=="LARP_RESOLUTION"
                ? info.EnvironmentVariables["LARP_NATIVE_OUTPUT"] ?? info.EnvironmentVariables["LARP_NATIVE_SIZE"] ?? info.EnvironmentVariables[key]
                : info.EnvironmentVariables[key]);
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"game settings");}};
        var previous=Btn("last crash");previous.Click+=delegate{try{ShowCrash(CrashReport.Find(CrashDirectory(),0,DateTime.MinValue,PackageData));}catch(Exception ex){status.Text=ex.Message;}};
        Actions("configuration",titleSettings,advanced);

        Actions("crash reports",previous,export);
        var startup=Btn("Open VODKA startup log");
        startup.Click+=delegate{try{
            string log=Path.Combine(root,"profile","vodka-startup.log");
            if(!File.Exists(log)){MessageBox.Show(this,"Launch VODKA 0.5.4 first.","VODKA startup log");return;}
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"),
                "\""+log+"\""){UseShellExecute=false});
        }catch(Exception ex){status.Text=ex.Message;}};
        Actions("runtime diagnostics",startup);
        var importSaves=Btn("import saves");var bundled=Btn("debug saves");var exportSaves=Btn("export saves");
        var restore=Btn("restore previous saves");
        grid=playersPage;PlayerControls();grid=savesPage;Row(PlayerLabels.Get("active player"),savePlayerName);
        Actions("your saves",importSaves,exportSaves);
        var saveProfiles=Btn("Manage save profiles");saveProfiles.Name="manageSaveProfiles";
        Describe(saveProfiles,"Optional: switch between existing separate save folders. This does not change the in-game account name.");
        saveProfiles.Click+=delegate{
            if(settingsSavesCard==null)return;
            OpenSettingsSection(settingsSavesCard,"These existing profiles use separate save folders. They do not change your name in game.",playersPage);
            settingsSectionTitle.Text="Save profiles";
        };
        int profileRow=savesPage.RowCount;
        Actions("existing save profiles",saveProfiles);
        legacyProfileActions=savesPage.Controls.Cast<Control>().Where(c=>savesPage.GetRow(c)==profileRow).ToArray();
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
        var stats=Btn("stats and warm-up");stats.Click+=delegate{Page(statsPage);};
        Actions("performance",stats);
        if(HasPackage())Actions("existing installation",packagePlay);
        var gpus = new List<string>();
        try { using(var query = new ManagementObjectSearcher("select Name from Win32_VideoController"))
            using(var adapters = query.Get()) foreach(ManagementObject item in adapters) gpus.Add(Convert.ToString(item["Name"])); } catch(ManagementException) {}
        var real = gpus.Where(g => Regex.IsMatch(g,"NVIDIA|Radeon|Intel|AMD",RegexOptions.IgnoreCase)).ToArray();
        if(real.Any(g=>g.IndexOf("NVIDIA",StringComparison.OrdinalIgnoreCase)>=0)){
            var nv=Btn("nvidia setup guide");Actions("graphics tools",nv);
            nv.Click+=delegate{OptionalSetup(this,true);};
        }
        var history=Btn("release history");
        Describe(history,"Open the launcher's release notes on GitHub.");
        history.Click+=delegate{
            try{Process.Start("https://github.com/ughhlarpers/larp-launcher/releases");}
            catch(System.ComponentModel.Win32Exception ex){status.Text=ex.Message;}
        };
        Row("launcher "+LauncherIdentity.Display,history);grid=pointerPage;AddPointerControls();
        grid=updates;



        Row("gpu",new Label { Text = string.Join(" / ", real.Length > 0 ? real : gpus.ToArray()).ToLowerInvariant(), AutoSize = true });
        Choices(channel,"Windows stable (NVIDIA)","Windows stable (AMD)","Windows test (AMD)");
        if(real.Any(g=>Regex.IsMatch(g,"Radeon|AMD",RegexOptions.IgnoreCase)) && !real.Any(g=>g.Contains("NVIDIA"))) channel.SelectedIndex=1;
        provider.Items.AddRange(CuratedCatalog.Sources);
        provider.SelectedItem=RuntimeSource.Official;
        provider.AccessibleName="Build family";releases.AccessibleName="Build release";Row("build family",provider);
        var reason=new Label{AutoSize=true,MaximumSize=new Size(460,0),ForeColor=Color.WhiteSmoke};
        Row("gpu channel",channel);Row("release",releases);Row("details",reason);
        describePublisher=()=>{
            var selected=releases.SelectedItem as Release;
            reason.Text=provider.SelectedIndex>=0?SelectedSource.Description:"Choose a build family to see its releases.";
            if(selected!=null)reason.Text+=Environment.NewLine+CuratedCatalog.Receipt(selected);
            if(selected!=null && PublisherPackageUnavailable(selected))
                reason.Text+=Environment.NewLine+"The publisher no longer lists this reviewed file. See Publisher updates for details.";
        };
        describePublisher();
        Describe(provider,"Choose the build you want, such as LarpCity, DILIH or MiniXS.");
        Actions("",install,notes,check);
        foreach(var table in new[]{settings,settingsMore,savesPage,playersPage,pointerPage,installedPage,updates,modPage}){
            table.RowCount++;table.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        }
        overrides["LARP_DATA_DIR"]=Path.Combine(root,"profile","game-data");
        overrides["LARP_CACHE_DIR"]=Path.Combine(root,"profile","cache");
        LoadProfile();RefreshPlayers();
        SelectLatestInstalled();
        effectiveProfile=ReadControlValues();
        privateCache.Enabled=version.SelectedIndex>=0 && !RuntimeLayout.RequiresOwnCache(version.Text);privateCache.Checked=separateCaches.Contains(version.Text) || RuntimeLayout.RequiresOwnCache(version.Text);
        latestInstalled.CheckedChanged+=delegate {SelectLatestInstalled();EnabledState();};
        version.SelectionChangeCommitted+=delegate {latestInstalled.Checked=false;SaveProfile();EnabledState();};
        Page(home);
        provider.SelectedIndexChanged += delegate { releases.Items.Clear();describePublisher();EnabledState();SaveProfile(); };
        channel.SelectedIndexChanged += delegate { releases.Items.Clear();describePublisher();SelectLatestInstalled();EnabledState(); };
        provider.SelectionChangeCommitted+=async delegate{await Task.Yield();if(!busy)await CheckReleases("");};
        channel.SelectionChangeCommitted+=async delegate{SaveProfile();await Task.Yield();if(!busy)await CheckReleases("");};
        releases.SelectedIndexChanged += delegate { describePublisher();EnabledState(); };
        updates.VisibleChanged+=async delegate{
            if(updates.Visible && !busy && releases.Items.Count==0)await CheckReleases("");
        };
        check.Click += async delegate {RequestPublisherRefresh();await CheckReleases("");};
        notes.Click += delegate { var r=(Release)releases.SelectedItem;
            Process.Start(r.PageUrl); };
        install.Click += async delegate {
            var r=releases.SelectedItem as Release;if(busy || r==null)return;
            busy=true;EnabledState();
            try{
                CuratedCatalog.ConfirmLibraryChoice(r,await LocalHardware());
                if(File.Exists(RuntimeLayout.Executable(root,r.Folder))){
                    if(!await Task.Run(()=>CuratedCatalog.SameInstalledBinary(root,r))){
                        status.Text="Your installed copy has a different runtime. Choose it under Installed to keep using it.";return;
                    }
                    latestInstalled.Checked=false;Versions(r.Folder);SaveProfile();buildSection(InstalledPage);status.Text="selected "+BuildCaption(r.Folder);
                }else{
                    status.Text="Downloading and verifying "+r.DisplayTag+"…";
                    await Task.Run(()=>InstallBuild(r));Versions(r.Folder);SelectLatestInstalled();SaveProfile();buildSection(InstalledPage);status.Text="Installed "+r.DisplayTag+"."+await MaybeRecycleOlderBuildsAsync(r.Folder);
                }
            }catch(Exception ex){status.Text=ex.Message;}finally{busy=false;EnabledState();}
        };
        warm.Click+=delegate {Launch(true);};
        play.Click+=delegate{
            if(activeHomeSession!=null)CloseGame(activeHomeSession);
            else PlayHomeChoice();
        };
        FormClosing += delegate(object sender,FormClosingEventArgs e) { if(busy){e.Cancel=true;status.Text="Setup is still running. Close the launcher when it finishes.";return;} try {SaveProfile();} catch(IOException) {} catch(UnauthorizedAccessException) {}
            if(e.CloseReason==CloseReason.UserClosing && (Warmup.Active || gameWasRunning)){e.Cancel=true;Hide();}
        };
        EnabledState();
        Shown+=async delegate {sessionTimer.Start();await RefreshSessions();if(!IsDisposed)await CheckRuntimeUpdate();};
        sessionTimer.Tick+=async delegate {await RefreshSessions();};
        FormClosed+=delegate {sessionTimer.Dispose();SetMatchingGameBadge(null);if(packageWindow!=null)packageWindow.Dispose();};
    }
    internal void RestoreWindow(){RestoreCaptionWindow();}
    void SessionFinished(int pid,DateTime start,string error,LocalGameplayRecord feedback=null){
        if(IsDisposed || !IsHandleCreated)return;
        try{BeginInvoke(new Action(delegate{
            if(error!=null)status.Text="session monitor: "+error;
            ReadFinalReport(pid,start);
            AskGameplayFeedback(feedback);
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
    void ApplyDefaultOverrides(ProcessStartInfo info) {
        foreach(var option in overrides)info.EnvironmentVariables[option.Key]=option.Value;
        if(ValidSize(resolution.Text))Packages.SetExplicitResolution(info,resolution.Text);
    }
    async void Launch(bool warming, LaunchPreset preset=null,bool keepSelection=false,string repeatBuild=null) {
            try { if(!CanStartGame(game.Text,HasPackage()?PackageExe:null))return;
                if(!keepSelection && latestInstalled.Checked && (preset==null || String.IsNullOrEmpty(preset.Build))){Versions(version.Text);SelectLatestInstalled();}
                var info=preset==null ? Packages.LaunchInfo(root,repeatBuild??version.Text,game.Text,resolution.Text,mode.Text,
                new[]{"auto","mnk","pad"}[input.SelectedIndex],console.SelectedIndex==0?"series-x":"series-s") : PresetInfo(preset);
                if(IceAmd.IsBuild(IceAmd.BuildId(info.FileName)))IceAmd.ApplyOptions(info);
                if(preset==null)ApplyDefaultOverrides(info);
                ApplyCache(info,IceAmd.BuildId(info.FileName));
                string build=IceAmd.BuildId(info.FileName);
                InputBindings.ApplyForkBindings(root,build,info);
                string notice=Path.Combine(root,"profile","cache-notice-"+build+".txt");
                bool firstRebuild=(build=="1.2.4" || build=="1.2.4-amd-preview" || build=="1.2.4-amd") && !File.Exists(notice);
                if(firstRebuild && MessageBox.Show(this,"LarpCity 1.2.4 rebuilds shaders on first use. This can take several minutes. To keep the older build’s cache separate, choose Cancel and enable ‘separate cache for this build’ in settings. Choose OK to continue.","first launch · shader cache",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
                SaveProfile();
                DateTime launch=DateTime.UtcNow.AddSeconds(-2);
                string launchMod=warming?null:(preset==null?null:preset.Mod)??BuildMod(root,build);
                if(!warming)ApplyLaunchMod(root,build,info,launchMod);
                if(!warming && preset!=null)StoryMod.Combine(root,build,info,launchMod,preset.AddOns);
                if(!warming && (launchMod=="Account Name" || (preset!=null && (preset.AddOns??new string[0]).Contains("Account Name"))))info.EnvironmentVariables["IGNITION_ACCOUNT_NAME"]=PlayerName(playerId);
                bool vodkaStartup=VodkaSetup.FinalizePlayWithReuse(info,build,RuntimeLayout.Executable(root,build), VodkaSetup.Supported(build)?RuntimeLayout.Executable(root,build==VodkaSetup.Build?VodkaSetup.NewBuild:VodkaSetup.Build):null);
                if(vodkaStartup && !warming && build==VodkaSetup.NewBuild) {
                    string data=info.EnvironmentVariables["LARP_DATA_DIR"];
                    string settingsPath=null;
                    try{settingsPath=Path.Combine(SaveImport.TitleFolder(game.Text,String.IsNullOrWhiteSpace(data)?ActiveDataRoot():data),"settings.ini");}
                    catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Xml.XmlException){}
                    string missing=VodkaSetup.MissingFrameGen(info,settingsPath);
                    if(missing!=null) {
                        if(MessageBox.Show(this,"Set up "+missing+" for the frame generation mode you selected, then play?\n\n"+
                            "LARP checks other verified local VODKA builds first. This does not enable a different graphics mode.",
                            "Set up & play",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
                        if(Storage.AnyRuntime() || FindGameSessions(game.Text,HasPackage()?PackageExe:null).Count!=0)
                            throw new IOException("Close the game before preparing graphics runtimes.");
                        busy=true;EnabledState();
                        try {
                            status.Text="Setting up "+missing+".";
                            string[] desired=missing=="AMD FidelityFX"?new[]{"FSR"}:missing=="Intel XeSS"?new[]{"XeSS"}:
                                missing=="DLSS INT8"?new[]{"DLSSINT8"}:
                                String.IsNullOrWhiteSpace(info.EnvironmentVariables["LARP_DLSS_INT8"]) ||
                                info.EnvironmentVariables["LARP_DLSS_INT8"].Equals("off",StringComparison.OrdinalIgnoreCase)
                                    ?new[]{"DLSS","Streamline"}:new[]{"DLSS","Streamline","DLSSINT8"};
                            string engine=RuntimeLayout.Executable(root,build),sibling=RuntimeLayout.Executable(root,VodkaSetup.Build);
                            await Task.Run(()=>{
                                string[] reuse=VodkaSetup.MatchesBuild(sibling,VodkaSetup.Build)?new[]{Path.GetDirectoryName(sibling)}:new string[0];
                                foreach(var rows in RuntimeReadiness.Groups(VodkaSetup.ReadManifest().Where(r=>desired.Contains(r[0])).ToArray()))
                                    VodkaSetup.InstallPinnedComponent(Path.GetDirectoryName(engine),"vodka.exe",VodkaSetup.EngineFor(build),rows,reuse);
                                VodkaSetup.FinalizePlayWithReuse(info,build,engine,sibling);
                            });
                            var unresolved=VodkaSetup.MissingFrameGen(info,settingsPath);
                            if(unresolved!=null)throw new IOException(unresolved+" was not found in the configured path. LARP left the game closed.");
                        }finally{busy=false;EnabledState();}
                    }
                }
                string cacheReuse=MaybeReusePipelineCache(build,info,game.Text,warming);
                if(cacheReuse!=null && !CanStartGame(game.Text,HasPackage()?PackageExe:null))return;
                bool promptPreview=false;
                if(!warming && build==ControllerPrompts.Build){
                    string style=ControllerPrompts.Read(root);
                    if(style==ControllerPrompts.Keyboard){
                        busy=true;EnabledState();
                        try{
                            string title=game.Text;
                            await Task.Run(()=>ControllerPrompts.ApplyKeyboard(root,info,title));
                            promptPreview=true;
                        }finally{busy=false;EnabledState();}
                        if(!CanStartGame(game.Text,HasPackage()?PackageExe:null))return;
                    }else if(style!=ControllerPrompts.Packs[0]){
                        busy=true;EnabledState();
                        try{
                            status.Text="Preparing the isolated Controller Prompts test copy…";
                            string runtime=info.FileName,title=game.Text;
                            Func<bool> running=()=>Storage.AnyRuntime();
                            info.FileName=await Task.Run(()=>ControllerPrompts.Stage(root,runtime,title,style,running));
                            info.WorkingDirectory=Path.GetDirectoryName(info.FileName);
                            promptPreview=true;
                        }finally{busy=false;EnabledState();}
                        if(!CanStartGame(game.Text,HasPackage()?PackageExe:null))return;
                    }
                }
                var feedback=warming||promptPreview?null:CaptureFeedback(build,info.FileName,launchMod,preset==null?null:preset.AddOns);
                Action<int,DateTime,string> complete=(id,started,error)=>SessionFinished(id,started,error,feedback);
                int pid=Warmup.StartWithLaunchBadge(info,warming,complete,game.Text,
                    vodkaStartup && !warming?Path.Combine(root,"profile","vodka-startup.log"):null,matchingGameBadge);observed[pid]=launch;details.Visible=false;if(!warming)WatchPointer(pid);
                if(firstRebuild){try{File.WriteAllText(notice,"shown");}catch(IOException){}catch(UnauthorizedAccessException){}}
                NoticeDuringGame();
                if(warming){monitoredPid=pid;menuWasReady=false;status.Text="warm-up started · pid "+pid;}
                else{
                    status.Text="started larp "+build+" · pid "+pid+(String.IsNullOrWhiteSpace(cacheReuse)?"":" · "+cacheReuse);
                    try{RememberPlay(build,preset,launchMod);}catch(IOException ex){status.Text+=" · could not save last play: "+ex.Message;}catch(UnauthorizedAccessException ex){status.Text+=" · could not save last play: "+ex.Message;}
                }
            } catch(Exception ex) {status.Text=ex.Message;}
    }
    async Task CheckReleases(string tag) {
        busy=true; EnabledState(); releases.Items.Clear(); status.Text="Checking "+provider.Text+"…";
        try {
            var source=SelectedSource;
            bool amd=channel.SelectedIndex>0 && source.HasChannels, test=channel.SelectedIndex==2 && source.HasChannels;
            var pc=await LocalHardware();
            var rows=provider.SelectedIndex<0?new List<Release>():CuratedCatalog.LibraryPackages(source,amd,test,pc);
            foreach(var row in rows)if(String.IsNullOrEmpty(tag) || String.Equals(row.tag_name,tag,StringComparison.OrdinalIgnoreCase))releases.Items.Add(row);
            if(releases.Items.Count>0)releases.SelectedIndex=0;
            if(releases.Items.Count>0)status.Text="";
            else if(provider.SelectedIndex<0)status.Text="Choose a build family to browse its releases.";
            else if(pc.Adapters.Count==0)status.Text="Windows could not identify a graphics card for this catalog.";
            else status.Text="No reviewed release matches your graphics card on this channel. Try another build family or GPU channel.";
        } catch(Exception ex){status.Text=ex.Message;} finally{busy=false;EnabledState();}
    }
    string[] originalProfile,effectiveProfile;
    string previousSource,previousSourceList="[]";
    string[] ReadControlValues(){
        var source=provider.SelectedItem as RuntimeSource;
        return new[]{game.Text,version.Text,resolution.Text,mode.Text,input.Text,console.Text,channel.Text,repo.Text,
            new JavaScriptSerializer().Serialize(overrides),source!=null?source.Id:(previousSource??""),
            latestInstalled.Checked.ToString(),previousSourceList,new JavaScriptSerializer().Serialize(separateCaches.OrderBy(s=>s).ToArray()),
            Boolean.TrueString,playerId,lockPointer.Checked.ToString(),quitKey.Text,hideKey.Text};
    }
    void SaveProfile(){WriteProfile(false);}
    void WriteProfile(bool confirmSetup) {
        var current=ReadControlValues();
        if(confirmSetup)current[1]=Convert.ToString(version.SelectedItem);
        // Finish setup explicitly confirms game and build, even if a UI fallback already displays that build.
        bool setupChanged=confirmSetup && (originalProfile==null || originalProfile.Length<2 ||
            originalProfile[0]!=current[0] || originalProfile[1]!=current[1]);
        if(!setupChanged && originalProfile!=null && effectiveProfile!=null && current.SequenceEqual(effectiveProfile))return;
        var values=new string[Math.Max(current.Length,originalProfile==null?0:originalProfile.Length)];
        if(originalProfile!=null)Array.Copy(originalProfile,values,originalProfile.Length);
        for(int i=0;i<current.Length;i++){
            if((confirmSetup && i<2) || originalProfile==null || i>=originalProfile.Length || effectiveProfile==null || current[i]!=effectiveProfile[i])values[i]=current[i];
        }
        Directory.CreateDirectory(Path.GetDirectoryName(profile));
        string temp=profile+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(temp,new JavaScriptSerializer().Serialize(values));
        try { if(File.Exists(profile)) File.Replace(temp,profile,null); else File.Move(temp,profile);
            originalProfile=values;effectiveProfile=current;
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    int SourceIndex(string id){
        var source=RuntimeSource.FromSetting(id);
        if(source==null)return -1;
        for(int i=0;i<provider.Items.Count;i++)
            if(((RuntimeSource)provider.Items[i]).Id.Equals(source.Id,StringComparison.OrdinalIgnoreCase))return i;
        return -1;
    }
    void LoadProfile() {
        if(!File.Exists(profile)) return;
        try {var v=new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(profile)); if(v==null || v.Length<7)return;
            originalProfile=v;
            game.Text=v[0]; var boxes=new[]{version,resolution,mode,input,console,channel};
            for(int i=0;i<boxes.Length;i++) SelectValue(boxes[i],i==5 && v[i+1]=="AMD test releases"?"Windows stable (AMD)":v[i+1]);
            if(!String.IsNullOrWhiteSpace(v[1]) && !version.Items.Contains(v[1]))version.SelectedIndex=-1;
            latestInstalled.Checked=v.Length>=11?String.Equals(v[10],"True",StringComparison.OrdinalIgnoreCase):
                !((v[1]??"").StartsWith("import-") && version.Items.Contains(v[1]) && !IsPrewarm(v[1]));
            if(v.Length>=12)previousSourceList=v[11];
            if(v.Length>=18){lockPointer.Checked=v[15]=="True";SelectValue(quitKey,v[16]);SelectValue(hideKey,v[17]);}
            Guid savedId;if(v.Length>=15 && Guid.TryParseExact(v[14],"N",out savedId) && Directory.Exists(PlayerFolder(v[14])))playerId=v[14];
            if(v.Length>=10){previousSource=v[9];provider.SelectedIndex=SourceIndex(previousSource);}
            if(v.Length>=9){repo.Text=v[7];overrides=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(v[8])??new Dictionary<string,string>();}
            if(v.Length>=13)foreach(string id in new JavaScriptSerializer().Deserialize<string[]>(v[12])??new string[0])if(Packages.IsVersion(id))separateCaches.Add(id);
        } catch(Exception) {}
    }
#if DEV_PREVIEW
    static string PreviewActivationName() {
        string folder=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar).ToUpperInvariant();
        using(var digest=SHA256.Create())
            return @"Local\Ughhlarpers.LarpLauncher.Preview."+BitConverter.ToString(digest.ComputeHash(System.Text.Encoding.UTF8.GetBytes(folder)),0,12).Replace("-","");
    }
#endif
    [STAThread] static void Main(string[] args) {

        bool first;
        using(var activate=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,
            #if DEV_PREVIEW
            PreviewActivationName(),out first)
#else
            @"Local\Ughhlarpers.LarpLauncher.Activate",out first)
#endif
            ){
            if(!first){activate.Set();return;}
            LauncherWindow.EnableWindowScaling();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(var form=new Launcher()){
                var timer=new Timer {Interval=250};
                timer.Tick+=delegate{if(activate.WaitOne(0)){form.RestoreWindow();}};
                timer.Start();try{Application.Run(form);}finally{timer.Dispose();}
            }
        }
    }
}
