using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Management;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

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
    const uint QueryLimitedInformation=0x1000, Synchronize=0x100000, Terminate=0x0001;
    const uint WaitObject=0, WaitTimeout=258;
    [DllImport("kernel32",SetLastError=true)]
    static extern SafeProcessHandle OpenProcess(uint access,bool inherit,int id);
    [DllImport("kernel32",SetLastError=true)]
    static extern bool GetProcessTimes(SafeProcessHandle process,out long creation,out long exit,out long kernel,out long user);
    [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool QueryFullProcessImageName(SafeProcessHandle process,uint flags,StringBuilder path,ref int length);
    [DllImport("kernel32",SetLastError=true)]
    static extern uint WaitForSingleObject(SafeProcessHandle process,uint milliseconds);
    [DllImport("kernel32",SetLastError=true)]
    static extern bool TerminateProcess(SafeProcessHandle process,uint code);
    delegate bool WindowCallback(IntPtr window,IntPtr data);
    [DllImport("user32")] static extern bool EnumWindows(WindowCallback callback,IntPtr data);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window,out int processId);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] static extern bool IsWindowEnabled(IntPtr window);
    [DllImport("user32")] static extern IntPtr GetWindow(IntPtr window,uint command);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool PostMessage(IntPtr window,uint message,IntPtr wParam,IntPtr lParam);

    // A crashed engine can have an exit code while it still holds GPU resources.
    // Only a signaled process handle means Windows has finished terminating it.
    static bool Exited(SafeProcessHandle process,uint milliseconds) {
        uint result=WaitForSingleObject(process,milliseconds);
        if(result==WaitObject)return true;
        if(result==WaitTimeout)return false;
        throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    static SafeProcessHandle Open(int id,bool allowTerminate) {
        var process=OpenProcess(QueryLimitedInformation|Synchronize|(allowTerminate?Terminate:0),false,id);
        if(!process.IsInvalid)return process;
        int error=Marshal.GetLastWin32Error();
        process.Dispose();
        if(error==87)return null; // ERROR_INVALID_PARAMETER: PID no longer exists.
        if(error==5)throw new Win32Exception(error,"Windows denied access to runtime process "+id+". Close it before trying again.");
        throw new Win32Exception(error);
    }
    static bool ReadIdentity(SafeProcessHandle process,out DateTime start,out string image) {
        start=default(DateTime);
        image=null;
        if(process==null || Exited(process,0))return false;
        try {
            long created,exit,kernel,user;
            if(!GetProcessTimes(process,out created,out exit,out kernel,out user))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            var path=new StringBuilder(32768);
            int length=path.Capacity;
            if(!QueryFullProcessImageName(process,0,path,ref length))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            start=DateTime.FromFileTime(created);
            image=path.ToString();
            return true;
        } catch(Win32Exception){
            if(Exited(process,0))return false;
            throw;
        }
    }
    // Called for a candidate whose process name matches a known engine. On permission
    // failure, protect the files it may still be using until it exits.
    internal static bool IsEngineRunning(int id) {
        try {
            using(var process=Open(id,false)){
                DateTime start;
                string image;
                return ReadIdentity(process,out start,out image) && RuntimeLayout.KnownFile(Path.GetFileName(image));
            }
        } catch(Win32Exception ex){
            if(ex.NativeErrorCode==5)return true;
            throw;
        }
    }
    static bool BelongsTo(IntPtr window,int id) {
        int owner;
        return GetWindowThreadProcessId(window,out owner)!=0 && owner==id;
    }
    internal static IntPtr MainWindow(int id) {
        IntPtr result=IntPtr.Zero;
        EnumWindows(delegate(IntPtr window,IntPtr data) {
            if(!BelongsTo(window,id) || !IsWindowVisible(window) || GetWindow(window,4)!=IntPtr.Zero)return true; // GW_OWNER
            result=window;
            return false;
        },IntPtr.Zero);
        return result;
    }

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
        using(var query=new ManagementObjectSearcher("select ProcessId, CreationDate, CommandLine, ExecutablePath from Win32_Process where "+String.Join(" OR ",RuntimeLayout.EngineNames.Select(name=>"Name='"+name+"'"))))
        using(var rows=query.Get()) foreach(ManagementObject row in rows) {
            string executable=Convert.ToString(row["ExecutablePath"]);
            bool package=packageExe!=null && String.Equals(packageExe,executable,StringComparison.OrdinalIgnoreCase);
            if(!RunsTitle(Convert.ToString(row["CommandLine"]),package?null:path) || (!package && path==null))continue;
            int id=Convert.ToInt32(row["ProcessId"]);
            using(var process=Open(id,false)){
                DateTime start;
                string image;
                if(!ReadIdentity(process,out start,out image))continue;
                // WMI reports creation to the microsecond. Match its command line to this handle.
                DateTime rowStart=ManagementDateTimeConverter.ToDateTime((string)row["CreationDate"]);
                if(start.Ticks/10!=rowStart.Ticks/10)continue;
                if(!RuntimeLayout.KnownFile(Path.GetFileName(image)) ||
                    (executable.Length!=0 && !String.Equals(image,executable,StringComparison.OrdinalIgnoreCase)))continue;
                list.Add(new GameSession {Id=id,Start=start,Executable=image,HasWindow=MainWindow(id)!=IntPtr.Zero});
            }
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
        using(var process=Open(Id,end)) {
            DateTime start;
            string image;
            if(!ReadIdentity(process,out start,out image)){
                if(end)return;
                throw new InvalidOperationException("this session has already ended");
            }
            if(start!=Start || !String.Equals(image,Executable,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("this session has already ended");
            if(end){
                if(!TerminateProcess(process,1)){
                    int error=Marshal.GetLastWin32Error();
                    if(!Exited(process,0))throw new Win32Exception(error);
                }
                if(!Exited(process,8000))throw new TimeoutException("the game has not finished closing yet");
                return;
            }
            var window=MainWindow(Id);
            if(window==IntPtr.Zero || !BelongsTo(window,Id))throw new InvalidOperationException("this session has no game window");
            if(IsIconic(window))ShowWindowAsync(window,9);
            if(!SetForegroundWindow(window))throw new InvalidOperationException("select the game window on the taskbar");
        }
    }
    public bool RequestClose(int timeoutMs) {
        if(timeoutMs< -1)throw new ArgumentOutOfRangeException("timeoutMs");
        using(var process=Open(Id,false)){
            DateTime start;
            string image;
            if(!ReadIdentity(process,out start,out image) || start!=Start)return true;
            if(!String.Equals(image,Executable,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("the game session has changed");
            IntPtr window=MainWindow(Id);
            if(window!=IntPtr.Zero && IsWindowEnabled(window) && BelongsTo(window,Id))
                PostMessage(window,0x0010,IntPtr.Zero,IntPtr.Zero); // WM_CLOSE lets the runtime handle a normal exit.
            return Exited(process,unchecked((uint)timeoutMs));
        }
    }
}
