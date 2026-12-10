using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class InputBindings {
    static string ForkBindings(string root,string build){
        return Path.Combine(root,"profile","bindings",build,"controls.ini");
    }
    internal static void ApplyForkBindings(string root,string build,System.Diagnostics.ProcessStartInfo info){
        if(!build.EndsWith("-dilih",StringComparison.OrdinalIgnoreCase))return;
        string configured=info.EnvironmentVariables["LARP_CONTROLS_INI"];
        string shared=Path.Combine(root,"profile","controls.ini");
        if(!String.IsNullOrEmpty(configured) && !String.Equals(configured,shared,StringComparison.OrdinalIgnoreCase))return;
        string own=ForkBindings(root,build);
        if(File.Exists(own))info.EnvironmentVariables["LARP_CONTROLS_INI"]=own;
        else if(File.Exists(Path.Combine(root,build,"controls.ini")))info.EnvironmentVariables["LARP_CONTROLS_INI"]=Path.Combine(root,build,"controls.ini");
        else info.EnvironmentVariables.Remove("LARP_CONTROLS_INI");
    }
    internal static async System.Threading.Tasks.Task<bool> EditForkBindings(Launcher owner,string root,string build,string configured,string game){
        var info=new System.Diagnostics.ProcessStartInfo();
        if(!String.IsNullOrEmpty(configured))info.EnvironmentVariables["LARP_CONTROLS_INI"]=configured;
        ApplyForkBindings(root,build,info);
        string source=info.EnvironmentVariables["LARP_CONTROLS_INI"];
        if(!String.IsNullOrWhiteSpace(source))source=Storage.Resolve(source,String.IsNullOrEmpty(game)?root:Path.GetDirectoryName(Path.GetFullPath(game)));
        string target=ForkBindings(root,build);
        if(!String.IsNullOrEmpty(source) && !String.Equals(source,Path.Combine(root,build,"controls.ini"),StringComparison.OrdinalIgnoreCase))target=source;
        bool existed=File.Exists(target);
        string readPath=existed?target:source;
        string original="# DILIH controls. Missing bindings use the runtime defaults."+Environment.NewLine;
        Encoding encoding=new UTF8Encoding(false);
        if(!String.IsNullOrEmpty(readPath) && File.Exists(readPath)){
            if(new FileInfo(readPath).Length>1024*1024)throw new IOException("This controls file is too large to edit as a keybindings file.");
            using(var reader=new StreamReader(readPath,encoding,true)){original=reader.ReadToEnd();encoding=reader.CurrentEncoding;}
        }
        using(var sheet=new LauncherWindow{Text="DILIH input bindings",Font=owner.Font}){
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(12),ColumnCount=1,RowCount=3};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var help=new Label{Text="Edit this build's controls.ini. Changes apply the next time you play.",AutoSize=true,Padding=new Padding(0,0,0,6)};
            var editor=new TextBox{AccessibleName="DILIH controls.ini",Multiline=true,WordWrap=false,ScrollBars=ScrollBars.Both,Dock=DockStyle.Fill,AcceptsReturn=true,
                BackColor=Color.FromArgb(26,26,26),ForeColor=Color.WhiteSmoke,Text=original,MaxLength=1024*1024};
            var buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};
            var save=new LauncherButton{Text="save bindings",AutoSize=true};var cancel=new LauncherButton{Text="cancel",AutoSize=true};
            buttons.Controls.AddRange(new Control[]{save,cancel});
            layout.Controls.Add(help,0,0);layout.Controls.Add(editor,0,1);layout.Controls.Add(buttons,0,2);sheet.Controls.Add(layout);
            bool saved=false;
            cancel.Click+=delegate{sheet.Close();};
            save.Click+=delegate{
                try{
                    if(editor.Text!=original){
                        if(File.Exists(target)!=existed || (readPath!=null && File.Exists(readPath) && File.ReadAllText(readPath)!=original))
                            throw new IOException("The controls file changed while you were editing it. Reopen bindings and try again.");
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
                        try{File.WriteAllText(temp,editor.Text,encoding);if(existed)File.Replace(temp,target,null);else File.Move(temp,target);}
                        finally{if(File.Exists(temp))File.Delete(temp);}
                        saved=true;
                    }
                    sheet.DialogResult=DialogResult.OK;sheet.Close();
                }catch(Exception ex){MessageBox.Show(sheet,ex.Message,"DILIH input bindings");}
            };
            await owner.Inline(sheet);return saved;
        }
    }
    // Aliases appear in the same priority order as the runtime's controls.ini parser.
    static readonly string[] KeysList={
        "move_up|moveup W","move_down|movedown S","move_left|moveleft A","move_right|moveright D",
        "sprint|a SHIFT","confirm ENTER","jump|x SPACE","reload|b R","cancel BACKSPACE","enter_vehicle|y F",
        "interact E","weapon_wheel|lb TAB","cover|rb Q","crouch|ls CTRL","look_behind|rs C","view V","menu ESC",
        "pause P","map M","aim_key|lt Z","shoot_key|rt X","dpad_up|dpadup UP","dpad_down|dpaddown DOWN",
        "dpad_left|dpadleft LEFT","dpad_right|dpadright RIGHT"};
    static readonly string[] Mouse={"mouse_left rt","mouse_right lt","mouse_middle rs","mouse_x1 lb","mouse_x2 rb","wheel_up left","wheel_down right"};
    static readonly string[] Targets={"a","b","x","y","lb","rb","ls","rs","lt","rt","up","down","left","right","menu","view","none"};
    [StructLayout(LayoutKind.Sequential)] struct State { public uint packet;public ushort buttons;public byte left,right;public short lx,ly,rx,ry; }
    [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint index,out State state);
    internal static string Controller() {
        var names=new List<string>();for(uint i=0;i<4;i++){State s;if(XInputGetState(i,out s)==0){
            names.Add("player "+(i+1)+(s.buttons!=0 || s.left>30 || s.right>30 || Math.Abs((int)s.lx)>8000 || Math.Abs((int)s.ly)>8000 || Math.Abs((int)s.rx)>8000 || Math.Abs((int)s.ry)>8000?" · input active":" · connected"));}}
        return names.Count==0?"xinput · no controller connected":"xinput · "+String.Join(" / ",names);
    }
    sealed class Capture : LauncherWindow {
        public string Binding;
        public Capture(string action){Text="assign key";StartPosition=FormStartPosition.CenterParent;ClientSize=new Size(320,80);
            BackColor=Color.Black;ForeColor=Color.White;Controls.Add(new Label{Text="press a key for "+action+"\nclose this window to cancel",AutoSize=true,Location=new Point(15,15)});}
        protected override bool ProcessCmdKey(ref Message msg,Keys data){
            var k=data & Keys.KeyCode;int n=(int)k;
            if(n<8 || n>254)return true;
            if(n>=65 && n<=90 || n>=48 && n<=57)Binding=((char)n).ToString();
            else if(n>=96 && n<=105)Binding="NUM"+(n-96);
            else if(n>=112 && n<=123)Binding=k.ToString();
            else switch(k){case Keys.Return:Binding="ENTER";break;case Keys.ShiftKey:Binding="SHIFT";break;case Keys.ControlKey:Binding="CTRL";break;
                case Keys.Menu:Binding="ALT";break;case Keys.Space:Binding="SPACE";break;case Keys.Back:Binding="BACKSPACE";break;case Keys.Escape:Binding="ESC";break;
                case Keys.Tab:case Keys.Up:case Keys.Down:case Keys.Left:case Keys.Right:Binding=k.ToString().ToUpperInvariant();break;
                default:Binding="0x"+n.ToString("X2");break;}
            DialogResult=DialogResult.OK;return true;
        }
    }
    internal static Dictionary<string,string> Read(string[] lines){
        var d=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string line in lines){string content=line.Split(';','#')[0];int i=content.IndexOf('=');if(i>0)d[content.Substring(0,i).Trim()]=content.Substring(i+1).Trim();}
        return d;
    }
    internal static string[] Merge(string[] lines,Dictionary<string,string> changes){
        var result=lines.ToList();
        foreach(var kv in changes){
            int last=result.FindLastIndex(line=>{int i=line.IndexOf('=');return i>0 && line.Substring(0,i).Trim().Equals(kv.Key,StringComparison.OrdinalIgnoreCase);});
            if(last<0){result.Add(kv.Key+" = "+kv.Value);continue;}
            string old=result[last];int comment=old.IndexOfAny(new[]{';','#'});result[last]=old.Substring(0,old.IndexOf('=')+1)+" "+kv.Value+(comment>=0?" "+old.Substring(comment):"");
        }return result.ToArray();
    }
    public static string Edit(Form owner,string root,string version,string game,string configured,string data){
        string gameDir=String.IsNullOrEmpty(game)?root:Path.GetDirectoryName(Path.GetFullPath(game));
        string managed=Path.Combine(root,"profile","controls.ini");
        string bin=IceAmd.Bin(Path.Combine(root,version));
        string explicitFile=String.IsNullOrWhiteSpace(configured)?Environment.GetEnvironmentVariable("LARP_CONTROLS_INI"):configured;
        if(!String.IsNullOrWhiteSpace(explicitFile))explicitFile=Storage.Resolve(explicitFile,gameDir);
        string source=new[]{explicitFile,Path.Combine(root,"controls.ini"),Path.Combine(root,"data","7952987A","controls.ini"),Path.Combine(bin,"controls.ini"),Path.Combine(gameDir,"controls.ini"),Path.Combine(Storage.Resolve(String.IsNullOrWhiteSpace(data)?Environment.GetEnvironmentVariable("LARP_DATA_DIR")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"larp","data"):data,gameDir),"7952987A","controls.ini")}.FirstOrDefault(File.Exists);
        string[] original=source==null?new string[0]:File.ReadAllLines(source);
        var current=Read(original);bool supports=File.Exists(Path.Combine(bin,"larp-input-v1.txt"));
        using(var f=new LauncherWindow{Text="input bindings",BackColor=Color.Black,ForeColor=Color.White,Font=owner.Font,ClientSize=new Size(585,525),StartPosition=FormStartPosition.CenterParent})
        using(var timer=new Timer{Interval=250}){
            var controller=new Label{Dock=DockStyle.Top,Height=29,Text=Controller(),Padding=new Padding(6)};
            timer.Tick+=delegate{controller.Text=Controller();};timer.Start();
            var hint=new Label{Dock=DockStyle.Top,Height=76,Text="double-click a keyboard binding to capture a key. changes apply on the next game launch.\n"+(supports?"mouse bindings use xbox button names (lt = aim, rt = shoot).":"this runtime fixes mouse buttons. select the mouse-bindings runtime to edit them.")+"\nin-game prompts can still show the original key or controller button after rebinding."};
            var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=Color.Black,SelectionMode=DataGridViewSelectionMode.CellSelect};
            grid.DefaultCellStyle.BackColor=Color.FromArgb(28,28,28);grid.DefaultCellStyle.ForeColor=Color.White;grid.Columns.Add("action","control");grid.Columns.Add("binding","binding");
            grid.Columns[0].ReadOnly=true;grid.Columns[0].SortMode=grid.Columns[1].SortMode=DataGridViewColumnSortMode.NotSortable;
            var start=new Dictionary<int,string>();var iniKeys=new Dictionary<int,string>();
            foreach(string spec in KeysList.Concat(Mouse)){
                var parts=spec.Split(' ');var aliases=parts[0].Split('|');
                var ordered=aliases.Length==2?new[]{aliases[1],aliases[0]}:aliases;
                if(aliases[0]=="view")ordered=new[]{"view","back","select"};if(aliases[0]=="menu")ordered=new[]{"menu","start"};
                string key=ordered.FirstOrDefault(current.ContainsKey)??aliases[0];string val=current.ContainsKey(key)?current[key]:parts[1];
                if(grid.Rows.Count>=KeysList.Length && !supports)val=parts[1];
                int i=grid.Rows.Add(aliases[0].Replace('_',' '),val);
                grid.Rows[i].Cells[1].ReadOnly=true;
                if(i>=KeysList.Length && supports){
                    var cell=new DataGridViewComboBoxCell();cell.Items.AddRange(Targets);grid.Rows[i].Cells[1]=cell;cell.ReadOnly=false;
                    val=Targets.Contains(val.ToLowerInvariant())?val.ToLowerInvariant():parts[1];cell.Value=val;
                }
                iniKeys[i]=key;start[i]=val;
            }
            Action<int,bool> capture=(i,append)=>{if(i<0||i>=KeysList.Length)return;using(var c=new Capture(Convert.ToString(grid.Rows[i].Cells[0].Value))){if(c.ShowDialog(f)==DialogResult.OK){
                    var cell=grid.Rows[i].Cells[1];
                    cell.Value=append?String.Join(", ",Convert.ToString(cell.Value).Split(',').Select(k=>k.Trim()).Concat(new[]{c.Binding}).Distinct(StringComparer.OrdinalIgnoreCase)):c.Binding;
                }}};
            grid.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){capture(e.RowIndex,false);};
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true};
            var change=new LauncherButton{Text="assign key",AutoSize=true,FlatStyle=FlatStyle.Flat};change.Click+=delegate{if(grid.CurrentCell!=null)capture(grid.CurrentCell.RowIndex,false);};
            var alternate=new LauncherButton{Text="add alternate key",AutoSize=true,FlatStyle=FlatStyle.Flat};
            Action enableAlternate=()=>{var row=grid.CurrentCell;Version v;
                alternate.Enabled=row!=null && row.RowIndex>=0 && row.RowIndex<4 && Version.TryParse(version.Split('-')[0],out v) && v>=new Version(1,2,4) && !version.EndsWith("-dilih");};
            grid.CurrentCellChanged+=delegate{enableAlternate();};enableAlternate();
            alternate.Click+=delegate{if(alternate.Enabled)capture(grid.CurrentCell.RowIndex,true);};
            var save=new LauncherButton{Text="save bindings",AutoSize=true,FlatStyle=FlatStyle.Flat};
            var cancel=new LauncherButton{Text="cancel",AutoSize=true,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};bar.Controls.Add(change);bar.Controls.Add(alternate);bar.Controls.Add(save);bar.Controls.Add(cancel);
            string saved=null;
            save.Click+=delegate{try{grid.EndEdit();var changes=new Dictionary<string,string>();
                foreach(var row in start){string v=Convert.ToString(grid.Rows[row.Key].Cells[1].Value);if(row.Value!=v)changes[iniKeys[row.Key]]=v;}
                if(changes.Count>0){
                    if(source!=null && !File.ReadAllLines(source).SequenceEqual(original))throw new IOException("controls file changed; reopen bindings to reload it");
                    Directory.CreateDirectory(Path.GetDirectoryName(managed));string tmp=managed+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try{File.WriteAllLines(tmp,Merge(original,changes),new UTF8Encoding(false));if(File.Exists(managed))File.Replace(tmp,managed,null);else File.Move(tmp,managed);}finally{if(File.Exists(tmp))File.Delete(tmp);}
                    saved=managed;
                }f.DialogResult=DialogResult.OK;
            }catch(Exception ex){MessageBox.Show(f,ex.Message,"input bindings");}};
            f.Controls.Add(grid);f.Controls.Add(hint);f.Controls.Add(controller);f.Controls.Add(bar);
            LauncherStyle.PageGrid(grid);f.ShowDialog(owner);return saved;
        }
    }
}
