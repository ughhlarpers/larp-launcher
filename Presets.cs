using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Web.Script.Serialization;

public sealed class LaunchPreset {
    public string[] AddOns;
    public string Name, Resolution, Display, Console, Input, Build, Mod;
}

public sealed class RecentLaunch {
    public string Build;
    public LaunchPreset Preset;
}
sealed class PresetTile : LauncherButton {
    protected override void OnPaint(PaintEventArgs e){
        if(Width<5 || Height<5)return;
        PaintButtonSurface(e.Graphics);
        string[] lines=Text.Split(new[]{Environment.NewLine},StringSplitOptions.None);
        var fmt=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
        int inset=Font.Height;
        int row=(ClientSize.Height-2*inset)/3;
        TextRenderer.DrawText(e.Graphics,lines[0],Font,new Rectangle(inset,inset,Width-2*inset,row),ForeColor,fmt);
        using(var small=LauncherStyle.Font(Font.Size*0.96f)){
            for(int i=1;i<lines.Length && i<3;i++)
                TextRenderer.DrawText(e.Graphics,lines[i],small,new Rectangle(inset,inset+i*row,Width-2*inset,row),i==1?LauncherStyle.Text:LauncherStyle.Muted,fmt);
        }

    }
}
sealed partial class Launcher {
    const string Recommended = "recommended";
    readonly LaunchPreset[] slots = new LaunchPreset[3];
    string PresetPath { get { return Path.Combine(Path.GetDirectoryName(profile),"presets.json"); } }
    internal static string BuildCaption(string id) {
        if(String.IsNullOrEmpty(id))return "follow launcher";
        if(IceAmd.IsBuild(id))return "iceboerg AMD "+id.Substring(IceAmd.Prefix.Length);
        if(id.EndsWith("-dilih",StringComparison.Ordinal))return "dilih "+id.Substring(0,id.Length-6);
        if(!id.StartsWith("import-",StringComparison.Ordinal))return "larpcity "+id;
        if(!Packages.IsVersion(id))return "unavailable build";
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,id,"launcher-source.txt");
        try{
            if(File.Exists(path)){
                string source=File.ReadAllText(path).Trim();
                Uri uri;
                if(Uri.TryCreate(source,UriKind.Absolute,out uri) && uri.Scheme=="https")source=Uri.UnescapeDataString(uri.AbsolutePath);
                string name=Path.GetFileName(source.TrimEnd('/'));
                if(name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))name=Path.GetFileNameWithoutExtension(name);
                if(!String.IsNullOrWhiteSpace(name))return name.Replace('\r',' ').Replace('\n',' ');
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return id;
    }
    static readonly string[] modNames=new[]{"no mod","Menyoo"}.Concat(StoryMod.Catalog.Select(m=>m.Name)).ToArray();
    RecentLaunch lastPlay;
    string RecentPath {get{return Path.Combine(Path.GetDirectoryName(profile),"last-play.json");}}
    void LoadRecentPlay(){
        try{
            if(File.Exists(RecentPath)){
                var saved=new JavaScriptSerializer().Deserialize<RecentLaunch>(File.ReadAllText(RecentPath));
                if(saved!=null && Packages.IsVersion(saved.Build)){
                    if(saved.Preset!=null)saved.Preset.Build=saved.Build;
                    lastPlay=saved;
                }
            }
        }catch(IOException){}catch(ArgumentException){}catch(InvalidOperationException){}
    }
    string PlayBuild {get{return lastPlay==null?version.Text:lastPlay.Build;}}
    static string BuildMod(string root,string build){
        var story=StoryMod.Selected(root,build);
        return story!=null?story.Name:Menyoo.Enabled(root,build)?"Menyoo":"no mod";
    }
    void UpdatePlaySummary(){
        string build=PlayBuild;
        if(!Packages.IsVersion(build)){summary.Text="choose set up game to get started";return;}
        var p=lastPlay==null?null:lastPlay.Preset;
        string name=p==null?"play defaults":p.Name;
        var values=p==null?new[]{resolution.Text,mode.Text,console.Text,input.Text}:new[]{p.Resolution,p.Display,p.Console,p.Input};
        var settings=String.Join(" · ",values.Where(v=>!String.IsNullOrEmpty(v)).ToArray());
        string mod=p!=null && !String.IsNullOrEmpty(p.Mod)?p.Mod:BuildMod(root,build);
        if(p!=null && p.AddOns!=null && p.AddOns.Length>0)mod+=" + "+String.Join(", ",p.AddOns);
        summary.Text=BuildCaption(build)+" · "+mod+(playerId.Length==0?"":" · "+PlayerName(playerId));
        Describe(summary,(String.IsNullOrEmpty(name)?"preset":name)+" · "+summary.Text+Environment.NewLine+(settings.Length==0?"recommended defaults":settings));
    }
    void RememberPlay(string build,LaunchPreset preset,string mod){
        var saved=new RecentLaunch{Build=build};
        if(preset!=null)saved.Preset=new LaunchPreset{Build=build,Mod=mod,AddOns=preset.AddOns,Name=preset.Name,Resolution=preset.Resolution,
            Display=preset.Display,Console=preset.Console,Input=preset.Input};
        lastPlay=saved;UpdatePlaySummary();
        string tmp=RecentPath+"."+Guid.NewGuid().ToString("N")+".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(tmp));
        try{
            File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(saved));
            if(File.Exists(RecentPath))File.Replace(tmp,RecentPath,null);else File.Move(tmp,RecentPath);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static void ApplyLaunchMod(string root,string build,ProcessStartInfo info,string choice){
        if(String.IsNullOrEmpty(choice)){
            var selected=StoryMod.Selected(root,build);
            choice=selected!=null?selected.Name:Menyoo.Enabled(root,build)?"Menyoo":"no mod";
        }
        if(choice=="no mod")return;
        if(choice=="Menyoo"){
            if(Menyoo.Installed(root,build)==null)throw new IOException("install Menyoo for "+BuildCaption(build)+" under builds → installed first");
            Menyoo.Apply(root,build,info);return;
        }
        var story=StoryMod.Find(choice);
        if(story==null)throw new IOException("unknown preset mod. right-click the preset to choose another.");
        if(story.Installed(root,build)=="")throw new IOException("install "+story.Name+" for "+BuildCaption(build)+" under builds → installed first");
        story.Apply(root,build,info);
    }
    string SlotLabel(int index, LaunchPreset preset) {
        var choices=new[]{preset.Resolution,preset.Console,preset.Display,preset.Input}.Where(v=>!String.IsNullOrWhiteSpace(v)).ToList();
        string build=String.IsNullOrEmpty(preset.Build)?"auto · "+BuildCaption(version.Text):BuildCaption(preset.Build);
        if(!String.IsNullOrEmpty(preset.Mod))choices.Insert(0,preset.Mod);
        if(preset.AddOns!=null)choices.AddRange(preset.AddOns);
        string title=String.IsNullOrWhiteSpace(preset.Name)?"preset "+(index+1):preset.Name.Trim();
        return title+Environment.NewLine+build+Environment.NewLine+(choices.Count==0?"recommended - default":String.Join(" · ",choices));
    }
    void AddPresetButtons(FlowLayoutPanel parent) {
        try {
            if(File.Exists(PresetPath)){
                var saved=new JavaScriptSerializer().Deserialize<LaunchPreset[]>(File.ReadAllText(PresetPath));
                if(saved!=null)Array.Copy(saved,slots,Math.Min(saved.Length,slots.Length));
            }
        }catch(Exception ex){status.Text="could not read presets: "+ex.Message;}
        for(int i=0;i<slots.Length;i++){
            int slot=i;
            slots[i]=slots[i]??new LaunchPreset();

            var button=new PresetTile{Text=SlotLabel(i,slots[i]),FlatStyle=FlatStyle.Flat,BackColor=LauncherStyle.Surface,ForeColor=LauncherStyle.Text,Cursor=Cursors.Hand,Margin=new Padding(5)};
            button.FlatAppearance.BorderSize=0;
            button.UseMnemonic=false;button.AutoSize=false;button.Size=new Size(195,100);button.AutoEllipsis=true;
            parent.Controls.Add(button);
            version.SelectedIndexChanged+=delegate{if(String.IsNullOrEmpty(slots[slot].Build))button.Text=SlotLabel(slot,slots[slot]);};
            button.Click+=delegate {
                if(busy)return;
                if((version.SelectedIndex<0 && String.IsNullOrEmpty(slots[slot].Build)) || !File.Exists(game.Text)){ShowGuidedSetup();return;}
                Launch(false,slots[slot]);
            };
            button.MouseUp+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Right&&!busy)EditPreset(slot,button);};
            button.KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.KeyCode==Keys.Apps || (e.Shift && e.KeyCode==Keys.F10)){
                    e.SuppressKeyPress=true;if(!busy)EditPreset(slot,button);
                }
            };
        }
    }

    ProcessStartInfo PresetInfo(LaunchPreset preset) {
        string build=String.IsNullOrEmpty(preset.Build)?version.Text:preset.Build;
        if(!String.IsNullOrEmpty(preset.Build) && (!Packages.IsVersion(build) || !File.Exists(Path.Combine(IceAmd.Bin(Path.Combine(root,build)),"larp.exe"))))
            throw new IOException("preset build is unavailable. right-click the preset to choose an installed build or follow launcher.");
        var info=Packages.LaunchInfo(root,build,game.Text,"Game setting","windowed","auto","series-x");
        // Keep the selected data and cache locations, including the preview's isolated profile.
        foreach(var key in new[]{"LARP_DATA_DIR","LARP_CACHE_DIR","LARP_CONTROLS_INI"})
            if(overrides.ContainsKey(key))info.EnvironmentVariables[key]=overrides[key];
        info.Arguments="run \""+Path.GetFullPath(game.Text)+"\" --execute";
        foreach(var key in new[]{"LARP_RESOLUTION","LARP_DISPLAY_MODE","LARP_CONTROLS"})
            info.EnvironmentVariables.Remove(key);
        if(ValidSize(preset.Resolution))info.EnvironmentVariables["LARP_RESOLUTION"]=preset.Resolution;
        if(mode.Items.Contains(preset.Display??""))info.EnvironmentVariables["LARP_DISPLAY_MODE"]=preset.Display;
        int controller=input.Items.IndexOf(preset.Input??"");
        if(controller>=0)info.EnvironmentVariables["LARP_CONTROLS"]=new[]{"auto","mnk","pad"}[controller];
        if(console.Items.Contains(preset.Console??""))info.Arguments+=" --console "+(preset.Console=="Series S"?"series-s":"series-x");
        return info;
    }

    void StoreSlot(int slot, LaunchPreset value) {
        var updated=(LaunchPreset[])slots.Clone();updated[slot]=value;
        Directory.CreateDirectory(Path.GetDirectoryName(PresetPath));
        string temp=PresetPath+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temp,new JavaScriptSerializer().Serialize(updated));
            if(File.Exists(PresetPath))File.Replace(temp,PresetPath,null);else File.Move(temp,PresetPath);
            slots[slot]=value;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }

    async System.Threading.Tasks.Task DownloadPresetMod(string build,string name,Form owner){
        var item=StoryMod.Find(name);
        if(item==null && name!="Menyoo")throw new IOException("unknown mod");
        var release=await System.Threading.Tasks.Task.Run(()=>item==null?Menyoo.Latest():item.Latest());
        string installed=item==null?Menyoo.Installed(root,build):item.Installed(root,build);
        if(item==null?!Menyoo.NeedsUpdate(installed,release.tag_name):installed==release.tag_name)return;
        if(Storage.AnyRuntime())throw new IOException("close the game before downloading mods");
        string prompt="Download "+name+" "+release.tag_name+" from "+(item==null?"joeplenty/menyoo-dx12":item.Repository)+" for "+BuildCaption(build)+"? This installs third-party code in a separate runtime copy."+(item==null?"":item.DependencyNote(build));
        if(MessageBox.Show(owner,prompt,"mod download",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)throw new OperationCanceledException("download cancelled");
        await System.Threading.Tasks.Task.Run(()=>{if(item==null)Menyoo.Install(root,build,release);else item.Install(root,build,release,Storage.AnyRuntime);});
    }
    async void EditPreset(int slot, Button button) {
        using(var dialog=new LauncherWindow{Text="edit preset "+(slot+1),Font=Font,BackColor=Color.Black,ForeColor=Color.WhiteSmoke,
                ClientSize=new Size(475,355),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,Padding=new Padding(14),AutoScroll=false};
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));dialog.Controls.Add(grid);
            Action<string,Control> row=(label,field)=>{int r=grid.RowCount++;grid.Controls.Add(new Label{Text=label,AutoSize=true,Anchor=AnchorStyles.Left},0,r);field.Dock=DockStyle.Fill;grid.Controls.Add(field,1,r);};
            var initial=slots[slot];
            var name=new TextBox{Text=initial.Name??"",MaxLength=32};row("name",name);
            var build=List();build.Items.Add("follow launcher");
            foreach(var item in version.Items)build.Items.Add(item);
            if(!String.IsNullOrEmpty(initial.Build) && !build.Items.Contains(initial.Build))build.Items.Add(initial.Build);
            build.SelectedIndex=0;SelectValue(build,initial.Build??"follow launcher");row("build for this preset",build);
            var mod=List();mod.Items.AddRange(new[]{"use build setting","no mod"});mod.Items.AddRange(StoryMod.Menus);
            var legacy=StoryMod.AddOns.FirstOrDefault(m=>m.Name==initial.Mod);
            mod.SelectedIndex=0;if(legacy!=null)mod.SelectedIndex=1;else if(mod.Items.Contains(initial.Mod??""))mod.SelectedItem=initial.Mod;
            row("trainer menu",mod);
            var desc=new Label{AutoSize=true};row("",desc);
            mod.SelectedIndexChanged+=delegate{desc.Text=StoryMod.Guide(mod.Text);};desc.Text=StoryMod.Guide(mod.Text);
            var extras=new CheckedListBox{CheckOnClick=true,IntegralHeight=false,Height=132,BackColor=Color.Black,ForeColor=Color.White};
            foreach(var m in StoryMod.AddOns)extras.Items.Add(m.Name+"   ·   "+StoryMod.Description(m.Name),m==legacy || (initial.AddOns??new string[0]).Contains(m.Name));
            row("optional add-ons",extras);
            var addonKey=new Label{AutoSize=true};row("default shortcut",addonKey);
            extras.SelectedIndexChanged+=delegate{addonKey.Text=extras.SelectedIndex<0?"Select an add-on to see its shortcut.":StoryMod.Shortcut(StoryMod.AddOns[extras.SelectedIndex].Name);};
            extras.SelectedIndex=0;
            Func<string[]> checkedNames=()=>extras.CheckedIndices.Cast<int>().Select(i=>StoryMod.AddOns[i].Name).ToArray();
            Func<string,ComboBox,string,ComboBox> choice=(label,source,value)=>{
                var box=List();box.Items.Add(Recommended);
                foreach(string item in source.Items)if(item!="Game setting")box.Items.Add(item);
                box.SelectedIndex=0;if(source==resolution)CustomSizes(box);SelectValue(box,value);row(label,box);return box;
            };
            var res=choice("resolution",resolution,initial.Resolution);var display=choice("display",mode,initial.Display);
            var machine=choice("console",console,initial.Console);var controls=choice("controls",input,initial.Input);
            var note=new Label{AutoSize=true,MaximumSize=new Size(435,0),Text="Choose one menu and tick any add-ons. Download your choices for this build before playing."};
            int line=grid.RowCount++;grid.Controls.Add(note,0,line);grid.SetColumnSpan(note,2);
            var bar=new FlowLayoutPanel{AutoSize=true,WrapContents=false};
            line=grid.RowCount++;grid.Controls.Add(bar,0,line);grid.SetColumnSpan(bar,2);
            var download=Btn("download selected");bar.Controls.Add(download);
            var reset=Btn("reset");var save=Btn("save");var start=Btn("save & launch");var cancel=Btn("cancel");
            start.UseMnemonic=false;bar.Controls.AddRange(new Control[]{reset,save,start,cancel});cancel.DialogResult=DialogResult.Cancel;dialog.CancelButton=cancel;cancel.Click+=delegate{dialog.Close();};
            download.Click+=async delegate{
                string id=build.SelectedIndex==0?version.Text:build.Text;
                try{
                    if(!Packages.IsVersion(id))throw new IOException("choose an installed build first");
                    string menu=mod.SelectedIndex==0?BuildMod(root,id):mod.Text;
                    var names=new[]{menu}.Concat(checkedNames()).Where(n=>n!="no mod").Distinct().ToArray();
                    if(names.Length==0){note.Text="choose a menu or add-on to download";return;}
                    dialog.Enabled=false;
                    foreach(string n in names){
                        note.Text="checking "+n+" for "+BuildCaption(id)+"…";
                        await DownloadPresetMod(id,n,this);
                    }
                    note.Text="ready for "+BuildCaption(id)+" · "+String.Join(", ",names);
                }catch(Exception ex){note.Text=ex.Message;}
                finally{if(!dialog.IsDisposed)dialog.Enabled=true;}
            };
            reset.Click+=delegate{for(int i=0;i<extras.Items.Count;i++)extras.SetItemChecked(i,false);name.Clear();foreach(var box in new[]{build,mod,res,display,machine,controls})box.SelectedIndex=0;};
            Func<ComboBox,string> selected=box=>box.SelectedIndex==0?null:box.Text;
            Action<bool> finish=launch=>{
                try{
                    StoreSlot(slot,new LaunchPreset{Name=name.Text.Trim(),Build=selected(build),AddOns=checkedNames(),Mod=mod.SelectedIndex==0?null:(string)mod.SelectedItem,Resolution=selected(res),Display=selected(display),Console=selected(machine),Input=selected(controls)});
                    button.Text=SlotLabel(slot,slots[slot]);dialog.DialogResult=launch?DialogResult.Yes:DialogResult.OK;dialog.Close();
                }catch(Exception ex){note.Text=ex.Message;}
            };
            save.Click+=delegate{finish(false);};start.Click+=delegate{finish(true);};
            if(await Inline(dialog)==DialogResult.Yes)button.PerformClick();
        }
    }
}
