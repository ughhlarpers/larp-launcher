using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

static class SaveImport {
    public static string TitleFolder(string game,string data){
        string dir=Path.GetDirectoryName(Path.GetFullPath(game));
        var xml=new XmlDocument{XmlResolver=null};
        using(var r=XmlReader.Create(Path.Combine(dir,"MicrosoftGame.config"),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit}))xml.Load(r);
        var node=xml.SelectSingleNode("/*/*[local-name()='TitleId']");
        string id=node==null?"":node.InnerText.Trim();
        if(!Regex.IsMatch(id,@"\A[0-9a-fA-F]{8}\z"))throw new IOException("could not identify the title from MicrosoftGame.config");
        return Path.Combine(Storage.Resolve(data,dir),id.ToUpperInvariant());
    }
    static void CheckVersion(DirectoryInfo version){
        var files=version.GetFiles();
        var manifest=files.SingleOrDefault(f=>f.Name=="manifest");
        if(manifest==null || manifest.Length>1024*1024)throw new IOException("missing or invalid save manifest");
        int fields=0;
        using(var reader=new BinaryReader(manifest.OpenRead())){
            while(reader.BaseStream.Position<reader.BaseStream.Length){
                uint size=reader.ReadUInt32();
                if(size>reader.BaseStream.Length-reader.BaseStream.Position)throw new IOException("incomplete save manifest");
                new UTF8Encoding(false,true).GetString(reader.ReadBytes((int)size));fields++;
            }
        }
        if(fields<2 || files.Length!=fields-1)throw new IOException("save blob count differs from manifest");
        for(int i=0;i<fields-2;i++)if(!File.Exists(Path.Combine(version.FullName,i.ToString())))throw new IOException("missing save blob "+i);
    }
    static readonly string[] Levels={@"^[0-9a-fA-F]{16}$",@"^[A-Za-z0-9_%\-]+$",@"^[A-Za-z0-9_%\-]*~[a-fA-F0-9]{16}$",@"^v[0-9]+$",@"^(manifest|[0-9]+)$"};
    static int Copy(DirectoryInfo src,string dest,int depth){
        Directory.CreateDirectory(dest);int count=0;
        foreach(var item in src.EnumerateFileSystemInfos()){
            bool directory=item is DirectoryInfo;
            if((item.Attributes&FileAttributes.ReparsePoint)!=0 || directory!=(depth<4) || !Regex.IsMatch(item.Name,Levels[depth]))throw new IOException("unexpected save entry: "+item.Name);
            string target=Path.Combine(dest,item.Name);
            if(directory)count+=Copy((DirectoryInfo)item,target,depth+1);
            else ((FileInfo)item).CopyTo(target);
        }
        if(depth==4){CheckVersion(new DirectoryInfo(dest));return 1;}
        if(count==0)throw new IOException("empty or incomplete LARP save folder");
        return count;
    }
    public static string InstallArchive(string archive,string title,Func<bool> running){
        if(!Path.GetFileName(title).Equals("7952987A",StringComparison.OrdinalIgnoreCase))throw new IOException("these debug saves are for title 7952987A");
        string temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"larp-save-"+Guid.NewGuid().ToString("N"))).FullName;
        try{
            Imports.Extract(archive,temp);
            return InstallCore(Path.Combine(temp,"saves"),title,running,true);
        }finally{Directory.Delete(temp,true);}
    }
    public static void Export(string title,string destination,Func<bool> running){
        if(running())throw new IOException("close the game before exporting saves");
        string id=Path.GetFileName(title),source=Path.Combine(title,"saves");
        if(!Regex.IsMatch(id,@"\A[0-9a-fA-F]{8}\z"))throw new IOException("invalid title folder");
        if(!Directory.Exists(source))throw new IOException("no saves found for this game yet");
        destination=Path.GetFullPath(destination);
        if(!Path.GetExtension(destination).Equals(".zip",StringComparison.OrdinalIgnoreCase) ||
            destination.StartsWith(Path.GetFullPath(title).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))
            throw new IOException("choose a ZIP outside the active game's data folder");
        Storage.NoLinks(source);
        string temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"larp-export-"+Guid.NewGuid().ToString("N"))).FullName;
        string archive=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Copy(new DirectoryInfo(source),Path.Combine(temp,id,"saves"),0);
            if(running())throw new IOException("the game started during export. close it and try again");
            ZipFile.CreateFromDirectory(temp,archive);
            if(File.Exists(destination))File.Replace(archive,destination,null);else File.Move(archive,destination);
        }finally{if(File.Exists(archive))File.Delete(archive);Imports.CleanInstallDirectory(temp);}
    }
    public static string RestoreZip(string archive,string title,Func<bool> running){
        if(running())throw new IOException("close the game before importing saves");
        string temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"larp-restore-"+Guid.NewGuid().ToString("N"))).FullName;
        try{
            Imports.Extract(archive,temp);
            string source=Path.Combine(temp,Path.GetFileName(title),"saves");
            if(!Directory.Exists(source))throw new IOException("this ZIP does not contain a launcher backup for this game");
            return Install(source,title,running);
        }finally{Imports.CleanInstallDirectory(temp);}
    }
    public static string Install(string source,string title,Func<bool> running){
        return InstallCore(source,title,running,false);
    }
    static string Previous(string title){return Path.Combine(title,"saves-before-debug");}
    public static bool HasPrevious(string title){
        string previous=Previous(title);
        Storage.NoLinks(previous);
        return Directory.Exists(previous) && Directory.EnumerateFileSystemEntries(previous).Any();
    }
    public static void RestorePrevious(string title,Func<bool> running){
        if(!HasPrevious(title))throw new IOException("there is no saved progress from before a debug checkpoint for this game");
        InstallCore(Previous(title),title,running,false);
    }
    static string InstallCore(string source,string title,Func<bool> running,bool debug){
        if(running())throw new IOException("close the game before changing saves");
        source=Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar);
        if(Directory.Exists(Path.Combine(source,"saves")))source=Path.Combine(source,"saves");
        var parent=Directory.GetParent(source);
        if(parent!=null && Regex.IsMatch(parent.Name,@"^[0-9a-fA-F]{8}$") && !String.Equals(parent.Name,Path.GetFileName(title),StringComparison.OrdinalIgnoreCase))throw new IOException("the source belongs to another title");
        string dest=Path.Combine(title,"saves");
        Storage.NoLinks(source);Storage.NoLinks(dest);
        if((source+"\\").StartsWith(dest+"\\",StringComparison.OrdinalIgnoreCase) || (title+"\\").StartsWith(source+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("select a separate backup folder");
        Directory.CreateDirectory(title);
        string id=Guid.NewGuid().ToString("N"),stage=Path.Combine(title,".s-"+id.Substring(0,12));
        string backup=Path.Combine(title,"saves-backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+id.Substring(0,6));
        string previous=Previous(title);
        Storage.NoLinks(previous);
        using(var saveLock=new FileStream(Path.Combine(title,".save-lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose)){
            bool protect=debug && !Directory.Exists(previous);
            bool retire=!debug && Directory.Exists(previous);
            string retired=Path.Combine(title,"backup-"+id.Substring(0,12));
            if(protect)backup=previous;
            bool moved=false,emptyMarker=false,archived=false;
            try{
                Copy(new DirectoryInfo(source),stage,0);
                if(running())throw new IOException("the game started. close it and try again");
                if(retire){Directory.Move(previous,retired);archived=true;}
                if(Directory.Exists(dest)){Directory.Move(dest,backup);moved=true;}
                else if(protect){Directory.CreateDirectory(previous);emptyMarker=true;}
                Directory.Move(stage,dest);
                return moved?backup:null;
            }catch{
                if(moved)Directory.Move(backup,dest);
                if(emptyMarker)Directory.Delete(previous);
                if(archived)Directory.Move(retired,previous);
                throw;
            }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
        }
    }
}

sealed partial class Launcher {
    async Task ChooseSave(bool bundled){
        if(Storage.AnyRuntime())throw new IOException("save and close the game first");
        string title=SaveImport.TitleFolder(game.Text,Support.DataRoot(overrides));
        if(bundled && Path.GetFileName(title)!="7952987A")throw new IOException("these debug saves are for title 7952987A");
        using(var page=new LauncherWindow{Text=bundled?"debug saves":"import saves",BackColor=Color.Black,ForeColor=Color.WhiteSmoke,Font=Font}){
            var list=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,Padding=new Padding(8)};
            for(int i=0;i<2;i++)list.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            page.Controls.Add(list);
            var hint=new Label{AutoSize=true,Margin=new Padding(4,8,4,12),Text=bundled?"choose a checkpoint to download. your progress is backed up before use.":"choose a launcher backup ZIP or an extracted saves folder."};
            list.Controls.Add(hint,0,0);list.SetColumnSpan(hint,2);
            int count=0;
            Func<string,Button> addButton=name=>{
                var button=Btn(name);button.Dock=DockStyle.Fill;
                int row=count/2+1;if(count%2==0)list.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                list.Controls.Add(button,count%2,row);count++;return button;
            };
            Action<string,Action> add=(name,action)=>{
                addButton(name).Click+=delegate{
                    try{action();}catch(Exception ex){MessageBox.Show(page,ex.Message,page.Text);}
                };
            };
            Action<string,Func<string>> use=(name,install)=>{
                if(MessageBox.Show(page,"Use "+name+"? Your current saves will be backed up first.","replace saves",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                string backup=install();page.Close();
                MessageBox.Show(this,backup==null?"saves are ready for your next launch":"saves are ready. your previous saves are in:\n"+backup,"saves");
            };
            if(bundled){
                bool installing=false;
                page.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(installing)e.Cancel=true;};
                foreach(var checkpoint in DebugCheckpoint.Catalog()){
                    string name=Regex.Replace(Path.GetFileNameWithoutExtension(checkpoint.FileName),@"^%(\d+)","$1%").TrimEnd('!');
                    addButton(name).Click+=async delegate{
                        if(installing || MessageBox.Show(page,"Use "+name+"? Your current saves will be backed up first.","use checkpoint",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                        installing=true;list.Enabled=false;hint.Text="getting "+name+"…";
                        try{
                            await Task.Run(()=>checkpoint.Install(root,title,Storage.AnyRuntime));
                        }catch(Exception ex){
                            hint.Text="could not load checkpoint. choose one to retry.";
                            MessageBox.Show(page,ex.Message,"debug saves");return;
                        }finally{installing=false;list.Enabled=true;}
                        page.Close();status.Text=name+" is ready for your next launch";
                    };
                }
            }else{
                add("choose backup zip",()=>{using(var pick=new OpenFileDialog{Filter="launcher save backup (*.zip)|*.zip"})
                    if(pick.ShowDialog(page)==DialogResult.OK)use(Path.GetFileName(pick.FileName),()=>SaveImport.RestoreZip(pick.FileName,title,Storage.AnyRuntime));});
                add("choose saves folder",()=>{using(var pick=new FolderBrowserDialog{Description="choose the saves folder to import",ShowNewFolderButton=false})
                    if(pick.ShowDialog(page)==DialogResult.OK)use(pick.SelectedPath,()=>SaveImport.Install(pick.SelectedPath,title,Storage.AnyRuntime));});
            }
            list.RowStyles.Add(new RowStyle(SizeType.AutoSize));list.RowCount=(count+1)/2+2;list.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            await Inline(page);
        }
    }
}
