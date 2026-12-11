using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class GameBadgeTests {
    const string Caption="Americas | larp fixture | 44 fps";
    const uint GetIcon=0x007f, Close=0x0010;
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")]
    static extern IntPtr Send(IntPtr window,uint message,UIntPtr size,IntPtr value,uint flags,uint milliseconds,out UIntPtr result);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,uint message,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] static extern IntPtr CopyIcon(IntPtr icon);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static Icon MakeBadge(Color color){
        using(var image=new Bitmap(32,32)){
            using(var graphics=Graphics.FromImage(image))graphics.Clear(color);
            IntPtr created=image.GetHicon();
            try{return (Icon)Icon.FromHandle(created).Clone();}finally{DestroyIcon(created);}
        }
    }
    static Color ReadIcon(IntPtr window,uint size){
        UIntPtr result;
        if(Send(window,GetIcon,new UIntPtr(size),IntPtr.Zero,3,200,out result)==IntPtr.Zero||result==UIntPtr.Zero)return Color.Empty;
        IntPtr icon=CopyIcon(new IntPtr(unchecked((long)result.ToUInt64())));
        if(icon==IntPtr.Zero)return Color.Empty;
        try{using(var image=Icon.FromHandle(icon).ToBitmap())return image.GetPixel(image.Width/2,image.Height/2);}
        finally{DestroyIcon(icon);}
    }
    static IntPtr WaitWindow(Process child){
        var sw=Stopwatch.StartNew();
        while(sw.ElapsedMilliseconds<6500){
            child.Refresh();if(child.HasExited)throw new Exception("Fixture exited without a window");
            if(child.MainWindowHandle!=IntPtr.Zero)return child.MainWindowHandle;
            Thread.Sleep(25);
        }
        throw new Exception("Fixture window was not found");
    }
    static bool SameColor(Color first,Color other){
        return first.A==other.A&&first.R==other.R&&first.G==other.G&&first.B==other.B;
    }
    static void Target(){
        using(var form=new Form{Text=Caption,StartPosition=FormStartPosition.Manual,
            Location=new Point(-20000,-20000),Size=new Size(300,125),Icon=SystemIcons.Application})
            Application.Run(form);
    }
    [STAThread] static int Main(string[] args){
        if(args.Length==1&&args[0]=="--target"){Target();return 0;}
        Process child=null;
        try{
            string exe=Application.ExecutablePath;
            string fixture=AppDomain.CurrentDomain.BaseDirectory;
            var launcher=Assembly.LoadFrom(Path.Combine(fixture,"LarpLauncher.exe"));
            var stats=launcher.GetType("PlayHistory",true);
            var warmup=launcher.GetType("Warmup",true);
            const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
            var apply=stats.GetMethod("SetOwnedGameBadge",flags);
            var start=warmup.GetMethod("StartWithLaunchBadge",flags);
            var join=new ManualResetEvent(false);
            var info=new ProcessStartInfo(exe,"--target"){UseShellExecute=false,WorkingDirectory=fixture};
            string completionError=null;
            Action<int,DateTime,string> done=(pid,startTime,error)=>{completionError=error;join.Set();};
            Color accent=Color.FromArgb(255,21,211,128);
            int id;
            using(var matching=MakeBadge(accent)){
                id=(int)start.Invoke(null,new object[]{info,false,done,exe,null,matching});
            } // Simulates changing Appearance after launch; monitor owns its own badge.
            child=Process.GetProcessById(id);
            IntPtr handle=WaitWindow(child);
            using(var red=MakeBadge(Color.Red)){
                Check(!(bool)apply.Invoke(null,new object[]{handle,Process.GetCurrentProcess().Id,red}),"Wrong PID accepted");
            }
            var sw=Stopwatch.StartNew();
            while(sw.ElapsedMilliseconds<6500&&!SameColor(ReadIcon(handle,1),accent))Thread.Sleep(40);
            Check(SameColor(ReadIcon(handle,0),accent)&&SameColor(ReadIcon(handle,1),accent),"Small and large target icon did not match the selected accent");
            child.Refresh();
            Check(child.MainWindowTitle==Caption,"The game-style FPS caption changed");
            Thread.Sleep(1200);
            Check(SameColor(ReadIcon(handle,1),accent),"Icon vanished while the caller was disposed");
            Check((bool)apply.Invoke(null,new object[]{handle,id,null}),"Default badge could not be set");
            var returned=ReadIcon(handle,1);
            Check(returned!=Color.Empty&&!SameColor(returned,accent),"Turning off matching did not use the embedded icon");
            Check(PostMessage(handle,Close,IntPtr.Zero,IntPtr.Zero),"Fixture window did not close normally");
            Check(child.WaitForExit(5000)&&join.WaitOne(5000)&&completionError==null,"Managed monitor did not complete cleanly");
            Console.WriteLine("PASS actual launcher-managed synthetic process: wrong PID rejected; accent small and large icon stay valid after caller disposed; embedded default works; FPS caption and exit behavior unchanged.");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{if(child!=null){try{if(!child.HasExited)child.Kill();}catch(InvalidOperationException){}child.Dispose();}}
    }
}