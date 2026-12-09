using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Drawing;

sealed class StoryMod {
    internal static readonly StoryMod Swap=new StoryMod("protagonist swap","Sweet-Victory/protagonist-swap-mod");
    internal static readonly StoryMod Kerosene=new StoryMod("kerosene","ACDevkit/Kerosene");
    internal readonly string Name,Repository;
    StoryMod(string name,string repo){Name=name;Repository=repo;}

    static string Home(string root,string build){
        if(!Packages.IsVersion(build))throw new IOException("choose an installed build first");
        return Path.Combine(root,"profile","story-mods",build);
    }
    string Folder(string root,string build){return Path.Combine(Home(root,build),Name);}
    static string Read(string path){return File.Exists(path)?File.ReadAllText(path).Trim():"";}
    static void Write(string path,string value){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+"."+Guid.NewGuid().ToString("N");
        try{File.WriteAllText(temp,value);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static StoryMod Selected(string root,string build){
        if(!Packages.IsVersion(build))return null;
        string name=Read(Path.Combine(Home(root,build),"selected"));
        return name==Kerosene.Name?Kerosene:null;
    }
    internal string Installed(string root,string build){
        string tag=Read(Path.Combine(Folder(root,build),"installed"));
        return ValidTag(tag)?tag:"";
    }
    static bool ValidTag(string tag){return Regex.IsMatch(tag??"",@"\A[a-zA-Z0-9][a-zA-Z0-9._-]{0,60}\z");}
    internal void Select(string root,string build,bool enabled){
        if(enabled && Installed(root,build)=="")throw new IOException("install the mod first");
        Write(Path.Combine(Home(root,build),"selected"),enabled?Name:"");
    }
    internal Release Latest(){
        using(var client=Packages.Client()){
            var r=new JavaScriptSerializer().Deserialize<Release>(client.DownloadString("https://api.github.com/repos/"+Repository+"/releases/latest"));
            if(r==null || r.draft || !ValidTag(r.tag_name))throw new IOException("no supported release found");
            string pattern=this==Swap?@"\AProtagonistSwapMod-[A-Za-z0-9._-]+\.zip\z":@"\AKerosene-[A-Za-z0-9._-]+-larp\.zip\z";
            r.communityAsset=(r.assets??new Asset[0]).SingleOrDefault(a=>Regex.IsMatch(a.name??"",pattern) &&
                a.browser_download_url=="https://github.com/"+Repository+"/releases/download/"+r.tag_name+"/"+a.name &&
                a.size>0 && a.size<256L*1024*1024 && Regex.IsMatch(a.digest??"",@"\Asha256:[0-9a-fA-F]{64}\z"));
            if(r.communityAsset==null)throw new IOException("no verified CNF package found");
            return r;
        }
    }
    internal void Install(string root,string build,Release release,Func<bool> running){
        string folder=Folder(root,build),original=Path.Combine(root,build);
        if(running())throw new IOException("close the game before installing a mod");
        if(!File.Exists(Path.Combine(IceAmd.Bin(original),"larp.exe")))throw new IOException("the selected runtime is missing");
        Directory.CreateDirectory(folder);
        using(new FileStream(Path.Combine(folder,"install.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
            string old=Installed(root,build),tag=release.tag_name;
            if(old==tag)return;
            string temp=Directory.CreateDirectory(Path.Combine(folder,".stage-"+Guid.NewGuid().ToString("N"))).FullName;
            try{
                string zip=Path.Combine(temp,"download.zip"),unpack=Path.Combine(temp,"unpack"),ready=Path.Combine(temp,"ready");
                var asset=release.communityAsset;
                using(var client=Packages.Client())client.DownloadFile(asset.browser_download_url,zip);
                if(new FileInfo(zip).Length!=asset.size || !asset.digest.Equals("sha256:"+Imports.Hash(zip),StringComparison.OrdinalIgnoreCase))
                    throw new IOException("mod download failed verification");
                Imports.Extract(zip,unpack);
                string runtime=Path.Combine(ready,build),bin=Path.Combine(runtime,"bin");
                Menyoo.CopyFolder(original,IceAmd.IsBuild(build)?runtime:bin,File.Copy);
                if(this==Swap){
                    File.Copy(Path.Combine(unpack,"for-CNF","winmm.dll"),Path.Combine(bin,"winmm.dll"));
                    if(old!=""){
                        string ini=Path.Combine(folder,old,build,"bin","protagonist-swap.ini");
                        if(File.Exists(ini))File.Copy(ini,Path.Combine(bin,"protagonist-swap.ini"),true);
                    }
                }else{
                    string mods=Path.Combine(runtime,"mods"),payload=Path.Combine(unpack,"mods");
                    if(Directory.Exists(mods) || !File.Exists(Path.Combine(payload,"ViceHook.dll")) || !File.Exists(Path.Combine(payload,"Kerosene.asi")) || !Directory.Exists(Path.Combine(payload,"Kerosene")))
                        throw new IOException("incompatible mods folder or incomplete Kerosene package");
                    File.Copy(Path.Combine(unpack,"bin","xinput1_4.dll"),Path.Combine(bin,"xinput1_4.dll"));
                    Menyoo.CopyFolder(payload,mods,File.Copy);
                    if(old!=""){
                        string settings=Path.Combine(folder,old,build,"mods","Kerosene","settings.ini");
                        if(File.Exists(settings))File.Copy(settings,Path.Combine(mods,"Kerosene","settings.ini"),true);
                    }
                }
                if(running())throw new IOException("close the game before finishing installation");
                const string marker=".story-mod-complete";
                File.WriteAllText(Path.Combine(runtime,marker),tag);
                Menyoo.Commit(ready,folder,tag,build,marker);
                Write(Path.Combine(folder,"installed"),tag);
            }finally{Imports.CleanInstallDirectory(temp);}
        }
    }
    internal void Apply(string root,string build,ProcessStartInfo info){
        string tag=Installed(root,build);
        string bin=Path.Combine(Folder(root,build),tag,build,"bin"),exe=Path.Combine(bin,"larp.exe");
        if(tag==""||!File.Exists(exe)||!File.Exists(Path.Combine(bin,this==Swap?"winmm.dll":"xinput1_4.dll")))
            throw new IOException("the mod runtime is incomplete. open story mods and turn it off");
        info.FileName=exe;
    }
}

sealed partial class Launcher {
    async Task KeroseneSettings(string build){
        using(var sheet=new LauncherWindow{Text="kerosene",Font=Font,BackColor=Color.Black,ForeColor=Color.WhiteSmoke}){
            var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12)};
            sheet.Controls.Add(panel);
            panel.Controls.Add(new Label{AutoSize=true,MaximumSize=new Size(540,0),Text="Kerosene for "+BuildCaption(build)+". Install it here, then choose it for this build or a preset."});
            var m=StoryMod.Kerosene;
            var state=new Label{AutoSize=true,MaximumSize=new Size(530,0)};
            Button installMod=Btn("check release"),use=Btn("use mod");
            panel.Controls.AddRange(new Control[]{state,installMod,use});

            Action refresh=()=>{
                string tag=m.Installed(root,build);bool active=StoryMod.Selected(root,build)==m;
                state.Text=(tag==""?"not installed":tag)+(active?" · selected for play":"");
                installMod.Text=tag==""?"install mod":"check for update";
                use.Enabled=tag!="";use.Text=active?"turn off":"use for play";
            };

            use.Click+=delegate{try{m.Select(root,build,StoryMod.Selected(root,build)!=m);refresh();}catch(Exception ex){state.Text=ex.Message;}};
            bool working=false;
            sheet.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(working)e.Cancel=true;};
            installMod.Click+=async delegate{
                if(working)return;
                working=true;panel.Enabled=false;
                try{
                    state.Text="checking GitHub…";
                    var release=await Task.Run(()=>m.Latest());
                    if(m.Installed(root,build)==release.tag_name){refresh();state.Text+=" · up to date";return;}
                    if(MessageBox.Show(sheet,"Install "+m.Name+" "+release.tag_name+" from "+m.Repository+" for "+BuildCaption(build)+"? This downloads third-party code and makes a separate runtime copy.","install mod",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){refresh();return;}
                    state.Text="downloading and verifying…";await Task.Run(()=>m.Install(root,build,release,Storage.AnyRuntime));refresh();
                }catch(Exception ex){state.Text=ex.Message;}finally{panel.Enabled=true;working=false;}
            };
            refresh();await Inline(sheet);
        }
    }
}
