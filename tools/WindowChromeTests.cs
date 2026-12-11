using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class WindowChromeTests {
    const BindingFlags Instance=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    const BindingFlags Static=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
    const int WmSysCommand=0x0112, WmNcHitTest=0x0084;
    const int ScMinimize=0xF020, ScMaximize=0xF030, ScClose=0xF060, ScRestore=0xF120;
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
    static void Assert(bool value,string why){if(!value)throw new InvalidOperationException(why);}
    static void Command(Form form,int command) {
        SendMessage(form.Handle,WmSysCommand,(IntPtr)command,IntPtr.Zero);
        Application.DoEvents();
    }
    static Point ClientOrigin(Form form){return form.PointToScreen(Point.Empty);}
    static int Hit(Form form,Point point){
        int xy=unchecked((short)point.X & 0xffff)|(unchecked((short)point.Y)<<16);
        return SendMessage(form.Handle,WmNcHitTest,IntPtr.Zero,(IntPtr)xy).ToInt32();
    }
    static void NavigationFits(Form window) {
        var available=window.RectangleToScreen(window.ClientRectangle);
        var previous=Rectangle.Empty;
        foreach(string name in new[]{"navHome","navLibrary","navSettings"}){
            var button=window.Controls.Find(name,true).Single();
            var bounds=button.RectangleToScreen(button.ClientRectangle);
            Assert(button.Visible && bounds.Width>0 && bounds.Height>0 && available.Contains(bounds),
                   "Navigation escapes client frame: "+name+" "+bounds+" in "+available);
            Assert(previous.IsEmpty || previous.Right<=bounds.Left,"Navigation buttons overlap");
            previous=bounds;
        }
    }
    [STAThread] static int Main() {
        try {
            string root=AppDomain.CurrentDomain.BaseDirectory;
            Assert(File.Exists(Path.Combine(root,"chrome-fixture.txt")),"Run from isolated fixture");
            WebRequest.DefaultWebProxy=new WebProxy("http://127.0.0.1:1");
            var app=Assembly.LoadFrom(Path.Combine(root,"LarpLauncher.exe"));
            var chrome=app.GetType("LauncherWindow",true);
            chrome.GetMethod("EnableWindowScaling",Static).Invoke(null,null);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var type=app.GetType("Launcher",true);
            using(var form=(Form)Activator.CreateInstance(type,true)){
                form.Opacity=0;
                form.StartPosition=FormStartPosition.CenterScreen;
                form.Show();
                Application.DoEvents();
                Assert(form.Text=="LARP Launcher","Missing title in native frame");
                Assert(form.Controls.Find("windowCommands",true).Length==0,"Custom buttons still present");
                // Check the real non-client title bar is between Window.Top and Client.Top.
                Point c=ClientOrigin(form);
                Point caption=new Point(form.Left+form.Width/2,c.Y-8);
                Assert(c.Y>form.Top+12 && Hit(form,caption)==2,"Native title area not handling drag");
                float scale=(float)chrome.GetProperty("DisplayScale",Instance).GetValue(form,null);
                Console.WriteLine("DPI scaling: "+scale);
                int dark;int attrResult=DwmGetWindowAttribute(form.Handle,20,out dark,4);
                Console.WriteLine("DWM dark attribute status="+attrResult+", value="+dark);
                var original=form.Bounds;
                NavigationFits(form);
                form.Size=form.MinimumSize;
                Application.DoEvents();
                NavigationFits(form);
                Console.WriteLine("Minimum client area: "+form.ClientSize);
                form.Bounds=original;
                Command(form,ScMaximize);
                Assert(form.WindowState==FormWindowState.Maximized && IsZoomed(form.Handle),"Maximize did not use system window state");
                var work=Screen.FromControl(form).WorkingArea;
                Assert(work.Contains(form.RectangleToScreen(form.ClientRectangle)),"Maximize overlaps taskbar or monitor bounds");
                NavigationFits(form);
                Command(form,ScMinimize);
                Assert(form.WindowState==FormWindowState.Minimized && IsIconic(form.Handle),"System minimize failed");
                type.GetMethod("RestoreWindow",Instance).Invoke(form,null);
                Application.DoEvents();
                Assert(form.WindowState==FormWindowState.Maximized && IsZoomed(form.Handle),"Activation did not restore the prior maximized placement");
                Command(form,ScRestore);
                Assert(form.WindowState==FormWindowState.Normal && form.Bounds==original,"Restore lost normal placement");
                Command(form,ScMinimize);
                type.GetMethod("RestoreWindow",Instance).Invoke(form,null);
                Application.DoEvents();
                Assert(form.WindowState==FormWindowState.Normal && form.Bounds==original,"Normal minimize/restore lost placement");
                var busy=type.GetField("busy",Instance);
                if(busy==null)throw new InvalidOperationException("Missing launcher busy state");
                busy.SetValue(form,true);
                Command(form,ScClose);
                Assert(!form.IsDisposed && form.Visible,"Busy operation was interrupted by Close");
                Assert(((Label)type.GetField("status",Instance).GetValue(form)).Text.StartsWith("Setup is still running"),"Busy Close did not explain why the window stays open");
                busy.SetValue(form,false);
                Command(form,ScClose);
                Assert(form.IsDisposed,"Native Close did not complete");
            }
            using(var dialog=(Form)Activator.CreateInstance(chrome,true))
            using(var timer=new Timer{Interval=50}){
                dialog.Text="Setup fixture";
                dialog.FormBorderStyle=FormBorderStyle.FixedDialog;
                dialog.ShowInTaskbar=false;
                dialog.MinimizeBox=false;
                dialog.MaximizeBox=false;
                dialog.Opacity=0;
                dialog.StartPosition=FormStartPosition.CenterScreen;
                bool framed=false, didClose=false;
                timer.Tick+=delegate{
                    timer.Stop();
                    var client=ClientOrigin(dialog);
                    framed=client.Y>dialog.Top+12 && Hit(dialog,new Point(dialog.Left+dialog.Width/2,client.Y-8))==2;
                    didClose=true;Command(dialog,ScClose);
                };
                timer.Start();
                Assert(dialog.ShowDialog()==DialogResult.Cancel && framed && didClose,"Fixed dialog did not cancel through the native close path");
            }
            Console.WriteLine("PASS Windows caption and navigation: close, minimize, maximize, restore, modal close, and minimum/default layout.");
            return 0;
        }catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
}
