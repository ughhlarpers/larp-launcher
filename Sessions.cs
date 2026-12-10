using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Linq;
using System.Runtime.InteropServices;

sealed class GameSession {
    public int Id;
    public DateTime Start;
    public string Executable;
    public bool HasWindow;
    [DllImport("shell32", CharSet=CharSet.Unicode)] static extern IntPtr CommandLineToArgvW(string command, out int count);
    [DllImport("kernel32")] static extern IntPtr LocalFree(IntPtr memory);
    [DllImport("user32")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32")] static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr window);

    internal static bool RunsTitle(string command,string game) {
        int count;
        if(String.IsNullOrWhiteSpace(command))return false;
        IntPtr argv=CommandLineToArgvW(command,out count);
        if(argv==IntPtr.Zero)return false;
        try {
            bool run=false,execute=false,title=false;
            for(int i=1;i<count;i++) {
                string arg=Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv,i*IntPtr.Size));
                if(arg=="--")break;
                if(!run){run=arg=="run";continue;}
                if(arg=="--execute")execute=true;
                if(String.Equals(arg,game,StringComparison.OrdinalIgnoreCase) || (game==null && arg.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)))title=true;
            }
            return run && execute && title;
        } finally {LocalFree(argv);}
    }
    public static List<GameSession> Find(string game, string packageExe=null) {
        var list=new List<GameSession>();
        if(String.IsNullOrWhiteSpace(game) && packageExe==null)return list;
        string path=String.IsNullOrWhiteSpace(game)?null:Path.GetFullPath(game);
        using(var query=new ManagementObjectSearcher("select ProcessId, CommandLine, ExecutablePath from Win32_Process where "+String.Join(" OR ",RuntimeLayout.EngineNames.Select(name=>"Name='"+name+"'"))))
        using(var rows=query.Get()) foreach(ManagementObject row in rows) {
            string executable=Convert.ToString(row["ExecutablePath"]);
            bool package=packageExe!=null && String.Equals(packageExe,executable,StringComparison.OrdinalIgnoreCase);
            if(!RunsTitle(Convert.ToString(row["CommandLine"]),package?null:path) || (!package && path==null))continue;
            try {
                using(var p=Process.GetProcessById(Convert.ToInt32(row["ProcessId"]))) {
                    if(p.HasExited || !RuntimeLayout.KnownFile(p.ProcessName+".exe"))continue;
                    list.Add(new GameSession {Id=p.Id,Start=p.StartTime,Executable=Convert.ToString(row["ExecutablePath"]),HasWindow=p.MainWindowHandle!=IntPtr.Zero});
                }
            } catch(ArgumentException) {} catch(InvalidOperationException) {}
        }
        list.Sort((a,b)=>a.Id.CompareTo(b.Id));
        return list;
    }
    public string VersionName(string root) {
        if(String.IsNullOrEmpty(Executable))return "larp";
        string folder=Path.GetDirectoryName(Executable);
        if(String.Equals(folder,root.TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase))return "original build";
        return IceAmd.BuildId(Executable);
    }
    public void Act(bool end) {
        using(var p=Process.GetProcessById(Id)) {
            // Hold a process handle while checking identity so Windows cannot recycle this PID.
            IntPtr handle=p.Handle;
            if(p.HasExited || p.StartTime!=Start || !String.Equals(p.MainModule.FileName,Executable,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("this session has already ended");
            if(end){
                p.Kill();
                if(!p.WaitForExit(8000))throw new TimeoutException("the game has not finished closing yet");
                return;
            }
            var window=p.MainWindowHandle;
            if(window==IntPtr.Zero)throw new InvalidOperationException("this session has no game window");
            if(IsIconic(window))ShowWindowAsync(window,9);
            if(!SetForegroundWindow(window))throw new InvalidOperationException("select the game window on the taskbar");
        }
    }
    public bool RequestClose(int timeoutMs) {
        Process target;
        try{target=Process.GetProcessById(Id);}catch(ArgumentException){return true;}
        using(target){
            try {
                IntPtr handle=target.Handle;
                if(target.HasExited || target.StartTime!=Start)return true;
                if(!String.Equals(target.MainModule.FileName,Executable,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("the game session has changed");
                target.CloseMainWindow();
                return target.WaitForExit(timeoutMs);
            }catch(InvalidOperationException){if(target.HasExited)return true;throw;}
        }
    }
}
