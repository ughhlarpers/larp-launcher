using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Integration test of the packaged GUI with temporary LarpCity and VODKA stand-ins.
static class HomeCloseTests {
    const BindingFlags Instance=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    const BindingFlags Static=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
    static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Title=Path.Combine(Root,"test-title.exe");
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static IEnumerable<Control> Descendants(Control owner) {
        foreach(Control item in owner.Controls){yield return item;foreach(var child in Descendants(item))yield return child;}
    }
    static int VisibleButtons(Form form,string label) {
        return Descendants(form).OfType<Button>().Count(b=>b.Visible && String.Equals(b.Text,label,StringComparison.OrdinalIgnoreCase));
    }
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
    static void Capture(Form form){
        using(var image=new Bitmap(form.Width,form.Height))using(var graphics=Graphics.FromImage(image)){
            IntPtr dc=graphics.GetHdc();try{Check(PrintWindow(form.Handle,dc,2),"Could not capture Home");}
            finally{graphics.ReleaseHdc(dc);}
            image.Save(Path.Combine(Root,"running.png"),System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static bool IsPlayingButton(Button primary) {return String.Equals(primary.Text,"Play",StringComparison.OrdinalIgnoreCase);}
    static double CenterY(Control control){return control.Parent.PointToScreen(control.Location).Y+control.Height/2.0;}
    static void CheckPresetLayout(Form form){
        var preset=Descendants(form).OfType<ComboBox>().Single(c=>c.Name=="homePreset");
        var row=(TableLayoutPanel)Descendants(form).Single(c=>c.Name=="homeBuildSummary").Parent;
        var label=row.Controls.OfType<Label>().Single(c=>c.Text=="Preset");
        var edit=row.Controls.OfType<Button>().Single(c=>c.Name=="editHomePreset");
        var summary=row.Controls.OfType<Label>().Single(c=>c.Name=="homeBuildSummary");
        int initialWidth=form.Width,initialChoice=preset.SelectedIndex;
        foreach(int width in new[]{initialWidth,form.MinimumSize.Width,initialWidth}){
            form.Width=width;
            Application.DoEvents();
            Check(Math.Abs(CenterY(preset)-CenterY(label))<=1 && Math.Abs(CenterY(preset)-CenterY(edit))<=1,
                "Preset picker, label and edit button must align at width "+width+
                ": center Y "+CenterY(preset)+", "+CenterY(label)+", "+CenterY(edit)+
                "; picker bounds "+preset.Bounds+", preferred height "+preset.PreferredSize.Height);
            bool wrapped=row.GetRow(summary)==1;
            if(width==initialWidth)Check(!wrapped,"Default window should keep the preset summary on the same row");
            if(wrapped)
                Check(summary.Top>=Math.Max(row.PointToClient(preset.Parent.PointToScreen(new Point(preset.Left,preset.Bottom))).Y,Math.Max(label.Bottom,edit.Bottom)) && summary.Bottom<=row.ClientSize.Height,
                    "Wrapped preset summary must fit below the controls at width "+width);
            else{
                Check(Math.Abs(CenterY(preset)-CenterY(summary))<=1 && summary.TextAlign==ContentAlignment.MiddleLeft,
                    "Single-row preset summary must be vertically centered at width "+width);
                int contentHeight=new[]{preset.Height,label.Height,edit.Height,summary.Height}.Max();
                int compactHeight=Math.Max(row.MinimumSize.Height,row.Padding.Vertical+contentHeight);
                Check(row.Height<=compactHeight+1,"Preset row height "+row.Height+" exceeds compact height "+compactHeight+" at width "+width);
            }
            if(width!=initialWidth){
                preset.SelectedIndex=1;
                Check(edit.Text=="Edit preset","Selecting the fixture preset should update its edit action");
                preset.SelectedIndex=initialChoice;
                Check(edit.Text=="Edit presets","Returning to Last played should restore its edit action");
            }
            Console.WriteLine("PASS preset row at "+width+"px, summary "+(wrapped?"below":"inline"));
        }
    }
    static void Until(Func<bool> check,string message,int timeout=12500) {
        var clock=Stopwatch.StartNew();
        while(!check() && clock.ElapsedMilliseconds<timeout){Application.DoEvents();Thread.Sleep(15);}
        Check(check(),message);
    }
    static void Fixture(string[] args) {
        if(args.Contains("--window")){
            using(var f=new Form{Text="Grand Theft Auto VI | larp 42 fps",ShowInTaskbar=true,StartPosition=FormStartPosition.Manual,Location=new Point(-28000,-28000),Size=new Size(80,80)})
            using(var ttl=new System.Windows.Forms.Timer{Interval=65000}){
                ttl.Tick+=delegate{f.Close();};ttl.Start();Application.Run(f);
            }
        } else if(args.Contains("--managed-fixture")){
            string release=Path.Combine(Path.GetDirectoryName(args[1]),"finish-managed-fixture");
            var clock=Stopwatch.StartNew();
            while(!File.Exists(release) && clock.ElapsedMilliseconds<65000)Thread.Sleep(25);
        } else if(args.Contains("--headless"))Thread.Sleep(65000);
        else if(args.Length>=2 && File.Exists(Path.Combine(Path.GetDirectoryName(args[1]),"qa-fixture.txt"))){
            // A second launch from the real Play handler would reach this branch.
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(args[1]),"duplicate-launch"),"started");
        }
    }
    static ProcessStartInfo ChildInfo(bool window,string title,string mode) {
        var exe=window?Path.Combine(Root,"1.3.0","larp.exe"):Path.Combine(Root,"vodka-0.5.2","vodka.exe");
        return new ProcessStartInfo(exe,"run \""+title+"\" --execute "+mode){
            WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true
        };
    }
    static void CheckChangedIdentity(object session,Process child,string fieldName,object replacement) {
        var type=session.GetType();
        var field=type.GetField(fieldName);
        var original=field.GetValue(session);
        try{
            field.SetValue(session,replacement);
            bool refused=false;
            try{type.GetMethod("Act").Invoke(session,new object[]{true});}
            catch(TargetInvocationException e){if(!(e.InnerException is InvalidOperationException))throw;refused=true;}
            Check(refused && !child.HasExited,"Force-close must refuse changed process "+fieldName);
        }finally{field.SetValue(session,original);}
    }
    static void CheckRuntimeCaption(Assembly launcher) {
        const string caption="Grand Theft Auto VI | larp 42 fps";
        var start=launcher.GetType("Warmup",true).GetMethod("Start",Static);
        using(var complete=new ManualResetEventSlim()){
            Action<int,DateTime,string> finished=(childId,time,error)=>complete.Set();
            int pid=(int)start.Invoke(null,new object[]{ChildInfo(true,Title,"--window"),false,finished,Title});
            using(var child=Process.GetProcessById(pid)){
                try{
                    Until(()=>{child.Refresh();return child.MainWindowTitle==caption;},"Runtime caption was not created.");
                    var clock=Stopwatch.StartNew();
                    while(clock.ElapsedMilliseconds<2300){
                        child.Refresh();
                        Check(child.MainWindowTitle==caption,"Launcher rewrote the runtime FPS caption.");
                        Thread.Sleep(35);
                    }
                }finally{
                    if(!child.HasExited && !child.CloseMainWindow())child.Kill();
                    Check(complete.Wait(10000),"Caption test runtime did not finish");
                }
            }
        }
        Console.WriteLine("PASS runtime FPS caption retained even with legacy profile setting off");
    }
    static void CheckManagedFallback(Assembly launcher) {
        var warm=launcher.GetType("Warmup",true);
        var session=launcher.GetType("GameSession",true);
        var list=typeof(List<>).MakeGenericType(session);
        var merge=warm.GetMethod("IncludeManaged",Static);
        var start=warm.GetMethod("Start",Static);
        using(var complete=new ManualResetEventSlim()){
            string monitorError=null;
            Action<int,DateTime,string> finished=(childId,time,error)=>{monitorError=error;complete.Set();};
            var info=ChildInfo(false,Title,"--managed-fixture");
            int pid=(int)start.Invoke(null,new object[]{info,false,finished,Title});
            try{
                var found=(IList)Activator.CreateInstance(list);
                merge.Invoke(null,new object[]{found,Path.Combine(Root,"other-title.exe")});
                Check(found.Count==0,"Managed fallback incorrectly claimed another title");
                merge.Invoke(null,new object[]{found,Title});
                Check(found.Count==1 && (int)session.GetField("Id").GetValue(found[0])==pid,
                    "Managed fallback must find the running headless child when discovery has no rows");
                Check(String.Equals((string)session.GetField("Executable").GetValue(found[0]),info.FileName,StringComparison.OrdinalIgnoreCase),
                    "Managed fallback must retain the actual executable");
                var fromWmi=(IList)session.GetMethod("Find",Static).Invoke(null,new object[]{Title,null});
                Check(fromWmi.Count==1,"Synthetic title should have one running process");
                merge.Invoke(null,new object[]{fromWmi,Title});
                Check(fromWmi.Count==1,"WMI and managed process must yield a single session");
            }finally{
                File.WriteAllText(Path.Combine(Root,"finish-managed-fixture"),"exit normally");
                Check(complete.Wait(10000),"Managed test runtime did not finish");
            }
            Check(monitorError==null,"Managed test runtime monitor: "+monitorError);
            var after=(IList)Activator.CreateInstance(list);merge.Invoke(null,new object[]{after,Title});
            Check(after.Count==0,"Managed fallback must release an exited runtime");
        }
        Console.WriteLine("PASS managed VODKA fallback, title isolation, deduplication and normal exit");
    }
    delegate bool EnumCallback(IntPtr window,IntPtr extra);
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread,EnumCallback callback,IntPtr extra);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window,uint command);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder value,int count);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder value,int count);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);

    // Only answer dialogs owned by this exact test Form on this UI thread.
    static bool AnswerDialog(IntPtr owner,bool force,bool yes) {
        uint process;
        uint thread=GetWindowThreadProcessId(owner,out process);
        Check(process==Process.GetCurrentProcess().Id,"Expected an owned test window");
        var clock=Stopwatch.StartNew();
        while(clock.ElapsedMilliseconds<14000) {
            IntPtr modal=IntPtr.Zero;
            EnumThreadWindows(thread,(window,unused)=>{
                if(GetWindow(window,4)!=owner)return true;
                var s=new StringBuilder(160);
                GetClassName(window,s,s.Capacity);if(s.ToString()!="#32770")return true;
                s.Clear();GetWindowText(window,s,s.Capacity);
                if(s.ToString().IndexOf("close game",StringComparison.OrdinalIgnoreCase)<0 ||
                   (s.ToString().IndexOf("force",StringComparison.OrdinalIgnoreCase)>=0)!=force)return true;
                modal=window;return false;
            },IntPtr.Zero);
            if(modal!=IntPtr.Zero){
                bool defaultsNo=(SendMessage(modal,0x400,IntPtr.Zero,IntPtr.Zero).ToInt64()&65535)==7;
                PostMessage(modal,0x111,(IntPtr)(yes && defaultsNo?6:7),IntPtr.Zero);
                Check(defaultsNo,"Closing must default to No");
                return true;
            }
            Thread.Sleep(20);
        }
        throw new TimeoutException("Missing "+(force?"force-close":"save-before-close")+" dialog");
    }
    static void Exercise(Form form,Button primary,bool visibleChild) {
        using(var child=Process.Start(ChildInfo(visibleChild,Title,visibleChild?"--window":"--headless")))try {
            Until(()=>String.Equals(primary.Text,"Close game",StringComparison.OrdinalIgnoreCase) &&
                VisibleButtons(form,"Return to game")== (visibleChild?1:0),"Running Home must show primary Close game and only an available Return action");
            Check(VisibleButtons(form,"Close game")==1,"Home must have exactly one close action");
            Check(primary.Enabled && primary.CanSelect,"Running primary action must be keyboard accessible");
            if(visibleChild){form.Refresh();Application.DoEvents();Capture(form);}
            primary.Focus();
            var owner=form.Handle;
            var no=Task.Run(()=>AnswerDialog(owner,false,false));
            bool dispatched=(bool)typeof(Form).GetMethod("ProcessDialogKey",Instance).Invoke(form,new object[]{Keys.Enter});
            Check(dispatched && no.GetAwaiter().GetResult() && !child.HasExited,"Enter/No must leave the game running");
            Check(primary.Enabled,"Cancel must restore Close game");
            if(!visibleChild) {
                var launcher=form.GetType();
                var sessionType=launcher.Assembly.GetType("GameSession",true);
                var find=sessionType.GetMethod("Find",Static);
                var found=(IList)find.Invoke(null,new object[]{Title,null});
                Check(found.Count==1 && (int)sessionType.GetField("Id").GetValue(found[0])==child.Id,"Windowless VODKA must be discovered");
                Check(((IList)find.Invoke(null,new object[]{Path.Combine(Root,"other-title.exe"),null})).Count==0,"A different title must not claim this VODKA process");
                CheckChangedIdentity(found[0],child,"Start",child.StartTime.AddHours(-1));
                CheckChangedIdentity(found[0],child,"Executable",Path.Combine(Root,"different","vodka.exe"));
                launcher.GetMethod("Launch",Instance).Invoke(form,new object[]{false,null,true,"1.3.0"});
                var cancelForce=Task.Run(()=> {AnswerDialog(owner,false,true);return AnswerDialog(owner,true,false);});
                var clock=Stopwatch.StartNew();primary.PerformClick();
                Until(()=>cancelForce.IsCompleted,"Missing fallback confirmation",15500);
                Check(cancelForce.GetAwaiter().GetResult() && clock.ElapsedMilliseconds>=7900 && !child.HasExited,"Force-close needs a fresh choice after the graceful timeout");
                Check(!File.Exists(Path.Combine(Root,"duplicate-launch")),"A headless VODKA session allowed a second runtime to launch");
                Until(()=>primary.Enabled,"Cancelled force-close must restore primary action");
            }
            var finish=Task.Run(()=>{AnswerDialog(owner,false,true);if(!visibleChild)AnswerDialog(owner,true,true);});
            primary.PerformClick();
            Until(()=>finish.IsCompleted && child.HasExited && IsPlayingButton(primary),"Confirmed close must return Home to Play",20000);
            finish.GetAwaiter().GetResult();
            Until(()=>VisibleButtons(form,"Close game")==0 && VisibleButtons(form,"Return to game")==0,
                "Stale running controls after exit: "+String.Join(", ",Descendants(form).OfType<Button>().Where(b=>b.Visible).Select(b=>b.Name+"="+b.Text)),6000);
            if(visibleChild)Check(child.ExitCode==0,"Visible stand-in did not close normally");
            Console.WriteLine(visibleChild?"PASS visible session, keyboard cancel, graceful exit, Home reset":"PASS headless VODKA, title and identity guards, duplicate launch blocked, 8-second wait, force cancel, explicit force close, Home reset");
        }catch{
            var status=(Label)form.GetType().GetField("status",Instance).GetValue(form);
            Console.Error.WriteLine("Test status: "+status.Text+"; primary="+primary.Text+"/"+primary.Enabled+"; child exited="+child.HasExited+"; session="+form.GetType().GetField("sessionKey",Instance).GetValue(form));
            throw;
        }finally {
            if(!child.HasExited){child.Kill();child.WaitForExit(5000);}
        }
    }
    static void Test() {
        Check(File.Exists(Path.Combine(Root,"qa-fixture.txt")) && File.Exists(Title),"Run from a fresh synthetic QA folder");
        WebRequest.DefaultWebProxy=new WebProxy("http://127.0.0.1:1");
        var type=Assembly.LoadFrom(Path.Combine(Root,"LarpLauncher.exe")).GetType("Launcher",true);
        CheckManagedFallback(type.Assembly);
        CheckRuntimeCaption(type.Assembly);
        using(var form=(Form)Activator.CreateInstance(type,true)){
            form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-24000,-24000);
            form.Show();var primary=Descendants(form).OfType<Button>().Single(b=>b.Name=="primaryLaunch");
            Until(()=>IsPlayingButton(primary),"Fixture should start on Play");
            Check(primary.Visible && primary.Enabled && VisibleButtons(form,"Friends")==0,
                "Home should open with Play available and the retired Friends button absent");
            Exercise(form,primary,true);Exercise(form,primary,false);
            var setup=Descendants(form).OfType<Button>().Single(b=>b.Name=="homeRuntimeSetup");
            var chooser=Descendants(form).OfType<ComboBox>().Single(b=>b.Name=="homePreset");
            var presets=(Array)form.GetType().GetField("slots",Instance).GetValue(form);
            var slot=presets.GetValue(0);
            var buildField=slot.GetType().GetField("Build");
            foreach(string build in new[]{"1.3.0","vodka-0.5.4","vodka-9.9.9"}){
                buildField.SetValue(slot,build);chooser.SelectedIndex=0;chooser.SelectedIndex=1;Application.DoEvents();
                if(build=="vodka-9.9.9")Check(!setup.Visible,"Missing target should not offer a setup action");
                else {Until(()=>setup.Visible && setup.Text=="Runtimes not checked","Unverified pretend engine must be labeled not checked: "+build);Check(!setup.Enabled,"Unknown build must not have an active fix button");}
            }
            Console.WriteLine("PASS Home setup distinguishes unverified and missing builds");
            chooser.SelectedIndex=0;
            CheckPresetLayout(form);form.Close();
        }
    }
    [STAThread] static int Main(string[] args) {
        if(args.Length>0 && args[0]=="run"){Fixture(args);return 0;}
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        int exit=0;
        using(var context=new ApplicationContext()){
            EventHandler start=null;
            start=delegate{
                Application.Idle-=start;
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                try{Test();}catch(Exception e){Console.Error.WriteLine(e);exit=1;}
                finally{context.ExitThread();}
            };
            Application.Idle+=start;Application.Run(context);
        }
        return exit;
    }
}
