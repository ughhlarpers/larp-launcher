using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Invoked on isolated copies by Test-QuickTour.ps1. All clicks target controls on this process's own form.
static class QuickTourTests {
    const BindingFlags Instance=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    static void Check(bool success,string message){if(!success)throw new InvalidOperationException(message);}
    static Control ControlByName(Form form,string name){
        return form.Controls.Find(name,true).FirstOrDefault(c=>c.Visible);
    }
    static void Until(Func<bool> ready,string message){
        var clock=Stopwatch.StartNew();
        while(!ready() && clock.ElapsedMilliseconds<5500){Application.DoEvents();Thread.Sleep(15);}
        Check(ready(),message);
    }
    static Button Action(Form form,string name){
        Until(()=>ControlByName(form,name) is Button,"Missing action: "+name);
        var button=(Button)ControlByName(form,name);
        Check(button.Enabled,name+" is disabled");
        return button;
    }
    static void Click(Form form,string name){Action(form,name).PerformClick();Application.DoEvents();}
    static Control Field(Form form,string name){return (Control)form.GetType().GetField(name,Instance).GetValue(form);}
    static void OnPage(Form form,string name){
        Until(()=>Field(form,"activePage")==Field(form,name) && Field(form,name).Visible,"Expected actual page "+name);
    }
    static System.Collections.Generic.IEnumerable<Control> Contents(Control parent){
        foreach(Control item in parent.Controls){
            if(!item.Visible)continue;
            yield return item;foreach(var child in Contents(item))yield return child;
        }
    }
    static void Fits(Control parent,Control child){
        var frame=parent.RectangleToScreen(parent.ClientRectangle);
        var bounds=child.RectangleToScreen(child.ClientRectangle);
        Check(bounds.Width>0 && bounds.Height>0 && frame.Contains(bounds),
            "Clipped "+child.Name+" ("+child.Text+"): "+bounds+" in "+frame);
    }
    static void VerifyLayout(Form form){
        var bar=ControlByName(form,"quickTourBar");
        Check(bar!=null,"Missing visible tour bar");
        foreach(var size in new[]{new Size(620,478),new Size(1080,583)}){
            form.Size=size;form.PerformLayout();Application.DoEvents();
            Fits(form,bar);
            var items=Contents(bar).Where(c=>c is Button || c is Label).ToArray();
            Check(items.OfType<Button>().Any(),"Tour bar has no actions");
            for(int i=0;i<items.Length;i++){
                var item=items[i];Fits(bar,item);
                var box=item.RectangleToScreen(item.ClientRectangle);
                for(int j=0;j<i;j++){
                    var intersection=Rectangle.Intersect(box,items[j].RectangleToScreen(items[j].ClientRectangle));
                    Check(intersection.Width<2 || intersection.Height<2,"Overlapping controls: "+item.Name+" and "+items[j].Name);
                }
            }
            if(Field(form,"activePage")==Field(form,"home")){
                Fits(form,Action(form,"primaryLaunch"));
                Fits(form,ControlByName(form,"homePreset"));
            }
        }
    }
    static void Capture(Form form,string file){
        form.Invalidate(true);form.Refresh();Application.DoEvents();
        // Capture the custom-drawn client area, including the launcher's own header.
        var shell=form.Controls.Cast<Control>().Single(c=>c.Dock==DockStyle.Fill);
        using(var image=new Bitmap(shell.Width,shell.Height)){
            shell.DrawToBitmap(image,new Rectangle(Point.Empty,shell.Size));
            image.Save(Path.Combine(Root,file),ImageFormat.Png);
        }
    }
    static void Exercise(Form form,string scenario){
        OnPage(form,"home");
        if(scenario=="returning"){
            Check(Action(form,"primaryLaunch").Text.Length>0,"Missing main action on restart");
            Check(ControlByName(form,"quickTourBar")==null,"Dismissed invitation returned after restart");
            Click(form,"navSettings");Click(form,"settingsQuickTour");OnPage(form,"home");
            Action(form,"tourNext");Click(form,"tourSkip");
            Check(ControlByName(form,"quickTourBar")==null,"Skipping manual replay left the guide open");
            return;
        }
        var primary=Action(form,"primaryLaunch");
        Check(primary.Text.Equals(scenario=="fresh"?"Set up game":"Play",StringComparison.OrdinalIgnoreCase),
            "Wrong primary action: "+primary.Text);
        Action(form,"tourStart");Action(form,"tourSkip");VerifyLayout(form);
        var tip=(Label)ControlByName(form,"tourTip");
        Check(tip!=null && tip.Text.IndexOf(scenario=="fresh"?"New here":"Welcome back",StringComparison.OrdinalIgnoreCase)>=0,
            "Wrong invitation for "+scenario);
        if(scenario=="existing"){
            var presets=(ComboBox)ControlByName(form,"homePreset");
            Check(presets.Items.Contains("Weekend drive"),"Legacy preset missing");
            Click(form,"tourSkip");
            Check(ControlByName(form,"quickTourBar")==null,"Skipping the invite left the guide open");
            return;
        }
        Capture(form,"quick-tour-invite.png");
        // The tour and setup handoff do not need to query the test host's real GPU.
        var pcType=form.GetType().Assembly.GetType("HardwareProfile",true);
        var pc=Activator.CreateInstance(pcType,true);
        var ready=typeof(Task).GetMethod("FromResult").MakeGenericMethod(pcType).Invoke(null,new[]{pc});
        form.GetType().GetField("hardwareRead",Instance).SetValue(form,ready);
        primary.PerformClick();Application.DoEvents();
        Until(()=>ControlByName(form,"setupCancel") is Button,"Guided Setup should open while the invitation is present");
        Check(ControlByName(form,"quickTourBar")==null,"Invitation covers Guided Setup");
        Click(form,"setupCancel");OnPage(form,"home");Action(form,"tourStart");
        Click(form,"tourStart");OnPage(form,"home");Action(form,"tourNext");VerifyLayout(form);Capture(form,"quick-tour-home.png");
        Click(form,"tourNext");OnPage(form,"buildsHost");VerifyLayout(form);Capture(form,"quick-tour-library.png");
        Click(form,"tourBack");OnPage(form,"home");Click(form,"tourNext");OnPage(form,"buildsHost");
        Click(form,"tourNext");OnPage(form,"settingsHost");VerifyLayout(form);Capture(form,"quick-tour-settings.png");
        Click(form,"tourNext");
        Check(ControlByName(form,"quickTourBar")==null,"Finishing the guide left the tour open");
    }
    [STAThread] static int Main(string[] args){
        try{
            Check(args.Length==1 && new[]{"fresh","existing","returning"}.Contains(args[0]) &&
                File.Exists(Path.Combine(Root,"quick-tour-fixture.txt")),"Run via Test-QuickTour.ps1");
            WebRequest.DefaultWebProxy=new WebProxy("http://127.0.0.1:1");
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            var type=Assembly.LoadFrom(Path.Combine(Root,"LarpLauncher.exe")).GetType("Launcher",true);
            using(var form=(Form)Activator.CreateInstance(type,true)){
                form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-23000,-23000);
                form.Show();Application.DoEvents();Exercise(form,args[0]);form.Close();Application.DoEvents();
            }
            Console.WriteLine("PASS quick tour: "+args[0]);return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
