using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;

static class IceAmd {
    internal const string Repo="iceboerg00/larp-amd";
    internal const string Prefix="iceboerg-";
    internal static bool IsBuild(string id){
        return Regex.IsMatch(id??"", @"\Aiceboerg-[0-9]{1,4}(?:\.[0-9]{1,4}){1,3}\z");
    }
    internal static string Bin(string folder){
        return IsBuild(Path.GetFileName(folder))?Path.Combine(folder,"bin"):folder;
    }
    internal static string BuildId(string exe){
        var folder=new DirectoryInfo(Path.GetDirectoryName(exe));
        return folder.Name.Equals("bin",StringComparison.OrdinalIgnoreCase) && folder.Parent!=null && Packages.IsVersion(folder.Parent.Name)?folder.Parent.Name:folder.Name;
    }
    internal static List<Release> Releases(){
        var list=new List<Release>();
        foreach(var row in Packages.CommunityReleases(RuntimeSource.ByAdapter("ice-amd"))){
            var tag=Regex.Match(row.tag_name,@"\A(?:v[0-9]{4}\.[0-9]{2}\.[0-9]{2}-)?amd-([0-9]{1,4}(?:\.[0-9]{1,4}){1,3})\z");
            if(!tag.Success)continue;
            string v=tag.Groups[1].Value;
            if(row.communityAsset.name!="larp-amd-"+v+".zip" && row.communityAsset.name!="larp-amd-fix-"+v+".zip")continue;
            row.iceBuild=Prefix+v;row.name="larp-amd "+v+" · Windows Radeon";list.Add(row);
        }
        return list.OrderByDescending(r=>new Version(r.iceBuild.Substring(Prefix.Length))).ToList();
    }
    internal static void Install(string root,Release release){
        if(!IsBuild(release.iceBuild) || release.source!=RuntimeSource.ByAdapter("ice-amd"))throw new IOException("unknown AMD package");
        var dir=Directory.CreateDirectory(Path.Combine(root,".install-"+Guid.NewGuid().ToString("N"))).FullName;
        try{
            var asset=release.communityAsset;
            string zip=Path.Combine(dir,"download.zip"), unpack=Path.Combine(dir,"package");
            var reviewed=CuratedCatalog.Verify(release);CuratedCatalog.Download(release,zip);
            Imports.Extract(zip,unpack);
            var bins=Directory.GetFiles(unpack,"larp.exe",SearchOption.AllDirectories);
            if(bins.Length!=1)throw new IOException("expected one Windows runtime");
            var bin=new FileInfo(bins[0]).Directory;
            if(bin.Name!="bin" || bin.Parent==null || !File.Exists(Path.Combine(bin.Parent.FullName,"options.ini")) ||
               !File.Exists(Path.Combine(bin.FullName,"D3D12","D3D12Core.dll")) || !Directory.GetFiles(Path.Combine(bin.FullName,"shader-replace"),"*.dxil").Any())
                throw new IOException("incomplete Radeon package");
            Imports.CheckWindowsBinary(bins[0]);
            if(!String.Equals(Imports.Hash(bins[0]),reviewed.BinSha,StringComparison.OrdinalIgnoreCase))throw new IOException("AMD runtime does not match the reviewed executable.");
            Directory.Move(bin.Parent.FullName,Path.Combine(root,release.iceBuild));
        }finally{Imports.CleanInstallDirectory(dir);}
    }
    internal static ProcessStartInfo Panel(string root,string id){
        if(!IsBuild(id))throw new IOException("choose an installed iceboerg00 build");
        string folder=Path.Combine(root,id), script=Path.Combine(folder,"bin","launcher.ps1");
        if(!File.Exists(script))throw new IOException("this release does not include the AMD control panel");
        return new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -STA -File \""+script+"\""){WorkingDirectory=folder,UseShellExecute=false,CreateNoWindow=true};
    }

    // key, value which leaves the runtime default in effect, environment variable.
    static readonly string[] switches={
        "frame_rate default FRAME_RATE","wave_lanes default HOST_MAX_WAVE","darner_mouse off MNK",
        "fsr_fg_version default FSR_FG_VERSION","gpu_debug off D3D12_DRED","pipeline_wait full PIPELINE_WAIT_MS",
        "cpu_cores fast CORES","compile_threads default PRELOAD_THREADS","leave_out none LEAVE_OUT",
        "fg_hudless on FG_HUDLESS","heap_nonuniform default HEAP_NONUNIFORM","mesh_counts default MESH_COUNTS",
        "no_live_quads default NO_LIVE_QUADS","amd_leave_out default AMD_LEAVE_OUT","defer_discards off DEFER_DISCARDS",
        "pipeline_hold all PIPELINE_HOLD","fg_proxy off FSR_FG_PROXY","game_taa auto KEEP_GAME_TAA",
        "bindings_only off BINDINGS_ONLY","prompts auto PROMPTS","antilag2 menu ANTILAG2","heap_first_lane default HEAP_FIRST_LANE",
        "audio_gain default DSP_GAIN","audio_reverb on DSP_CONVOLVE","byte_views default BYTE_VIEWS"
    };
    static readonly Dictionary<string,string[]> catalog=ReadCatalog();
    static Dictionary<string,string[]> ReadCatalog(){
        var rows=new Dictionary<string,string[]>();
        using(var r=new StreamReader(typeof(IceAmd).Assembly.GetManifestResourceStream("AmdOptions.tsv"))){string line;while((line=r.ReadLine())!=null){var fields=line.Split('\t');rows.Add(fields[0],fields);}}
        return rows;
    }
    internal static bool ValidOption(string key,string value){string[] row;return catalog.TryGetValue(key,out row) && value!=null && value.Length<=4096 && Regex.IsMatch(value,@"\A(?:"+row[2]+@")\z");}
    internal static void ApplyOptions(ProcessStartInfo info){
        string bin=Path.GetDirectoryName(info.FileName), folder=Directory.GetParent(bin).FullName;
        var settings=InputBindings.Read(File.ReadAllLines(Path.Combine(folder,"options.ini")));
        info.WorkingDirectory=folder; // Darner resolves bindings.ini here.
        info.EnvironmentVariables["LARP_FSR_PATH"]=Path.Combine(bin,"fsr");
        info.EnvironmentVariables["LARP_DLSS_PATH"]=Path.Combine(bin,"dlss");
        foreach(var spec in switches){
            var parts=spec.Split(' ');string value;
            if(!settings.TryGetValue(parts[0],out value) || value=="default" || value==parts[1])continue;
            if(value=="on" || value=="keep")value="1";else if(value=="off")value="0";
            info.EnvironmentVariables["LARP_"+parts[2]]=value;
        }
        string budget;
        if(settings.TryGetValue("stream_budget",out budget) && budget!="default"){
            if(!Regex.IsMatch(budget,@"\A[1-9][0-9]{0,6}\z"))throw new IOException("stream_budget must be a positive number of MB or default");
            info.Arguments+=" --stream-budget "+budget;
        }
        string choice;
        if(settings.TryGetValue("shader_replace",out choice) && choice=="off")
            info.EnvironmentVariables["LARP_SHADER_REPLACE"]=Directory.CreateDirectory(Path.Combine(bin,"shader-replace-none")).FullName;
        if(settings.TryGetValue("xess_fg",out choice) && Regex.IsMatch(choice,"^[234]$") &&
            File.Exists(Path.Combine(bin,"xess","libxess_fg.dll")) && File.Exists(Path.Combine(bin,"xess","libxell.dll"))){
            info.EnvironmentVariables["LARP_XESS_PATH"]=Path.Combine(bin,"xess");
            info.EnvironmentVariables["LARP_XESS_FG"]=choice;
        }
        info.Arguments+=" -- -skipToIIS";
    }

    static void InstallXess(string folder){
        const string url="https://github.com/intel/xess/releases/download/v3.0.2/XeSS_SDK_3.0.2.zip";
        const string digest="88b8a373f30e33f3558a77a93e634f11b8132fc3047ea1a8edeead32b8471990";
        string bin=Bin(folder),dest=Path.Combine(bin,"xess");
        string temp=Directory.CreateDirectory(Path.Combine(bin,".xess-"+Guid.NewGuid().ToString("N"))).FullName;
        try{
            if(Directory.Exists(dest))throw new IOException("an XeSS folder already exists in this build");
            string zip=Path.Combine(temp,"sdk.zip");
            using(var client=Packages.Client())client.DownloadFile(url,zip);
            if(Imports.Hash(zip)!=digest)throw new IOException("Intel SDK checksum mismatch");
            string stage=Directory.CreateDirectory(Path.Combine(temp,"files")).FullName;
            using(var archive=ZipFile.OpenRead(zip)){
                foreach(string path in new[]{"bin/libxess_fg.dll","bin/libxell.dll","LICENSE.txt"}){
                    var entry=archive.GetEntry(path);
                    if(entry==null)throw new IOException("missing Intel SDK file: "+path);
                    entry.ExtractToFile(Path.Combine(stage,path=="LICENSE.txt"?"LICENSE-XeSS.txt":Path.GetFileName(path)));
                }
            }
            Directory.Move(stage,dest);
        }finally{Imports.CleanInstallDirectory(temp);}
    }
    internal static void Edit(Form owner,string root,string id,string game){
        string folder=Path.Combine(root,id), path=Path.Combine(folder,"options.ini");
        string[] original=File.ReadAllLines(path);
        var values=InputBindings.Read(original);
        using(var f=new LauncherWindow{Text="Radeon build settings",ClientSize=new Size(675,490),Font=owner.Font,
            StartPosition=FormStartPosition.CenterParent,BackColor=Color.Black,ForeColor=Color.White}){
            var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
                RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=Color.Black};
            grid.Columns.Add("key","option");grid.Columns.Add("value","this build");grid.Columns[0].ReadOnly=true;
            var comments=new List<string>();var tips=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(string line in original){
                string s=line.Trim();
                if(s.StartsWith(";"))comments.Add(s.Substring(1).Trim());
                else{
                    int eq=s.IndexOf('=');
                    if(eq>0)tips[s.Substring(0,eq).Trim()]=String.Join(" ",comments);
                    comments.Clear();
                }
            }
            if(id=="iceboerg-4.6")foreach(var row in catalog.Values)if(!values.ContainsKey(row[0]))values.Add(row[0],row[1]);
            foreach(var pair in values){int i=grid.Rows.Add(pair.Key,pair.Value);string tip;
                if(tips.TryGetValue(pair.Key,out tip))grid.Rows[i].Cells[0].ToolTipText=tip;}
            var help=new Label{Dock=DockStyle.Top,Height=70,Padding=new Padding(6),Text="Select an option for details."};
            grid.SelectionChanged+=delegate{if(grid.CurrentCell!=null)help.Text=grid.Rows[grid.CurrentCell.RowIndex].Cells[0].ToolTipText;};
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true};
            var save=new LauncherButton{Text="save",AutoSize=true};var panel=new LauncherButton{Text="open full AMD control panel",AutoSize=true,
                Enabled=File.Exists(Path.Combine(folder,"bin","launcher.ps1"))};
            var xess=new LauncherButton{Text="install Intel XeSS",AutoSize=true,Enabled=!Directory.Exists(Path.Combine(folder,"bin","xess"))};
            bool downloading=false;
            xess.Click+=async delegate{
                if(MessageBox.Show(f,"Download Intel’s 77 MB XeSS SDK for this build? The launcher verifies the pinned SHA-256 and installs two DLLs and their license.","Intel XeSS",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                downloading=true;bar.Enabled=false;help.Text="downloading Intel XeSS…";
                try{await Task.Run(()=>InstallXess(folder));help.Text="XeSS ready for this build";xess.Enabled=false;}
                catch(Exception ex){help.Text=ex.Message;}
                finally{downloading=false;bar.Enabled=true;}
            };
            f.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(downloading)e.Cancel=true;};
            var cancel=new LauncherButton{Text="cancel",DialogResult=DialogResult.Cancel};f.CancelButton=cancel;
            save.Click+=delegate{try{
                grid.EndEdit();var edits=new Dictionary<string,string>();
                foreach(DataGridViewRow row in grid.Rows){
                    string key=(string)row.Cells[0].Value,v=Convert.ToString(row.Cells[1].Value).Trim();
                    if(values[key]==v)continue;
                    if(!ValidOption(key,v))throw new IOException("invalid value for "+key);
                    edits[key]=v;
                }
                if(edits.Count>0){
                    if(!File.ReadAllLines(path).SequenceEqual(original))throw new IOException("settings changed on disk; reopen this editor");
                    string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try{File.WriteAllLines(tmp,InputBindings.Merge(original,edits),new System.Text.UTF8Encoding(false));File.Replace(tmp,path,null);}
                    finally{if(File.Exists(tmp))File.Delete(tmp);}
                }
                f.DialogResult=DialogResult.OK;
            }catch(Exception ex){help.Text=ex.Message;}};
            panel.Click+=delegate{try{
                if(File.Exists(game) && String.Equals(Path.GetFileName(game),"game_scarlett_master.exe",StringComparison.OrdinalIgnoreCase) && !File.Exists(Path.Combine(folder,"game-dir.txt")))
                    File.WriteAllText(Path.Combine(folder,"game-dir.txt"),Path.GetDirectoryName(Path.GetFullPath(game)));
                Process.Start(Panel(root,id));f.Close();
            }catch(Exception ex){help.Text=ex.Message;}};
            bar.Controls.AddRange(new Control[]{save,panel,xess,cancel});f.Controls.Add(grid);f.Controls.Add(help);f.Controls.Add(bar);
            LauncherStyle.PageGrid(grid);f.ShowDialog(owner);
        }
    }
}
