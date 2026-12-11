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
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Run via Test-GuidedSetup.ps1. Only stand-ins beneath the unique fixture folder receive process calls.
static class GuidedSetupTests {
    const BindingFlags Instance=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
    static string Root {get{return Environment.GetEnvironmentVariable("LARP_GUIDED_QA_ROOT");}}
    static string Inspector {get{return Path.Combine(Root,@"WinGet\Packages\Orbmu2k.nvidiaProfileInspector_Microsoft.Winget.Source_8wekyb3d8bbwe\nvidiaProfileInspector.exe");}}
    static string At(string name){return Path.Combine(Root,name);}
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    static IEnumerable<Control> Children(Control parent){
        foreach(Control child in parent.Controls){yield return child;foreach(var c in Children(child))yield return c;}
    }
    static T Named<T>(Control parent,string name) where T:Control{
        return Children(parent).OfType<T>().FirstOrDefault(c=>c.Visible && c.Name==name);
    }
    static Button ButtonText(Control parent,string text){
        return Children(parent).OfType<Button>().SingleOrDefault(b=>b.Visible && String.Equals(b.Text,text,StringComparison.OrdinalIgnoreCase));
    }
    static Button NamedButton(Control parent,string name){
        var button=Named<Button>(parent,name);Check(button!=null,"Missing visible button "+name);return button;
    }
    static void Click(Button button){Check(button!=null && button.Visible && button.Enabled,"Missing or disabled action: "+(button==null?"<missing>":button.Name));button.PerformClick();Application.DoEvents();}
    static void Until(Func<bool> predicate,string message,int timeout=6500){
        var clock=Stopwatch.StartNew();
        while(!predicate() && clock.ElapsedMilliseconds<timeout){Application.DoEvents();Thread.Sleep(15);}
        Check(predicate(),message);
    }
    static void InWindow(Form form,Control control){
        Check(control!=null && control.Visible,"Missing control in layout");
        var bounds=control.RectangleToScreen(control.ClientRectangle);
        Check(form.RectangleToScreen(form.ClientRectangle).Contains(bounds),control.Name+" clipped at "+form.Size);
    }
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
    static void Capture(Form form,string file){
        form.Refresh();Application.DoEvents();
        using(var image=new Bitmap(form.Width,form.Height))using(var graphics=Graphics.FromImage(image)){
            IntPtr dc=graphics.GetHdc();try{Check(PrintWindow(form.Handle,dc,2),"Could not capture "+file);}finally{graphics.ReleaseHdc(dc);}
            image.Save(At(file),System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void UseSyntheticHardware(Form form){
        var type=form.GetType();var asm=type.Assembly;
        var hardware=asm.GetType("HardwareProfile",true);var pc=Activator.CreateInstance(hardware,true);
        hardware.GetField("WindowsX64",Instance).SetValue(pc,true);
        hardware.GetField("Os",Instance).SetValue(pc,"11");
        var adapter=asm.GetType("AdapterInfo",true);var gpu=Activator.CreateInstance(adapter,true);
        adapter.GetField("Name",Instance).SetValue(gpu,"NVIDIA GeForce RTX 4070");
        adapter.GetField("Vendor",Instance).SetValue(gpu,"nvidia");
        adapter.GetField("MemoryBytes",Instance).SetValue(gpu,12L<<30);
        ((IList)hardware.GetField("Adapters",Instance).GetValue(pc)).Add(gpu);
        var completed=typeof(Task).GetMethod("FromResult").MakeGenericMethod(hardware).Invoke(null,new[]{pc});
        type.GetField("hardwareRead",Instance).SetValue(form,completed);
    }
    static void DownloadReview(Form form){
        var primary=NamedButton(form,"primaryLaunch");
        Click(primary);
        Until(()=>Named<TextBox>(form,"setupFolder")!=null,"Fresh setup did not open");
        Named<TextBox>(form,"setupFolder").Text=At("sample game");
        Click(NamedButton(form,"setupNext"));
        var builds=Named<ComboBox>(form,"setupRuntime");
        Check(builds!=null && !builds.Items.Cast<object>().Any(b=>b is string),"Expected no installed runtimes");
        if(builds.Items.Count==0){
            var manual=Children(form).OfType<CheckBox>().Single(c=>c.Visible && c.Text.IndexOf("installation tests",StringComparison.OrdinalIgnoreCase)>=0);
            manual.Checked=true;Application.DoEvents();
        }
        Check(builds.Items.Count>0,"No available build for the test adapter");
        builds.SelectedIndex=0;Application.DoEvents();Click(NamedButton(form,"setupNext"));
        Check(Children(form).OfType<Label>().Any(c=>c.Visible && c.Text.IndexOf("MiB",StringComparison.OrdinalIgnoreCase)>=0),"Expected package size on review");
        Check(NamedButton(form,"setupFinish").Enabled,"Expected available download on review");
        Click(NamedButton(form,"setupCancel"));
        Until(()=>primary.Visible,"Cancel did not return to Home");
        Check(!Directory.Exists(At("1.3.0")),"Opening and cancelling a review installed a build");
        Console.WriteLine("PASS no installed runtime, catalog selection, download review and Cancel without installing");
    }
    static DataGridViewRow LibraryRow(DataGridView grid,string name,string tag){
        return grid.Rows.Cast<DataGridViewRow>().Single(r=>Convert.ToString(r.Cells[0].Value).StartsWith(name,StringComparison.OrdinalIgnoreCase)
            && Convert.ToString(r.Cells[1].Value)==tag);
    }
    static void Captions(Form owner,string screen){
        int count=0;
        var basis=owner.GetType().Assembly.GetType("LauncherButton");
        var required=basis.GetProperty("RequiredCaptionSize",Instance);
        foreach(var button in Children(owner).OfType<Button>().Where(b=>b.Visible&&b.Text.Length>0&&b.Width>0&&b.Height>0)){
            if(!basis.IsInstanceOfType(button)||button.GetType().Name=="SettingsActionCard")continue;
            var expected=(Size)required.GetValue(button,null);
            Check(button.ClientSize.Width>=expected.Width&&button.ClientSize.Height>=expected.Height,
                screen+": clipped "+button.Name+" \""+button.Text+"\". Actual "+button.ClientSize+" needs "+expected);
            count++;
        }
        Console.WriteLine("PASS "+screen+" button captions ("+count+" checked)");
    }
    static void PrimaryCaptions(Form form){
        foreach(int width in new[]{620,1080}){
            form.ClientSize=new Size(width,520);Application.DoEvents();
            Click(NamedButton(form,"navHome"));Captions(form,"Home "+width);
            Click(ButtonText(form,"Library"));Captions(form,"Library Builds "+width);
            Click(ButtonText(form,"Mods"));Captions(form,"Library Mods "+width);
            Click(NamedButton(form,"navSettings"));
            Click(NamedButton(form,"settingsMouse"));Captions(form,"Controls "+width);
            Click(NamedButton(form,"settingsBack"));Click(NamedButton(form,"settingsSaves"));Captions(form,"Saves "+width);
            Click(NamedButton(form,"settingsBack"));Click(NamedButton(form,"settingsAppearance"));Captions(form,"Appearance "+width);
            Click(NamedButton(form,"settingsBack"));Click(NamedButton(form,"settingsDefaults"));Captions(form,"Play defaults "+width);
            Click(NamedButton(form,"settingsBack"));Click(NamedButton(form,"settingsTools"));Captions(form,"Tools "+width);
        }
    }
    static void LibraryManualInstall(Form form){
        Click(ButtonText(form,"Library"));
        var grid=Named<DataGridView>(form,"publisherUpdates");
        Check(grid!=null && grid.Columns.Count==5,"Fresh Library must open the Builds table");
        Check(ButtonText(form,"Find builds")==null&&ButtonText(form,"Publisher updates")==null,"Old Library tabs are still exposed");
        ClickBuild(grid,LibraryRow(grid,"VODKA","v0.5.5"));
        Check(NamedButton(form,"installPublisherUpdate").Enabled,"Pinned VODKA 0.5.5 requires no live publisher result");
        Check(Convert.ToString(grid.CurrentRow.Cells[4].Value)=="Untested","Untested .5 was presented as verified gameplay");
        ClickBuild(grid,LibraryRow(grid,"VODKA","v0.5.2"));
        Check(Convert.ToString(grid.CurrentRow.Cells[4].Value).Contains("tested"),"Reviewed older build evidence missing");
        var filter=Named<TextBox>(form,"buildFilter");
        filter.Text="VODKA";Application.DoEvents();
        Check(grid.Rows.Count>=2&&grid.Rows.Cast<DataGridViewRow>().All(r=>Convert.ToString(r.Cells[0].Value).Contains("VODKA")),"Version filter is wrong");
        filter.Text="";Application.DoEvents();
        Click(ButtonText(form,"Mods"));
        Check(Named<Button>(form,"controllerPrompts")==null,"Controller Prompts stayed in Mods.");
        Click(NamedButton(form,"navSettings"));Click(NamedButton(form,"settingsMouse"));
        var prompts=Named<Button>(form,"controllerPrompts");
        if(prompts!=null)using(var timer=new System.Windows.Forms.Timer{Interval=40}){
            Check(Named<Button>(form,"settingsVodkaKeybindings")!=null,"Controls Settings did not expose the direct editor.");
            bool original=false;
            timer.Tick+=delegate{
                var sheet=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text.StartsWith("Controller Prompts"));
                if(sheet==null)return;
                var style=Named<ComboBox>(sheet,"controllerPromptStyle");
                Captions(sheet,"Controller Prompts");
                Capture(sheet,"controller-prompts.png");
                original=style!=null&&style.Items.Count==5&&style.SelectedIndex==0&&Named<Button>(sheet,"editVodkaKeybindings")!=null;
                timer.Stop();sheet.DialogResult=DialogResult.Cancel;
            };
            timer.Start();Click(prompts);
            Check(original&&!File.Exists(At(@"profile\controller-prompts\preview-pack.txt")),"Controller Prompts did not default to Original or Cancel wrote a setting");
            Console.WriteLine("PASS Controller Prompts opens from Controls Settings, defaults to Original, and Cancel changes nothing");
        }
        Click(ButtonText(form,"Library"));Click(ButtonText(form,"Mods"));
        var group=Named<ComboBox>(form,"modCategory");
        var mods=Named<DataGridView>(form,"modCards");
        Check(mods!=null&&mods.Columns.Count==4&&mods.Rows.Count>=4,"Mods did not open a shared table");
        group.SelectedItem="Trainer menus";
        Check(mods.Rows.Cast<DataGridViewRow>().Any(r=>Convert.ToString(r.Cells[0].Value)=="VISE Menu"),"VISE Menu is not in trainers");
        group.SelectedItem="Add-ons";
        Check(mods.Rows.Cast<DataGridViewRow>().Any(r=>Convert.ToString(r.Cells[0].Value)=="Window Title") &&
              !mods.Rows.Cast<DataGridViewRow>().Any(r=>Convert.ToString(r.Cells[0].Value)=="VISE Menu"),"Trainer and add-on categories are mixed");
        Console.WriteLine("PASS Library opens Builds and Mods tables; pinned VODKA .5 remains selectable with offline publisher; explicit untested label and category filters.");
    }
    static void ClickBuild(DataGridView grid,DataGridViewRow row){
        grid.CurrentCell=row.Cells[0];Application.DoEvents();
    }
    static void Wizard(Form form){
        var primary=NamedButton(form,"primaryLaunch");
        Check(String.Equals(primary.Text,"Set up game",StringComparison.OrdinalIgnoreCase),"Fresh profile should open on Set up game");
        Click(primary);
        Until(()=>Named<TextBox>(form,"setupFolder")!=null,"Game folder step did not open");
        var folder=Named<TextBox>(form,"setupFolder");
        var first=NamedButton(form,"setupNext");
        Check(!first.Enabled && folder.Text.Length==0,"Missing game files must block Next");
        Captions(form,"Guided setup");Capture(form,"guided-setup.png");
        form.Size=form.MinimumSize;Application.DoEvents();InWindow(form,first);
        folder.Text=At("incomplete game");Application.DoEvents();
        Check(!first.Enabled,"Missing game database must block Next");
        folder.Text=At("sample game");Application.DoEvents();
        Click(first);
        var runtime=Named<ComboBox>(form,"setupRuntime");
        Check(runtime!=null && runtime.Items.Contains("1.3.0"),"Could not find the installed fixture build");
        InWindow(form,runtime);InWindow(form,NamedButton(form,"setupBack"));InWindow(form,NamedButton(form,"setupNext"));
        runtime.SelectedIndex=-1;Application.DoEvents();
        Check(!NamedButton(form,"setupNext").Enabled,"A missing build must block Next");
        runtime.SelectedItem="1.3.0";Application.DoEvents();
        Click(NamedButton(form,"setupBack"));
        Check(Named<TextBox>(form,"setupFolder").Text==At("sample game"),"Back lost the chosen folder");
        Click(NamedButton(form,"setupNext"));
        Check(Equals(Named<ComboBox>(form,"setupRuntime").SelectedItem,"1.3.0"),"Back lost the selected build");
        Click(NamedButton(form,"setupNext"));InWindow(form,NamedButton(form,"setupFinish"));
        Click(NamedButton(form,"setupOptional"));
        Until(()=>Named<Button>(form,"driverSkip")!=null && NamedButton(form,"driverSkip").Enabled,"Review did not open optional graphics setup inline",15000);
        InWindow(form,NamedButton(form,"driverNext"));InWindow(form,NamedButton(form,"driverSkip"));
        // Real wiring is exercised only to enter/leave the page; never install or apply here.
        Click(NamedButton(form,"driverSkip"));
        Until(()=>Named<Button>(form,"setupFinish")!=null,"Skipping optional tools did not return to review");
        Click(NamedButton(form,"setupFinish"));
        Until(()=>primary.Visible && String.Equals(primary.Text,"Play",StringComparison.OrdinalIgnoreCase),"Finish did not return to Ready to play");
        string settingsFile=At(@"profile\settings.json");
        string saved=File.ReadAllText(settingsFile);
        var settings=new JavaScriptSerializer().Deserialize<string[]>(saved);
        Check(String.Equals(settings[0],At(@"sample game\game_scarlett_master.exe"),StringComparison.OrdinalIgnoreCase) && settings[1]=="1.3.0","Unexpected saved game or build: '"+settings[0]+"' / '"+settings[1]+"'");
        Click(ButtonText(form,"Library"));Click(NamedButton(form,"libraryBuildOptions"));Click(NamedButton(form,"libraryGameSetup"));
        Until(()=>Named<TextBox>(form,"setupFolder")!=null,"Could not reopen setup");
        folder=Named<TextBox>(form,"setupFolder");
        Check(folder.Text==At("sample game"),"Existing installation did not retain its game folder");
        folder.Text=At("incomplete game");Application.DoEvents();Click(NamedButton(form,"setupCancel"));
        Until(()=>Named<Button>(form,"libraryGameSetup")!=null,"Cancel did not restore Build options");
        Check(File.ReadAllText(settingsFile)==saved,"Cancel modified an existing setup");
        Console.WriteLine("PASS fresh setup, incomplete files and build gating, Back/Next, optional skip, Finish, existing configuration and Cancel");
    }
    delegate bool EnumCallback(IntPtr window,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread,EnumCallback callback,IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder text,int capacity);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder text,int capacity);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window,uint message,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,uint message,IntPtr wp,IntPtr lp);
    static void AnswerImport(IntPtr owner,bool yes){
        uint process;uint thread=GetWindowThreadProcessId(owner,out process);
        Check(process==Process.GetCurrentProcess().Id,"Expected this test's own UI thread");
        var clock=Stopwatch.StartNew();
        while(clock.ElapsedMilliseconds<5000){
            IntPtr modal=IntPtr.Zero;
            EnumThreadWindows(thread,(window,data)=>{
                var value=new StringBuilder(96);GetClassName(window,value,value.Capacity);
                if(value.ToString()!="#32770")return true;
                value.Clear();GetWindowText(window,value,value.Capacity);
                if(!String.Equals(value.ToString(),"Apply NVIDIA profile",StringComparison.OrdinalIgnoreCase))return true;
                modal=window;return false;
            },IntPtr.Zero);
            if(modal!=IntPtr.Zero){
                bool defaultsNo=(SendMessage(modal,0x400,IntPtr.Zero,IntPtr.Zero).ToInt64()&65535)==7;
                PostMessage(modal,0x111,(IntPtr)(yes && defaultsNo?6:7),IntPtr.Zero);
                Check(defaultsNo,"Applying a driver profile must default to No");
                return;
            }
            Thread.Sleep(15);
        }
        throw new TimeoutException("Missing driver-profile confirmation");
    }
    static void Driver(Form form){
        string winget=At("winget.exe");
        var locate=form.GetType().Assembly.GetType("NvidiaInspector",true).GetMethod("FindIn",BindingFlags.Static|BindingFlags.NonPublic);
        Check(locate!=null,"Missing portable package locator");
        Func<string> find=()=>(string)locate.Invoke(null,new object[]{new string[0],new[]{At("WinGet")},new string[0]});
        var method=form.GetType().GetMethod("ShowDriverSetup",Instance,null,new[]{typeof(bool),typeof(Func<string>),typeof(string),typeof(string)},null);
        Check(method!=null,"Missing installer UI entry point");
        Func<Task> open=()=>(Task)method.Invoke(form,new object[]{true,find,winget,"leonida-nvidia-1.3"});
        var sheet=open();
        Until(()=>Named<Button>(form,"driverNext")!=null && NamedButton(form,"driverNext").Enabled,"Driver steps did not open");
        var next=NamedButton(form,"driverNext");
        Check(next.Text.IndexOf("install",StringComparison.OrdinalIgnoreCase)>=0,"Expected a fresh install");
        InWindow(form,next);Captions(form,"Graphics setup");Capture(form,"nvidia-setup.png");
        File.WriteAllText(At("fail-install.once"),"Simulated package-manager error");
        Click(next);
        Until(()=>next.Enabled && Named<Button>(form,"driverBrowse")!=null,"Failed install did not offer recovery");
        Check(!File.Exists(Inspector) && Named<Label>(form,"driverStatus").Text.Contains("0x"),"Failed install incorrectly reported success");
        Click(next);
        Until(()=>File.Exists(Inspector) && next.Enabled && next.Text.IndexOf("next",StringComparison.OrdinalIgnoreCase)>=0,"Installer finished but the UI did not discover the package");
        var installArgs=File.ReadAllLines(At("installer-args.txt"));
        Check(installArgs.Contains("install") && installArgs.Contains("--exact") && installArgs.Contains("Orbmu2k.nvidiaProfileInspector"),"Unexpected package install invocation");
        Check(!File.Exists(At("inspector-args.txt")),"Installation applied the driver profile automatically");
        Click(next);InWindow(form,next);
        Check(next.Text.IndexOf("apply",StringComparison.OrdinalIgnoreCase)>=0,"Expected explicit profile action");
        var instructions=Named<Label>(form,"driverInstructions");
        Check(instructions.Text.Contains("only larp.exe and game_scarlett_master.exe") && instructions.Text.Contains("larp-nv.exe"),
            "Driver profile coverage does not distinguish the selected fork executable");
        Click(NamedButton(form,"driverBack"));
        Check(next.Text=="Next","Back lost the located Inspector");
        Click(next);
        var owner=form.Handle;
        var decline=Task.Run(()=>AnswerImport(owner,false));Click(next);decline.GetAwaiter().GetResult();
        Check(!File.Exists(At("inspector-args.txt")),"Declined profile apply launched Inspector");
        var accept=Task.Run(()=>AnswerImport(owner,true));Click(next);accept.GetAwaiter().GetResult();
        Until(()=>File.Exists(At("inspector-args.txt")) && next.Enabled && next.Text.IndexOf("done",StringComparison.OrdinalIgnoreCase)>=0,"Accepted import did not reach the final step");
        Check(instructions.Text.Contains("Add larp-nv.exe from your chosen build") && !instructions.Text.Contains("Add larp.exe"),
            "Windows graphics guidance points to the wrong runtime");
        var importArgs=File.ReadAllLines(At("inspector-args.txt"));
        Check(importArgs.Length==2 && importArgs[0]=="-mergeImport","Unexpected profile import arguments");
        string profile=importArgs.Single(a=>a.EndsWith("cnf.nip",StringComparison.OrdinalIgnoreCase));
        Check(Path.IsPathRooted(profile) && Path.GetFullPath(profile)==At(@"profile\setup\cnf.nip") && File.Exists(profile),"Fake Inspector did not receive the embedded profile from this copy");
        Click(next);Until(()=>sheet.IsCompleted,"Done did not return from graphics setup");sheet.GetAwaiter().GetResult();
        var installed=open();Until(()=>Named<Button>(form,"driverNext")!=null && NamedButton(form,"driverNext").Enabled,"Could not reopen driver setup");
        Check(NamedButton(form,"driverNext").Text.IndexOf("install",StringComparison.OrdinalIgnoreCase)<0,"Installed package prompts for reinstall");
        Click(NamedButton(form,"driverSkip"));Until(()=>installed.IsCompleted,"Skip did not return");installed.GetAwaiter().GetResult();
        Console.WriteLine("PASS WinGet failure/retry, automatic package discovery, Back, explicit import No/Yes, full profile path, Done and re-entry");
    }
    static void PublisherUpdates(Form form){
        var type=form.GetType();
        Action<bool> game=playing=>type.GetMethod("ObservePublisherUpdates",Instance).Invoke(form,new object[]{playing});
        Action refresh=()=>type.GetMethod("RefreshPublisherUpdatesView",Instance).Invoke(form,null);
        game(false);
        var builds=(ComboBox)type.GetField("version",Instance).GetValue(form);
        var pages=(DataGridView)type.GetField("publisherTable",Instance).GetValue(form);
        string id="1.2.4.2-dilih";
        builds.Items.Add(id);refresh();
        Click(NamedButton(form,"publisherUpdateNotice"));
        Check(pages.Visible,"Home update notice does not lead to Builds");
        var older=LibraryRow(pages,"DILIH","v1.2.4.2");
        Check(Convert.ToString(older.Cells[3].Value)=="Update available","An older installed build was not marked");
        ClickBuild(pages,LibraryRow(pages,"DILIH","v1.3.1"));
        form.Size=form.MinimumSize;Application.DoEvents();
        foreach(var name in new[]{"refreshPublishers","openPublisherReleases","libraryBuildOptions"})InWindow(form,NamedButton(form,name));
        var selected=pages.CurrentRow;refresh();Check(pages.CurrentRow==selected,"Refreshing moved the selected release");
        var cleanup=NamedButton(form,"libraryCleanUpBuilds");InWindow(form,cleanup);
        using(var timer=new System.Windows.Forms.Timer{Interval=40}){
            bool reached=false;
            timer.Tick+=delegate{
                var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Manage older builds");
                if(dialog==null)return;
                Captions(dialog,"Clean up old builds");
                reached=Named<ListView>(dialog,"olderBuildReview")!=null;
                timer.Stop();dialog.DialogResult=DialogResult.Cancel;
            };
            timer.Start();Click(cleanup);
            Check(reached,"Library entry did not open the old-build review");
        }
        var rowType=type.Assembly.GetType("BuildCleanup").GetNestedType("Row",BindingFlags.NonPublic);
        var cleanupRow=Activator.CreateInstance(rowType,true);
        rowType.GetField("Build",Instance).SetValue(cleanupRow,"vodka-0.5.2");
        var cleanupRows=Array.CreateInstance(rowType,1);cleanupRows.SetValue(cleanupRow,0);
        var confirmation=type.GetMethod("ConfirmOlderBuildCleanup",Instance);
        foreach(int count in new[]{0,1}){
            bool defaultsCorrect=false;
            using(var timer=new System.Windows.Forms.Timer{Interval=40}){
                timer.Tick+=delegate{
                    var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Clean up old build");
                    if(dialog==null)return;
                    var keep=NamedButton(dialog,"keepBuildPipelines");
                    var fresh=NamedButton(dialog,"recycleBuildPipelines");
                    var cancel=ButtonText(dialog,"Cancel");
                    defaultsCorrect=ReferenceEquals(dialog.AcceptButton,cancel)&&ReferenceEquals(dialog.CancelButton,cancel)&&keep.Enabled&&fresh.Enabled==(count!=0);
                    timer.Stop();dialog.DialogResult=DialogResult.Cancel;
                };
                timer.Start();
                var decision=(DialogResult)confirmation.Invoke(form,new object[]{form,cleanupRows,count});
                Check(defaultsCorrect&&decision==DialogResult.Cancel,"Cleanup choices or safe default were incorrect");
            }
        }
        Console.WriteLine("PASS Library cleanup review, Keep pipelines default, and conditional fresh-compile choice");
        game(true);Check(!NamedButton(form,"refreshPublishers").Enabled,"Publisher checks were available during gameplay");
        game(false);builds.Items.Remove(id);refresh();
        Console.WriteLine("PASS Builds update state, Home route, preserved row selection, minimum size and gameplay pause");
    }
    static void Restart(Form form){
        Check(NamedButton(form,"primaryLaunch").Text=="Play","Restart did not pick up the saved setup");
        Click(ButtonText(form,"Library"));
        var table=Named<DataGridView>(form,"publisherUpdates");
        var indexed=table.Rows.Cast<DataGridViewRow>().First(r=>Convert.ToString(r.Cells[1].Value)=="v1.3.0" &&
            (Convert.ToString(r.Cells[3].Value)=="Installed"||Convert.ToString(r.Cells[3].Value)=="Update available"));
        ClickBuild(table,indexed);
        Click(NamedButton(form,"libraryBuildOptions"));
        var selected=Children(form).OfType<ComboBox>().Single(c=>c.Visible && c.Items.Contains("1.3.0"));
        Check(selected.Text=="1.3.0","Browsing releases lost the installed build selection");
        Click(ButtonText(form,"Back to Builds"));
        Check(table.Visible,"Build options did not return to Builds");
        Click(ButtonText(form,"Library"));Click(NamedButton(form,"libraryBuildOptions"));Click(NamedButton(form,"libraryGameSetup"));
        Until(()=>Named<TextBox>(form,"setupFolder")!=null,"Could not reopen setup on a fresh launcher instance");
        Check(String.Equals(Named<TextBox>(form,"setupFolder").Text,At("sample game"),StringComparison.OrdinalIgnoreCase),"Restart lost the confirmed game folder");
        Click(NamedButton(form,"setupNext"));
        Check(Equals(Named<ComboBox>(form,"setupRuntime").SelectedItem,"1.3.0"),"Restart lost the confirmed build");
        Click(NamedButton(form,"setupCancel"));
        Console.WriteLine("PASS installed builds and options; saved folder and build after restarting the launcher");
    }

    static void GameplayFeedback(Form form){
        var type=form.GetType();var asm=type.Assembly;
        var statics=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        string path=At(@"profile\gameplay-feedback.json");
        string engine=At(@"1.3.0\larp.exe");
        object record=type.GetMethod("CaptureFeedback",Instance).Invoke(form,new object[]{"1.3.0",engine,"no mod",new string[0]});
        Check(record!=null,"Runtime session was not identified");
        var complete=type.GetMethod("SessionFinished",Instance);
        Action<string> finish=choice=>{
            using(var polling=new System.Windows.Forms.Timer{Interval=40}){
                polling.Tick+=delegate{
                    var prompt=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="How was your gameplay?");
                    if(prompt==null)return;
                    polling.Stop();
                    if(choice=="Not now")Click(ButtonText(prompt,choice));
                    else {
                        var option=Named<RadioButton>(prompt,choice);Check(option!=null,"Missing gameplay option");
                        option.Checked=true;
                        Click(ButtonText(prompt,"Save on this PC"));
                    }
                };
                polling.Start();
                try{
                    complete.Invoke(form,new object[]{-1,DateTime.Now,null,record});
                    Until(()=>!polling.Enabled,"Session completion did not offer local gameplay feedback");
                }finally{polling.Stop();}
            }
        };
        finish("Not now");
        Check(!File.Exists(path),"Not now wrote gameplay feedback");
        finish("gameplayPlayable");
        Check(File.Exists(path)&&File.ReadAllText(path).Contains("Playable"),"Playability was not written to the local profile");
        Click(ButtonText(form,"Library"));
        var table=Named<DataGridView>(form,"publisherUpdates");
        Until(()=>table.Rows.Cast<DataGridViewRow>().Any(r=>Convert.ToString(r.Cells[4].Value)=="Locally tested, playable"),"Build did not show local feedback");
        object existing=asm.GetType("LocalGameplay",true).GetMethod("Load",statics).Invoke(null,new object[]{path});
        var key=record.GetType().GetProperty("Hardware").GetValue(record,null);
        Check(asm.GetType("LocalGameplay",true).GetMethod("Find",statics).Invoke(null,new[]{existing,(object)"1.3.0",new string('f',64),key})==null,
            "Different engine hash inherited playability");
        Check(asm.GetType("LocalGameplay",true).GetMethod("Find",statics).Invoke(null,new[]{existing,(object)"1.3.0",record.GetType().GetProperty("EngineSha").GetValue(record,null),(object)"Other GPU"})==null,
            "Different GPU configuration inherited playability");
        Console.WriteLine("PASS session callback prompts, skip is read-only, local result changes the correct build only; different engine/GPU gets no result");
    }
    static void KeyboardEditor(Form form){
        Click(NamedButton(form,"navSettings"));Click(NamedButton(form,"settingsMouse"));
        var target=At(@"profile\controller-prompts\custom-bindings.ini");
        var original=At(@"vodka-0.5.5\bindings.ini");
        string before=File.ReadAllText(original);
        var prompts=NamedButton(form,"settingsVodkaKeybindings");
        int phase=1;Exception error=null;
        using(var timer=new System.Windows.Forms.Timer{Interval=40}){
            timer.Tick+=delegate{
                try{
                    var forms=Application.OpenForms.Cast<Form>().ToArray();
                    if(phase==1){
                        var panel=forms.FirstOrDefault(f=>f.Text=="VODKA 0.5.5 keybindings");
                        if(panel==null)return;
                        Captions(panel,"VODKA keybinding editor");
                        Named<TextBox>(panel,"filterVodkaBindings").Text="DpadRight";
                        var entries=Named<ListView>(panel,"vodkaKeybindings");
                        Check(entries.Items.Count==1,"Filtering did not find the existing interaction binding");
                        entries.Items[0].Selected=true;
                        phase=2;NamedButton(panel,"rebindVodkaKey").PerformClick();
                    }else if(phase==2){
                        var capture=forms.FirstOrDefault(f=>f.Text=="Press a key or mouse button");
                        if(capture==null)return;
                        phase=3;
                        var msg=new Message();
                        capture.GetType().GetMethod("ProcessCmdKey",Instance).Invoke(capture,new object[]{msg,Keys.K});
                    }else if(phase==3){
                        var panel=forms.FirstOrDefault(f=>f.Text=="VODKA 0.5.5 keybindings");
                        if(panel==null)return;
                        var save=NamedButton(panel,"saveVodkaKeybindings");
                        Check(save.Enabled,"Captured key did not activate Save");
                        phase=4;timer.Stop();save.PerformClick();
                    }
                }catch(Exception ex){
                    error=ex;timer.Stop();
                    foreach(var open in Application.OpenForms.Cast<Form>().Where(f=>f!=form).ToArray())open.DialogResult=DialogResult.Cancel;
                }
            };
            timer.Start();Click(prompts);
        }
        if(error!=null)throw error;
        Check(phase==4&&File.Exists(target)&&File.ReadAllText(target).Contains("DpadRight = K")&&File.ReadAllText(original)==before,
            "Launcher UI did not save the rebound key in a separate copy");
        Console.WriteLine("PASS Controls Settings direct editor, filter, key capture and save on real bindings copy");
    }
    static int FakeTool(string name,string[] args){
        Check(!String.IsNullOrEmpty(Root) && File.Exists(At("guided-setup-qa.txt")),"Missing test marker");
        string exe=Application.ExecutablePath;
        if(name=="winget"){
            Check(exe==At("winget.exe"),"Unexpected installer location");
            File.WriteAllLines(At("installer-args.txt"),args);
            if(File.Exists(At("fail-install.once"))){File.Delete(At("fail-install.once"));return 1;}
            Directory.CreateDirectory(Path.GetDirectoryName(Inspector));File.Copy(exe,Inspector);
        }else{
            Check(name=="nvidiaprofileinspector" && exe==Inspector,"Unexpected Inspector location");
            File.WriteAllLines(At("inspector-args.tmp"),args);
            File.Move(At("inspector-args.tmp"),At("inspector-args.txt"));
        }
        return 0;
    }
    static void RunLauncher(Assembly asm,Action<Form> exercise){
        using(var form=(Form)Activator.CreateInstance(asm.GetType("Launcher",true),true)){
            // Exercise the UI with fixtures even when the publisher is offline.
            form.GetType().GetField("nextPublisherCheck",Instance).SetValue(form,DateTime.MaxValue);
            UseSyntheticHardware(form);
            form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-24000,-24000);
            Exception error=null;
            form.Shown+=delegate{form.BeginInvoke(new Action(delegate{
                try{exercise(form);}catch(Exception ex){error=ex;Console.Error.WriteLine(ex);}finally{form.Close();}
            }));};
            Application.Run(form);if(error!=null)throw error;
        }
    }
    [STAThread] public static int Main(string[] args){
        try{
            string name=Path.GetFileNameWithoutExtension(Application.ExecutablePath).ToLowerInvariant();
            if(name!="guidedsetuptests")return FakeTool(name,args);
            Environment.SetEnvironmentVariable("LARP_GUIDED_QA_ROOT",AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));
            Check(File.Exists(At("guided-setup-qa.txt")),"Unknown test folder");
            WebRequest.DefaultWebProxy=new WebProxy("http://127.0.0.1:1");
            var asm=Assembly.LoadFrom(At("LarpLauncher.exe"));
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            RunLauncher(asm,LibraryManualInstall);
            RunLauncher(asm,PublisherUpdates);
            RunLauncher(asm,DownloadReview);
            foreach(string file in new[]{@"1.3.0\larp.exe",@"1.3.0\D3D12\D3D12Core.dll",@"1.3.0\shader-replace\qa.dxil"}){
                Directory.CreateDirectory(Path.GetDirectoryName(At(file)));
                File.WriteAllText(At(file),"inert test runtime");
            }
            RunLauncher(asm,Driver);
            RunLauncher(asm,Wizard);
            RunLauncher(asm,Restart);
            RunLauncher(asm,GameplayFeedback);
            RunLauncher(asm,PrimaryCaptions);
            if(File.Exists(At("fixture-vodka.exe"))){
                Directory.CreateDirectory(At("vodka-0.5.5"));
                File.Copy(At("fixture-vodka.exe"),At(@"vodka-0.5.5\vodka.exe"));
                File.Copy(At("fixture-bindings.ini"),At(@"vodka-0.5.5\bindings.ini"));
                RunLauncher(asm,KeyboardEditor);
            }
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
