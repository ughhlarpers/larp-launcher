using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class Launcher {
    async void OptionalSetup(Form owner,bool nvidia,object choice=null){
        if(owner==this)choice=version.SelectedItem;
        var release=choice as Release;
        var local=choice as LocalRuntime;
        string build=release!=null?release.Folder:local!=null?local.Build.Release().Folder:choice as string;
        string winget=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WindowsApps","winget.exe");
        try{await ShowDriverSetup(nvidia,NvidiaInspector.Find,winget,build);}
        catch(Exception ex){if(!IsDisposed && !owner.IsDisposed)status.Text="Graphics setup: "+ex.Message;}
    }

    static async Task<int> InstallInspector(string winget){
        string args="install --source winget --exact --id "+NvidiaInspector.PackageId+
            " --accept-source-agreements --accept-package-agreements --disable-interactivity";
        using(var installer=Process.Start(new ProcessStartInfo(winget,args){UseShellExecute=false,CreateNoWindow=true})){
            await Task.Run(()=>installer.WaitForExit());
            return installer.ExitCode;
        }
    }

    internal async Task ShowDriverSetup(bool nvidia,Func<string> findInspector,string winget,string build){
        string engine=Packages.IsVersion(build)?RuntimeLayout.FileName(build):null;
        using(var dialog=new LauncherWindow{Text="Optional graphics setup",Font=Font,BackColor=Color.Black,ForeColor=Color.WhiteSmoke}){
            var frame=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(16,8,16,10)};
            frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));frame.RowStyles.Add(new RowStyle(SizeType.Percent,100));frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dialog.Controls.Add(frame);
            var heading=SetupCaption("");heading.Name="driverStep";frame.Controls.Add(heading,0,0);
            var body=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};frame.Controls.Add(body,0,1);
            var page=SetupStepPage(body);
            var instructions=SetupCaption("");instructions.Name="driverInstructions";SetupStepRow(page,null,instructions);
            var result=SetupCaption("");result.Name="driverStatus";SetupStepRow(page,null,result);
            var browse=Btn("Choose a portable copy…");browse.Name="driverBrowse";SetupStepRow(page,null,browse);
            var open=Btn("Open Inspector");SetupStepRow(page,null,open);
            var graphics=Btn("Open Windows graphics settings");graphics.Name="driverGraphics";SetupStepRow(page,null,graphics);
            var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true,Margin=Padding.Empty};
            var back=Btn("Back");back.Name="driverBack";var next=Btn("Next");next.Name="driverNext";
            var skip=Btn("Skip");skip.Name="driverSkip";footer.Controls.AddRange(new Control[]{back,next,skip});frame.Controls.Add(footer,0,2);

            int step=nvidia?1:3;
            bool working=nvidia,recovery=false;
            string inspector=null;
            Action refresh=delegate{
                bool installed=File.Exists(inspector),hasWinGet=File.Exists(winget);
                heading.Text=step==1?"Step 1 of 3 · Find NVIDIA Profile Inspector":step==2?"Step 2 of 3 · Review the NVIDIA profile":
                    nvidia?"Step 3 of 3 · Finish graphics setup":"Windows graphics preference";
                if(step==1){
                    instructions.Text=installed?"Choose Next to review the optional cnf driver profile.":
                        hasWinGet?"WinGet can install NVIDIA Profile Inspector and the launcher will find it automatically. Choosing Install accepts the WinGet source and package agreements. Windows may ask for permission.":
                        "To install Inspector, get App Installer from the Microsoft Store, then choose Check again. You can also skip this optional tool.";
                    next.Text=installed?"Next":hasWinGet?"Install Inspector":"Check again";
                }else if(step==2){
                    instructions.Text="The optional cnf profile sets NVIDIA driver option 0x001ABC0F to 0x80000000. It covers only larp.exe and game_scarlett_master.exe, across installations."+
                        (engine!=null && engine!="larp.exe"?" Your build runs as "+engine+", outside that profile.":"")+
                        " If you have a custom cnf profile, export it in Inspector first.";
                    next.Text="Apply cnf profile";
                }else{
                    instructions.Text=(nvidia?"Check the import result in Inspector. To undo a new cnf profile, delete it there and apply, or restore a previous export.\n\n":"")+
                        "To prefer the high-performance GPU, open Windows graphics settings. Add "+
                        (engine==null?"the runtime executable from your chosen build":engine+" from your chosen build")+
                        " and game_scarlett_master.exe from your game folder. Choose High performance for each and save.";
                    next.Text="Done";
                }
                next.Enabled=!working;back.Visible=nvidia && step>1;back.Enabled=!working;
                skip.Visible=step<3;skip.Enabled=!working;
                browse.Visible=step==1 && !working && !installed && (recovery || !hasWinGet);
                open.Visible=step==2 && installed;graphics.Visible=step==3;
            };
            Func<Task<string>> locate=()=>Task.Run(findInspector);
            dialog.Shown+=async delegate{
                if(!nvidia)return;
                try{inspector=await locate();if(!dialog.IsDisposed)result.Text=File.Exists(inspector)?"Inspector found on this PC.":"Inspector hasn’t been found on this PC.";}
                catch(Exception ex){if(!dialog.IsDisposed){recovery=true;result.Text="Could not check for Inspector. "+ex.Message;}}
                finally{working=false;if(!dialog.IsDisposed)refresh();}
            };
            browse.Click+=delegate{
                using(var pick=new OpenFileDialog{Title="Choose your portable NVIDIA Profile Inspector",Filter="NVIDIA Profile Inspector|nvidiaProfileInspector.exe",CheckFileExists=true}){
                    if(pick.ShowDialog(dialog)==DialogResult.OK && File.Exists(pick.FileName)){
                        inspector=pick.FileName;result.Text="Portable Inspector selected.";refresh();
                    }
                }
            };
            open.Click+=delegate{
                try{using(Process.Start(new ProcessStartInfo(inspector){UseShellExecute=true})){}}
                catch(Exception ex){result.Text="Could not open Inspector. "+ex.Message;}
            };
            graphics.Click+=delegate{
                try{Process.Start(new ProcessStartInfo("ms-settings:display-advancedgraphics"){UseShellExecute=true});}
                catch(Exception ex){result.Text="Open Windows Settings → System → Display → Graphics. "+ex.Message;}
            };
            back.Click+=delegate{if(!working && step>1){step--;result.Text="";refresh();}};
            skip.Click+=delegate{if(!working)dialog.Close();};
            next.Click+=async delegate{
                if(working)return;
                if(step==3){dialog.Close();return;}
                if(step==1 && File.Exists(inspector)){step=2;result.Text="";refresh();return;}
                working=true;refresh();
                try{
                    if(step==1){
                        result.Text="Checking for Inspector…";
                        inspector=await locate();
                        if(dialog.IsDisposed)return;
                        if(!File.Exists(inspector) && File.Exists(winget)){
                            result.Text="Installing Inspector with WinGet…";
                            int exit=await InstallInspector(winget);
                            if(dialog.IsDisposed)return;
                            result.Text="Finding the installed Inspector…";
                            for(int attempt=0;attempt<5;attempt++){
                                inspector=await locate();
                                if(File.Exists(inspector) || exit!=0 || attempt==4)break;
                                await Task.Delay(400);
                            }
                            if(dialog.IsDisposed)return;
                            if(!File.Exists(inspector))result.Text=exit==0?
                                "WinGet finished, but Inspector could not be found. Retry the install or choose a portable copy.":
                                "WinGet could not finish (0x"+unchecked((uint)exit).ToString("X8")+"). Retry the install, choose a portable copy, or skip this step.";
                        }else if(!File.Exists(inspector))result.Text="WinGet is still unavailable.";
                        if(File.Exists(inspector))result.Text="Inspector found on this PC.";
                        else recovery=true;
                    }else{
                        if(!File.Exists(inspector))inspector=await locate();
                        if(dialog.IsDisposed)return;
                        if(!File.Exists(inspector)){step=1;recovery=true;result.Text="Inspector has moved. Install or locate it again.";return;}
                        if(MessageBox.Show(dialog,"Import the cnf profile into your NVIDIA driver for larp.exe and game_scarlett_master.exe?",
                            "Apply NVIDIA profile",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                        using(Process.Start(new ProcessStartInfo(inspector,"-mergeImport \""+SetupResource("cnf.nip")+"\""){UseShellExecute=true})){}
                        step=3;result.Text="Profile sent to Inspector.";
                    }
                }catch(Exception ex){if(!dialog.IsDisposed){recovery=true;result.Text="Could not complete this step. "+ex.Message;}}
                finally{working=false;if(!dialog.IsDisposed)refresh();}
            };
            dialog.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(working)e.Cancel=true;};
            if(nvidia)result.Text="Checking for Inspector…";
            refresh();await Inline(dialog,false);
        }
    }
}
