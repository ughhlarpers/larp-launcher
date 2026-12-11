using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

sealed class CrashReport {
    public string FilePath,Title,Details,Explanation,Resolution;
    public DateTime Time;
    public int Pid;
    internal bool ResetResolution;
    static readonly Regex Header=new Regex(@"(?m)^unix time (\d+), process (\d+)\s*$");
    internal static string Tail(string path) {
        using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            if(f.Length>262144)f.Position=f.Length-262144;
            using(var r=new StreamReader(f))return r.ReadToEnd();
        }
    }
    internal void Explain() {
        var mismatch=Regex.Match(Details,@"FSR4 configuration mismatch:[^\r\n]*?maxUpscaleSize must be (\d+x\d+); received (\d+x\d+)",RegexOptions.IgnoreCase);
        if(mismatch.Success){Resolution=mismatch.Groups[1].Value;Explanation="the title requires "+Resolution+" for its fsr4 shaders. it received "+mismatch.Groups[2].Value+".";return;}
        if(Regex.IsMatch(Details,@"(?im)^(?:larp:\s*)?unhandled exception\s+0x80000003\s+at\s+larp-image-[0-9a-f]+\.dll\+0x0*247af2d\b")){
            ResetResolution=true;
            Explanation="this startup crash matches a custom output resolution issue. reset both resolution settings to use the console default on the next launch.";
            return;
        }
        if(Regex.IsMatch(Details,@"(?im)^\s*(?:larp:\s*)?unhandled exception\s+0xC0000005\s+at\s+vise-menu\.asi\+0x0*52943\b")){
            Explanation="VISE Menu hit an access violation. This was observed with VISE Menu 0.3.2 on VODKA. Close any remaining session, then try the same preset with no mod menu or add-ons.";
            return;
        }
        var said=Regex.Match(Details,@"(?im)^\s*title said:\s*(.+)$");
        if(said.Success){Explanation="the game reported: "+said.Groups[1].Value.Trim();return;}
        if(Details.IndexOf("host GPU failure",StringComparison.OrdinalIgnoreCase)>=0){
            Explanation="larp reported a gpu failure. the log below gives the driver error; the underlying cause is unconfirmed.";return;
        }
        var exception=Regex.Match(Details,@"(?i)unhandled exception (0x[0-9a-f]+)");
        Explanation=exception.Success?"the game stopped with exception "+exception.Groups[1].Value+". the underlying cause is unknown.":
            "the session ended unexpectedly. the underlying cause is unknown; review the recorded output below.";
    }
    public static CrashReport Find(string data,int pid,DateTime since,string packageData=null) {
        var list=new List<CrashReport>();
        foreach(var source in new[]{data,packageData}.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        foreach(var dir in Directory.GetDirectories(source)){
            string file=Path.Combine(dir,"crashes.log");if(!File.Exists(file))continue;
            string log=Tail(file);var headers=Header.Matches(log);
            for(int i=headers.Count-1;i>=0;i--){
                var h=headers[i];int id;long stamp;
                if(!Int32.TryParse(h.Groups[2].Value,out id) || (pid!=0 && pid!=id) || !Int64.TryParse(h.Groups[1].Value,out stamp) || stamp<0 || stamp>253402300799L)continue;
                var time=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(stamp);
                if(time<since)continue;
                int end=i+1<headers.Count?headers[i+1].Index:log.Length;
                list.Add(new CrashReport{FilePath=file,Time=time,Pid=id,Title=Path.GetFileName(dir),Details=log.Substring(h.Index,end-h.Index).Trim()});break;
            }
        }
        string reports=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LarpLauncher","reports");
        if(Directory.Exists(reports))foreach(var f in new DirectoryInfo(reports).EnumerateFiles("*.log").OrderByDescending(x=>x.LastWriteTimeUtc)){
            if(f.LastWriteTimeUtc<since)break;
            int id;if(!Int32.TryParse(f.Name.Split('-')[0],out id) || (pid!=0 && pid!=id))continue;
            if(list.Any(x=>x.Pid==id && Math.Abs((x.Time-f.LastWriteTimeUtc).TotalMinutes)<5))continue;
            list.Add(new CrashReport{FilePath=f.FullName,Time=f.LastWriteTimeUtc,Pid=id,Title="launcher",Details=Tail(f.FullName)});break;
        }
        var last=list.OrderByDescending(x=>x.Time).FirstOrDefault();if(last!=null)last.Explain();return last;
    }
    public bool Show(Form owner,bool canApply) {
        using(var form=new LauncherWindow{Text="crash details",ClientSize=new Size(720,420),StartPosition=FormStartPosition.CenterParent,BackColor=Color.Black,ForeColor=Color.WhiteSmoke,Font=owner.Font}){
            var intro=new Label{Dock=DockStyle.Top,Height=90,Padding=new Padding(10),Text=Time.ToLocalTime().ToString("g")+" · "+Title+" · pid "+Pid+"\r\n\r\n"+Explanation};
            var text=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.None,WordWrap=true,Dock=DockStyle.Fill,BackColor=Color.FromArgb(28,28,28),ForeColor=Color.WhiteSmoke,Text=Details.Replace("\r\n","\n").Replace("\n","\r\n")};
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true};
            foreach(var label in new[]{"previous","next"}){var page=new LauncherButton{Text=label,FlatStyle=FlatStyle.Flat};bool down=label=="next";page.Click+=delegate{LauncherStyle.TextPage(text,down);};buttons.Controls.Add(page);}
            var file=new LauncherButton{Text="show log",AutoSize=true,FlatStyle=FlatStyle.Flat};file.Click+=delegate{Process.Start("explorer.exe","/select,\""+FilePath+"\"");};buttons.Controls.Add(file);
            if(canApply){var apply=new LauncherButton{Text=ResetResolution?"reset both resolution settings":"use "+Resolution,AutoSize=true,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.OK};buttons.Controls.Add(apply);}
            form.Controls.Add(text);form.Controls.Add(intro);form.Controls.Add(buttons);return form.ShowDialog(owner)==DialogResult.OK;
        }
    }
}
