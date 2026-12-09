using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class Support {
    public static bool CreateLauncherShortcut(string desktop,string executable) {
        if(!Directory.Exists(desktop) || !File.Exists(executable))throw new IOException("desktop folder or launcher unavailable");
        string destination=Path.Combine(desktop,"LARP Launcher.lnk");
        if(File.Exists(destination))return false;
        string temp=Path.Combine(desktop,"LARP-"+Guid.NewGuid().ToString("N")+".lnk");
        dynamic shell=null,link=null;
        try {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            link=shell.CreateShortcut(temp);
            link.TargetPath=Path.GetFullPath(executable);
            link.IconLocation=Path.GetFullPath(executable)+",0";
            link.WorkingDirectory=Path.GetDirectoryName(Path.GetFullPath(executable));
            link.Description="Open LARP Launcher";
            link.Save();
            try {File.Move(temp,destination);}
            catch(IOException){if(File.Exists(destination))return false;throw;}
            return true;
        } finally {
            if((object)link!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject((object)link);
            if((object)shell!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject((object)shell);
            if(File.Exists(temp))File.Delete(temp);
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
