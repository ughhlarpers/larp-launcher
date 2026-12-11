using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal static class VodkaBindingEditor {
    static readonly string[] Actions={
        "MoveUp|Move forward / accelerate","MoveDown|Move back / brake","MoveLeft|Move left","MoveRight|Move right",
        "DpadRight|Interact / D-pad right","Y|Enter vehicle / Y","X|Jump / X","A|Confirm / sprint / A","B|Reload / back / B",
        "RT|Fire / right trigger","LT|Aim / left trigger","LB|Weapon wheel / LB","RB|Cover / RB","LS|Left stick click","RS|Right stick click",
        "Sprint|Dedicated sprint","Handbrake|Handbrake","Headlights|Headlights","QuickThrow|Quick throw","SwitchShoulder|Switch shoulder",
        "VehicleAim|Aim from vehicle","AircraftYawLeft|Aircraft yaw left","AircraftYawRight|Aircraft yaw right","Focus|Focus",
        "Dive|Dive","RightStickMouse|Mouse as right stick","LookUp|Look up","LookDown|Look down","LookLeft|Look left","LookRight|Look right",
        "DpadUp|D-pad up","DpadDown|D-pad down","DpadLeft|D-pad left","Menu|Pause / Menu","View|View"};
    static readonly Regex Token=new Regex(@"\A(?:[A-Z0-9]|0x[0-9a-f]{2}|NONE|MOUSE[1-5]|WHEEL(?:UP|DOWN)|SHIFT|CTRL|ALT|ESC|SPACE|ENTER|BACKSPACE|TAB|LEFT|RIGHT|UP|DOWN|NUM[0-9]|F(?:[1-9]|1[0-2]))\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static string PathFor(string root){return VodkaSetup.Target(root,"profile/controller-prompts/custom-bindings.ini");}
    internal static byte[] Read(string file){
        Storage.NoLinks(Path.GetDirectoryName(file));
        var f=new FileInfo(file);
        if(!f.Exists || (f.Attributes&FileAttributes.ReparsePoint)!=0 || f.Length>262144)
            throw new IOException("The VODKA bindings file could not be read safely.");
        byte[] data=File.ReadAllBytes(file);
        if(data.Length>262144)throw new IOException("The VODKA bindings file is too large.");
        return data;
    }
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    static Regex Line(string key){
        return new Regex(@"^([ \t]*(?:\ufeff)?"+Regex.Escape(key)+@"[ \t]*=[ \t]*)([^#\r\n]*)([^\r\n]*)",
            RegexOptions.Multiline|RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    internal static string Value(byte[] data,string key){
        return String.Join(", ",Line(key).Matches(Utf8.GetString(data)).Cast<Match>().Select(m=>m.Groups[2].Value.Trim()).Where(x=>x.Length!=0));
    }
    internal static byte[] Change(byte[] data,string key,string token,bool add){
        if(!Actions.Any(item=>String.Equals(item.Split('|')[0],key,StringComparison.OrdinalIgnoreCase))||!Token.IsMatch(token))
            throw new IOException("Unsupported key or action.");
        string s=Utf8.GetString(data), nl=s.IndexOf("\r\n",StringComparison.Ordinal)>=0?"\r\n":"\n";
        var lines=Line(key);
        if(!lines.IsMatch(s))throw new IOException("This action is not present in your bindings file.");
        if(add){
            var old=Value(data,key).Split(',').Select(x=>x.Trim()).Where(v=>v.Length!=0&&!v.Equals("none",StringComparison.OrdinalIgnoreCase));
            token=String.Join(", ",old.Concat(new[]{token}).Distinct(StringComparer.OrdinalIgnoreCase));
        }
        bool written=false;
        // VODKA appends repeated action records. Remove earlier values from this action only.
        string revised=lines.Replace(s,m=>{
            if(written)return "# Previous "+key+" entry: "+m.Value.TrimStart('\ufeff');
            written=true;
            string spacing=m.Groups[2].Value;
            return m.Groups[1].Value+token+spacing.Substring(spacing.TrimEnd().Length)+m.Groups[3].Value;
        });
        if(revised.IndexOf('\n')<0)revised+=nl;
        return Utf8.GetBytes(revised);
    }
    internal static void Save(string root,byte[] bytes,byte[] expected){
        string target=PathFor(root);
        if(File.Exists(target)!=(expected!=null) || (expected!=null&&!Read(target).SequenceEqual(expected)))
            throw new IOException("The launcher binding copy changed. Reopen the editor before saving.");
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        string temp=VodkaSetup.Target(root,"profile/controller-prompts/keys-"+Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(bytes,0,bytes.Length);
            if(expected==null)File.Move(temp,target);else File.Replace(temp,target,null);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static string[][] Rows(){
        return Actions.Select(s=>s.Split('|')).ToArray();
    }
    internal static string Key(Keys key){
        var code=key&Keys.KeyCode;int n=(int)code;
        if(n>=48&&n<=57||n>=65&&n<=90)return ((char)n).ToString();
        if(n>=96&&n<=105)return "Num"+(n-96);
        if(n>=112&&n<=123)return "F"+(n-111);
        switch(code){
            case Keys.ShiftKey:return "Shift";case Keys.ControlKey:return "Ctrl";case Keys.Menu:return "Alt";
            case Keys.Space:return "Space";case Keys.Escape:return "Esc";case Keys.Return:return "Enter";
            case Keys.Back:return "Backspace";case Keys.Tab:return "Tab";
            case Keys.Left:case Keys.Right:case Keys.Up:case Keys.Down:return code.ToString();
        }
        if(n>=8&&n<=254)return "0x"+n.ToString("X2");
        return null;
    }
    internal sealed class Capture : LauncherWindow {
        internal string Chosen;
        internal Capture(){
            Text="Press a key or mouse button";ClientSize=new Size(350,115);StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;ShowInTaskbar=false;MinimizeBox=MaximizeBox=false;KeyPreview=true;
            BackColor=LauncherStyle.Canvas;ForeColor=LauncherStyle.Text;
            var target=new Label{Text="Press a key, click here, or scroll.\nClose this window to cancel. Esc can be assigned.",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter};
            Controls.Add(target);target.MouseDown+=delegate(object sender,MouseEventArgs e){
                int index=Array.IndexOf(new[]{MouseButtons.Left,MouseButtons.Right,MouseButtons.Middle,MouseButtons.XButton1,MouseButtons.XButton2},e.Button);
                if(index>=0)Finish("Mouse"+(index+1));
            };
            MouseWheel+=delegate(object sender,MouseEventArgs e){if(e.Delta!=0)Finish(e.Delta>0?"WheelUp":"WheelDown");};
        }
        void Finish(string value){if(value!=null){Chosen=value;DialogResult=DialogResult.OK;}}
        protected override bool ProcessCmdKey(ref Message msg,Keys data){Finish(Key(data));return true;}
    }
}

sealed partial class Launcher {
    sealed class BindingButton:LauncherButton {
        internal bool Primary;
        internal BindingButton(){AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;FlatStyle=FlatStyle.Flat;}
        public override Size GetPreferredSize(Size proposed){
            Size best=base.GetPreferredSize(proposed);return new Size(best.Width,Math.Max(36,best.Height));
        }
    }
    void ShowVodkaKeybindings(){
        if(busy||BuildCleanupBusy()){status.Text="Close the game before editing launcher keybindings.";return;}
        try{
            string saved=VodkaBindingEditor.PathFor(root);
            byte[] prior=File.Exists(saved)?VodkaBindingEditor.Read(saved):null;
            string source=prior!=null?saved:RecentVodkaBindings();
            if(source==null)throw new IOException("Play VODKA 0.5.5 once with Keyboard + Mouse prompts, then come back to load its bindings.");
            byte[] edits=VodkaBindingEditor.Read(source), initial=edits;
            using(var form=new LauncherWindow{Text="VODKA 0.5.5 keybindings",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(710,510),
                MinimizeBox=false,ShowInTaskbar=false,Font=Font,BackColor=LauncherStyle.Canvas,ForeColor=LauncherStyle.Text}){
                var top=new Label{Text="Double-click an action to rebind it. Changes use a launcher copy and apply on the next VODKA 0.5.5 launch with Keyboard + Mouse prompts.",
                    Dock=DockStyle.Top,Height=47,Padding=new Padding(10,5,10,0)};
                var list=new ListView{View=View.Details,Dock=DockStyle.Fill,FullRowSelect=true,MultiSelect=false,HideSelection=false,
                    BackColor=LauncherStyle.Field,ForeColor=LauncherStyle.Text,Name="vodkaKeybindings"};
                list.Columns.Add("Action",290);list.Columns.Add("Assigned input",365);
                var filter=new TextBox{Dock=DockStyle.Top,Name="filterVodkaBindings",AccessibleName="Filter controls",BackColor=LauncherStyle.Field,ForeColor=LauncherStyle.Text};
                var filterTitle=new Label{Text="Filter actions or keys",Dock=DockStyle.Top,Height=27,Padding=new Padding(10,4,0,0),ForeColor=LauncherStyle.Accent};
                Action refresh=()=>{
                    list.BeginUpdate();list.Items.Clear();
                    foreach(var row in VodkaBindingEditor.Rows()){
                        var val=VodkaBindingEditor.Value(edits,row[0]);string match=filter.Text.Trim();
                        if(val!=""&&(String.IsNullOrEmpty(match)||row[0].IndexOf(match,StringComparison.OrdinalIgnoreCase)>=0||
                            row[1].IndexOf(match,StringComparison.OrdinalIgnoreCase)>=0||val.IndexOf(match,StringComparison.OrdinalIgnoreCase)>=0))
                            list.Items.Add(new ListViewItem(new[]{row[1],val}){Tag=row[0]});
                    }
                    list.EndUpdate();
                    if(list.Items.Count>0)list.Items[0].Selected=true;
                };
                filter.TextChanged+=delegate{refresh();};refresh();
                var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,Padding=new Padding(6)};
                var replace=new BindingButton{Text="Rebind",Name="rebindVodkaKey"};
                var add=new BindingButton{Text="Add alternate"};
                var clear=new BindingButton{Text="Unbind"};
                var save=new BindingButton{Text="Save keybindings",Name="saveVodkaKeybindings",Enabled=false,Primary=true};
                var cancel=new BindingButton{Text="Cancel",DialogResult=DialogResult.Cancel};
                var reset=new BindingButton{Text="Use original",Enabled=prior!=null};
                foreach(var b in new[]{replace,add,clear,save,reset,cancel}){
                    b.FlatAppearance.BorderColor=b.Primary?LauncherStyle.Accent:LauncherStyle.Field;
                    b.ForeColor=b.Primary?LauncherStyle.Accent:LauncherStyle.Text;b.BackColor=LauncherStyle.Field;
                    buttons.Controls.Add(b);
                }
                Action<string,bool> assign=(token,isAdd)=>{
                    if(list.SelectedItems.Count!=1)return;
                    var selected=list.SelectedItems[0];string key=(string)selected.Tag;
                    edits=VodkaBindingEditor.Change(edits,key,token,isAdd);
                    selected.SubItems[1].Text=VodkaBindingEditor.Value(edits,key);
                    save.Enabled=!edits.SequenceEqual(initial);
                };
                Action<bool> capture=isAdd=>{
                    if(list.SelectedItems.Count!=1)return;
                    using(var sheet=new VodkaBindingEditor.Capture())if(sheet.ShowDialog(form)==DialogResult.OK)assign(sheet.Chosen,isAdd);
                };
                replace.Click+=delegate{capture(false);};list.DoubleClick+=delegate{capture(false);};
                add.Click+=delegate{capture(true);};clear.Click+=delegate{assign("none",false);};
                save.Click+=delegate{
                    try{
                        if(BuildCleanupBusy())throw new IOException("Close the game before saving keybindings.");
                        VodkaBindingEditor.Save(root,edits,prior);
                        ControllerPrompts.Save(root,ControllerPrompts.Keyboard);
                        status.Text="Launcher keybindings saved. The original bindings are unchanged.";form.DialogResult=DialogResult.OK;
                    }catch(Exception ex){MessageBox.Show(form,ex.Message,"VODKA keybindings");}
                };
                reset.Click+=delegate{
                    if(BuildCleanupBusy())return;
                    if(MessageBox.Show(form,"Stop using the edited launcher copy? The original bindings stay as they are.",
                        "Use original keybindings",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    try{
                        if(!VodkaBindingEditor.Read(VodkaBindingEditor.PathFor(root)).SequenceEqual(prior))
                            throw new IOException("The launcher binding copy changed. Reopen the editor.");
                        File.Delete(VodkaBindingEditor.PathFor(root));
                        status.Text="Using original VODKA bindings again.";form.DialogResult=DialogResult.OK;
                    }catch(Exception ex){MessageBox.Show(form,ex.Message,"VODKA keybindings");}
                };
                form.Controls.Add(list);form.Controls.Add(filter);form.Controls.Add(filterTitle);form.Controls.Add(top);form.Controls.Add(buttons);form.CancelButton=cancel;
                form.ShowDialog(this);
            }
        }catch(Exception ex){status.Text="VODKA keybindings: "+ex.Message;MessageBox.Show(this,ex.Message,"VODKA keybindings");}
    }
    string RecentVodkaBindings(){
        var bin=RuntimeLayout.Executable(root,ControllerPrompts.Build);
        if(!File.Exists(game.Text)||!VodkaSetup.MatchesBuild(bin,ControllerPrompts.Build))return null;
        // Prefer the active VODKA preset; if it has not run, prefer the base binding configuration.
        var preset=homePreset.SelectedIndex>0?slots[homePreset.SelectedIndex-1]:lastPlay==null?null:lastPlay.Preset;
        var info=preset!=null&&preset.Build==ControllerPrompts.Build?PresetInfo(preset):
            Packages.LaunchInfo(root,ControllerPrompts.Build,game.Text,resolution.Text,mode.Text,"auto","series-x");
        if(preset==null||preset.Build!=ControllerPrompts.Build)ApplyDefaultOverrides(info);
        if(!String.IsNullOrWhiteSpace(info.EnvironmentVariables["LARP_MNK_BINDINGS"]))
            return ControllerPrompts.FindNativeBindings(root,info,game.Text);
        var snapshots=VodkaSetup.Target(root,"profile/controller-prompts/keyboard-snapshots");
        if(Directory.Exists(snapshots)){
            var last=new DirectoryInfo(snapshots).EnumerateDirectories()
                .Where(d=>Regex.IsMatch(d.Name,@"\A[0-9a-f]{32}\z")&&(d.Attributes&FileAttributes.ReparsePoint)==0)
                .Select(d=>new FileInfo(Path.Combine(d.FullName,"bindings.ini"))).Where(f=>f.Exists)
                .OrderByDescending(f=>f.LastWriteTimeUtc).FirstOrDefault();
            if(last!=null)return last.FullName;
        }
        return ControllerPrompts.FindNativeBindings(root,info,game.Text);
    }
}