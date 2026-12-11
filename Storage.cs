using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

static class Storage {
    static readonly Regex Shader=new Regex(@"^[a-f0-9]{2}\\[a-f0-9]{62}$",RegexOptions.IgnoreCase);
    static readonly Regex Pipeline=new Regex(@"^(?:(?:blobs|blobs-pix)\\[a-f0-9]{2}\\[a-f0-9]{30}|created-pipelines\.bin|created-shaders\.bin|quad-pipelines\.txt)$",RegexOptions.IgnoreCase);
    public static string Resolve(string path,string cwd) {return Path.GetFullPath(Path.IsPathRooted(path)?path:Path.Combine(cwd,path));}
    internal static void NoLinks(string path) {
        for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)
            if(d.Exists && (d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("linked directory: "+d.FullName);
    }
    static IEnumerable<FileInfo> Files(DirectoryInfo root,bool strict) {
        if(!root.Exists)yield break;
        var pending=new Stack<DirectoryInfo>();pending.Push(root);
        while(pending.Count>0)foreach(var item in pending.Pop().EnumerateFileSystemInfos()){
            if((item.Attributes&FileAttributes.ReparsePoint)!=0){if(strict)throw new IOException("linked item: "+item.FullName);continue;}
            if(item is DirectoryInfo)pending.Push((DirectoryInfo)item);else yield return (FileInfo)item;
        }
    }
    static List<FileInfo> Candidates(string cache,string data,string gameFolder,string runtime) {
        if(String.Equals(cache.TrimEnd('\\'),Path.GetPathRoot(cache).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))throw new IOException("a drive root cannot be reset");
        var files=new List<FileInfo>();
        foreach(string kind in new[]{"pipelines","shaders"}) {
            string dir=Path.Combine(cache,kind);NoLinks(dir);
            string prefix=dir.TrimEnd('\\')+"\\";
            foreach(string p in new[]{data,gameFolder,runtime})if(!String.IsNullOrWhiteSpace(p)){
                string protectedPath=Path.GetFullPath(p).TrimEnd('\\')+"\\";
                if(prefix.StartsWith(protectedPath,StringComparison.OrdinalIgnoreCase) || protectedPath.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("cache overlaps a protected folder: "+p);
            }
            foreach(var f in Files(new DirectoryInfo(dir),true)) {
                if(!(kind=="shaders"?Shader:Pipeline).IsMatch(f.FullName.Substring(prefix.Length)))throw new IOException("unrecognized cache file; reset cancelled: "+f.FullName);
                files.Add(f);
            }
        }
        return files;
    }
    internal static bool AnyRuntime() {
        if(Warmup.Active)return true;
        var processes=RuntimeLayout.EngineNames.SelectMany(name=>Process.GetProcessesByName(Path.GetFileNameWithoutExtension(name))).ToArray();
        try{return processes.Any(p=>GameSession.IsEngineRunning(p.Id));}
        finally{foreach(var p in processes)p.Dispose();}
    }
    internal static long Reset(string cache,string data,string gameFolder,string runtime,Func<bool> inUse) {
        if(inUse())throw new IOException("end running larp sessions before resetting the shared cache");
        var files=Candidates(cache,data,gameFolder,runtime);
        if(inUse())throw new IOException("a larp session started; reset cancelled");
        long total=0;
        foreach(var file in files){long size=file.Length;file.Delete();total+=size;}
        return total;
    }
    static string Size(long n){return n<1024*1024?n.ToString("N0")+" bytes":n<1024L*1024*1024?(n/1048576.0).ToString("0.0")+" MiB":(n/1073741824.0).ToString("0.00")+" GiB";}
    public static bool Dialog(Form owner,string cache,string data,string game,string runtime,bool canStart){
        string gameDir=String.IsNullOrWhiteSpace(game)?null:Path.GetDirectoryName(Path.GetFullPath(game));
        using(var form=new LauncherWindow {Text="storage",ClientSize=new Size(750,350),StartPosition=FormStartPosition.CenterParent,BackColor=Color.Black,ForeColor=Color.White,Font=owner.Font}) {
            var list=new ListView {View=View.Details,Scrollable=false,ShowItemToolTips=true,Dock=DockStyle.Fill,FullRowSelect=true,BackColor=Color.FromArgb(24,24,24),ForeColor=Color.White,BorderStyle=BorderStyle.None};
            list.Columns.Add("location",125);list.Columns.Add("file size",105);list.Columns.Add("folder",490);
            foreach(string kind in new[]{"pipelines","shaders","images","dstorage"})list.Items.Add(new ListViewItem(new[]{kind,"…",Path.Combine(cache,kind)}));
            list.Items.Add(new ListViewItem(new[]{"saves / data","…",data}));
            if(runtime!=null)list.Items.Add(new ListViewItem(new[]{"selected runtime","…",runtime}));
            list.SizeChanged+=delegate{list.Columns[2].Width=Math.Max(100,list.ClientSize.Width-list.Columns[0].Width-list.Columns[1].Width-4);};
            foreach(ListViewItem item in list.Items)item.ToolTipText=item.SubItems[2].Text;
            var footer=new FlowLayoutPanel {Dock=DockStyle.Bottom,AutoSize=true};
            var reset=new LauncherButton{Text="clear + warm up",AutoSize=true,Enabled=false};
            var clear=new LauncherButton{Text="clear caches",AutoSize=true,Enabled=false};
            var open=new LauncherButton{Text="open folder",AutoSize=true};
            foreach(var b in new[]{open,clear,reset}){b.FlatStyle=FlatStyle.Flat;footer.Controls.Add(b);}
            var msg=new Label{Text="measuring file sizes…",Dock=DockStyle.Bottom,Height=42};form.Controls.Add(list);form.Controls.Add(msg);form.Controls.Add(footer);
            open.Click+=delegate{if(list.SelectedItems.Count>0){string dir=list.SelectedItems[0].SubItems[2].Text;if(Directory.Exists(dir))Process.Start("explorer.exe","\""+dir+"\"");}};
            bool deleting=false;form.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(deleting)e.Cancel=true;};
            form.Shown+=async delegate {
                var rows=list.Items.Cast<ListViewItem>().ToArray();long shared=0;bool measured=true;
                foreach(var row in rows){string dir=row.SubItems[2].Text;try{
                    long n=await Task.Run(()=>{NoLinks(dir);return Files(new DirectoryInfo(dir),false).Sum(f=>f.Length);});
                    if(form.IsDisposed)return;row.SubItems[1].Text=Size(n);if(row.Index<2)shared+=n;
                }catch(Exception ex){if(form.IsDisposed)return;row.SubItems[1].Text="unavailable";row.ToolTipText=ex.Message;if(row.Index<2)measured=false;}}
                msg.Text="pipeline + shader caches: "+Size(shared)+". shared by titles and builds using this cache. sizes are logical file sizes.";
                clear.Enabled=measured;reset.Enabled=measured && canStart;
            };
            EventHandler remove=async delegate(object sender,EventArgs args) {
                bool start=sender==reset;
                if(MessageBox.Show(form,"delete the pipeline and shader cache files below"+(start?", then start the selected game to warm up":"")+"? this affects every title sharing this cache.\n\n"+Path.Combine(cache,"pipelines")+"\n"+Path.Combine(cache,"shaders"),
                    "fresh warm-up",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                clear.Enabled=reset.Enabled=false;deleting=true;msg.Text="checking and clearing cache files…";
                try{long n=await Task.Run(()=>Reset(cache,data,gameDir,runtime,AnyRuntime));deleting=false;
                    if(start)form.DialogResult=DialogResult.OK;else{msg.Text="cleared "+Size(n);list.Items[0].SubItems[1].Text=list.Items[1].SubItems[1].Text="0 bytes";}}
                catch(Exception ex){msg.Text=ex.Message;clear.Enabled=true;reset.Enabled=canStart;}finally{deleting=false;}
            };
            clear.Click+=remove;reset.Click+=remove;
            return form.ShowDialog(owner)==DialogResult.OK;
        }
    }
}
