using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class LauncherWindow : Form {
    readonly ToolTip help=new ToolTip{InitialDelay=450,ReshowDelay=100,AutoPopDelay=16000,ShowAlways=true};
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        if(TopLevel){
            int yes=1,black=0;
            DwmSetWindowAttribute(Handle,20,ref yes,4);
            DwmSetWindowAttribute(Handle,35,ref black,4);
        }
    }
    protected override void OnLoad(EventArgs e){
        base.OnLoad(e);Watch(this);
        if(TopLevel && MinimumSize.IsEmpty){
            var area=Screen.FromControl(this).WorkingArea;
            MinimumSize=new System.Drawing.Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));
        }
    }
    protected override void Dispose(bool disposing){if(disposing&&help!=null)help.Dispose();base.Dispose(disposing);}
    static readonly Dictionary<string,string> Tips=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"play","Start the selected runtime using your launcher settings."},
        {"guided setup","Choose your game folder and review the runtime before downloading it."},
        {"warm up","Start the game to build pipelines ahead of play. New scenes can still need additional pipelines."},
        {"prepare pipelines","Compile previously recorded pipelines with a compatible runtime."},
        {"settings","Choose the game, runtime, graphics and controls."},{"storage","See cache locations, disk usage and cleanup options."},
        {"updates","Check available runtimes or import a package."},{"← back","Return to the previous screen."},
        {"browse…","Choose your own game executable on disk."},{"input bindings","View controller status and edit supported keyboard or mouse bindings."},
        {"advanced settings","Edit runtime overrides that apply when you launch with Play."},
        {"game settings","Edit the title’s saved settings for the next launch."},
        {"share crash logs","Create a ZIP on your PC for review. You decide whether to share it."},
        {"last crash","Open the latest available crash report."},{"crash details","Read the recorded failure and any available recovery options."},
        {"debug saves","Choose a bundled debugging save to import."},{"import saves","Choose a save to import into this title."},
        {"nvidia setup guide","Open instructions for the optional driver profile."},
        {"automatically update runtime","Check for a newer compatible runtime and select the latest installed version."},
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
        {"save source","Save the public GitHub repository from the URL field in your release-source list and check its releases."},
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
        StyleControl(c);
        ApplyHelp(c);
        if(c is ButtonBase)c.TextChanged+=delegate{ApplyHelp(c);};
        c.ControlAdded+=delegate(object sender,ControlEventArgs e){Watch(e.Control);};
        foreach(Control child in c.Controls)Watch(child);
    }
    protected void Describe(Control c,string tip){if(help.GetToolTip(c)!=tip){help.SetToolTip(c,tip);c.AccessibleDescription=tip;}}
    static void StyleControl(Control c){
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
        var surface=System.Drawing.Color.FromArgb(23,24,26);
        var edge=System.Drawing.Color.FromArgb(55,56,59);
        var button=c as Button;
        if(button!=null && !(button is PresetTile)){
            if(button.Parent is FlowLayoutPanel && button.Image==null){
                button.AutoSize=true;button.AutoSizeMode=AutoSizeMode.GrowAndShrink;
                button.MinimumSize=new System.Drawing.Size(0,button.PreferredSize.Height);
            }
            button.FlatStyle=FlatStyle.Flat;
            if(button.Text!="play"){
                if(button.BackColor!=System.Drawing.Color.Black)button.BackColor=surface;
                button.ForeColor=System.Drawing.Color.WhiteSmoke;
                button.FlatAppearance.BorderColor=edge;button.FlatAppearance.BorderSize=1;
                button.FlatAppearance.MouseOverBackColor=System.Drawing.Color.FromArgb(42,43,46);
            }
        }
        if(c is TextBox || c is ComboBox){c.BackColor=surface;c.ForeColor=System.Drawing.Color.WhiteSmoke;}
        if(c is TabPage){c.BackColor=System.Drawing.Color.Black;c.ForeColor=System.Drawing.Color.WhiteSmoke;}
        var tabs=c as TabControl;
        if(tabs!=null){
            tabs.DrawMode=TabDrawMode.OwnerDrawFixed;tabs.ItemSize=new System.Drawing.Size(84,28);tabs.SizeMode=TabSizeMode.Fixed;
            tabs.DrawItem+=delegate(object sender,DrawItemEventArgs e){
                bool active=e.Index==tabs.SelectedIndex;
                using(var brush=new System.Drawing.SolidBrush(active?surface:System.Drawing.Color.Black))e.Graphics.FillRectangle(brush,e.Bounds);
                TextRenderer.DrawText(e.Graphics,tabs.TabPages[e.Index].Text,tabs.Font,e.Bounds,active?System.Drawing.Color.White:System.Drawing.Color.Silver,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
                if(active)e.Graphics.DrawLine(System.Drawing.Pens.Silver,e.Bounds.Left+8,e.Bounds.Bottom-2,e.Bounds.Right-8,e.Bounds.Bottom-2);
            };
        }
        var grid=c as DataGridView;
        if(grid!=null){
            grid.DefaultCellStyle.WrapMode=DataGridViewTriState.True;
            grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;
            grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.EnableHeadersVisualStyles=false;grid.BorderStyle=BorderStyle.None;grid.BackgroundColor=System.Drawing.Color.Black;grid.GridColor=edge;
            grid.ColumnHeadersDefaultCellStyle.BackColor=surface;grid.ColumnHeadersDefaultCellStyle.ForeColor=System.Drawing.Color.Gainsboro;
            grid.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.Single;
            grid.DefaultCellStyle.SelectionBackColor=System.Drawing.Color.FromArgb(66,69,73);grid.DefaultCellStyle.SelectionForeColor=System.Drawing.Color.White;
            grid.AlternatingRowsDefaultCellStyle.BackColor=System.Drawing.Color.FromArgb(23,24,26);
        }
    }    protected void ApplyHelp(Control c){
        string key=c.Text??"",tip=null;
        if(c is ButtonBase){
            if(key=="guided setup" && Object.Equals(c.Tag,true))tip="Ready to launch: the selected game executable, runtime, Direct3D library and shaders were found. Click to review setup.";
            else if(c is PresetTile)tip=key+Environment.NewLine+"Left-click to launch. Right-click to rename, edit settings or choose a build.";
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
