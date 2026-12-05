using System;
using System.Collections.Generic;
using System.IO;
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
            return Install(Path.Combine(temp,"saves"),title,running);
        }finally{Directory.Delete(temp,true);}
    }
    public static string Install(string source,string title,Func<bool> running){
        if(running())throw new IOException("close the game before importing saves");
        source=Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar);
        if(Directory.Exists(Path.Combine(source,"saves")))source=Path.Combine(source,"saves");
        var parent=Directory.GetParent(source);
        if(parent!=null && Regex.IsMatch(parent.Name,@"^[0-9a-fA-F]{8}$") && !String.Equals(parent.Name,Path.GetFileName(title),StringComparison.OrdinalIgnoreCase))throw new IOException("the source belongs to another title");
        string dest=Path.Combine(title,"saves");
        Storage.NoLinks(source);Storage.NoLinks(dest);
        if((source+"\\").StartsWith(dest+"\\",StringComparison.OrdinalIgnoreCase) || (title+"\\").StartsWith(source+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("select a separate backup folder");
        Directory.CreateDirectory(title);
        string id=Guid.NewGuid().ToString("N"),stage=Path.Combine(title,".import-"+id);
        string backup=Path.Combine(title,"saves-backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+id.Substring(0,6));
        bool moved=false;
        try{
            Copy(new DirectoryInfo(source),stage,0);
            if(running())throw new IOException("a game started during import");
            if(Directory.Exists(dest)){Directory.Move(dest,backup);moved=true;}
            try{Directory.Move(stage,dest);}catch{if(moved)Directory.Move(backup,dest);throw;}
            return moved?backup:null;
        }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
}
