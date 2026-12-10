using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Compiled alongside NativeSocial.cs into a new temporary folder by Test-NativeSocial.ps1.
// The worker sees only our unique test pipe, including when Discord is running locally.
static class NativeSocialTests {
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    static void Check(bool expected,string scenario){if(!expected)throw new Exception(scenario);}
    static byte[] Read(Stream pipe,int count){var bytes=new byte[count];for(int i=0;i<count;){int n=pipe.Read(bytes,i,count-i);if(n==0)throw new EndOfStreamException();i+=n;}return bytes;}
    static Dictionary<string,object> Frame(Stream pipe,int expected){
        var header=Read(pipe,8);
        Check(BitConverter.ToInt32(header,0)==expected,"opcode "+expected);
        int length=BitConverter.ToInt32(header,4);Check(length>=0 && length<=65536,"bounded frame");
        return Json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(Read(pipe,length)));
    }
    static void Send(Stream pipe,int op,object row){
        var payload=Encoding.UTF8.GetBytes(Json.Serialize(row));
        var header=new byte[8];BitConverter.GetBytes(op).CopyTo(header,0);BitConverter.GetBytes(payload.Length).CopyTo(header,4);
        pipe.Write(header,0,8);pipe.Write(payload,0,payload.Length);pipe.Flush();
    }
    static void Reply(Stream pipe,Dictionary<string,object> command){
        Check((string)command["cmd"]=="SET_ACTIVITY","command");
        Send(pipe,1,new{cmd="SET_ACTIVITY",nonce=command["nonce"],data=(object)null});
    }
    static void CheckCard(Dictionary<string,object> fields,string details,DateTime since){
        Check((string)fields["details"]==details,"Discord details for "+details);
        var assets=(Dictionary<string,object>)fields["assets"];
        Check(!String.IsNullOrWhiteSpace((string)assets["large_image"]) &&
            (string)assets["large_text"]=="LARP Launcher","LARP badge and tooltip");
        var timestamps=(Dictionary<string,object>)fields["timestamps"];
        var epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
        long seconds=(since.ToUniversalTime()-epoch).Ticks/TimeSpan.TicksPerSecond;
        Check(Convert.ToInt64(timestamps["start"])==seconds,"elapsed time starts with "+details);
    }
    static void Lifecycle(bool stopByExit){
        string local="larp-test-"+Guid.NewGuid().ToString("N");
        var acknowledged=new ManualResetEventSlim(false);
        var cleared=new ManualResetEventSlim(false);
        var unsolicited=new ManualResetEventSlim(false);
        var root=AppDomain.CurrentDomain.BaseDirectory;
        var start=DateTime.UtcNow;
        NativeSocial.OpenPipe=index=>new DiscordPipe(local+"-"+index,15);
        using(var server=new NamedPipeServerStream(local+"-0",PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)){
            var protocol=Task.Run(delegate{
                server.WaitForConnection();
                var handshake=Frame(server,0);Check((string)handshake["client_id"]==NativeSocial.ApplicationId(),"id");
                Send(server,1,new{cmd="DISPATCH",evt="READY"});
                var set=Frame(server,1);var fields=(Dictionary<string,object>)((Dictionary<string,object>)set["args"])["activity"];
                CheckCard(fields,"Playing Grand Theft Auto VI",start);
                Check(!fields.ContainsKey("party") && !fields.ContainsKey("state"),"private gameplay by default");
                Reply(server,set);acknowledged.Set();
                Send(server,3,new{ping=42});var pong=Frame(server,4);Check((int)pong["ping"]==42,"pong");unsolicited.Set();
                var clear=Frame(server,1);Check(((Dictionary<string,object>)clear["args"])["activity"]==null,"clear activity");
                Reply(server,clear);cleared.Set();
            });
            NativeSocial.SetPreferences(root,new ActivityPreferences{Enabled=false});
            NativeSocial.Begin(481,start);
            Thread.Sleep(150);Check(!server.IsConnected,"off even during a game");
            NativeSocial.SetPreferences(root,new ActivityPreferences{Enabled=true,Timer=true});
            Check(acknowledged.Wait(4000),"publish timed out");Check(unsolicited.Wait(4000),"idle ping timed out");
            NativeSocial.End(481,start.AddTicks(-1));
            Check(!cleared.Wait(100),"a stale identity must not clear the new session");
            if(stopByExit)NativeSocial.End(481,start);else NativeSocial.SetPreferences(root,new ActivityPreferences{Enabled=false});
            Check(cleared.Wait(4000),"clear timed out");Check(protocol.Wait(1000),"server timed out");
            NativeSocial.End(481,start);
        }
        acknowledged.Dispose();cleared.Dispose();unsolicited.Dispose();
    }
    static void Preparation(bool entersGame){
        const int id=541;
        string root=AppDomain.CurrentDomain.BaseDirectory;
        string pipeName="larp-shaders-"+Guid.NewGuid().ToString("N");
        DateTime started=DateTime.UtcNow.AddMinutes(-3),playStarted=DateTime.UtcNow.AddSeconds(-12);
        NativeSocial.OpenPipe=index=>new DiscordPipe(pipeName+"-"+index,15);
        using(var server=new NamedPipeServerStream(pipeName+"-0",PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous))
        using(var preparing=new ManualResetEventSlim())
        using(var playing=new ManualResetEventSlim()){
            var protocol=Task.Run(delegate{
                server.WaitForConnection();Frame(server,0);Send(server,1,new{cmd="DISPATCH",evt="READY"});
                var set=Frame(server,1);var card=(Dictionary<string,object>)((Dictionary<string,object>)set["args"])["activity"];
                CheckCard(card,"Preparing shaders",started);
                Check(!card.ContainsKey("state") && !card.ContainsKey("party"),"preparation contains no gameplay data");
                Reply(server,set);preparing.Set();
                if(entersGame){
                    set=Frame(server,1);card=(Dictionary<string,object>)((Dictionary<string,object>)set["args"])["activity"];
                    CheckCard(card,"Playing Grand Theft Auto VI",playStarted);
                    Reply(server,set);playing.Set();
                }
                var clear=Frame(server,1);
                Check(((Dictionary<string,object>)clear["args"])["activity"]==null,"offline completion or game exit clears the card");
                Reply(server,clear);
            });
            NativeSocial.SetPreferences(root,new ActivityPreferences());
            NativeSocial.BeginPreparing(id,started);
            NativeSocial.MarkPlaying(id,started.AddTicks(-1),playStarted);
            NativeSocial.End(id+1,started);
            Thread.Sleep(100);Check(!server.IsConnected,"preparation respects opt-out");
            NativeSocial.SetPreferences(root,new ActivityPreferences{Enabled=true,Timer=true,Location=true,Players=true});
            NativeSocial.Report(id,GameActivity.Prefix+"{\"mission\":\"gone_fishing\",\"area\":\"vice_city\",\"players\":2,\"capacity\":4}");
            Check(preparing.Wait(4000),"preparing acknowledgement");
            if(entersGame){
                NativeSocial.MarkPlaying(id,started,playStarted);
                NativeSocial.MarkPlaying(id,started,playStarted.AddSeconds(5));
                Check(playing.Wait(8500),"playing acknowledgement with timer preserved on duplicate transition");
            }
            NativeSocial.End(id,started);
            Check(protocol.Wait(4000),"shader session cleared");
        }
    }
    static void Restart(){
        string name="larp-restart-"+Guid.NewGuid().ToString("N"),root=AppDomain.CurrentDomain.BaseDirectory;
        var up=new ManualResetEventSlim(false);var republished=new ManualResetEventSlim(false);
        NativeSocial.OpenPipe=index=>new DiscordPipe(name+"-"+index,15);
        var server=Task.Run(delegate{
            for(int i=0;i<2;i++)using(var channel=new NamedPipeServerStream(name+"-0",PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)){
                if(i==0)up.Set();
                channel.WaitForConnection();Frame(channel,0);Send(channel,1,new{cmd="DISPATCH",evt="READY"});
                var set=Frame(channel,1);
                var activity=(Dictionary<string,object>)((Dictionary<string,object>)set["args"])["activity"];
                Check(!activity.ContainsKey("timestamps"),"elapsed time disabled after reconnect");
                Reply(channel,set);
                if(i==1){republished.Set();var clear=Frame(channel,1);Check(((Dictionary<string,object>)clear["args"])["activity"]==null,"clear reconnected presence");Reply(channel,clear);}
            }
        });
        Check(up.Wait(2500),"test server startup");
        var now=DateTime.UtcNow;NativeSocial.SetPreferences(root,new ActivityPreferences{Enabled=true,Timer=false});NativeSocial.Begin(101,now);
        Check(republished.Wait(25000),"desktop client restart and republish");
        NativeSocial.End(101,now);Check(server.Wait(4000),"clear after reconnect");up.Dispose();republished.Dispose();
    }
    static void IdleTest(bool reject){
        string name="larp-card-test-"+Guid.NewGuid().ToString("N"),root=AppDomain.CurrentDomain.BaseDirectory;
        NativeSocial.SetPreferences(root,new ActivityPreferences());
        Check(SpinWait.SpinUntil(()=>NativeSocial.StatusText().Contains("off"),2000),"idle opt out status");
        NativeSocial.OpenPipe=index=>new DiscordPipe(name+"-"+index,15);
        using(var server=new NamedPipeServerStream(name+"-0",PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)){
            var job=Task.Run(delegate{
                server.WaitForConnection();Frame(server,0);Send(server,1,new{cmd="DISPATCH",evt="READY"});
                var set=Frame(server,1);var fields=(Dictionary<string,object>)((Dictionary<string,object>)set["args"])["activity"];
                var assets=(Dictionary<string,object>)fields["assets"];
                Check(fields.Count==3 && fields.ContainsKey("type") && (string)fields["details"]=="Testing Rich Presence" &&
                    !String.IsNullOrWhiteSpace((string)assets["large_image"]) && (string)assets["large_text"]=="LARP Launcher",
                    "explicit test shows the badge and sends no gameplay or timestamps");
                if(reject){Send(server,1,new{cmd="SET_ACTIVITY",evt="ERROR",nonce=set["nonce"],data=new{code=4000}});return;}
                Send(server,1,new{cmd="SET_ACTIVITY",nonce=set["nonce"],data=new{name="Sample app",details="Testing Rich Presence"}});
                var clear=Frame(server,1);Check(((Dictionary<string,object>)clear["args"])["activity"]==null,"temporary test cleared after deadline");
                Reply(server,clear);
            });
            Check(NativeSocial.StartTest(),"one-shot opt-in");
            Check(!NativeSocial.StartTest(),"reject overlapping test");
            if(reject){
                Check(SpinWait.SpinUntil(()=>NativeSocial.StatusText().Contains("rejected the activity (code 4000)"),2500),"specific Discord rejection");
                NativeSocial.StopTest();
            }else{
                Check(SpinWait.SpinUntil(()=>NativeSocial.StatusText().Contains("accepted"),2500),"desktop acknowledged test");
            }
            Check(job.Wait(23500),"test service completion");
            Check(SpinWait.SpinUntil(()=>NativeSocial.StatusText().Contains("off"),2500),"restored idle opt out");
        }
        NativeSocial.SetPreferences(root,new ActivityPreferences{Enabled=true});
        Check(NativeSocial.StatusText().StartsWith("Waiting for a game"),"opted-in idle status");
    }
    static bool Result(Task<bool> task){
        var limit=System.Diagnostics.Stopwatch.StartNew();
        while(!task.IsCompleted && limit.ElapsedMilliseconds<4000){Application.DoEvents();Thread.Sleep(5);}
        Check(task.IsCompleted,"complete existing-session check");return task.GetAwaiter().GetResult();
    }
    static void ExistingGame(){
        string noClient="larp-external-"+Guid.NewGuid().ToString("N");
        NativeSocial.OpenPipe=index=>new DiscordPipe(noClient+"-"+index,1);
        NativeSocial.SetPreferences(AppDomain.CurrentDomain.BaseDirectory,new ActivityPreferences{Enabled=true});
        using(var owner=new Launcher()){
            var one=new GameSession{Id=701,Start=DateTime.UtcNow,HasWindow=true};
            var reused=new GameSession{Id=701,Start=one.Start.AddSeconds(1),HasWindow=true};
            var targets=new List<GameSession>{one};
            owner.ObservePackageActivity(targets);Check(owner.CanShareExisting,"detected existing visible game");
            GameSession.Found=new List<GameSession>{reused};Check(!Result(owner.ShareExistingActivity()),"PID/start pair rechecked before adoption");
            Warmup.Mode="warming";owner.ObservePackageActivity(targets);Check(!owner.CanShareExisting,"skip managed warmup");
            Warmup.Mode="";owner.ObservePackageActivity(targets);GameSession.Found=targets;
            Check(Result(owner.ShareExistingActivity()),"explicit adoption after opt-in");
            owner.ObservePackageActivity(new List<GameSession>());
            Check(SpinWait.SpinUntil(()=>NativeSocial.StatusText().StartsWith("Waiting for a game"),2500),"adopted activity cleared at exit");
        }
    }
    [STAThread] public static void Main(){
        Environment.SetEnvironmentVariable("LARP_DISCORD_APPLICATION_ID",null);
        Check(NativeSocial.ApplicationId()==null,"missing publisher registration");
        var now=DateTime.UtcNow;var game=new GameActivity(42,now);var all=new ActivityPreferences{Location=true,Players=true,Timer=true};
        Check(!game.PublicFields(all,now).ContainsKey("party"),"opt-in alone supplies no room count");
        game.Report("{\"players\":2}",now);
        Check(!game.PublicFields(all,now).ContainsKey("party"),"occupancy alone supplies no room capacity");
        game.Report("{\"capacity\":8}",now);
        Check(!game.PublicFields(all,now).ContainsKey("party"),"a capacity alone supplies no player count");
        game.Report("{\"mission\":\"gone_fishing\",\"area\":\"vice_city\",\"players\":2,\"capacity\":4,\"room\":\"PRIVATE-ROOM\"}",now);
        var publicText=Json.Serialize(game.PublicFields(all,now));
        Check(publicText.Contains("Gone Fishing") && publicText.Contains("Vice City") && publicText.Contains("party") && !publicText.Contains("PRIVATE"),"approved fields only");
        Check(!game.PublicFields(all,now.AddSeconds(91)).ContainsKey("party"),"stale snapshot");
        game.Report("{\"mission\":\"private-name\",\"players\":6,\"capacity\":4}",now);
        Check(!game.PublicFields(all,now).ContainsKey("state") && !game.PublicFields(all,now).ContainsKey("party"),"unknown data is private");
        Environment.SetEnvironmentVariable("LARP_DISCORD_APPLICATION_ID","100000000000000001");
        Lifecycle(false);Lifecycle(true);Preparation(false);Preparation(true);Restart();IdleTest(false);IdleTest(true);
        var noClient="larp-none-"+Guid.NewGuid().ToString("N");var attempted=new ManualResetEventSlim(false);
        NativeSocial.OpenPipe=index=>{attempted.Set();return new DiscordPipe(noClient+index,5);};
        NativeSocial.SetPreferences(AppDomain.CurrentDomain.BaseDirectory,new ActivityPreferences{Enabled=true});
        NativeSocial.Begin(99,now);Check(attempted.Wait(3500),"missing client retry path");
        Check(SpinWait.SpinUntil(()=>NativeSocial.StatusText().Contains("desktop is unavailable"),2500),"desktop unavailable status");NativeSocial.End(99,now);
        ExistingGame();
        Console.WriteLine("PASS: LARP badge, preparing and playing cards, phase timers, standalone preparation completion, optional gameplay fields and privacy, play/opt-in/exit, reattaching to a running game, PID reuse and warm-up filtering, mock READY/ACK/rejection, timed test then clear, disconnect and reconnect, missing client.");
    }
}

// UI dependencies aren't needed for the local protocol test.
class LauncherWindow : Form {}
sealed class GameSession {
    public int Id{get;set;}public DateTime Start{get;set;}public string Executable{get;set;}public bool HasWindow{get;set;}
    internal static List<GameSession> Found=new List<GameSession>();
    internal static List<GameSession> Find(string path){return new List<GameSession>(Found);}
}
static class Warmup {public static string Mode="";public static string State(GameSession game){return Mode;}}
sealed partial class Launcher : Form {
    readonly TextBox game=new TextBox{Text="fixture-title"};
    System.Diagnostics.Process packageWindow{get;set;}
    string PackageExe {get{return "test-only";}}
    internal Task<DialogResult> Inline(Form sheet){return Task.FromResult(DialogResult.Cancel);}
}
class LauncherButton : Button {}
static class LauncherStyle {
    public static Font Font(float size){return SystemFonts.DefaultFont;}
    public static Color Canvas=Color.Black,Surface=Color.Black,Text=Color.White;
}
