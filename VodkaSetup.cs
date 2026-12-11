using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

static class VodkaSetup {
    internal const string Build = "vodka-0.5.4";
    internal const string EngineSha256 = "a1cdb4bcc922100ee138f37417f5cfd5a1d8b52086bb39308131bcde8b663f77";
    internal const string NewBuild = "vodka-0.5.5";
    internal const string NewEngineSha256 = "19043e468089703b21f64eff8963138685ce194f60ef6ed1f82b6b791fe1e037";
    internal static string EngineFor(string build) {
        if(String.Equals(build,Build,StringComparison.OrdinalIgnoreCase))return EngineSha256;
        if(String.Equals(build,NewBuild,StringComparison.OrdinalIgnoreCase))return NewEngineSha256;
        return null;
    }
    internal static bool Supported(string build) {return EngineFor(build)!=null;}
    internal static string[] ReusableBins(string root,string build){
        if(!Supported(build))return new string[0];
        string sibling=build==Build?NewBuild:Build,engine=RuntimeLayout.Executable(root,sibling);
        return MatchesBuild(engine,sibling)?new[]{Path.GetDirectoryName(engine)}:new string[0];
    }
    internal static Release PinnedPublisherUpgrade(){
        var asset=new Asset{name="vodka-win64.zip",size=17181336,
            digest="sha256:a7d809ff99f24631cb1c5fc1fb583a1cd3e889ec0c46d1b867d0f00262e7e1f8",
            browser_download_url="https://github.com/skuza-oss/vodka/releases/download/v0.5.5/vodka-win64.zip"};
        return new Release{tag_name="v0.5.5",assets=new[]{asset}};
    }
    internal static readonly string[] GraphicsKeys = {
        "LARP_FRAME_GENERATION","LARP_FRAME_GENERATOR","LARP_XESS_FG","LARP_DLSS_INT8","LARP_DLSS_INT8_DIR",
        "LARP_DLSS_PATH","LARP_FSR_PATH","LARP_XESS_PATH","LARP_STREAMLINE_DIR","LARP_MFG_UNLOCKER"
    };
    const long ArchiveLimit = 512L * 1024 * 1024, FileLimit = 128L * 1024 * 1024;
    internal static string[][] ReadManifest() {
        using (var stream=typeof(VodkaSetup).Assembly.GetManifestResourceStream("VodkaRuntimes.tsv"))
        using (var reader=new StreamReader(stream)) return reader.ReadToEnd().Split('\n').Select(s=>s.TrimEnd('\r'))
            .Where(s=>s.Length!=0 && s[0]!='#').Select(s=>s.Split('\t')).ToArray();
    }
    static void RejectLink(string path) {
        try {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Setup does not write through a link: "+Path.GetFileName(path));
        } catch(FileNotFoundException) {} catch(DirectoryNotFoundException) {}
    }
    internal static string Target(string root,string relative) {
        string[] parts=relative.Split('/');
        if(parts.Any(p=>p.Length==0 || p=="." || p==".." || p.EndsWith(".") || p.EndsWith(" ") ||
            p.IndexOfAny(Path.GetInvalidFileNameChars())>=0))throw new IOException("Invalid runtime file path.");
        string target=Path.GetFullPath(root);
        for(var dir=new DirectoryInfo(target);dir!=null;dir=dir.Parent)RejectLink(dir.FullName);
        foreach(string part in parts){target=Path.Combine(target,part);RejectLink(target);}
        return target;
    }
    static bool Digest(string path,string sha){
        return File.Exists(path) && String.Equals(Imports.Hash(path),sha,StringComparison.OrdinalIgnoreCase);
    }
    internal static string Status(string bin,string[][] rows) {
        var paths=rows.Select(r=>Target(bin,r[5])).ToArray();
        if(paths.Select((p,i)=>Directory.Exists(p) || (File.Exists(p) && !Digest(p,rows[i][6]))).Any(x=>x))
            return "Different files present; not replaced";
        return paths.All(File.Exists)?"Verified":"Missing";
    }
    static void CopyBounded(Stream input,string file,long limit) {
        using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            var buffer=new byte[65536]; long total=0; int count;
            while((count=input.Read(buffer,0,buffer.Length))!=0){
                total+=count;if(total>limit)throw new IOException("Runtime download or archive member is too large.");
                output.Write(buffer,0,count);
            }
            if(total==0)throw new IOException("Empty runtime file.");
        }
    }
    static bool SafeUrl(Uri u) {
        return u!=null && u.Scheme=="https" && u.IsDefaultPort && u.UserInfo.Length==0 &&
            (u.Host=="github.com" || u.Host=="raw.githubusercontent.com" || u.Host=="media.githubusercontent.com" ||
             u.Host=="release-assets.githubusercontent.com" || u.Host=="api.nuget.org");
    }
    static void Download(string url,string file,string sha,long limit) {
        Uri u=new Uri(url);
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        for(int i=0;i<7;i++){
            if(!SafeUrl(u))throw new IOException("Unexpected runtime download host.");
            var q=(HttpWebRequest)WebRequest.Create(u);
            q.AllowAutoRedirect=false;q.UserAgent="LARP Launcher VODKA runtime setup";q.Timeout=45000;q.ReadWriteTimeout=45000;
            using(var response=(HttpWebResponse)q.GetResponse()){
                int status=(int)response.StatusCode;
                if(status>=300 && status<400){
                    if(!Uri.TryCreate(u,response.Headers["Location"],out u))throw new IOException("Invalid runtime redirect.");
                    continue;
                }
                if(status!=200 || response.ContentLength>limit)throw new IOException("Invalid runtime download size.");
                using(var input=response.GetResponseStream())CopyBounded(input,file,limit);
            }
            if(!Digest(file,sha))throw new IOException("Download did not match the pinned SHA-256.");
            return;
        }
        throw new IOException("Too many runtime download redirects.");
    }
    internal static void InstallComponent(string bin,string[][] rows) {
        InstallPinnedComponent(bin,"vodka.exe",EngineSha256,rows);
    }
    internal static bool MatchesEngine(string bin,string engine,string sha) {return Digest(Target(bin,engine),sha);}
    internal static void InstallPinnedComponent(string bin,string engine,string sha,string[][] rows, string[] reusable=null) {
        if(!MatchesEngine(bin,engine,sha))throw new IOException("The installed engine does not match this repair recipe.");
        string status=Status(bin,rows);
        if(status=="Verified")return;
        if(status!="Missing")throw new IOException("Existing files differ; nothing was overwritten.");
        string stage=Directory.CreateDirectory(Path.Combine(bin,".vodka-setup-"+Guid.NewGuid().ToString("N"))).FullName;
        var placed=new System.Collections.Generic.List<string>();
        try {
            var missing=rows.Where(r=>!File.Exists(Target(bin,r[5]))).ToArray();
            var files=new string[missing.Length];
            var first=rows[0];
            for(int i=0;i<missing.Length;i++){
                var row=missing[i];var file=files[i]=Path.Combine(stage,"file-"+i);
                foreach(string source in reusable??new string[0]){
                    string candidate=Target(source,row[5]);
                    if(!Digest(candidate,row[6]))continue;
                    using(var input=File.OpenRead(candidate))CopyBounded(input,file,FileLimit);
                    if(!Digest(file,row[6]))throw new IOException("Local runtime file changed during reuse.");
                    break;
                }
            }
            var archive=Path.Combine(stage,"archive.zip");
            if(files.Any(file=>!File.Exists(file)) && first[3].Length!=0)Download(first[2],archive,first[3],ArchiveLimit);
            using(var zip=File.Exists(archive)?ZipFile.OpenRead(archive):null){
                for(int i=0;i<missing.Length;i++){
                    var row=missing[i];var file=files[i];
                    if(File.Exists(file))continue;
                    if(zip==null)Download(row[2],file,row[6],FileLimit);
                    else {
                        var entry=zip.GetEntry(row[4]);
                        if(entry==null || entry.Length<=0 || entry.Length>FileLimit)throw new IOException("Verified archive lacks a required runtime file.");
                        using(var input=entry.Open())CopyBounded(input,file,FileLimit);
                        if(!Digest(file,row[6]))throw new IOException("Archive member did not match the pinned SHA-256.");
                    }
                }
            }
            if(Status(bin,rows)=="Different files present; not replaced")throw new IOException("Runtime files changed while downloading; retry after closing other installers.");
            for(int i=0;i<missing.Length;i++){
                string target=Target(bin,missing[i][5]);
                if(Digest(target,missing[i][6]))continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Move(files[i],target);placed.Add(target);
            }
        }catch{
            foreach(string path in placed)try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
            throw;
        }finally{Imports.CleanInstallDirectory(stage);}
    }
    internal static ProcessStartInfo ShaderPrepInfo(ProcessStartInfo info,string gameFile,string cache) {
        if(!Path.GetFileName(info.FileName).Equals("vodka.exe",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Shader prep requires the selected VODKA engine.");
        string bin=Path.GetDirectoryName(Path.GetFullPath(info.FileName));
        string game=Path.GetDirectoryName(Path.GetFullPath(gameFile));
        string gameArgument=game.EndsWith("\\",StringComparison.Ordinal)?game+"\\":game;
        info.Arguments="prepare-shaders \""+gameArgument+"\" --pipelines";
        info.WorkingDirectory=bin;
        info.EnvironmentVariables["LARP_GAME_DIR"]=game;
        info.EnvironmentVariables["LARP_CACHE_DIR"]=Path.GetFullPath(cache);
        info.EnvironmentVariables["LARP_SHADER_REPLACE"]=Path.Combine(bin,"shader-replace");
        info.EnvironmentVariables.Remove("LARP_DATA_DIR");
        return info;
    }
    internal static bool IsShaderPrepEngine(string exe) {return Digest(exe,EngineSha256);}
    // VODKA v0.5.4 and v0.5.5 share the pinned runtime download manifest.
    internal static bool MatchesBuild(string exe,string build) {
        var sha=EngineFor(build);
        return sha!=null && !String.IsNullOrWhiteSpace(exe) && Path.GetFileName(exe).Equals("vodka.exe",StringComparison.OrdinalIgnoreCase) && Digest(exe,sha);
    }
    // Apply after preset/mod routing. Core DLLs still resolve next to the actual executable.
    internal static bool FinalizePlay(ProcessStartInfo info,string build,string baseEngine) {
        return FinalizePlayWithReuse(info,build,baseEngine,null);
    }
    internal static bool FinalizePlayWithReuse(ProcessStartInfo info,string build,string baseEngine,string siblingEngine) {
        if(!MatchesBuild(info.FileName,build))return false;
        string bin=Path.GetDirectoryName(Path.GetFullPath(info.FileName));
        string shaders=Path.Combine(bin,"shader-replace");
        if(!Directory.Exists(shaders))
            throw new IOException("The selected VODKA executable has no shader-replace folder. Repair that build or its mod copy.");
        // Keep the meaning of relative user-supplied paths when changing working folder.
        foreach(string key in new[]{"LARP_DATA_DIR","LARP_CACHE_DIR","LARP_CONTROLS_INI","LARP_MNK_BINDINGS",
                "LARP_SHADER_REPLACE","LARP_DLSS_PATH","LARP_FSR_PATH","LARP_XESS_PATH","LARP_STREAMLINE_DIR","LARP_DLSS_INT8_DIR","LARP_MFG_UNLOCKER"}){
            string path=info.EnvironmentVariables[key];
            if(!String.IsNullOrWhiteSpace(path) && !Path.IsPathRooted(path))
                info.EnvironmentVariables[key]=Path.GetFullPath(Path.Combine(info.WorkingDirectory,path));
        }
        info.WorkingDirectory=bin;
        if(String.IsNullOrWhiteSpace(info.EnvironmentVariables["LARP_SHADER_REPLACE"]))
            info.EnvironmentVariables["LARP_SHADER_REPLACE"]=shaders;
        // Official optional assets can be shared from the exact base engine; mod snapshots need not be rebuilt.
        if(MatchesBuild(baseEngine,build)) SetEnvironment(info,build,Path.GetDirectoryName(baseEngine));
        SetEnvironment(info,build,bin);
        string sibling=build==Build?NewBuild:Build;
        if(MatchesBuild(siblingEngine,sibling))
            SetEnvironment(info,build,Path.GetDirectoryName(siblingEngine),true);
        if(String.IsNullOrWhiteSpace(info.EnvironmentVariables["LARP_LOG"]) &&
           String.IsNullOrWhiteSpace(info.EnvironmentVariables["RUST_LOG"]))
            info.EnvironmentVariables["LARP_LOG"]="info";
        info.EnvironmentVariables["NO_COLOR"]="1";
        return true;
    }
    internal static void SetEnvironment(ProcessStartInfo info,string build) {
        if(build!=NewBuild)SetEnvironment(info,build,Path.GetDirectoryName(info.FileName));
    }
    static void SetEnvironment(ProcessStartInfo info,string build,string bin,bool pinnedOnly=false) {
        if(!Supported(build))return;
        var files=new[]{
            new[]{"LARP_DLSS_PATH","dlss","nvngx_dlss.dll","DLSS"},
            new[]{"LARP_FSR_PATH","fsr","amd_fidelityfx_loader_dx12.dll","FSR"},
            new[]{"LARP_STREAMLINE_DIR","streamline","sl.interposer.dll","Streamline"},
            new[]{"LARP_XESS_PATH","xess","libxess.dll","XeSS"}
        };
        foreach(var f in files)
            if((!info.EnvironmentVariables.ContainsKey(f[0]) || String.IsNullOrEmpty(info.EnvironmentVariables[f[0]])) &&
               (build==NewBuild || pinnedOnly?VerifiedComponent(bin,f[3]):File.Exists(Path.Combine(bin,f[1],f[2]))))
                info.EnvironmentVariables[f[0]]=Path.GetFullPath(Path.Combine(bin,f[1]));
        var int8=info.EnvironmentVariables["LARP_DLSS_INT8"];
        if(build==NewBuild && !String.IsNullOrWhiteSpace(int8) && !int8.Equals("off",StringComparison.OrdinalIgnoreCase) &&
            String.IsNullOrWhiteSpace(info.EnvironmentVariables["LARP_DLSS_INT8_DIR"]) && VerifiedComponent(bin,"DLSSINT8"))
            info.EnvironmentVariables["LARP_DLSS_INT8_DIR"]=Path.GetFullPath(Path.Combine(bin,"dlss-int8"));
        string mfg=Path.Combine(bin,"mfg","MFGUnlocker.dll");
        if((!info.EnvironmentVariables.ContainsKey("LARP_MFG_UNLOCKER") || String.IsNullOrEmpty(info.EnvironmentVariables["LARP_MFG_UNLOCKER"])) &&
           Digest(mfg,"ae31d1d40ad47c017e7a61c94b40ee828475ebc544bf4a84711c70b7fa46db7c"))
            info.EnvironmentVariables["LARP_MFG_UNLOCKER"]=mfg;
    }
    static bool VerifiedComponent(string bin,string id) {
        try {return Status(bin,ReadManifest().Where(r=>r[0]==id).ToArray())=="Verified";}
        catch(IOException){return false;} catch(UnauthorizedAccessException){return false;}
    }
    internal static string MissingFrameGen(ProcessStartInfo info,string settingsPath) {
        var saved=new System.Collections.Generic.Dictionary<string,string>();
        try{if(File.Exists(settingsPath))saved=InputBindings.Read(File.ReadAllLines(settingsPath));}
        catch(IOException){}catch(UnauthorizedAccessException){}
        Func<string,string,string> setting=(env,key)=>{
            string value=info.EnvironmentVariables[env];
            if(String.IsNullOrWhiteSpace(value) || value=="default")saved.TryGetValue(key,out value);
            return (value??"").Trim().ToLowerInvariant();
        };
        string fg=setting("LARP_FRAME_GENERATION","frame_generation");
        string provider=setting("LARP_FRAME_GENERATOR","frame_generator");
        string xess=info.EnvironmentVariables["LARP_XESS_FG"];
        if(xess=="2x" || xess=="3x" || xess=="4x")provider="xess";
        else if(fg!="2x" && fg!="3x" && fg!="4x")return null;
        if(provider=="fsr")return MissingFiles(info,"LARP_FSR_PATH","amd_fidelityfx_loader_dx12.dll")?"AMD FidelityFX":null;
        if(provider=="xess")return MissingFiles(info,"LARP_XESS_PATH","libxess_fg.dll")?"Intel XeSS":null;
        if(provider!="" && provider!="dlss")return null;
        if(MissingFiles(info,"LARP_STREAMLINE_DIR","sl.interposer.dll","sl.dlss_g.dll","nvngx_dlssg.dll"))return "NVIDIA Streamline (DLSS Frame Generation)";
        var int8=info.EnvironmentVariables["LARP_DLSS_INT8"];
        return !String.IsNullOrWhiteSpace(int8) && !int8.Equals("off",StringComparison.OrdinalIgnoreCase) &&
            MissingFiles(info,"LARP_DLSS_INT8_DIR","dlssg_sm86.dll")?"DLSS INT8":null;
    }
    static bool MissingFiles(ProcessStartInfo info,string key,params string[] files) {
        string path=info.EnvironmentVariables[key];
        return String.IsNullOrWhiteSpace(path) || files.Any(file=>!File.Exists(Path.Combine(path,file)));
    }
}

sealed partial class Launcher {
    readonly Button vodkaRuntimes=Btn("VODKA runtime setup");
    void ShowVodkaSetup(string requested=null){
        if(busy)return;
        var builds=new[]{requested,HomeBuild(),version.Text,VodkaSetup.NewBuild,VodkaSetup.Build};
        var selected=builds.FirstOrDefault(id=>VodkaSetup.Supported(id) && File.Exists(RuntimeLayout.Executable(root,id)));
        if(selected==null){MessageBox.Show(this,"Install VODKA 0.5.4 or 0.5.5 from Publisher updates first.","VODKA runtime setup");return;}
        var bin=Path.GetDirectoryName(RuntimeLayout.Executable(root,selected));
        var engineSha=VodkaSetup.EngineFor(selected);
        var sibling=selected==VodkaSetup.Build?VodkaSetup.NewBuild:VodkaSetup.Build;
        var siblingExe=RuntimeLayout.Executable(root,sibling);
        var siblingBin=Path.GetDirectoryName(siblingExe);
        var reusable=VodkaSetup.MatchesEngine(siblingBin,"vodka.exe",VodkaSetup.EngineFor(sibling))?new[]{siblingBin}:new string[0];
        if(FindGameSessions(game.Text,HasPackage()?PackageExe:null).Count!=0){MessageBox.Show(this,"Close the game before installing runtimes.","VODKA runtime setup");return;}
        busy=true;EnabledState();ShowPublisherDetail();
        try{
            using(var dialog=new Form{Text=BuildCaption(selected)+" runtime setup",Width=760,Height=430,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false}){
                var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(14)};
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var intro=new Label{AutoSize=true,Dock=DockStyle.Fill,Text="Select missing components for "+BuildCaption(selected)+". Existing changed files are never overwritten.\nThird-party MFG and INT8 are optional and are not preselected."};
                var list=new ListView{Dock=DockStyle.Fill,View=View.Details,CheckBoxes=true,FullRowSelect=true,HeaderStyle=ColumnHeaderStyle.Nonclickable,Name="vodkaRuntimeComponents"};
                list.Columns.Add("Component",345);list.Columns.Add("Status",365);
                var result=new Label{AutoSize=true,Dock=DockStyle.Fill,MaximumSize=new System.Drawing.Size(700,0)};
                var install=new Button{AutoSize=true,Text="Install selected",Name="installVodkaComponents"};
                var check=new Button{AutoSize=true,Text="Recheck"};
                var close=new Button{AutoSize=true,Text="Close"};
                var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};actions.Controls.AddRange(new Control[]{install,check,close});
                panel.Controls.Add(intro,0,0);panel.Controls.Add(list,0,1);panel.Controls.Add(result,0,2);panel.Controls.Add(actions,0,3);dialog.Controls.Add(panel);
                var groups=VodkaSetup.ReadManifest().GroupBy(r=>r[0]).Select(g=>g.ToArray()).ToArray();
                bool working=false, matchingEngine=false;
                string[] states=new string[0];
                Func<int,bool> optional=i=>new[]{"MFG","DLSSINT8","DLSSRR"}.Contains(groups[i][0][0]);
                Action syncAction=()=>{
                    bool actionable=matchingEngine && list.CheckedItems.Cast<ListViewItem>().Any(i=>(string)i.Tag=="Missing");
                    bool allReady=matchingEngine && states.Length==groups.Length && states.Where((v,i)=>!optional(i)).All(v=>v=="Verified");
                    install.Enabled=!working && actionable;
                    install.Text=working?"Checking runtimes…":actionable?"Install selected":allReady?"Runtimes ready":"No fixes selected";
                };
                list.ItemCheck+=delegate(object sender,ItemCheckEventArgs args){
                    if(!matchingEngine || (string)list.Items[args.Index].Tag!="Missing")args.NewValue=CheckState.Unchecked;
                    if(dialog.IsHandleCreated && !dialog.IsDisposed)dialog.BeginInvoke(syncAction);
                };
                Func<Task> refresh=async ()=>{
                    matchingEngine=await Task.Run(()=>VodkaSetup.MatchesEngine(bin,"vodka.exe",engineSha));
                    states=matchingEngine?await Task.Run(()=>groups.Select(g=>VodkaSetup.Status(bin,g)).ToArray()):
                        groups.Select(g=>"Engine differs; not checked").ToArray();
                    list.BeginUpdate();
                    try{
                        list.Items.Clear();
                        for(int i=0;i<groups.Length;i++){
                            var item=new ListViewItem(groups[i][0][1]){Tag=states[i]};
                            item.SubItems.Add(states[i]=="Verified"?"✓ Ready":states[i]=="Missing" && optional(i)?"Optional — not installed":states[i]);
                            if(states[i]=="Verified")item.ForeColor=System.Drawing.Color.FromArgb(30,115,61);
                            list.Items.Add(item);item.Checked=states[i]=="Missing" && !optional(i);
                        }
                    }finally{list.EndUpdate();}
                };
                Func<Func<Task>,Task> run=async work=>{
                    if(working)return;
                    working=true;check.Enabled=close.Enabled=list.Enabled=false;syncAction();
                    try{await work();}catch(Exception ex){result.Text=ex.Message;}
                    finally{working=false;check.Enabled=close.Enabled=list.Enabled=true;syncAction();}
                };
                dialog.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(working)e.Cancel=true;};
                close.Click+=delegate{dialog.Close();};
                dialog.Shown+=async delegate{await run(refresh);};
                check.Click+=async delegate{await run(refresh);};
                install.Click+=async delegate{
                    var chosenComponents=list.CheckedItems.Cast<ListViewItem>().Where(i=>(string)i.Tag=="Missing").Select(i=>i.Index).ToArray();
                    if(chosenComponents.Length==0)return;
                    if(MessageBox.Show(dialog,"Download and verify these components for this VODKA install only?\n\n"+String.Join("\n",chosenComponents.Select(i=>groups[i][0][1])),
                        "Install VODKA components",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    await run(async ()=>{
                        if(FindGameSessions(game.Text,HasPackage()?PackageExe:null).Count!=0)throw new System.IO.IOException("Close the game first.");
                        foreach(int i in chosenComponents){int n=i;result.Text="Verifying "+groups[n][0][1]+"…";await Task.Run(()=>VodkaSetup.InstallPinnedComponent(bin,"vodka.exe",engineSha,groups[n],reusable));}
                        await refresh();result.Text="Selected components verified. Graphics settings were not changed.";
                    });
                };
                dialog.ShowDialog(this);
            }
        } finally {busy=false;EnabledState();ShowPublisherDetail();}
    }
}
