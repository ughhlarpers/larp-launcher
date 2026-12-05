using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

static class BuildTools {
    static readonly string Programs=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
    static readonly string VsInstaller=Path.Combine(Programs,@"Microsoft Visual Studio\Installer");
    static readonly string[] Names={"rustup + cargo","visual studio 2022 c++ build tools","directx shader compiler (dxc.exe)"};
    static readonly string[] Packages={"Rustlang.Rustup","Microsoft.VisualStudio.2022.BuildTools","Microsoft.WindowsSDK.10.0.26100"};
    static readonly string[] Sites={"https://rustup.rs/","https://aka.ms/vs/17/release/vs_buildtools.exe","https://developer.microsoft.com/windows/downloads/windows-sdk/"};

    static string OnPath(string exe){
        return (Environment.GetEnvironmentVariable("PATH")??"").Split(';').Select(p=>p.Trim().Trim('"'))
            .Where(Path.IsPathRooted).Select(p=>Path.Combine(p,exe)).FirstOrDefault(File.Exists);
    }
    static string RustTool(string name){
        string home=Environment.GetEnvironmentVariable("CARGO_HOME");
        if(String.IsNullOrWhiteSpace(home))home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".cargo");
        string tool=Path.Combine(home,"bin",name);
        return File.Exists(tool)?tool:OnPath(name);
    }
    internal static string Cargo(){return RustTool("cargo.exe");}
    internal static string Dxc(){
        string configured=Environment.GetEnvironmentVariable("DXC");
        if(!String.IsNullOrWhiteSpace(configured) && File.Exists(configured))return Path.GetFullPath(configured);
        string kits=Path.Combine(Programs,@"Windows Kits\10\bin");
        string found=Directory.Exists(kits)?Directory.GetDirectories(kits).OrderByDescending(p=>p)
            .Select(p=>Path.Combine(p,@"x64\dxc.exe")).FirstOrDefault(File.Exists):null;
        return found??OnPath("dxc.exe");
    }
    static string VisualStudio(bool requireCompiler){
        string where=Path.Combine(VsInstaller,"vswhere.exe");
        if(!File.Exists(where))return null;
        var info=new ProcessStartInfo(where,"-all -products * -version [17.0,18.0) -property installationPath"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
        using(var p=Process.Start(info)){
            string paths=p.StandardOutput.ReadToEnd();p.WaitForExit();
            foreach(string path in paths.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                if(!Directory.Exists(path))continue;
                if(!requireCompiler)return path;
                string tools=Path.Combine(path,@"VC\Tools\MSVC");
                if(Directory.Exists(tools) && Directory.GetDirectories(tools).Any(d=>
                    File.Exists(Path.Combine(d,@"bin\Hostx64\x64\cl.exe")) &&
                    File.Exists(Path.Combine(d,@"bin\Hostx64\x64\link.exe"))))return path;
            }
            return null;
        }
    }
    internal static bool[] Detect(){
        return new[]{RustTool("rustup.exe")!=null && Cargo()!=null,VisualStudio(true)!=null,Dxc()!=null};
    }
    static ProcessStartInfo Installer(int index){
        if(index==1){
            string instance=VisualStudio(false),setup=Path.Combine(VsInstaller,"setup.exe");
            if(instance!=null && File.Exists(setup))return new ProcessStartInfo(setup,"modify --installPath \""+instance+"\" --add Microsoft.VisualStudio.Component.VC.Tools.x86.x64"){UseShellExecute=true};
        }
        string winget=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\winget.exe");
        if(!File.Exists(winget))return new ProcessStartInfo(Sites[index]){UseShellExecute=true};
        string args="install --exact --source winget --id "+Packages[index]+" --interactive";
        if(index==1)args+=" --override \"--wait --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended\"";
        return new ProcessStartInfo(winget,args){UseShellExecute=true};
    }
    public static void Show(Form owner){
        using(var form=new Form{Text="build dependencies",ClientSize=new Size(580,250),StartPosition=FormStartPosition.CenterParent,
            Font=owner.Font,BackColor=Color.Black,ForeColor=Color.White}){
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(14),ColumnCount=3,RowCount=6};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,22));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,18));
            var intro=new Label{Text="tools for building a runtime from source. prebuilt runtimes are ready to play.",AutoSize=true};
            layout.Controls.Add(intro,0,0);layout.SetColumnSpan(intro,3);
            var states=new Label[3];var install=new Button[3];
            var note=new Label{Text="dxc is included with the windows sdk.",AutoSize=true};
            Action refresh=delegate{
                var found=Detect();
                for(int i=0;i<3;i++){states[i].Text=found[i]?"detected":"missing";install[i].Enabled=!found[i];install[i].Visible=!found[i];}
            };
            for(int i=0;i<3;i++){
                int index=i;layout.Controls.Add(new Label{Text=Names[i],Anchor=AnchorStyles.Left,AutoSize=true},0,i+1);
                states[i]=new Label{Anchor=AnchorStyles.Left,AutoSize=true};layout.Controls.Add(states[i],1,i+1);
                install[i]=new Button{Text="install",FlatStyle=FlatStyle.Flat,AutoSize=true};
                install[i].Click+=async delegate{
                    try{
                        var info=Installer(index);
                        bool website=info.FileName.StartsWith("https://",StringComparison.Ordinal);
                        if(website){Process.Start(info);note.Text="finish the official installer, then select refresh.";return;}
                        foreach(var button in install)button.Enabled=false;
                        note.Text="finish the installer, then check the detected tools.";
                        using(var process=Process.Start(info)){await Task.Run(()=>process.WaitForExit());if(form.IsDisposed)return;
                            note.Text=process.ExitCode==0?"installer finished. detection refreshed.":"installer exit "+process.ExitCode+". check the installer for details.";}
                        refresh();
                    }catch(Exception ex){if(!form.IsDisposed){note.Text=ex.Message;refresh();}}
                };
                layout.Controls.Add(install[i],2,i+1);
            }
            var check=new Button{Text="refresh",FlatStyle=FlatStyle.Flat,AutoSize=true};check.Click+=delegate{refresh();};
            layout.Controls.Add(check,0,4);layout.Controls.Add(note,0,5);layout.SetColumnSpan(note,3);
            form.Controls.Add(layout);refresh();form.ShowDialog(owner);
        }
    }
}
