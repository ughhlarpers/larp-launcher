using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class Support {
    sealed class ShortcutReceipt {
        public string Name {get;set;}
        public string Desktop {get;set;}
        public string Target {get;set;}
        public string Sha256 {get;set;}
        public string Icon {get;set;}
    }
    const string ShortcutMarker="Open LARP Launcher (matching badge)";
    static readonly StringComparer IgnorePath=StringComparer.OrdinalIgnoreCase;
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern void SHChangeNotify(int eventId,uint flags,string item,IntPtr unused);
    static string Fingerprint(byte[] bytes) {
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
    }
    static void NoReparseFile(string path) {
        try{
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("A linked shortcut or icon was left untouched.");
        }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
    }
    static bool Exists(string path){return File.Exists(path)||Directory.Exists(path);}
    static string ThemedLinkName(string executable) {
        return String.IsNullOrEmpty(LauncherIdentity.Suffix)?"LARP Launcher (Matching Badge).lnk":"LARP Launcher (Preview Badge).lnk";
    }
    static string AlternateThemedLinkName(string executable) {
        string name=Path.GetFileNameWithoutExtension(ThemedLinkName(executable));
        return name+" "+Fingerprint(Encoding.UTF8.GetBytes(executable.ToUpperInvariant())).Substring(0,8)+".lnk";
    }
    static bool IsPreviewShortcutName(string name,string executable){
        const string preview="LARP Launcher (Preview Badge)";
        string suffix=Fingerprint(Encoding.UTF8.GetBytes(executable.ToUpperInvariant())).Substring(0,8);
        return IgnorePath.Equals(name,preview+".lnk") || IgnorePath.Equals(name,preview+" "+suffix+".lnk");
    }
    static ShortcutReceipt LoadShortcutReceipt(string path,string desktop,string executable){
        NoReparseFile(path);
        if(!File.Exists(path))return null;
        var file=new FileInfo(path);
        if(file.Length>8192)throw new IOException("The shortcut receipt is too large. Existing shortcuts were not changed.");
        var receipt=new JavaScriptSerializer{MaxJsonLength=8192}.Deserialize<ShortcutReceipt>(File.ReadAllText(file.FullName));
        if(receipt==null || !IgnorePath.Equals(receipt.Desktop,desktop) || !IgnorePath.Equals(receipt.Target,executable) ||
            !(IgnorePath.Equals(receipt.Name,ThemedLinkName(executable)) || IgnorePath.Equals(receipt.Name,AlternateThemedLinkName(executable)) ||
              (String.IsNullOrEmpty(LauncherIdentity.Suffix) && IsPreviewShortcutName(receipt.Name,executable))) ||
            !CuratedCatalog.Hash(receipt.Sha256))
            throw new IOException("The shortcut receipt does not match this launcher and Desktop. Existing shortcuts were not changed.");
        return receipt;
    }
    static string WriteThemedIcon(string iconRoot,Color accent) {
        byte[] bytes=LauncherAppearance.BadgeIconBytes(accent);
        string fingerprint=Fingerprint(bytes);
        string name="larp-"+LauncherAppearance.Hex(accent).Substring(1).ToLowerInvariant()+"-"+fingerprint.Substring(0,12)+".ico";
        string path=Path.Combine(iconRoot,name);
        NoReparseFile(path);
        if(Exists(path)){
            var file=new FileInfo(path);
            if(!file.Exists || file.Length!=bytes.Length || !IgnorePath.Equals(Imports.Hash(path),fingerprint))
                throw new IOException("An existing badge file did not verify. It was not replaced.");
            return path;
        }
        string temp=Path.Combine(iconRoot,".badge-"+Guid.NewGuid().ToString("N")+".part");
        try {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))stream.Write(bytes,0,bytes.Length);
            try{File.Move(temp,path);}
            catch(IOException){
                NoReparseFile(path);
                if(!File.Exists(path)||!IgnorePath.Equals(Imports.Hash(path),fingerprint))throw;
            }
        }finally{if(File.Exists(temp))File.Delete(temp);}
        return path;
    }
    static void SaveShellLink(string path,string executable,string iconPath) {
        dynamic shell=null,link=null;
        try {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            link=shell.CreateShortcut(path);
            link.TargetPath=executable;
            link.IconLocation=iconPath+",0";
            link.WorkingDirectory=Path.GetDirectoryName(executable);
            link.Description=ShortcutMarker;
            link.Save();
        }finally{
            if((object)link!=null)Marshal.FinalReleaseComObject((object)link);
            if((object)shell!=null)Marshal.FinalReleaseComObject((object)shell);
        }
    }
    static bool OwnsCurrentShortcut(string path,ShortcutReceipt receipt){
        NoReparseFile(path);
        var f=new FileInfo(path);
        return receipt!=null && f.Exists && f.Length>0 && f.Length<=65536 && IgnorePath.Equals(Imports.Hash(path),receipt.Sha256);
    }
    // Only the explicitly requested shortcut, verified against its prior receipt, can be refreshed.
    // Updating IconLocation is supported by Explorer. We intentionally do not rewrite taskbar pins or change AppUserModelID.
    internal static string MatchingDesktopShortcut(string desktop,string executable,Color accent,bool allowCreate) {
        executable=Path.GetFullPath(executable);
        string launcher=Path.GetDirectoryName(executable);
        string iconRoot=Path.Combine(launcher,"profile","launcher-icons");
        string receiptFile=Path.Combine(iconRoot,"desktop-shortcut.json");
        if(!allowCreate && !File.Exists(receiptFile))return null;
        if(String.IsNullOrWhiteSpace(desktop) || !Directory.Exists(desktop) || !File.Exists(executable))
            throw new IOException("The launcher or Desktop folder could not be found.");
        desktop=Path.GetFullPath(desktop).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
        Storage.NoLinks(desktop);Storage.NoLinks(iconRoot);
        NoReparseFile(executable);
        var receipt=LoadShortcutReceipt(receiptFile,desktop,executable);
        string name=receipt==null?ThemedLinkName(executable):receipt.Name;
        string destination=Path.Combine(desktop,name);
        bool replacing=OwnsCurrentShortcut(destination,receipt);
        if(!allowCreate && !replacing){
            if(receipt!=null && Exists(destination))throw new IOException("The existing desktop shortcut was edited and was not changed.");
            return null;
        }
        if(!replacing && receipt!=null && String.IsNullOrEmpty(LauncherIdentity.Suffix) && IsPreviewShortcutName(receipt.Name,executable)){
            name=ThemedLinkName(executable); destination=Path.Combine(desktop,name);
        }
        if(!replacing && Exists(destination)){
            name=AlternateThemedLinkName(executable);
            destination=Path.Combine(desktop,name);
            if(Exists(destination))throw new IOException("Matching-badge shortcut names are already in use. Existing shortcuts were not changed.");
        }
        Directory.CreateDirectory(iconRoot);
        string iconPath=WriteThemedIcon(iconRoot,accent);
        if(replacing && IgnorePath.Equals(receipt.Icon,iconPath))return destination;
        string nonce=Guid.NewGuid().ToString("N");
        string stage=Path.Combine(desktop,".larp-"+nonce+".lnk");
        string backup=Path.Combine(desktop,".larp-"+nonce+".lnk.bak");
        string receiptStage=Path.Combine(iconRoot,".shortcut-"+nonce+".part");
        try{
            SaveShellLink(stage,executable,iconPath);
            var latest=new ShortcutReceipt{Name=name,Target=executable,Desktop=desktop,Sha256=Imports.Hash(stage),Icon=iconPath};
            File.WriteAllText(receiptStage,new JavaScriptSerializer().Serialize(latest));
            if(replacing){
                if(!OwnsCurrentShortcut(destination,receipt))throw new IOException("The desktop shortcut changed. Nothing was overwritten.");
                // Keep an exact backup to catch a concurrent replacement during the final file operation.
                File.Replace(stage,destination,backup);
                if(!OwnsCurrentShortcut(backup,receipt)){
                    if(OwnsCurrentShortcut(destination,latest)){File.Replace(backup,destination,null);throw new IOException("The shortcut changed while updating. Its previous contents were restored.");}
                    throw new IOException("The shortcut changed while updating. The previous contents were preserved in "+Path.GetFileName(backup)+".");
                }
                File.Delete(backup);
            }else File.Move(stage,destination);
            NoReparseFile(receiptFile);
            if(File.Exists(receiptFile))File.Replace(receiptStage,receiptFile,null);else File.Move(receiptStage,receiptFile);
            SHChangeNotify(replacing?0x2000:0x0002,0x0005,destination,IntPtr.Zero);
            return destination;
        }finally{
            if(File.Exists(stage))File.Delete(stage);
            if(File.Exists(receiptStage))File.Delete(receiptStage);
        }
    }
    public static string DataRoot(IDictionary<string,string> overrides) {
        string data;
        if(!overrides.TryGetValue("LARP_DATA_DIR",out data)) data=Environment.GetEnvironmentVariable("LARP_DATA_DIR");
        return String.IsNullOrWhiteSpace(data)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"larp","data"):data;
    }
    public static int Export(string dest,string data,string game) {
        var logs=Directory.Exists(data)?Directory.GetDirectories(data).Where(d=>Regex.IsMatch(Path.GetFileName(d),"^[0-9a-fA-F]{8}$"))
            .Select(d=>Path.Combine(d,"crashes.log")).Where(File.Exists).ToArray():new string[0];
        if(logs.Length==0) throw new IOException("no title crash logs found in "+data);
        string temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var zip=ZipFile.Open(temp,ZipArchiveMode.Create)) foreach(var file in logs) {
                using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                using(var reader=new StreamReader(input)) {
                    long skip=Math.Max(0,input.Length-1024*1024);
                    if(skip>0) {input.Position=skip;reader.ReadLine();}
                    string text=reader.ReadToEnd();
                    foreach(var item in new[]{new[]{Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"<user>"},new[]{game,"<game>"}}) {
                        if(String.IsNullOrWhiteSpace(item[0])) continue;
                        foreach(string value in new[]{item[0],item[0].Replace('\\','/')})
                            text=Regex.Replace(text,Regex.Escape(value),item[1],RegexOptions.IgnoreCase);
                    }
                    var e=zip.CreateEntry(Path.GetFileName(Path.GetDirectoryName(file))+"/crashes.log");
                    using(var writer=new StreamWriter(e.Open())) writer.Write(text);
                }
            }
            if(File.Exists(dest)) File.Replace(temp,dest,null); else File.Move(temp,dest);
        } finally {if(File.Exists(temp))File.Delete(temp);}
        return logs.Length;
    }
    public static Dictionary<string,string> Edit(IWin32Window owner,Dictionary<string,string> values) {
        using(var f=new LauncherWindow {Text="advanced settings",ClientSize=new Size(720,470),BackColor=Color.Black,ForeColor=Color.White,
            StartPosition=FormStartPosition.CenterParent,Font=LauncherStyle.Font(10)}) {
            var table=new DataGridView {Dock=DockStyle.Fill,BackgroundColor=Color.Black,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible=false,AllowUserToOrderColumns=false,EnableHeadersVisualStyles=false,BorderStyle=BorderStyle.None};
            table.DefaultCellStyle.BackColor=Color.FromArgb(30,30,30);table.DefaultCellStyle.ForeColor=Color.White;
            table.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(45,45,45);table.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
            table.Columns.Add("key","runtime option");table.Columns.Add("value","override");table.Columns.Add("hint","values");
            table.Columns[2].ReadOnly=true;
            var options=new SortedDictionary<string,string>();
            using(var reader=new StreamReader(typeof(Support).Assembly.GetManifestResourceStream("Options.tsv"))) {
                string line;while((line=reader.ReadLine())!=null){var parts=line.Split('\t');if(parts.Length==2)options[parts[0]]=parts[1];}
            }
            foreach(var k in values.Keys)if(!options.ContainsKey(k))options[k]="custom";
            foreach(var opt in options){string value; values.TryGetValue(opt.Key,out value);table.Rows.Add(opt.Key,value,opt.Value);}
            var save=new LauncherButton {Text="save",Dock=DockStyle.Bottom,Height=38,BackColor=Color.FromArgb(36,36,36),FlatStyle=FlatStyle.Flat};
            var msg=new Label{Text="blank uses the runtime default. add a row for a fork-specific LARP_ option.",Dock=DockStyle.Top,Height=32};
            f.Controls.Add(table);f.Controls.Add(save);f.Controls.Add(msg);
            var result=new Dictionary<string,string>();
            save.Click+=delegate {table.EndEdit();result.Clear();foreach(DataGridViewRow row in table.Rows){
                string val=Convert.ToString(row.Cells[1].Value).Trim();if(val.Length==0)continue;
                string key=Convert.ToString(row.Cells[0].Value).Trim().ToUpperInvariant();
                if(!Regex.IsMatch(key,"^LARP_[A-Z0-9_]+$") || new[]{"LARP_GAME_DIR","LARP_RESOLUTION","LARP_CONTROLS","LARP_DISPLAY_MODE"}.Contains(key) || result.ContainsKey(key)){
                    msg.Text="use a unique LARP_ option; game, resolution, controls and display have dedicated fields.";return;}
                result.Add(key,val);
            }f.DialogResult=DialogResult.OK;};
            LauncherStyle.PageGrid(table);return f.ShowDialog(owner)==DialogResult.OK?result:values;
        }
    }
}
