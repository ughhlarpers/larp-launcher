using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;

sealed partial class Launcher {
    readonly CheckBox lockPointer=new CheckBox{Text=PlayerLabels.Get("keep mouse inside game after clicking"),AutoSize=true};
    readonly ComboBox quitKey=List(false),hideKey=List(false);
    readonly Timer pointerTimer=new Timer{Interval=100};
    Process pointerGame;
    Rectangle? clipOwned;
    bool clicked,quitRegistered,hideRegistered,cursorHidden,magnifier;
    const int QuitShortcut=181,HideShortcut=182;
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr window,out RECT rect);
    [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr window,ref Point point);
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr window,int id);
    [DllImport("Magnification.dll")]static extern bool MagInitialize();
    [DllImport("Magnification.dll")]static extern bool MagUninitialize();
    [DllImport("Magnification.dll")]static extern bool MagShowSystemCursor(bool show);
    [StructLayout(LayoutKind.Sequential)]struct RECT{public int Left,Top,Right,Bottom;}
    static void ShortcutChoices(ComboBox box){Choices(box,"off","Ctrl + Alt + H","Ctrl + Alt + Q","Ctrl + Alt + End");}
    void AddPointerControls(){
        Row(PlayerLabels.Get("mouse"),lockPointer);ShortcutChoices(quitKey);ShortcutChoices(hideKey);
        Row(PlayerLabels.Get("ask to close game"),quitKey);Row(PlayerLabels.Get("show or hide cursor"),hideKey);
        var controllerPrompts=Btn("Controller Prompts");controllerPrompts.Name="controllerPrompts";
        controllerPrompts.Click+=delegate{ShowControllerPrompts();};
        Describe(controllerPrompts,"Pick controller artwork or show native keyboard prompts for VODKA 0.5.5.");
        Row("Controller icons",controllerPrompts);
        var keybindings=Btn("Edit keybindings");keybindings.Name="settingsVodkaKeybindings";
        keybindings.Click+=delegate{ShowVodkaKeybindings();};
        Describe(keybindings,"Capture keys or mouse buttons for VODKA 0.5.5 in a separate launcher copy.");
        Row("VODKA keybindings",keybindings);
        Describe(quitKey,"Only active while your game is focused. Opens the launcher to confirm closing.");
        Describe(hideKey,"Only active while your game is focused. Switching windows restores the pointer.");
        quitKey.SelectionChangeCommitted+=delegate{ReleasePointer();};hideKey.SelectionChangeCommitted+=delegate{ReleasePointer();};
        pointerTimer.Tick+=delegate{UpdatePointer();};
        FormClosed+=delegate{ReleasePointer();pointerTimer.Dispose();if(pointerGame!=null)pointerGame.Dispose();};
    }
    void WatchPointer(int pid){
        ReleasePointer();if(pointerGame!=null)pointerGame.Dispose();pointerGame=null;
        try{pointerGame=Process.GetProcessById(pid);pointerTimer.Start();}catch(ArgumentException){}
    }
    void ReleasePointer(){
        if(clipOwned.HasValue && Cursor.Clip==clipOwned.Value)Cursor.Clip=Rectangle.Empty;
        clipOwned=null;clicked=false;
        if(cursorHidden){MagShowSystemCursor(true);cursorHidden=false;}
        if(magnifier){MagUninitialize();magnifier=false;}
        if(quitRegistered)UnregisterHotKey(Handle,QuitShortcut);
        if(hideRegistered)UnregisterHotKey(Handle,HideShortcut);
        quitRegistered=hideRegistered=false;
    }
    void RegisterChoice(ComboBox box,int id,ref bool registered){
        if(registered || box.SelectedIndex<=0)return;
        uint key=box.SelectedIndex==1?'H':box.SelectedIndex==2?'Q':(uint)Keys.End;
        registered=RegisterHotKey(Handle,id,0x4003,key);
        if(!registered){box.SelectedIndex=0;status.Text="shortcut already in use · choose another in settings";}
    }
    void UpdatePointer(){
        if(pointerGame==null || pointerGame.HasExited){ReleasePointer();pointerTimer.Stop();return;}
        pointerGame.Refresh();IntPtr window=pointerGame.MainWindowHandle;
        if(window==IntPtr.Zero || GetForegroundWindow()!=window){ReleasePointer();return;}
        RegisterChoice(quitKey,QuitShortcut,ref quitRegistered);RegisterChoice(hideKey,HideShortcut,ref hideRegistered);
        RECT client;var origin=Point.Empty;
        if(!GetClientRect(window,out client) || !ClientToScreen(window,ref origin))return;
        var area=new Rectangle(origin.X,origin.Y,client.Right,client.Bottom);
        if(area.Width<=0 || area.Height<=0)return;
        if(lockPointer.Checked && !clicked && area.Contains(Cursor.Position) && GetAsyncKeyState(1)<0)clicked=true;
        if(lockPointer.Checked && clicked && clipOwned!=area){Cursor.Clip=area;clipOwned=area;}
        if(!lockPointer.Checked && clipOwned.HasValue){if(Cursor.Clip==clipOwned.Value)Cursor.Clip=Rectangle.Empty;clipOwned=null;clicked=false;}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x0312 && pointerGame!=null && !pointerGame.HasExited && GetForegroundWindow()==pointerGame.MainWindowHandle){
            if(m.WParam.ToInt32()==HideShortcut && hideRegistered){
                if(!magnifier)magnifier=MagInitialize();
                if(magnifier && MagShowSystemCursor(cursorHidden))cursorHidden=!cursorHidden;
                return;
            }
            if(m.WParam.ToInt32()==QuitShortcut && quitRegistered){
                var stop=sessions.Controls.Find("close-"+pointerGame.Id,true);
                ReleasePointer();RestoreWindow();Page(home);
                if(stop.Length==1 && stop[0].Tag is GameSession)CloseGame((GameSession)stop[0].Tag);
                else status.Text="choose close game to finish this session";
                return;
            }
        }
        base.WndProc(ref m);
    }
}
