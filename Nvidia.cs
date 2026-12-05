using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

static class Nvidia {
    public static void Configure(string runtime,string game) {
        if(!File.Exists(runtime)||!File.Exists(game))throw new IOException("select an installed runtime and game executable");
        string name=Path.GetFileName(game);
        if(!Regex.IsMatch(name,@"^[\w .()-]+\.exe$",RegexOptions.IgnoreCase))throw new IOException("unsupported executable name");
        using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
            foreach(string file in new[]{runtime,game}) {
                string path=Path.GetFullPath(file);
                var fields=Convert.ToString(key.GetValue(path,"")).Split(';').Where(s=>s.Length>0 && !s.StartsWith("GpuPreference=",StringComparison.OrdinalIgnoreCase));
                key.SetValue(path,String.Join(";",fields.Concat(new[]{"GpuPreference=2"}))+";",RegistryValueKind.String);
            }
        string script;
        using(var reader=new StreamReader(typeof(Nvidia).Assembly.GetManifestResourceStream("NvidiaSetup.ps1")))script="$gameName='"+name+"'\n"+reader.ReadToEnd();
        string ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        var info=new ProcessStartInfo(ps,"-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(script))){
            UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden};
        try {using(var p=Process.Start(info)){p.WaitForExit();if(p.ExitCode!=0)throw new IOException("inspector import failed");}}
        catch(Exception ex){throw new IOException("windows preferences applied; driver setup incomplete: "+ex.Message);}
        var verify=new ProcessStartInfo(runtime,"nv-profile --exe \""+name+"\""){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,WorkingDirectory=Path.GetDirectoryName(runtime)};
        using(var p=Process.Start(verify)) {
            var lines=p.StandardOutput.ReadToEnd().Split('\n');p.WaitForExit();
            foreach(string exe in new[]{"larp.exe",name})if(!lines.Any(s=>s.StartsWith(exe+":",StringComparison.OrdinalIgnoreCase) && s.Contains("0x80000000")))
                throw new IOException("inspector import completed; verify both entries in the cnf profile");
        }
    }
}
