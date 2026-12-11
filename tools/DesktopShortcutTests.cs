using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;

static class DesktopShortcutTests {
    static readonly Color Ocean=Color.FromArgb(91,169,255), Rose=Color.FromArgb(245,135,171), Amber=Color.FromArgb(255,166,0);
    static readonly StringComparer Ignore=StringComparer.OrdinalIgnoreCase;
    static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    static string Desktop, Launcher;
    static MethodInfo Manage;
    static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    static string Call(Color accent,bool create){return (string)Manage.Invoke(null,new object[]{Desktop,Launcher,accent,create});}
    static byte[] Bytes(string path){return File.ReadAllBytes(path);}
    static void Unchanged(string path,byte[] before){Check(Bytes(path).SequenceEqual(before),"Unexpected edit: "+Path.GetFileName(path));}
    static string[] ShellLink(string path,string args=null){
        dynamic shell=null, link=null;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));link=shell.CreateShortcut(path);
            if(args!=null){link.Arguments=args;link.Save();}
            return new string[]{(string)link.TargetPath,(string)link.WorkingDirectory,(string)link.IconLocation,(string)link.Arguments};
        }finally{
            if((object)link!=null)Marshal.FinalReleaseComObject((object)link);
            if((object)shell!=null)Marshal.FinalReleaseComObject((object)shell);
        }
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct ShellInfo {
        internal IntPtr Icon;internal int Index;internal uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] internal string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] internal string Type;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path,uint attributes,out ShellInfo info,uint size,uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
    static void VerifyShellPixels(string link,string icon,Color accent){
        var data=Bytes(icon);
        Check(BitConverter.ToUInt16(data,4)>=6,"Missing icon sizes");
        for(int i=0;i<BitConverter.ToUInt16(data,4);i++)
            Check(BitConverter.ToUInt16(data,6+i*16+6)==32,"Icon was quantized below 32 bit");
        foreach(uint flags in new uint[]{0x100,0x101}){
            ShellInfo info;
            IntPtr ok=SHGetFileInfo(link,0,out info,(uint)Marshal.SizeOf(typeof(ShellInfo)),flags);
            Check(ok!=IntPtr.Zero&&info.Icon!=IntPtr.Zero,"Explorer could not read shortcut icon");
            try {
                using(var loaded=Icon.FromHandle(info.Icon))
                using(var image=loaded.ToBitmap()){
                    int match=0;
                    for(int y=0;y<image.Height;y++)for(int x=0;x<image.Width;x++){
                        Color p=image.GetPixel(x,y);
                        if(p.A>180&&Math.Abs(p.R-accent.R)<24&&Math.Abs(p.G-accent.G)<24&&Math.Abs(p.B-accent.B)<24)match++;
                    }
                    Check(match>=image.Width*image.Height/5,"Explorer lost the accent in "+image.Width+"px icon: "+match);
                }
            }finally{DestroyIcon(info.Icon);}
        }
    }
    static string VerifyLink(string path,string prefix){
        var values=ShellLink(path);
        Check(Ignore.Equals(values[0],Launcher) && Ignore.Equals(values[1],Root.TrimEnd('\\')) && values[3]=="","Shortcut target, cwd or args changed");
        int comma=values[2].LastIndexOf(',');
        Check(comma>0 && values[2].Substring(comma+1)=="0","Invalid shortcut icon location: "+values[2]);
        string icon=values[2].Substring(0,comma);
        Check(Path.GetFileName(icon).StartsWith(prefix,StringComparison.Ordinal) && File.Exists(icon),"Matching icon missing: "+icon);
        using(var loaded=new Icon(icon))Check(loaded.Width>=16 && loaded.Height>=16,"Unreadable themed icon");
        return icon;
    }
    [STAThread] static int Main(){
        try{
            Check(File.Exists(Path.Combine(Root,"shortcut-fixture.txt")),"Use a disposable test profile");
            Launcher=Path.Combine(Root,"LarpLauncher.exe");
            Desktop=Directory.CreateDirectory(Path.Combine(Root,"Synthetic Desktop, owned")).FullName;
            var app=Assembly.LoadFrom(Launcher);
            Manage=app.GetType("Support",true).GetMethod("MatchingDesktopShortcut",BindingFlags.Static|BindingFlags.NonPublic);
            var untouched=Path.Combine(Desktop,"LARP Launcher.lnk");
            var steam=Path.Combine(Desktop,"Steam game.url");
            File.WriteAllText(untouched,"unknown existing launcher shortcut");File.WriteAllText(steam,"unknown Steam shortcut");
            var before=Bytes(untouched);var steamBefore=Bytes(steam);var engineBefore=Bytes(Launcher);
            Check(Call(Ocean,false)==null && !Directory.Exists(Path.Combine(Root,"profile")),"No consent: refresh created files");
            var link=Call(Ocean,true);
            Check(link!=null && Ignore.Equals(Path.GetDirectoryName(link),Desktop) && !Ignore.Equals(link,untouched),"Expected a dedicated matching shortcut");
            string originalIcon=VerifyLink(link,"larp-5ba9ff-");
            VerifyShellPixels(link,originalIcon,Ocean);
            Unchanged(untouched,before);Unchanged(steam,steamBefore);Unchanged(Launcher,engineBefore);
            var noChange=Bytes(link);
            Check(Call(Ocean,false)==link,"Managed same-color refresh not recognized");
            Unchanged(link,noChange);
            Check(Call(Rose,false)==link,"Color refresh changed shortcut name");
            string roseIcon=VerifyLink(link,"larp-f587ab-");
            VerifyShellPixels(link,roseIcon,Rose);
            Check(!Ignore.Equals(originalIcon,roseIcon) && File.Exists(originalIcon),"Color refresh should write a new cache-safe icon, then keep the previous pin asset");
            Check(Call(Amber,false)==link,"Amber reset changed shortcut name");
            VerifyLink(link,"larp-ffa600-");
            ShellLink(link,"--user-edited");
            byte[] edited=Bytes(link);
            try{Call(Ocean,false);throw new InvalidOperationException("An edited shortcut was auto-refreshed");}
            catch(TargetInvocationException ex){Check(ex.InnerException is IOException,"Edited shortcut did not fail closed");}
            Unchanged(link,edited);Unchanged(untouched,before);Unchanged(steam,steamBefore);
            string newLink=Call(Rose,true);
            Check(newLink!=link,"Explicit creation replaced an edited shortcut");
            VerifyLink(newLink,"larp-f587ab-");Unchanged(link,edited);
            File.Delete(newLink);
            Check(Call(Amber,false)==null && !File.Exists(newLink),"Automatic refresh recreated a deleted shortcut");
            Unchanged(untouched,before);Unchanged(steam,steamBefore);Unchanged(Launcher,engineBefore);
            var receiptFile=Path.Combine(Root,"profile","launcher-icons","desktop-shortcut.json");
            var previewName="LARP Launcher (Preview Badge).lnk";
            var previewPath=Path.Combine(Desktop,previewName);
            var currentFileName=Path.GetFileName(newLink);
            var previewReceipt=File.ReadAllText(receiptFile).Replace(currentFileName,previewName);
            File.WriteAllText(receiptFile,previewReceipt);
            Check(Call(Amber,false)==null && !File.Exists(previewPath),"Orphaned Preview record recreated shortcut without consent");
            string recovered=Call(Rose,true);
            Check(!Ignore.Equals(recovered,previewPath),"Explicit repair used the old Preview name");
            VerifyLink(recovered,"larp-f587ab-");
            File.Move(recovered,previewPath);
            File.WriteAllText(receiptFile,File.ReadAllText(receiptFile).Replace(Path.GetFileName(recovered),previewName));
            Check(Call(Ocean,false)==previewPath,"Owned Preview shortcut not recognized by stable build");
            VerifyLink(previewPath,"larp-5ba9ff-");
            ShellLink(previewPath,"--user-edited");
            var editedPreview=Bytes(previewPath);
            try{Call(Rose,false);throw new InvalidOperationException("Edited Preview shortcut was refreshed");}
            catch(TargetInvocationException ex){Check(ex.InnerException is IOException,"Edited Preview did not fail closed");}
            string replacement=Call(Rose,true);
            VerifyLink(replacement,"larp-f587ab-");
            Unchanged(previewPath,editedPreview);
            Unchanged(link,edited);Unchanged(untouched,before);Unchanged(steam,steamBefore);Unchanged(Launcher,engineBefore);
            Console.WriteLine("PASS Preview-to-stable: missing link needs explicit recovery, owned link refreshes, edited link stays untouched.");
            Console.WriteLine("PASS desktop badge: separate owned link, stable target, per-accent icon paths, amber reset, no-op same color, protected edited and unrelated shortcuts, and no automatic recreation.");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
