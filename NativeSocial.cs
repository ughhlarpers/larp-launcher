using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Local settings stay separate from presets and old launcher profiles.
sealed class ActivityPreferences {
    public bool Enabled;
    public bool Timer = true;
    public bool Location;
    public bool Players;
}

sealed class GameActivity {
    public readonly int Id;
    public readonly DateTime Start;
    public DateTime PhaseStart { get; private set; }
    public bool Preparing { get; private set; }
    public const string PlayingDetails = "Playing Grand Theft Auto VI";
    const string BadgeUrl = "https://raw.githubusercontent.com/ughhlarpers/larp-launcher/6da5b6a2972168d1a167fdef4ca451223d8980a8/assets/larp-badge.png";
    public string Mission, Area;
    public int Count, Capacity;
    public DateTime LastReport;
    public GameActivity(int id, DateTime start, bool preparing=false) {
        Id=id; Start=start.ToUniversalTime(); PhaseStart=Start; Preparing=preparing;
    }

    public void MarkPlaying(DateTime since) {
        if(!Preparing)return;
        Preparing=false;
        PhaseStart=since.ToUniversalTime();
        if(PhaseStart<Start)PhaseStart=Start;
    }

    public static Dictionary<string,object> CardFields(string details) {
        return new Dictionary<string,object>{
            {"type",0},{"details",details},
            {"assets",new Dictionary<string,object>{{"large_image",BadgeUrl},{"large_text","LARP Launcher"}}}
        };
    }

    // Opt-in runtime protocol on the child process's stderr. Use public IDs only.
    // No game captions, folder names or freeform log messages leave the launcher.
    public const string Prefix = "LARP_ACTIVITY_V1 ";
    public void Report(string json, DateTime received) {
        if(Preparing || json.Length>512)return;
        Dictionary<string,object> row;
        try {row=new JavaScriptSerializer{MaxJsonLength=512,RecursionLimit=4}.Deserialize<Dictionary<string,object>>(json);}
        catch(ArgumentException){return;}catch(InvalidOperationException){return;}
        if(row==null)return;
        object mission,area,count,capacity;
        row.TryGetValue("mission",out mission);row.TryGetValue("area",out area);
        row.TryGetValue("players",out count);row.TryGetValue("capacity",out capacity);
        Mission=Object.Equals(mission,"gone_fishing")?"Gone Fishing":null;
        Area=Object.Equals(area,"leonida_keys")?"Leonida Keys":Object.Equals(area,"vice_city")?"Vice City":null;
        Count=count is int?(int)count:0;Capacity=capacity is int?(int)capacity:0;
        if(Count<1 || Capacity<Count || Capacity>128){Count=0;Capacity=0;}
        LastReport=received;
    }
    public Dictionary<string,object> PublicFields(ActivityPreferences prefs,DateTime now) {
        var fields=CardFields(Preparing?"Preparing shaders":PlayingDetails);
        if(prefs.Timer)fields["timestamps"]=new {start=(long)(PhaseStart-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds};
        if(Preparing || now<LastReport || now-LastReport>TimeSpan.FromSeconds(90))return fields;
        if(prefs.Location && (Mission!=null || Area!=null))fields["state"]=String.Join(" · ",new[]{Mission,Area}.Where(x=>x!=null));
        if(prefs.Players && Count>0)fields["party"]=new Dictionary<string,object>{{"size",new[]{Count,Capacity}}};
        return fields;
    }
}

// Native desktop RPC. No HTTP, Discord login, process hooks, or third-party library.
sealed class DiscordRejectedException : IOException {
    public DiscordRejectedException(int code):base("Discord rejected the activity"+(code>0?" (code "+code+")":"")+"."){}
}

sealed class DiscordPipe : IDisposable {
    const int MaxFrame=65536;
    readonly NamedPipeClientStream pipe;
    readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=MaxFrame,RecursionLimit=24};
    Task<Frame> read;
    sealed class Frame {public int Op;public byte[] Content;}
    public DiscordPipe(string name,int connectMs) {
        pipe=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.Asynchronous,
            System.Security.Principal.TokenImpersonationLevel.Identification);
        try{pipe.Connect(connectMs);}catch{pipe.Dispose();throw;}
    }
    public void Dispose(){pipe.Dispose();if(read!=null)Observe(read);}
    static void Observe(Task t) {
        t.ContinueWith(f=>{var ignored=f.Exception;},CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
    }
    async Task ReadAll(byte[] bytes){
        int offset=0;
        while(offset<bytes.Length){
            int n=await pipe.ReadAsync(bytes,offset,bytes.Length-offset).ConfigureAwait(false);
            if(n==0)throw new EndOfStreamException();
            offset+=n;
        }
    }
    async Task<Frame> Next(){
        var header=new byte[8];await ReadAll(header).ConfigureAwait(false);
        int length=BitConverter.ToInt32(header,4);
        if(length<0 || length>MaxFrame)throw new InvalidDataException("Invalid Discord RPC frame length.");
        var frame=new Frame{Op=BitConverter.ToInt32(header,0),Content=new byte[length]};
        await ReadAll(frame.Content).ConfigureAwait(false);return frame;
    }
    void Send(int op,byte[] payload){
        byte[] data=new byte[8+payload.Length];
        Buffer.BlockCopy(BitConverter.GetBytes(op),0,data,0,4);Buffer.BlockCopy(BitConverter.GetBytes(payload.Length),0,data,4,4);
        Buffer.BlockCopy(payload,0,data,8,payload.Length);
        var write=pipe.WriteAsync(data,0,data.Length);
        if(!write.Wait(900)){Observe(write);throw new TimeoutException();}
    }
    void Send(int op,object value){Send(op,Encoding.UTF8.GetBytes(json.Serialize(value)));}
    Frame Read(int timeout){
        if(read==null)read=Next();
        if(!read.Wait(timeout))return null;
        var frame=read.Result;read=null;return frame;
    }
    Dictionary<string,object> ReadResponse(int timeout) {
        var frame=Read(timeout);if(frame==null)return null;
        if(frame.Op==3){Send(4,frame.Content);return null;}
        if(frame.Op==4)return null;
        if(frame.Op!=1 && frame.Op!=2)throw new IOException("Discord disconnected.");
        var row=json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(frame.Content));
        if(row==null)throw new InvalidDataException("Invalid response from Discord.");
        object evt;if(frame.Op==2 || (row.TryGetValue("evt",out evt) && Object.Equals(evt,"ERROR"))){
            object value,code;
            var data=row.TryGetValue("data",out value)?value as Dictionary<string,object>:null;
            if(data==null)data=row;
            int number=data.TryGetValue("code",out code) && code is int?(int)code:0;
            if(frame.Op==2 && number<=1001)throw new IOException("Discord disconnected.");
            throw new DiscordRejectedException(number);
        }
        return row;
    }
    Dictionary<string,object> Await(string key,string expected,string command){
        var clock=Stopwatch.StartNew();
        while(clock.ElapsedMilliseconds<1500){
            var row=ReadResponse((int)Math.Max(1,1500-clock.ElapsedMilliseconds));object value;
            object response;
            if(row!=null && row.TryGetValue(key,out value) && Object.Equals(value,expected) &&
                row.TryGetValue("cmd",out response) && Object.Equals(response,command))return row;
        }
        throw new TimeoutException("Discord did not acknowledge the update.");
    }
    public void Hello(string application){Send(0,new {v=1,client_id=application});Await("evt","READY","DISPATCH");}
    public Dictionary<string,object> Set(int pid,object activity){
        var nonce=Guid.NewGuid().ToString("N");
        Send(1,new {cmd="SET_ACTIVITY",args=new {pid=pid,activity=activity},nonce=nonce});return Await("nonce",nonce,"SET_ACTIVITY");
    }
    public void Poll(){ReadResponse(0);}
}

static class NativeSocial {
    // The public application ID is a resource so the launcher remains a single file.
    // Local maintainer builds can select a separate test registration.
    internal static string ApplicationId(){
        var raw=Environment.GetEnvironmentVariable("LARP_DISCORD_APPLICATION_ID");
        if(String.IsNullOrWhiteSpace(raw))using(var stream=typeof(NativeSocial).Assembly.GetManifestResourceStream("discord-application-id.txt"))
            if(stream!=null)using(var reader=new StreamReader(stream))raw=reader.ReadToEnd().Trim();
        return raw!=null && Regex.IsMatch(raw,@"\A[1-9][0-9]{16,19}\z")?raw:null;
    }
    static readonly object gate=new object();
    static readonly AutoResetEvent changed=new AutoResetEvent(false);
    static GameActivity session;
    static ActivityPreferences preferences=new ActivityPreferences();
    static string transportStatus="";
    static string acceptedCard="",lastTestResult="";
    static DateTime testUntil=DateTime.MinValue;
    static bool working;
    internal static Func<int,DiscordPipe> OpenPipe=index=>new DiscordPipe("discord-ipc-"+index,25);
    static string FileAt(string root,string name){return Path.Combine(root,"profile",name);}
    static T Load<T>(string path,T fallback) {
        if(!File.Exists(path))return fallback;
        var info=new FileInfo(path);
        if(info.Length>65536)throw new InvalidDataException("The social settings file is too large.");
        return new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=8}.Deserialize<T>(File.ReadAllText(path));
    }
    static void Save(string path,object value) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(value));
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static string SettingsSummary(string root){
        try{
            var saved=Load(FileAt(root,"discord-activity.json"),new ActivityPreferences());
            if(ApplicationId()==null)return "Unavailable in this build · Review Discord setup.";
            return saved!=null && saved.Enabled?"On · Share what you’re playing.":"Off · Share what you’re playing.";
        }catch(Exception){return "Review your saved activity preferences.";}
    }
    internal static void Begin(int id,DateTime start){BeginSession(new GameActivity(id,start));}
    internal static void BeginPreparing(int id,DateTime start){BeginSession(new GameActivity(id,start,true));}
    static void BeginSession(GameActivity next){
        lock(gate){
            if(session!=null && session.Id==next.Id && session.Start==next.Start)return;
            try{preferences=Load(FileAt(AppDomain.CurrentDomain.BaseDirectory,"discord-activity.json"),new ActivityPreferences())??new ActivityPreferences();}
            catch(Exception){preferences=new ActivityPreferences();}
            session=next;testUntil=DateTime.MinValue;acceptedCard="";transportStatus="";Wake();
        }
    }
    internal static void MarkPlaying(int id,DateTime start,DateTime since){
        lock(gate){
            if(session==null || session.Id!=id || session.Start!=start.ToUniversalTime() || !session.Preparing)return;
            session.MarkPlaying(since);Wake();
        }
    }
    internal static void End(int id,DateTime start){
        lock(gate){if(session==null || session.Id!=id || session.Start!=start.ToUniversalTime())return;session=null;acceptedCard="";Wake();}
    }
    internal static void SetPreferences(string root,ActivityPreferences next){
        Save(FileAt(root,"discord-activity.json"),next);
        lock(gate){preferences=next;if(!next.Enabled){testUntil=DateTime.MinValue;acceptedCard="";}Wake();}
    }
    internal static bool StartTest(){
        lock(gate){
            if(ApplicationId()==null || session!=null || testUntil>DateTime.UtcNow)return false;
            testUntil=DateTime.UtcNow.AddSeconds(20);transportStatus="";acceptedCard="";lastTestResult="";Wake();return true;
        }
    }
    internal static void StopTest(){
        lock(gate){if(testUntil!=DateTime.MinValue){testUntil=DateTime.MinValue;Wake();}}
    }
    static Dictionary<string,object> CurrentFields(DateTime now){
        if(session!=null && preferences.Enabled)return session.PublicFields(preferences,now);
        if(testUntil>now)return GameActivity.CardFields("Testing Rich Presence");
        return null;
    }
    static string Card(Dictionary<string,object> fields,Dictionary<string,object> ack){
        object data,name,state,party;
        var response=ack.TryGetValue("data",out data)?data as Dictionary<string,object>:null;
        var parts=new List<string>();
        if(response!=null && response.TryGetValue("name",out name) && name is string)parts.Add((string)name);
        parts.Add((string)fields["details"]);
        if(fields.TryGetValue("state",out state))parts.Add((string)state);
        if(fields.TryGetValue("party",out party)){
            var size=(int[])((Dictionary<string,object>)party)["size"];
            parts.Add(size[0]+" / "+size[1]+" players");
        }
        if(fields.ContainsKey("timestamps"))parts.Add("elapsed time");
        return String.Join(" · ",parts);
    }
    internal static string StatusText(){
        lock(gate){
            if(ApplicationId()==null)return "Unavailable. This build has no Discord application ID.";
            if(working || testUntil>DateTime.UtcNow || (preferences.Enabled && session!=null))
                return transportStatus.Length>0?transportStatus:"Connecting to Discord desktop…";
            return preferences.Enabled?"Waiting for a game or shader preparation.":"Game activity sharing is off.";
        }
    }
    internal static void Report(int id,string line){
        if(line==null || !line.StartsWith(GameActivity.Prefix,StringComparison.Ordinal) || line.Length>GameActivity.Prefix.Length+512)return;
        // The active worker reevaluates public fields once a second. Repeated snapshots don't wake it.
        lock(gate){if(session==null || session.Id!=id || !preferences.Enabled || (!preferences.Location && !preferences.Players))return;session.Report(line.Substring(GameActivity.Prefix.Length),DateTime.UtcNow);}
    }
    static void Wake(){
        if(!working && ((preferences.Enabled && session!=null) || testUntil>DateTime.UtcNow) && ApplicationId()!=null){
            working=true;Task.Run((Action)Publish);
        }
        changed.Set();
    }
    static void Status(string message){lock(gate){transportStatus=message;acceptedCard="";}}
    static void Publish(){
        DiscordPipe connection=null;
        int publisher;
        using(var process=Process.GetCurrentProcess())publisher=process.Id;
        var json=new JavaScriptSerializer();string last=null;
        bool testSent=false,wasTest=false;string testProblem="";
        DateTime reconnect=DateTime.MinValue, nextUpdate=DateTime.MinValue;
        try{
            for(;;){
                Dictionary<string,object> fields=null;
                lock(gate){fields=CurrentFields(DateTime.UtcNow);}
                if(fields==null)break;
                wasTest=Object.Equals(fields["details"],"Testing Rich Presence");
                try{
                    if(connection==null && DateTime.UtcNow>=reconnect){
                        for(int index=0;index<10 && connection==null;index++){
                            try{connection=OpenPipe(index);}
                            catch(TimeoutException){}catch(IOException){}catch(UnauthorizedAccessException){}
                        }
                        if(connection!=null)connection.Hello(ApplicationId());
                        else{testProblem="Discord desktop was unavailable.";Status("Discord desktop is unavailable. Open the desktop app. Retrying.");reconnect=DateTime.UtcNow.AddSeconds(15);}
                    }
                    if(connection!=null){
                        connection.Poll();
                        lock(gate){fields=CurrentFields(DateTime.UtcNow);if(fields==null)continue;}
                        string current=json.Serialize(fields);
                        if(current!=last && DateTime.UtcNow>=nextUpdate){
                            var receipt=connection.Set(publisher,fields);last=current;nextUpdate=DateTime.UtcNow.AddSeconds(5);
                            testSent=Object.Equals(fields["details"],"Testing Rich Presence");
                            lock(gate){transportStatus="Discord accepted the activity.";acceptedCard=Card(fields,receipt);}
                        }
                    }
                }catch(Exception ex){
                    if(connection!=null)connection.Dispose();connection=null;last=null;nextUpdate=DateTime.MinValue;
                    var error=ex.GetBaseException();testProblem=error is DiscordRejectedException?error.Message:
                        error is TimeoutException?"Discord did not acknowledge the request.":"Lost connection to Discord desktop.";
                    Status(testProblem+" Retrying.");
                    reconnect=DateTime.UtcNow.AddSeconds(15);
                }
                changed.WaitOne(1000);
            }
        }finally{
            bool clearAck=false;
            if(connection!=null){
                try{connection.Set(publisher,null);clearAck=true;}catch(Exception){}finally{connection.Dispose();}
            }
            lock(gate){
                if(wasTest)lastTestResult=testSent?(clearAck?"Last test accepted and cleared by Discord.":"Last test accepted. The connection closed before a clear was acknowledged."):
                    "Last test ended without an acknowledgement. "+testProblem;
                working=false;transportStatus="";acceptedCard="";
                if(testUntil<=DateTime.UtcNow)testUntil=DateTime.MinValue;Wake();
            }
        }
    }

    static Form Sheet(string title,Size size){
        var form=new LauncherWindow {Text=title,Size=size,MinimumSize=new Size(330,330),StartPosition=FormStartPosition.CenterParent,
            AutoScaleMode=AutoScaleMode.Font,Font=LauncherStyle.Font(10),BackColor=LauncherStyle.Canvas,ForeColor=LauncherStyle.Text,
            MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false};
        return form;
    }
    static TableLayoutPanel Rows(Form form){
        var outer=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=LauncherStyle.Canvas};
        var body=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=1,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(20),BackColor=LauncherStyle.Canvas};
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));outer.Controls.Add(body);form.Controls.Add(outer);return body;
    }
    static Label Caption(string text){return new Label{Text=text,AutoSize=true,Dock=DockStyle.Fill,Margin=new Padding(3,3,3,8)};}
    static Button ActionButton(string text){
        return new LauncherButton{Text=text,AutoSize=true,MinimumSize=new Size(90,36),Padding=new Padding(8,2,8,2),FlatStyle=FlatStyle.Flat,BackColor=LauncherStyle.Surface,ForeColor=LauncherStyle.Text};
    }
    static FlowLayoutPanel Actions(params Button[] buttons){
        var row=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};
        row.Controls.AddRange(buttons);return row;
    }
    static void Add(TableLayoutPanel layout,Control control){
        int i=layout.RowCount++;layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.Controls.Add(control,0,i);
    }
    internal static async void DiscordSettings(IWin32Window owner,string root){
        using(var form=Sheet("Discord activity",new Size(530,505))){
            var layout=Rows(form);var message=Caption("");string path=FileAt(root,"discord-activity.json");
            ActivityPreferences p;
            try{p=Load(path,new ActivityPreferences())??new ActivityPreferences();}
            catch(Exception){p=new ActivityPreferences();message.Text="Could not read activity preferences. Save to replace them.";}
            bool configured=ApplicationId()!=null;
            lock(gate){if(!working && session==null)preferences=p;}
            var launcher=owner as Launcher;
            var enabled=new CheckBox{Text="Share game activity on Discord",Checked=p.Enabled,AutoSize=true};
            var timer=new CheckBox{Text="Include elapsed time",Checked=p.Timer,AutoSize=true};
            var location=new CheckBox{Text="Include mission and area when reported",Checked=p.Location,AutoSize=true};
            var players=new CheckBox{Text="Include multiplayer size when reported",Checked=p.Players,AutoSize=true};
            var preview=Caption("");var connection=Caption("");var receipt=Caption("");
            var test=ActionButton("Share a 20-second test");var attach=ActionButton("Share the running game");
            var save=ActionButton("Save settings");var close=ActionButton("Done");
            System.Action refresh=delegate{
                lock(gate){
                    var now=DateTime.UtcNow;
                    var opts=new ActivityPreferences{Timer=timer.Checked,Location=location.Checked,Players=players.Checked};
                    var fields=session==null?null:session.PublicFields(opts,now);
                    var text=new List<string>{fields==null?GameActivity.PlayingDetails:(string)fields["details"]};
                    if(fields!=null && fields.ContainsKey("state"))text.Add((string)fields["state"]);
                    if(fields!=null && fields.ContainsKey("party"))text.Add(session.Count+" / "+session.Capacity+" players");
                    if(timer.Checked)text.Add(session==null?"elapsed time":((int)Math.Max(0,(now-session.PhaseStart).TotalMinutes))+"m elapsed");
                    preview.Text=String.Join("  ·  ",text);
                    connection.Text=StatusText();
                    receipt.Text=acceptedCard.Length>0?"Acknowledged card: "+acceptedCard:session==null && !working?lastTestResult:"";
                    receipt.Visible=receipt.Text.Length>0;
                    bool pending=enabled.Checked!=preferences.Enabled || timer.Checked!=preferences.Timer ||
                        location.Checked!=preferences.Location || players.Checked!=preferences.Players;
                    save.Enabled=configured && pending;
                    bool testing=testUntil>now;
                    test.Text=testing?"Stop test ("+Math.Max(1,(int)Math.Ceiling((testUntil-now).TotalSeconds))+"s)":"Share a 20-second test";
                    test.Enabled=configured && session==null;
                    attach.Visible=launcher!=null && launcher.CanShareExisting && session==null && preferences.Enabled;
                    attach.Enabled=attach.Visible && configured && enabled.Checked && !pending;
                }
            };
            enabled.Enabled=configured;form.CancelButton=close;form.AcceptButton=save;
            close.Click+=delegate{form.Close();};
            save.Click+=delegate{
                var next=new ActivityPreferences{Enabled=enabled.Checked,Timer=timer.Checked,Location=location.Checked,Players=players.Checked};
                try{SetPreferences(root,next);message.Text="Settings saved.";refresh();}
                catch(Exception){message.Text="Settings could not be saved. Check write access to the launcher profile.";}
            };
            test.Click+=delegate{
                bool testing;lock(gate)testing=testUntil>DateTime.UtcNow;
                if(testing)StopTest();else StartTest();
                message.Text="";
                refresh();
            };
            attach.Click+=async delegate{
                try{bool attached=await launcher.ShareExistingActivity();if(form.IsDisposed)return;
                    message.Text=attached?"Sharing this running game.":"Could not identify a single matching game. Start it from Play to share.";refresh();}
                catch(Exception){if(!form.IsDisposed)message.Text="The game could not be identified. Start it from Play to share.";}
            };
            foreach(var opt in new[]{enabled,timer,location,players})opt.CheckedChanged+=delegate{refresh();};
            Add(layout,enabled);Add(layout,timer);Add(layout,location);Add(layout,players);
            Add(layout,Caption("Game card preview"));
            var card=new TableLayoutPanel{ColumnCount=2,RowCount=1,AutoSize=true,Dock=DockStyle.Fill};
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,48));card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var badge=new PictureBox{AccessibleName="LARP badge",Size=new Size(40,40),SizeMode=PictureBoxSizeMode.Zoom,Anchor=AnchorStyles.Left};
            using(var stream=typeof(Launcher).Assembly.GetManifestResourceStream("larp-badge.png"))
                if(stream!=null)using(var bitmap=new Bitmap(stream))badge.Image=new Bitmap(bitmap);
            badge.Disposed+=delegate{if(badge.Image!=null)badge.Image.Dispose();};
            preview.TextAlign=ContentAlignment.MiddleLeft;card.Controls.Add(badge,0,0);card.Controls.Add(preview,1,0);
            Add(layout,card);Add(layout,connection);Add(layout,receipt);
            Add(layout,Caption("Discord decides who sees the card using your activity privacy settings."));
            Add(layout,Actions(test,attach));Add(layout,message);Add(layout,Actions(save,close));
            refresh();using(var tick=new System.Windows.Forms.Timer{Interval=1500}){
                tick.Tick+=delegate{refresh();};tick.Start();
                try{
                    if(launcher!=null)await launcher.Inline(form);
                    else form.ShowDialog(owner);
                }finally{StopTest();}
            }
        }
    }

}

sealed partial class Launcher {
    GameSession packageActivity,lastPackageCandidate,socialCandidate,adoptedActivity;
    internal bool CanShareExisting{get{return socialCandidate!=null;}}
    internal async Task<bool> ShareExistingActivity(){
        var candidate=socialCandidate;var path=game.Text;
        if(candidate==null || String.IsNullOrWhiteSpace(path))return false;
        // Verify the exact configured title again after the user clicks. Never
        // attach to an unrelated runtime based on its name or a recycled PID.
        var matching=await Task.Run(()=>GameSession.Find(path));
        if(IsDisposed || path!=game.Text || matching.Count!=1 ||
           !SameGame(candidate,matching[0]) || !SameGame(candidate,socialCandidate) || Warmup.State(candidate)!="")return false;
        adoptedActivity=candidate;NativeSocial.Begin(candidate.Id,candidate.Start);return true;
    }
    static bool SameGame(GameSession a,GameSession b){return a==null?b==null:b!=null && a.Id==b.Id && a.Start==b.Start;}
    static bool IsPackageChild(GameSession child,int shellId,DateTime shellStart){
        int id=child.Id;DateTime start=child.Start;
        try{
            for(int i=0;i<8 && start>=shellStart;i++){
                using(var parentJob=new ManagementObject("Win32_Process.Handle='"+id.ToString(CultureInfo.InvariantCulture)+"'"))
                    id=Convert.ToInt32(parentJob["ParentProcessId"],CultureInfo.InvariantCulture);
                using(var parent=Process.GetProcessById(id)){
                    if(parent.StartTime>start)return false;
                    start=parent.StartTime;if(id==shellId)return start==shellStart;
                }
            }
        }catch(ManagementException){}catch(UnauthorizedAccessException){}catch(InvalidOperationException){}catch(ArgumentException){}catch(System.ComponentModel.Win32Exception){}
        return false;
    }
    internal async void ObservePackageActivity(List<GameSession> found){
        if(adoptedActivity!=null && !found.Any(s=>SameGame(s,adoptedActivity))){
            NativeSocial.End(adoptedActivity.Id,adoptedActivity.Start);adoptedActivity=null;
        }
        socialCandidate=found.Count==1 && found[0].HasWindow && Warmup.State(found[0])==""?found[0]:null;
        if(packageWindow==null)return;
        // PackageCommand starts the actual runner in a child process. Track only that
        // executable during our launch, never an unrelated title discovered by WMI.
        DateTime launched;
        try{launched=packageWindow.HasExited?DateTime.MaxValue:packageWindow.StartTime;}catch(InvalidOperationException){launched=DateTime.MaxValue;}
        catch(System.ComponentModel.Win32Exception){launched=DateTime.MaxValue;}
        var next=found.FirstOrDefault(s=>s.Start>=launched && String.Equals(s.Executable,PackageExe,StringComparison.OrdinalIgnoreCase));
        if(SameGame(lastPackageCandidate,next))return;
        lastPackageCandidate=next;
        if(packageActivity!=null)NativeSocial.End(packageActivity.Id,packageActivity.Start);
        packageActivity=null;
        if(next==null)return;
        int shellId=packageWindow.Id;
        if(await Task.Run(()=>IsPackageChild(next,shellId,launched)) && !IsDisposed && SameGame(lastPackageCandidate,next)){
            packageActivity=next;NativeSocial.Begin(next.Id,next.Start);
        }
    }
}
