using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class LauncherWindow : Form {
    Control titleSurface;
    Button maximizeCaption;
    bool HasCustomCaption {get{return TopLevel && FormBorderStyle!=FormBorderStyle.None;}}
    bool CanSizeWindow {get{return FormBorderStyle==FormBorderStyle.Sizable || FormBorderStyle==FormBorderStyle.SizableToolWindow;}}
    [StructLayout(LayoutKind.Sequential)] struct WindowPoint {public int X,Y;}
    [StructLayout(LayoutKind.Sequential)] struct WindowRect {public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)] struct Limits {public WindowPoint Reserved,MaxSize,MaxPosition,MinTrackSize,MaxTrackSize;}
    [StructLayout(LayoutKind.Sequential)] struct MonitorWork {public int Size;public WindowRect Monitor,Work;public int Flags;}
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorWork info);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
    int frameDpi=96;
    int WindowScale(int pixels){return Math.Max(1,(int)Math.Round(pixels*frameDpi/96.0));}
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    internal static void EnableWindowScaling(){try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}}
    internal float DisplayScale {get{return frameDpi/96f;}}
    internal void AttachCaptionSurface(Control header){titleSurface=header;}
    internal FlowLayoutPanel CaptionActions(){
        var group=new FlowLayoutPanel{AutoSize=true,Anchor=AnchorStyles.Right,WrapContents=false,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=System.Drawing.Color.Transparent};
        if(MinimizeBox)group.Controls.Add(WindowCommand("Minimize","minimize",delegate{WindowState=FormWindowState.Minimized;}));
        if(MaximizeBox){maximizeCaption=WindowCommand("Maximize","maximize",ToggleWindowSize);group.Controls.Add(maximizeCaption);}
        if(ControlBox)group.Controls.Add(WindowCommand("Close","close",Close));
        group.Name="windowCommands";return group;
    }
    void ToggleWindowSize(){if(MaximizeBox)WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;}
    Button WindowCommand(string title,string symbol,Action click){
        var b=new ChromeButton(symbol){AccessibleName=title,AccessibleRole=AccessibleRole.PushButton,TabStop=true,Margin=Padding.Empty,Size=new System.Drawing.Size(39,30)};
        b.Click+=delegate{click();};Describe(b,title);return b;
    }
    void SyncMaximizeCaption(){
        if(maximizeCaption==null)return;
        var current=WindowState==FormWindowState.Maximized?"Restore":"Maximize";
        if(maximizeCaption.AccessibleName!=current){maximizeCaption.AccessibleName=current;Describe(maximizeCaption,current);maximizeCaption.Invalidate();}
    }
    void InstallDialogHeader(){
        if(!HasCustomCaption || titleSurface!=null)return;
        var header=new TableLayoutPanel{Dock=DockStyle.Top,Height=WindowScale(38),Margin=Padding.Empty,BackColor=System.Drawing.Color.FromArgb(20,20,20),ColumnCount=2};
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var title=new Label{Text=Text,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(15,0,0,0),ForeColor=System.Drawing.Color.WhiteSmoke};
        header.Controls.Add(title,0,0);header.Controls.Add(CaptionActions(),1,0);
        header.Name="dialogTitle";AttachCaptionSurface(header);Controls.Add(header);header.SendToBack();
    }
    int CaptionHit(System.Drawing.Point screen){
        if(!HasCustomCaption || !IsHandleCreated)return 1;
        var p=PointToClient(screen);int border=WindowState==FormWindowState.Normal && CanSizeWindow?WindowScale(6):0;
        if(border!=0){
            bool left=p.X<border,right=p.X>=ClientSize.Width-border,top=p.Y<border,bottom=p.Y>=ClientSize.Height-border;
            if(top)return left?13:right?14:12;
            if(bottom)return left?16:right?17:15;
            if(left)return 10;if(right)return 11;
        }
        if(titleSurface==null || !titleSurface.IsHandleCreated || !titleSurface.RectangleToScreen(titleSurface.ClientRectangle).Contains(screen))return 1;
        Control deepest=titleSurface;
        while(true){
            var child=deepest.GetChildAtPoint(deepest.PointToClient(screen),GetChildAtPointSkip.Invisible);
            if(child==null)break;deepest=child;
        }
        if(maximizeCaption!=null && deepest==maximizeCaption)return 9;
        return deepest is ButtonBase?1:2;
    }
    static System.Drawing.Point ScreenPoint(IntPtr value){long xy=value.ToInt64();return new System.Drawing.Point((short)xy,(short)(xy>>16));}
    // Child HWNDs covering the client area must pass frame hits to Windows for native resize, drag and Snap.
    sealed class CaptionRelay : NativeWindow {
        readonly LauncherWindow owner;
        internal CaptionRelay(LauncherWindow window,Control child){
            owner=window;child.HandleCreated+=delegate{AssignHandle(child.Handle);};
            child.HandleDestroyed+=delegate{ReleaseHandle();};if(child.IsHandleCreated)AssignHandle(child.Handle);
        }
        protected override void WndProc(ref Message msg){
            if(msg.Msg==0x84 && owner.CaptionHit(ScreenPoint(msg.LParam))!=1){msg.Result=new IntPtr(-1);return;}
            base.WndProc(ref msg);
        }
    }
    protected override void WndProc(ref Message msg){
        if(msg.Msg==0x02e0)frameDpi=(int)(msg.WParam.ToInt64() & 65535);
        if(HasCustomCaption){
            if(msg.Msg==0x83){msg.Result=IntPtr.Zero;return;} // Keep window commands/styles, draw the complete frame in the client.
            if(msg.Msg==0x84){int hit=CaptionHit(ScreenPoint(msg.LParam));if(hit!=1){msg.Result=(IntPtr)hit;return;}msg.Result=(IntPtr)1;return;}
            if(msg.Msg==0xa2 && (int)msg.WParam==9){ToggleWindowSize();msg.Result=IntPtr.Zero;return;}
            if(msg.Msg==0x24 && IsHandleCreated){
                base.WndProc(ref msg);var mon=new MonitorWork{Size=Marshal.SizeOf(typeof(MonitorWork))};
                if(GetMonitorInfo(MonitorFromWindow(Handle,2),ref mon)){
                    var bounds=(Limits)Marshal.PtrToStructure(msg.LParam,typeof(Limits));
                    bounds.MaxPosition.X=mon.Work.Left-mon.Monitor.Left;bounds.MaxPosition.Y=mon.Work.Top-mon.Monitor.Top;
                    bounds.MaxSize.X=mon.Work.Right-mon.Work.Left;bounds.MaxSize.Y=mon.Work.Bottom-mon.Work.Top;
                    Marshal.StructureToPtr(bounds,msg.LParam,false);
                }return;
            }
        }
        base.WndProc(ref msg);
    }
    sealed class ChromeButton:Button {
        readonly string symbol;
        internal ChromeButton(string value){symbol=value;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;BackColor=System.Drawing.Color.FromArgb(20,20,20);Name="window"+value;}
        protected override void OnPaint(PaintEventArgs e){
            var r=ClientRectangle;bool hover=Enabled && r.Contains(PointToClient(Cursor.Position));var bg=hover?(symbol=="close"?System.Drawing.Color.FromArgb(154,40,40):System.Drawing.Color.FromArgb(56,56,56)):BackColor;
            e.Graphics.Clear(bg);float s=e.Graphics.DpiX/96f,x=r.Width/2f,y=r.Height/2f,a=4.5f*s;
            using(var pen=new System.Drawing.Pen(System.Drawing.Color.Gainsboro,Math.Max(1,s))){
                if(symbol=="minimize")e.Graphics.DrawLine(pen,x-a,y,x+a,y);
                else if(symbol=="close"){e.Graphics.DrawLine(pen,x-a,y-a,x+a,y+a);e.Graphics.DrawLine(pen,x-a,y+a,x+a,y-a);}
                else if(AccessibleName=="Restore"){e.Graphics.DrawRectangle(pen,x-a+2*s,y-a,2*a-2*s,2*a-2*s);using(var fill=new System.Drawing.SolidBrush(bg))e.Graphics.FillRectangle(fill,x-a,y-a+2*s,2*a-2*s,2*a-2*s);e.Graphics.DrawRectangle(pen,x-a,y-a+2*s,2*a-2*s,2*a-2*s);}
                else e.Graphics.DrawRectangle(pen,x-a,y-a,2*a,2*a);
            }
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,System.Drawing.Rectangle.Inflate(r,-2,-2));
        }
    }

    static readonly System.Drawing.Icon Badge=new System.Drawing.Icon(typeof(LauncherWindow),"larp.ico");
    public LauncherWindow(){Icon=Badge;}
    readonly ToolTip help=new ToolTip{InitialDelay=450,ReshowDelay=100,AutoPopDelay=16000,ShowAlways=true};
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);using(var g=CreateGraphics())frameDpi=(int)Math.Round(g.DpiX);
        if(TopLevel){
            int yes=1,black=0,rounded=2;
            DwmSetWindowAttribute(Handle,33,ref rounded,4);
            DwmSetWindowAttribute(Handle,20,ref yes,4);
            DwmSetWindowAttribute(Handle,35,ref black,4);
        }
    }
    // Present the parent and its transparent child windows as one composed frame.
    protected override CreateParams CreateParams {
        get {
            var cp=base.CreateParams;
            if(TopLevel)cp.ExStyle|=0x02000000; // WS_EX_COMPOSITED
            return cp;
        }
    }
    protected void ChangeView(Action change){
        SuspendLayout();
        try{change();}
        finally{ResumeLayout(true);Invalidate(true);}
    }
    System.Drawing.Bitmap menuBackground;
    System.Drawing.Bitmap artworkSource;
    ArtworkChoice homeArt;
    int loadedArtwork;
    int renderedArtTop;
    protected virtual int ArtworkTop {get{return 0;}}
    string artworkScreen;
    internal void SelectArtwork(string screen){
        artworkScreen=screen;
        FitArtwork();
    }
    internal void ReloadArtwork(){
        homeArt=null;loadedArtwork=0;FitArtwork();
    }
    void FitArtwork(){
        if(!String.Equals(artworkScreen,"home",StringComparison.OrdinalIgnoreCase)){
            BackgroundImage=null;
            if(menuBackground!=null){menuBackground.Dispose();menuBackground=null;}
            if(artworkSource!=null){artworkSource.Dispose();artworkSource=null;}
            loadedArtwork=0;
            return;
        }
        if(homeArt==null)homeArt=HomeArtwork.Load(AppDomain.CurrentDomain.BaseDirectory);
        int number=homeArt.Scene;
        if(!IsHandleCreated || IsDisposed || Disposing || ClientSize.Width<=0 || ClientSize.Height<=0 ||
            (menuBackground!=null && menuBackground.Size==ClientSize && number==loadedArtwork && renderedArtTop==ArtworkTop))return;
        var previous=menuBackground;
        if(number!=loadedArtwork){
            System.Drawing.Bitmap next;
            try{next=homeArt.Image();}
            catch(Exception ex){
                if(!(ex is ArgumentException) && !(ex is FormatException) && !(ex is System.Runtime.InteropServices.ExternalException) && !(ex is OutOfMemoryException))throw;
                homeArt=new ArtworkChoice();number=homeArt.Scene;next=homeArt.Image();
            }
            if(artworkSource!=null)artworkSource.Dispose();
            artworkSource=next;
            loadedArtwork=number;
        }
        renderedArtTop=ArtworkTop;
        menuBackground=HomeArtwork.Banner(ClientSize,renderedArtTop,artworkSource,homeArt);
        BackgroundImageLayout=ImageLayout.None;BackgroundImage=menuBackground;
        if(previous!=null)previous.Dispose();
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);SyncMaximizeCaption();FitArtwork();}
    protected override void OnLoad(EventArgs e){
        InstallDialogHeader();DoubleBuffered=true;FitArtwork();
        base.OnLoad(e);Watch(this);
        if(TopLevel && MinimumSize.IsEmpty){
            var area=Screen.FromControl(this).WorkingArea;
            MinimumSize=new System.Drawing.Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));
        }
    }
    protected override void Dispose(bool disposing){if(disposing){if(help!=null)help.Dispose();if(artworkSource!=null){artworkSource.Dispose();artworkSource=null;}if(menuBackground!=null){BackgroundImage=null;menuBackground.Dispose();menuBackground=null;}}base.Dispose(disposing);}
    static readonly Dictionary<string,string> Tips=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"play","Start the selected runtime using your launcher settings."},
        {"guided setup","Choose your game folder and review the runtime before downloading it."},
        {"warm up","Start the game to build pipelines ahead of play. New scenes can still need additional pipelines."},
        {"prepare pipelines","Compile previously recorded pipelines with a compatible runtime."},
        {"home","Choose a preset, start playing or close a running game."},
        {"library","Find builds and manage mods for each installed build."},
        {"settings","Change Home artwork, manage Discord activity or revisit game setup."},
        {"quick tour","Walk through Home, Library and Settings. You can skip at any time."},
        {"edit preset","Change the name, build, mods and launch options for this preset."},
        {"edit presets","Choose which of your three presets to edit."},
        {"change artwork","Pick a built-in scene or crop your own screenshot for Home."},
        {"manage activity","Preview Discord activity and choose what to share."},
        {"storage","See cache locations, disk usage and cleanup options."},
        {"updates","Check available runtimes or import a package."},{"← back","Return to the previous screen."},
        {"browse…","Choose your own game executable on disk."},{"input bindings","View controller status and edit supported keyboard or mouse bindings."},
        {"advanced settings","Edit runtime overrides that apply when you launch with Play."},
        {"game settings","Edit the title’s saved settings for the next launch."},
        {"share crash logs","Create a ZIP on your PC for review. You decide whether to share it."},
        {"last crash","Open the latest available crash report."},{"crash details","Read the recorded failure and any available recovery options."},
        {"debug saves","Download and use one debug checkpoint."},{"import saves","Choose a save to import into this title."},
        {"nvidia setup guide","Open instructions for the optional driver profile."},
        {"automatically update runtime","Allow automatic upgrades of the selected runtime within its build family and GPU channel after gameplay testing. Publisher update notices also work with this off."},
        {"check releases","Fetch the available releases for this source and GPU channel."},
        {"install","Download the selected runtime, verify its checksum and install it beside the launcher."},
        {"release notes","Open the selected runtime’s release notes in your browser."},
        {"import zip","Choose a local runtime or source ZIP. Source builds ask before running build scripts."},
        {"import url","Fetch the package or repository at the entered address."},
        {"install prewarm + mouse runtime","Download the separate runtime with offline pipeline preparation and mouse bindings."},
        {"end session","Stop the running session. Unsaved game progress may be lost."},{"show","Bring the running game window forward."},
        {"play existing series x","Start the existing package using its Series X command and settings."},
        {"choose game folder","Select the folder containing game_scarlett_master.exe."},
        {"check setup","Look up the matching runtime and show the download details for review."},
        {"finish setup","Use the displayed runtime, downloading and verifying it if needed, and save the launcher configuration."},
        {"optional tools and driver setup","Review optional system installs and NVIDIA driver changes."},
        {"create desktop shortcut","Add LARP Launcher to your Windows desktop. The shortcut opens this copy of the launcher."},
        {"save source","Add this repository to your build sources and check its published releases."},
        {"remove source","Remove this saved repository from the list. Its installed runtimes remain available."},
        {"nvidia profile inspector","Install NVIDIA Profile Inspector using Windows Package Manager after confirmation."},
        {"open cnf profile in inspector","Import the cnf driver setting for both executable names. It affects matching copies across installations."},
        {"profile instructions and undo","Read how to back up an existing profile and undo a driver change."},
        {"windows graphics preferences","Open Windows Settings to choose a GPU for an executable."},
        {"rustup","Install the Rust toolchain manager for building from source. Prebuilt runtimes can skip it."},
        {"visual studio 2022 c++ build tools","Install the C++ build workload and recommended components for source builds."},
        {"source build instructions","Open the local guide to compilers, the Windows SDK and source builds."},
        {"reset","Clear this slot’s choices in the editor. Click Save to keep the reset."},
        {"save & launch","Save this slot and start the game using its choices."},{"cancel","Close the editor and discard uncommitted edits."},
        {"assign key","Capture a new key for the selected binding."},{"save bindings","Write the edited controls for the next launch."},
        {"previous","Show the previous page."},{"next","Show the next page."},{"show log","Select the original log in File Explorer."},
        {"open folder","Open the selected storage location in File Explorer."},
        {"clear caches","After confirmation, delete the pipeline and shader caches so they can be rebuilt."},
        {"clear + warm up","After confirmation, clear the pipeline and shader caches and start a fresh warm-up."},
        {"reset both resolution settings","Reset the launcher and saved game resolution choices."},
        {"game executable","Path to your own installed game executable."},{"installed release","Choose which installed runtime Play will use."},
        {"resolution","Choose the launch resolution. The game setting lets the title decide."},
        {"display mode","Choose windowed, borderless or fullscreen output."},{"controls","Choose automatic, keyboard and mouse, or controller input."},
        {"console","Choose which console model the game sees."},{"release source","Choose the service used to check for releases."},
        {"update channel","Choose the Windows runtime for your graphics card."},{"release","Choose the runtime version to install."},
        {"source url","Enter a trusted repository or package address to import."},{"game folder","The folder containing your own game executable."},
        {"graphics card","Choose the GPU family used to find a compatible Windows runtime."},{"name","Give this preset a name to show on the home screen."},
        {"display","Choose the display mode for this preset only."}
    };
    void Watch(Control c){
        if(c!=this && c is Form)return;
        if(c!=this && TopLevel)new CaptionRelay(this,c);
        StyleControl(c);
        ApplyHelp(c);
        if(c is ButtonBase)c.TextChanged+=delegate{ApplyHelp(c);};
        c.ControlAdded+=delegate(object sender,ControlEventArgs e){Watch(e.Control);};
        foreach(Control child in c.Controls)Watch(child);
    }
    protected void Describe(Control c,string tip){if(help.GetToolTip(c)!=tip){help.SetToolTip(c,tip);c.AccessibleDescription=tip;}}
    static void StyleControl(Control c){
        if(c is ChromeButton)return;
        var label=c as Label;
        if(label!=null && (label.Dock==DockStyle.Top || label.Dock==DockStyle.Bottom) && !label.AutoSize){
            Action fit=()=>{
                if(label.Width<=label.Padding.Horizontal)return;
                int height=TextRenderer.MeasureText(label.Text,label.Font,
                    new System.Drawing.Size(label.Width-label.Padding.Horizontal,int.MaxValue),
                    TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl|TextFormatFlags.NoPrefix).Height+label.Padding.Vertical+4;
                if(label.Height!=height)label.Height=height;
            };
            label.SizeChanged+=delegate{fit();};label.TextChanged+=delegate{fit();};fit();
        }
        var surface=LauncherStyle.Surface;
        if(c is Form)c.BackColor=LauncherStyle.Canvas;
        if(c is Panel && !(c is GlassPanel)){
            if(c is TabPage)((TabPage)c).UseVisualStyleBackColor=false;
            c.BackColor=System.Drawing.Color.Transparent;
        }
        if(c is CheckBox || c is RadioButton)c.ForeColor=LauncherStyle.Text;
        if(label!=null && (label.ForeColor==System.Drawing.Color.Silver || label.ForeColor==System.Drawing.Color.Gainsboro))
            label.ForeColor=LauncherStyle.Muted;
        var edge=LauncherStyle.Edge;
        var button=c as Button;
        if(button!=null){
            if(button.Parent is FlowLayoutPanel && button.Image==null && button.MinimumSize.IsEmpty){
                button.AutoSize=true;button.AutoSizeMode=AutoSizeMode.GrowAndShrink;
                button.MinimumSize=new System.Drawing.Size(0,button.PreferredSize.Height);
            }
            button.FlatStyle=FlatStyle.Flat;
            if(button.Name=="primaryLaunch"){
                button.BackColor=LauncherStyle.Field;
                button.ForeColor=LauncherStyle.Text;
                button.FlatAppearance.BorderColor=LauncherStyle.Accent;
                button.FlatAppearance.BorderSize=0;
                button.FlatAppearance.MouseOverBackColor=LauncherStyle.Hover;
                button.FlatAppearance.MouseDownBackColor=LauncherStyle.Canvas;
            }else{
                button.BackColor=LauncherStyle.Field;
                button.ForeColor=LauncherStyle.Text;
                if(button.FlatAppearance.BorderColor!=LauncherStyle.Accent)button.FlatAppearance.BorderColor=edge;
                button.FlatAppearance.BorderSize=0;
                button.FlatAppearance.MouseOverBackColor=LauncherStyle.Hover;
            }
        }
        if(c is TextBoxBase || c is ComboBox || c is NumericUpDown || c is ListView){c.BackColor=LauncherStyle.Field;c.ForeColor=LauncherStyle.Text;}
        if(c is TabPage)c.ForeColor=LauncherStyle.Text;
        var tabs=c as TabControl;
        if(tabs!=null){
            tabs.DrawMode=TabDrawMode.OwnerDrawFixed;tabs.ItemSize=new System.Drawing.Size(84,28);tabs.SizeMode=TabSizeMode.Fixed;
            tabs.DrawItem+=delegate(object sender,DrawItemEventArgs e){
                bool active=e.Index==tabs.SelectedIndex;
                using(var brush=new System.Drawing.SolidBrush(active?surface:LauncherStyle.Canvas))e.Graphics.FillRectangle(brush,e.Bounds);
                TextRenderer.DrawText(e.Graphics,tabs.TabPages[e.Index].Text,tabs.Font,e.Bounds,active?System.Drawing.Color.White:System.Drawing.Color.Silver,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
                if(active)using(var pen=new System.Drawing.Pen(LauncherStyle.Accent,2))e.Graphics.DrawLine(pen,e.Bounds.Left+8,e.Bounds.Bottom-2,e.Bounds.Right-8,e.Bounds.Bottom-2);
            };
        }
        var grid=c as DataGridView;
        if(grid!=null){
            grid.CellPainting+=delegate(object sender,DataGridViewCellPaintingEventArgs e){
                if(e.RowIndex<0 || e.ColumnIndex<0 || !(grid[e.ColumnIndex,e.RowIndex] is DataGridViewComboBoxCell))return;
                if(grid.IsCurrentCellInEditMode && grid.CurrentCellAddress==new System.Drawing.Point(e.ColumnIndex,e.RowIndex))return;
                e.PaintBackground(e.ClipBounds,true);
                bool selected=(e.State & DataGridViewElementStates.Selected)!=0;
                var bounds=e.CellBounds;
                var textBounds=new System.Drawing.Rectangle(bounds.X+7,bounds.Y,Math.Max(1,bounds.Width-28),bounds.Height);
                var ink=selected?e.CellStyle.SelectionForeColor:e.CellStyle.ForeColor;
                TextRenderer.DrawText(e.Graphics,Convert.ToString(e.FormattedValue),e.CellStyle.Font,textBounds,ink,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
                int x=bounds.Right-13,y=bounds.Top+bounds.Height/2;
                using(var pen=new System.Drawing.Pen(ink,1.5f))e.Graphics.DrawLines(pen,new[]{new System.Drawing.Point(x-3,y-2),new System.Drawing.Point(x,y+1),new System.Drawing.Point(x+3,y-2)});
                e.Paint(e.ClipBounds,DataGridViewPaintParts.Border|DataGridViewPaintParts.Focus|DataGridViewPaintParts.ErrorIcon);
                e.Handled=true;
            };
            grid.DefaultCellStyle.WrapMode=DataGridViewTriState.True;
            grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;
            grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.EnableHeadersVisualStyles=false;grid.BorderStyle=BorderStyle.None;grid.BackgroundColor=LauncherStyle.Canvas;grid.GridColor=edge;
            grid.ColumnHeadersDefaultCellStyle.BackColor=surface;grid.ColumnHeadersDefaultCellStyle.ForeColor=System.Drawing.Color.Gainsboro;
            grid.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.Single;
            grid.DefaultCellStyle.BackColor=LauncherStyle.Field;grid.DefaultCellStyle.ForeColor=LauncherStyle.Text;
            grid.DefaultCellStyle.SelectionBackColor=LauncherStyle.Accent;grid.DefaultCellStyle.SelectionForeColor=LauncherStyle.Ink;
            grid.AlternatingRowsDefaultCellStyle.BackColor=surface;
        }
    }    protected void ApplyHelp(Control c){
        string key=c.Text??"",tip=null;
        if(c is ButtonBase){
            if(key=="guided setup" && Object.Equals(c.Tag,true))tip="Ready to launch: the selected game executable, runtime, Direct3D library and shaders were found. Click to review setup.";
            else if(key.StartsWith("launcher v")||key.StartsWith("launcher update"))tip="Open the latest launcher release in your browser.";
            else if(key=="save")tip=Text.StartsWith("edit preset")?"Save only this preset. The game stays closed.":"Write these edits for future launches.";
            else if(key.StartsWith("use "))tip="Apply the suggested resolution for the next launch.";
            else Tips.TryGetValue(key,out tip);
        }else if(c is ComboBox || c is TextBox){
            var table=c.Parent as TableLayoutPanel;
            if(table!=null){var label=table.GetControlFromPosition(0,table.GetRow(c)) as Label;if(label!=null)key=label.Text;}
            else if(Text=="guided setup")key=c is ComboBox?"graphics card":"game folder";
            Tips.TryGetValue(key,out tip);
            if(c is ComboBox && key=="runtime build")tip="Follow the launcher’s selected build, or pin this preset to an installed runtime.";
            else if(c is ComboBox && Text.StartsWith("edit preset"))tip="Choose "+key+" for this slot only. Recommended leaves it to the game and runtime.";
        }else if(c is DataGridView){
            tip=Text=="input bindings"?"Select a binding to edit it. Save bindings applies it on the next launch.":
                Text=="advanced settings"?"Enter an override value, or leave it blank for the runtime default.":"Choose a saved value and click Save to apply it on the next launch.";
        }
        if(tip!=null && help.GetToolTip(c)!=tip){help.SetToolTip(c,tip);c.AccessibleDescription=tip;}
    }
}
