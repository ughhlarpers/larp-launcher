using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

using System.Windows.Forms;

internal static class ControllerPrompts {
    internal const string Build="vodka-0.5.5", Release="v0.8.11";
    internal const string Publisher="https://github.com/thyaguster/gta-vi-controller-icons-mod";
    const string Archive="GTA-VI-Controller-Icons-v0.8.11-Source";
    const string Sha="38e2a6e37c3e7f3a37b5e118f5029cb1eecfafcc189ef776e401b3ebe7d3a5d5";
    const long ArchiveBytes=2259441;
    internal const string GameSha="e95020b2fa4a721db3df59fdecf75621730ac559d8835252f6c3b658d5a08993";
    internal const string Keyboard="native-keys";
    internal static readonly string[] Packs={"original","xbox-color","ps-classic","switch-solid",Keyboard};
    internal static readonly string[] Captions={"Original (off)","Xbox · Color","PlayStation · Classic","Switch · Solid","Keyboard + Mouse · Match my binds"};
    static bool Match(string path,string sha){return File.Exists(path)&&String.Equals(Imports.Hash(path),sha,StringComparison.OrdinalIgnoreCase);}
    static string Owned(string root,string path){return VodkaSetup.Target(root,"profile/controller-prompts/"+path);}
    static string Setting(string root){return Owned(root,"preview-pack.txt");}
    internal static string Read(string root){
        var setting=Setting(root);
        if(!File.Exists(setting))return Packs[0];
        if(new FileInfo(setting).Length>60)throw new IOException("Controller Prompts setting could not be read.");
        string value=File.ReadAllText(setting);
        return Packs.Contains(value)?value:Packs[0];
    }
    internal static void Save(string root,string pack){
        if(!Packs.Contains(pack))throw new IOException("Choose a supported Controller Prompts style.");
        string target=Setting(root);
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        string temp=Owned(root,"setting-"+Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                var bytes=Encoding.ASCII.GetBytes(pack);stream.Write(bytes,0,bytes.Length);
            }
            if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static string Package(string root){
        string zip=Owned(root,Archive+".zip");
        if(File.Exists(zip)){
            if(new FileInfo(zip).Length!=ArchiveBytes || !Match(zip,Sha))throw new IOException("The cached Controller Prompts ZIP does not match v0.8.11. It was not used.");
            return zip;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(zip));
        string temp=Owned(root,"download-"+Guid.NewGuid().ToString("N")+".part");
        try{
            CuratedCatalog.DownloadExact(new Uri(Publisher+"/releases/download/"+Release+"/"+Archive+".zip"),temp,ArchiveBytes,Sha);
            File.Move(temp,zip);return zip;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static ZipArchiveEntry Member(ZipArchive zip,string name,long limit){
        var member=zip.GetEntry(name);
        if(member==null||member.Length<=0||member.Length>limit)throw new IOException("Controller Prompts archive is missing a reviewed file.");
        return member;
    }
    static void CopyMember(ZipArchiveEntry entry,string path){
        using(var source=entry.Open())using(var dest=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))source.CopyTo(dest);
    }
    internal static void Payload(string zip,string to,string pack){
        if(pack==Keyboard || !Packs.Skip(1).Contains(pack))throw new IOException("Unknown custom Controller Prompts style.");
        if(new FileInfo(zip).Length!=ArchiveBytes||!Match(zip,Sha))throw new IOException("Controller Prompts package verification failed.");
        using(var source=ZipFile.OpenRead(zip)){
            using(var render=Member(source,Archive+"/assets/art-packs.zip",2000000).Open())
            using(var memory=new MemoryStream()){
                render.CopyTo(memory);memory.Position=0;
                using(var art=new ZipArchive(memory,ZipArchiveMode.Read))CopyMember(Member(art,pack+".bin",131072),Path.Combine(to,"larp-button-icons.art"));
            }
            CopyMember(Member(source,Archive+"/payload/button-icons-dxgi.dll",1000000),Path.Combine(to,"dxgi.dll"));
        }
        File.WriteAllText(Path.Combine(to,"larp-button-icons.ini"),"style=Pack\r\npack="+pack+"\r\n",Encoding.ASCII);
    }
    internal static void CheckInput(string root,string engine){
        string full=Path.GetFullPath(engine);
        if(!full.StartsWith(Path.GetFullPath(root).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Controller Prompts preview requires a launcher-managed runtime.");
        string bin=Path.GetDirectoryName(full);Storage.NoLinks(bin);
        if((File.GetAttributes(full)&FileAttributes.ReparsePoint)!=0 || !VodkaSetup.MatchesBuild(full,Build))
            throw new IOException("Controller Prompts requires the exact verified VODKA 0.5.5 engine.");
        foreach(string name in new[]{"dxgi.dll","button-icons-chain.dll","larp-button-icons.ini","larp-button-icons.art","button-icons-mod"})
            if(File.Exists(Path.Combine(bin,name))||Directory.Exists(Path.Combine(bin,name)))
                throw new IOException("This preset already uses a DXGI mod. Choose an isolated preset without it, or select Original under Controller Prompts. Nothing was overwritten.");
    }
    static bool Disabled(string setting){
        return new[]{"0","off","false","no"}.Contains((setting??"").Trim(),StringComparer.OrdinalIgnoreCase);
    }
    internal static string FindNativeBindings(string root,ProcessStartInfo info,string title){
        string path=info.EnvironmentVariables["LARP_MNK_BINDINGS"];
        if(!String.IsNullOrWhiteSpace(path)){
            path=Storage.Resolve(path,info.WorkingDirectory);
            if(!File.Exists(path))throw new IOException("The configured VODKA bindings file is missing. Choose Original or fix LARP_MNK_BINDINGS.");
            return path;
        }
        // Match the official launcher's game-folder override, then the engine's own search order.
        string bin=Path.GetDirectoryName(info.FileName);
        var candidates=new System.Collections.Generic.List<string>();
        candidates.Add(Path.Combine(Path.GetDirectoryName(title),"bindings.ini"));
        if(String.Equals(Path.GetFileName(bin),"bin",StringComparison.OrdinalIgnoreCase))
            candidates.Add(Path.Combine(Path.GetDirectoryName(bin),"bindings.ini"));
        candidates.Add(Path.Combine(bin,"bindings.ini"));
        candidates.Add(Path.Combine(Path.GetDirectoryName(RuntimeLayout.Executable(root,Build)),"bindings.ini"));
        string data=info.EnvironmentVariables["LARP_DATA_DIR"];
        if(String.IsNullOrWhiteSpace(data))data=info.EnvironmentVariables["LOCALAPPDATA"];
        if(!String.IsNullOrWhiteSpace(data))candidates.Add(Path.Combine(Storage.Resolve(data,info.WorkingDirectory),"larp","bindings.ini"));
        return candidates.FirstOrDefault(File.Exists);
    }
    internal static string ApplyKeyboard(string root,ProcessStartInfo info,string title){
        if(!Match(title,GameSha)||!VodkaSetup.MatchesBuild(info.FileName,Build))
            throw new IOException("Matching keyboard prompts require the verified VODKA 0.5.5 and game 1.0.2.1.");
        if(Disabled(info.EnvironmentVariables["LARP_MNK"]))
            throw new IOException("This preset explicitly turns off VODKA mouse and keyboard. Remove LARP_MNK=off or choose Original.");
        string custom=VodkaBindingEditor.PathFor(root);
        string source=File.Exists(custom)?custom:FindNativeBindings(root,info,title);
        byte[] original=null;
        if(source!=null){
            Storage.NoLinks(Path.GetDirectoryName(source));
            var binding=new FileInfo(source);
            if((binding.Attributes&FileAttributes.ReparsePoint)!=0||binding.Length>262144)
                throw new IOException("The existing keybindings could not be copied safely.");
            original=File.ReadAllBytes(source);
            if(original.Length>262144)throw new IOException("The existing keybindings are too large.");
            string text=new UTF8Encoding(false,true).GetString(original).TrimStart('\ufeff');
            string enabled=null;
            using(var reader=new StringReader(text)){
                string line;
                while((line=reader.ReadLine())!=null){
                    line=line.Split('#')[0];
                    int equals=line.IndexOf('=');
                    if(equals>0 && line.Substring(0,equals).Trim().Equals("Enabled",StringComparison.OrdinalIgnoreCase))
                        enabled=line.Substring(equals+1).Trim();
                }
            }
            if(Disabled(enabled))throw new IOException("Mouse and keyboard are disabled in your bindings.ini. The file was not changed.");
        }
        string path=Owned(root,"keyboard-snapshots/"+Guid.NewGuid().ToString("N")+"/bindings.ini");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        if(original!=null)using(var target=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))target.Write(original,0,original.Length);
        // If no INI exists the exact runtime creates its defaults at the private path.
        info.EnvironmentVariables["LARP_MNK_BINDINGS"]=path;
        info.EnvironmentVariables["LARP_PROMPTS"]="keys";
        return source;
    }
    internal static string Stage(string root,string engine,string title,string pack,Func<bool> inUse){
        if(inUse())throw new IOException("Close the game before preparing Controller Prompts.");
        CheckInput(root,engine);
        if(!Match(title,GameSha))throw new IOException("Controller Prompts v0.8.11 requires the exact supported game build (1.0.2.1).");
        string zip=Package(root), token=Guid.NewGuid().ToString("N");
        string parent=Owned(root,"test-runs");Directory.CreateDirectory(parent);
        if(Directory.EnumerateDirectories(parent,"run-*").Take(8).Count()>=8)
            throw new IOException("Controller Prompts preview reached its eight test copies. Select Original to play without creating another copy.");
        var drive=new DriveInfo(Path.GetPathRoot(parent));
        if(drive.AvailableFreeSpace<3L*1024*1024*1024)throw new IOException("Controller Prompts needs at least 3 GiB free for a test copy.");
        string stage=Owned(root,"test-runs/.stage-"+token), result=Owned(root,"test-runs/run-"+token);
        string bin=Path.GetDirectoryName(engine);
        Directory.CreateDirectory(stage);
        try{
            string payload=Directory.CreateDirectory(Path.Combine(stage,Build)).FullName;
            long bytes=0;
            foreach(string item in Directory.GetFileSystemEntries(bin)){
                string name=Path.GetFileName(item);
                if(new[]{"profile","data","saves","cache","caches","logs","captures","userfiles","pipelines","shaders"}.Contains(name,StringComparer.OrdinalIgnoreCase))continue;
                var attributes=File.GetAttributes(item);
                if((attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("A linked runtime item cannot be copied.");
                string output=Path.Combine(payload,name);
                Action<string,string> copy=(from,to)=>{
                    bytes+=new FileInfo(from).Length;
                    if(bytes>1024L*1024*1024)throw new IOException("This test copy exceeds 1 GiB; the original runtime is untouched.");
                    File.Copy(from,to);
                };
                if((attributes&FileAttributes.Directory)!=0)Menyoo.CopyFolder(item,output,copy);else copy(item,output);
            }
            if(!VodkaSetup.MatchesBuild(Path.Combine(payload,"vodka.exe"),Build))throw new IOException("The copied VODKA engine changed.");
            Payload(zip,payload,pack);
            if(inUse())throw new IOException("A game started while preparing the preview.");
            Directory.Move(stage,result);
            return Path.Combine(result,Build,"vodka.exe");
        }finally{Imports.CleanInstallDirectory(stage);}
    }
}
sealed partial class Launcher {
    void ShowControllerPrompts(){
        if(busy)return;
        try{
            using(var dialog=new LauncherWindow{Text="Controller Prompts · Preview",ClientSize=new Size(515,218),StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false,Font=Font,
                BackColor=LauncherStyle.Canvas,ForeColor=LauncherStyle.Text}){
                var layout=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,Padding=new Padding(14),WrapContents=false};
                var copy=new Label{Text="Choose the button icons for your next VODKA 0.5.5 session. Keyboard + Mouse uses your existing bindings and native VODKA keycaps. Custom controller styles never overwrite existing DXGI mods.",AutoSize=true,MaximumSize=new Size(468,0)};
                var style=new LauncherDropdown{DropDownStyle=ComboBoxStyle.DropDownList,Width=344,Name="controllerPromptStyle",
                    BackColor=LauncherStyle.Field,ForeColor=LauncherStyle.Text};
                style.Items.AddRange(ControllerPrompts.Captions);style.SelectedIndex=Array.IndexOf(ControllerPrompts.Packs,ControllerPrompts.Read(root));
                var buttons=new FlowLayoutPanel{AutoSize=true,WrapContents=true,MaximumSize=new Size(480,0)};
                var save=new LauncherButton{Text="Use this style",DialogResult=DialogResult.OK,AutoSize=true,Name="saveControllerPromptStyle"};
                var cancel=new LauncherButton{Text="Cancel",DialogResult=DialogResult.Cancel,AutoSize=true,Name="cancelControllerPrompts"};
                var upstream=new LinkLabel{Text="Controller Icons Mod · v0.8.11 source and credits",AutoSize=true,LinkColor=LauncherStyle.Accent};
                upstream.LinkClicked+=delegate{Process.Start(ControllerPrompts.Publisher+"/releases/tag/"+ControllerPrompts.Release);};
                var edit=new LauncherButton{Text="Edit keybindings",AutoSize=true,FlatStyle=FlatStyle.Flat,Name="editVodkaKeybindings",
                    ForeColor=LauncherStyle.Text,BackColor=LauncherStyle.Field};
                bool openBindings=false;
                edit.Click+=delegate{openBindings=true;dialog.DialogResult=DialogResult.Cancel;};
                buttons.Controls.AddRange(new Control[]{save,edit,cancel});
                layout.Controls.AddRange(new Control[]{copy,style,buttons,upstream});dialog.Controls.Add(layout);
                dialog.AcceptButton=save;dialog.CancelButton=cancel;
                if(dialog.ShowDialog(this)==DialogResult.OK){
                    ControllerPrompts.Save(root,ControllerPrompts.Packs[style.SelectedIndex]);
                    status.Text="Controller Prompts: "+ControllerPrompts.Captions[style.SelectedIndex]+".";
                }
                if(openBindings)ShowVodkaKeybindings();
            }
        }catch(Exception ex){status.Text="Controller Prompts: "+ex.Message;}
    }
}