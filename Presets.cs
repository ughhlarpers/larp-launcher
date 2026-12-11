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
sealed partial class Launcher {
    const string Recommended = "recommended";
    readonly LaunchPreset[] slots = new LaunchPreset[3];
    string PresetPath { get { return Path.Combine(Path.GetDirectoryName(profile),"presets.json"); } }
    internal static string BuildCaption(string id) {
        if(String.IsNullOrEmpty(id))return "follow launcher";
        if(LeonidaRuntime.IsBuild(id))return "Leonida "+id.Split('-')[1].ToUpperInvariant()+" "+id.Split('-')[2];
        if(IceAmd.IsBuild(id))return "iceboerg AMD "+id.Substring(IceAmd.Prefix.Length);
        if(RuntimeLayout.IsStandalone(id))return (id.StartsWith("minixs-")?"MiniXS ":"VODKA ")+id.Substring(id.IndexOf('-')+1);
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
                    lastPlay=saved;homeLibraryBuild=null;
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
        string build=HomeBuild();
        if(!Packages.IsVersion(build)){summary.Text="No runtime selected";return;}
        var p=homePreset.SelectedIndex>0?slots[homePreset.SelectedIndex-1]:(homeLibraryBuild!=null||lastPlay==null?null:lastPlay.Preset);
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
        int selection=homePreset.SelectedIndex;
        lastPlay=saved;homeLibraryBuild=null;
        RefreshHomePresets(selection>0 && Object.ReferenceEquals(slots[selection-1],preset)?selection:0);
        UpdatePlaySummary();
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
            if(Menyoo.Installed(root,build)==null)throw new IOException("install Menyoo for "+BuildCaption(build)+" in Library → Mods first");
            Menyoo.Apply(root,build,info);return;
        }
        var story=StoryMod.Find(choice);
        if(story==null)throw new IOException("unknown preset mod. open Edit preset to choose another.");
        if(story.Installed(root,build)=="")throw new IOException("install "+story.Name+" for "+BuildCaption(build)+" in Library → Mods first");
        story.Apply(root,build,info);
    }
    void LoadPresetSlots() {
        try {
            if(File.Exists(PresetPath)){
                var saved=new JavaScriptSerializer().Deserialize<LaunchPreset[]>(File.ReadAllText(PresetPath));
                if(saved!=null)Array.Copy(saved,slots,Math.Min(saved.Length,slots.Length));
            }
        }catch(Exception ex){status.Text="could not read presets: "+ex.Message;}
        for(int i=0;i<slots.Length;i++)slots[i]=slots[i]??new LaunchPreset();
    }

    ProcessStartInfo PresetInfo(LaunchPreset preset) {
        string build=String.IsNullOrEmpty(preset.Build)?version.Text:preset.Build;
        if(!String.IsNullOrEmpty(preset.Build) && (!Packages.IsVersion(build) || !File.Exists(RuntimeLayout.Executable(root,build))))
            throw new IOException("preset build is unavailable. open Edit preset to choose an installed build or follow launcher.");
        var info=Packages.LaunchInfo(root,build,game.Text,preset.Resolution,"windowed","auto","series-x");
        // Keep the selected data and cache locations, including the preview's isolated profile.
        foreach(var key in new[]{"LARP_DATA_DIR","LARP_CACHE_DIR","LARP_CONTROLS_INI"})
            if(overrides.ContainsKey(key))info.EnvironmentVariables[key]=overrides[key];
        // A mod preset chooses the program and scene options, not a different graphics profile.
        if(build==VodkaSetup.NewBuild)
            foreach(var key in VodkaSetup.GraphicsKeys.Concat(new[]{"LARP_MNK_BINDINGS","LARP_MNK","LARP_PROMPTS"}))
                if(overrides.ContainsKey(key))info.EnvironmentVariables[key]=overrides[key];
        info.Arguments="run \""+Path.GetFullPath(game.Text)+"\" --execute";
        foreach(var key in new[]{"LARP_DISPLAY_MODE","LARP_CONTROLS"})
            info.EnvironmentVariables.Remove(key);
        if(mode.Items.Contains(preset.Display??""))info.EnvironmentVariables["LARP_DISPLAY_MODE"]=preset.Display;
        int controller=input.Items.IndexOf(preset.Input??"");
        if(controller>=0)info.EnvironmentVariables["LARP_CONTROLS"]=new[]{"auto","mnk","pad"}[controller];
        if(console.Items.Contains(preset.Console??""))info.Arguments+=" --console "+(preset.Console=="Series S"?"series-s":"series-x");
        return info;
    }

    string PreviousSlotPath(int slot){return Path.Combine(Path.GetDirectoryName(PresetPath),"previous-preset-"+(slot+1)+".json");}
    LaunchPreset PreviousSlot(int slot){
        string path=PreviousSlotPath(slot);
        if(!File.Exists(path))return null;
        var previous=new JavaScriptSerializer().Deserialize<LaunchPreset[]>(File.ReadAllText(path));
        if(previous==null || slot>=previous.Length)throw new IOException("the previous preset could not be read");
        return previous[slot]??new LaunchPreset();
    }
    void StoreSlot(int slot, LaunchPreset value) {
        var updated=(LaunchPreset[])slots.Clone();updated[slot]=value;
        Directory.CreateDirectory(Path.GetDirectoryName(PresetPath));
        string temp=PresetPath+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temp,new JavaScriptSerializer().Serialize(updated));
            if(File.Exists(PresetPath))File.Replace(temp,PresetPath,PreviousSlotPath(slot));else{File.WriteAllText(PreviousSlotPath(slot),new JavaScriptSerializer().Serialize(slots));File.Move(temp,PresetPath);}
            slots[slot]=value;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }

    int VodkaUpgradeSlot(){
        int active=homePreset.SelectedIndex-1;
        if(active>=0)return active;
        return Array.FindIndex(slots,p=>p!=null && p.Name==null && p.Build==null && p.Mod==null &&
            p.Resolution==null && p.Display==null && p.Console==null && p.Input==null && (p.AddOns??new string[0]).Length==0);
    }
    internal static LaunchPreset UpgradePreset(LaunchPreset current,string inheritedMod){
        current=current??new LaunchPreset();
        return new LaunchPreset{Name=String.IsNullOrWhiteSpace(current.Name)?"VODKA 0.5.5":current.Name,
            Build=VodkaSetup.NewBuild,Mod=current.Mod??inheritedMod,Resolution=current.Resolution,
            Display=current.Display,Console=current.Console,Input=current.Input,
            AddOns=(current.AddOns??new string[0]).ToArray()};
    }
    async System.Threading.Tasks.Task UpgradeHomeVodka(){
        int slot=VodkaUpgradeSlot();
        if(busy || slot<0 || HomeBuild()!=VodkaSetup.Build || !File.Exists(game.Text))return;
        string oldId=VodkaSetup.Build,newId=VodkaSetup.NewBuild;
        bool fromLastPlayed=homePreset.SelectedIndex<=0;
        var current=!fromLastPlayed?slots[homePreset.SelectedIndex-1]:(homeLibraryBuild!=null||lastPlay==null?null:lastPlay.Preset);
        if(current==null)current=new LaunchPreset{Resolution=resolution.Text,Display=mode.Text,Console=console.Text,Input=input.Text};
        var candidate=UpgradePreset(current,BuildMod(root,oldId));
        busy=true;EnabledState();
        try{
            if(Storage.AnyRuntime() || FindGameSessions(game.Text,HasPackage()?PackageExe:null).Count!=0)
                throw new IOException("Close the game before updating this setup.");
            string oldExe=RuntimeLayout.Executable(root,oldId),newExe=RuntimeLayout.Executable(root,newId);
            if(!await System.Threading.Tasks.Task.Run(()=>VodkaSetup.MatchesBuild(oldExe,oldId)))
                throw new IOException("LARP cannot verify this VODKA 0.5.4 engine. Your setup was not changed.");
            var packages=new List<KeyValuePair<string,Release>>();
            var names=new[]{candidate.Mod}.Concat(candidate.AddOns).Where(s=>s!=null && s!="no mod").Distinct().ToArray();
            status.Text="Checking which of your mods can move to VODKA 0.5.5.";
            foreach(string name in names){
                var mod=StoryMod.Find(name);
                if(mod==null && name!="Menyoo")throw new IOException("LARP has no verified install recipe for "+name+".");
                string oldTag=mod==null?Menyoo.Installed(root,oldId):mod.Installed(root,oldId);
                string newTag=mod==null?Menyoo.Installed(root,newId):mod.Installed(root,newId);
                if(String.IsNullOrEmpty(oldTag))throw new IOException(name+" was not found in the old setup. Your preset was not changed.");
                if(newTag==oldTag)continue;
                if(!String.IsNullOrEmpty(newTag))throw new IOException(name+" has a different installed version on 0.5.5. LARP will not replace it automatically.");
                var package=await System.Threading.Tasks.Task.Run(()=>ModUpdate.Exact(name,oldTag));
                packages.Add(new KeyValuePair<string,Release>(name,package));
            }
            bool install=!File.Exists(newExe);
            var family=CuratedCatalog.InstalledBuild("vodka-0.5.2");
            if(install && family==null)throw new IOException("No VODKA package recipe in this launcher.");
            var release=install?VodkaSetup.PinnedPublisherUpgrade():null;
            var uncached=await System.Threading.Tasks.Task.Run(()=>packages.Where(p=>!ModUpdate.InCache(root,p.Value)).ToArray());
            long bytes=(install?release.assets[0].size:0)+uncached.Sum(p=>p.Value.communityAsset.size);
            string message="Prepare VODKA 0.5.5 with "+(names.Length==0?"no mods":String.Join(", ",names))+
                "?\n\n"+(bytes==0?"The build and selected mod payloads can be reused locally.":
                    String.Format("Listed download size: {0:0.0} MB.",bytes/1000000.0))+
                "\nAny missing runtime or mod dependencies are checked separately. Your older preset files and saves stay where they are.";
            if(MessageBox.Show(this,message,"Update & play",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
            if(install){

                status.Text="Downloading and verifying VODKA 0.5.5.";
                await System.Threading.Tasks.Task.Run(()=>PublisherRuntimeInstall.Install(root,family,release,release.assets[0]));
            }
            if(!await System.Threading.Tasks.Task.Run(()=>VodkaSetup.MatchesBuild(newExe,newId)))
                throw new IOException("LARP cannot verify the installed 0.5.5 engine. Your preset was not changed.");
            await System.Threading.Tasks.Task.Run(()=>{
                RuntimeReadiness.RepairForPlay(root,newId);
                foreach(var kv in packages){
                    var mod=StoryMod.Find(kv.Key);
                    if(mod==null)Menyoo.Install(root,newId,kv.Value);
                    else mod.Install(root,newId,kv.Value,Storage.AnyRuntime);
                }
                StoryMod.CheckLoaders(root,newId,candidate.Mod,candidate.AddOns);
            });
            // Resolve the composed target now, so a broken loader does not replace the working preset.
            var prepared=PresetInfo(candidate);
            ApplyLaunchMod(root,newId,prepared,candidate.Mod);
            StoryMod.Combine(root,newId,prepared,candidate.Mod,candidate.AddOns);
            if(!VodkaSetup.MatchesBuild(prepared.FileName,newId))throw new IOException("The composed mod runtime did not match the verified engine.");
            if(fromLastPlayed){
                var fallback=UpgradePreset(current,BuildMod(root,oldId));
                fallback.Build=oldId;
                if(String.IsNullOrWhiteSpace(current.Name))fallback.Name="VODKA 0.5.4";
                StoreSlot(slot,fallback);
            }
            StoreSlot(slot,candidate);
            Versions(version.Text);RefreshHomePresets(slot+1);
            status.Text="VODKA 0.5.5 prepared. Undo preset change restores the previous setup."+(install?await MaybeRecycleOlderBuildsAsync(newId):"");
        }catch(Exception ex){status.Text=ex.Message;return;}
        finally{busy=false;EnabledState();RefreshSetupStatus();}
        Launch(false,candidate,true);
    }
    void UndoHomePreset(){
        int slot=homePreset.SelectedIndex-1;if(busy || slot<0)return;
        try{
            var previous=PreviousSlot(slot);if(previous==null)return;
            StoreSlot(slot,previous);RefreshHomePresets(slot+1);RefreshSetupStatus();
            status.Text="Previous preset restored. Installed versions and saves were left alone.";
        }catch(Exception ex){status.Text=ex.Message;}
    }
    async System.Threading.Tasks.Task DownloadPresetMod(string build,string name,Form owner,Release chosen=null){
        var item=StoryMod.Find(name);
        if(item==null && name!="Menyoo")throw new IOException("unknown mod");
        var release=chosen??await System.Threading.Tasks.Task.Run(()=>item==null?Menyoo.Latest():item.Latest());
        string installed=item==null?Menyoo.Installed(root,build):item.Installed(root,build);
        if(!ModUpdate.Newer(installed,release.tag_name))return;
        if(Storage.AnyRuntime())throw new IOException("close the game before downloading mods");
        bool reviewed=item==StoryMod.ViseMenu && release.tag_name==item.Latest().tag_name;
        string prompt="Install "+name+" "+release.tag_name+" for "+BuildCaption(build)+" from "+ModUpdate.Repository(name)+"?"+
            (reviewed?"":"\r\n\r\nThis "+(release.prerelease?"publisher prerelease":"publisher version")+" has not been reviewed by the launcher project. Its SHA-256 will be checked against the publisher’s release.")+
            "\r\n\r\nThis installs third-party code in a separate runtime copy."+(item==null?"":item.DependencyNote(build));
        if(MessageBox.Show(owner,prompt,"mod download",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)throw new OperationCanceledException("download cancelled");
        await System.Threading.Tasks.Task.Run(()=>{if(item==null)Menyoo.Install(root,build,release);else item.Install(root,build,release,Storage.AnyRuntime);});
    }
    async void EditPreset(int slot) {
        using(var dialog=new LauncherWindow{Text="edit preset "+(slot+1),Font=Font,BackColor=Color.Black,ForeColor=Color.WhiteSmoke,
                ClientSize=new Size(475,355),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,Padding=new Padding(14),AutoScroll=true};
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));dialog.Controls.Add(grid);
            Action<string,Control> row=(label,field)=>{int r=grid.RowCount++;grid.Controls.Add(new Label{Text=label,AutoSize=true,Anchor=AnchorStyles.Left},0,r);field.Dock=DockStyle.Fill;grid.Controls.Add(field,1,r);};
            var initial=slots[slot];
            var name=new TextBox{Text=initial.Name??"",MaxLength=32};row("name",name);
            var build=List();build.Items.Add("follow launcher");
            foreach(var item in version.Items)build.Items.Add(item);
            if(!String.IsNullOrEmpty(initial.Build) && !build.Items.Contains(initial.Build))build.Items.Add(initial.Build);
            build.SelectedIndex=0;SelectValue(build,initial.Build??"follow launcher");row("installed build",build);
            Describe(build,"Choose a build for this preset. Find more in Library → Download builds.");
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
            Action showAddon=delegate{
                if(extras.SelectedIndex<0){addonKey.Text="Select an add-on to see its shortcut.";return;}
                var addOn=StoryMod.AddOns[extras.SelectedIndex];
                string id=build.SelectedIndex==0?version.Text:build.Text;
                string loader=Packages.IsVersion(id)?addOn.LoaderFor(root,id):"";
                addonKey.Text=StoryMod.Shortcut(addOn.Name)+(loader.Length>0?"  ·  Includes "+loader:"");
            };
            extras.SelectedIndexChanged+=delegate{showAddon();};build.SelectedIndexChanged+=delegate{showAddon();};
            extras.SelectedIndex=0;
            Func<string[]> checkedNames=()=>extras.CheckedIndices.Cast<int>().Select(i=>StoryMod.AddOns[i].Name).ToArray();
            Func<string,ComboBox,string,ComboBox> choice=(label,source,value)=>{
                var box=List();box.Items.Add(Recommended);
                foreach(string item in source.Items)if(item!="Game setting")box.Items.Add(item);
                box.SelectedIndex=0;if(source==resolution)CustomSizes(box);SelectValue(box,value);row(label,box);return box;
            };
            var res=choice("resolution",resolution,initial.Resolution);var display=choice("display",mode,initial.Display);
            var machine=choice("console",console,initial.Console);var controls=choice("controls",input,initial.Input);
            var note=new Label{AutoSize=true,MaximumSize=new Size(435,0),Text="For more builds, open Library → Download builds."};
            int line=grid.RowCount++;grid.Controls.Add(note,0,line);grid.SetColumnSpan(note,2);
            var bar=new FlowLayoutPanel{AutoSize=true,WrapContents=true,Dock=DockStyle.Fill};
            line=grid.RowCount++;grid.Controls.Add(bar,0,line);grid.SetColumnSpan(bar,2);
            var download=Btn("download mods");bar.Controls.Add(download);
            Describe(download,"Download the selected trainer menu and add-ons for this build.");
            var reset=Btn("reset");var save=Btn("save");var start=Btn("save & launch");var cancel=Btn("cancel");
            start.UseMnemonic=false;bar.Controls.AddRange(new Control[]{reset,save,start,cancel});cancel.DialogResult=DialogResult.Cancel;dialog.CancelButton=cancel;cancel.Click+=delegate{dialog.Close();};
            var undo=Btn("previous preset");undo.Visible=File.Exists(PreviousSlotPath(slot));bar.Controls.Add(undo);
            Describe(undo,"Load the previous settings for this slot. Choose save to keep them or cancel to discard.");
            undo.Click+=delegate{
                try{
                    var previous=PreviousSlot(slot);if(previous==null)return;
                    name.Text=previous.Name??"";
                    build.SelectedIndex=0;if(!String.IsNullOrEmpty(previous.Build)){if(!build.Items.Contains(previous.Build))build.Items.Add(previous.Build);build.SelectedItem=previous.Build;}
                    var oldExtra=StoryMod.AddOns.FirstOrDefault(m=>m.Name==previous.Mod);
                    mod.SelectedItem=oldExtra!=null?"no mod":previous.Mod??"use build setting";
                    for(int i=0;i<extras.Items.Count;i++)extras.SetItemChecked(i,StoryMod.AddOns[i]==oldExtra || (previous.AddOns??new string[0]).Contains(StoryMod.AddOns[i].Name));
                    var boxes=new[]{res,display,machine,controls};var values=new[]{previous.Resolution,previous.Display,previous.Console,previous.Input};
                    for(int i=0;i<boxes.Length;i++){boxes[i].SelectedIndex=0;SelectValue(boxes[i],values[i]);}
                    note.Text="previous settings loaded · save to keep them";
                }catch(Exception ex){note.Text=ex.Message;}
            };
            download.Click+=async delegate{
                string id=build.SelectedIndex==0?version.Text:build.Text;
                try{
                    if(!Packages.IsVersion(id))throw new IOException("choose an installed build first");
                    string menu=mod.SelectedIndex==0?BuildMod(root,id):mod.Text;
                    StoryMod.CheckLoaders(root,id,menu,checkedNames());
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
                    string id=build.SelectedIndex==0?version.Text:build.Text;
                    if(Packages.IsVersion(id))StoryMod.CheckLoaders(root,id,mod.SelectedIndex==0?BuildMod(root,id):mod.Text,checkedNames());
                    StoreSlot(slot,new LaunchPreset{Name=name.Text.Trim(),Build=selected(build),AddOns=checkedNames(),Mod=mod.SelectedIndex==0?null:(string)mod.SelectedItem,Resolution=selected(res),Display=selected(display),Console=selected(machine),Input=selected(controls)});
                    RefreshHomePresets(slot+1);dialog.DialogResult=launch?DialogResult.Yes:DialogResult.OK;dialog.Close();
                }catch(Exception ex){note.Text=ex.Message;}
            };
            save.Click+=delegate{finish(false);};start.Click+=delegate{finish(true);};
            if(await Inline(dialog)==DialogResult.Yes)PlayHomeChoice();
        }
    }
}
