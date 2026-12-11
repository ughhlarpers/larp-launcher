using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

// Identify the bytes the player chose against the selected publisher's release.
// The normal installer still owns staging, dependency checks and activation.
internal sealed class LocalModPackage {
    const long MaxSize = 256L * 1024 * 1024;
    readonly string path, member;
    internal readonly Release Release;
    LocalModPackage(string path,string member,Release release) {
        this.path=path;this.member=member;Release=release;
    }
    internal static LocalModPackage Review(string path,string name) {
        var mod=StoryMod.Find(name);
        if(mod==null && name!="Menyoo")throw new IOException("Choose a mod from the library first.");
        string ignored;
        var source=RuntimeSource.Parse("https://github.com/"+(mod==null?"joeplenty/menyoo-dx12":mod.Repository),out ignored);
        // The reviewed Windows VISE bundle can also be imported offline.
        if(mod==StoryMod.ViseMenu)return Match(path,mod,source,StoryMod.ReviewedViseBundles());
        return Match(path,mod,source,source.PublishedReleases());
    }
    internal static LocalModPackage Match(string path,StoryMod mod,RuntimeSource source,System.Collections.Generic.IEnumerable<Release> releases) {
        long size=new FileInfo(path).Length;
        if(size<1 || size>MaxSize)throw new IOException("Choose a mod ZIP under 256 MB.");
        string member=null, digest="sha256:"+Imports.Hash(path);
        using(var archive=ZipFile.OpenRead(path)) {
            if(archive.Entries.Count>50000)throw new IOException("This package contains too many files.");
            // A single-file release can also travel inside a ZIP. Only that exact
            // member is installed, and its expanded bytes must match the publisher.
            var items=archive.Entries.Where(e=>e.Name.Length>0).ToArray();
            if(items.Length==1 && mod!=null && mod.Recognizes(items[0].Name) && !items[0].Name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)){
                var entry=items[0];size=entry.Length;member=entry.FullName;
                if(size<1 || size>MaxSize)throw new IOException("Mod file exceeds the import limit.");
                using(var stream=entry.Open())using(var sha=SHA256.Create())
                    digest="sha256:"+BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
            }
        }
        foreach(var r in releases) {
            if(r==null || r.draft || r.assets==null || !Regex.IsMatch(r.tag_name??"", @"\A[a-zA-Z0-9][a-zA-Z0-9._-]{0,60}\z"))continue;
            foreach(var a in r.assets) {
                if(!source.OwnsAsset(r,a) || a.size!=size || !String.Equals(a.digest,digest,StringComparison.OrdinalIgnoreCase))continue;
                bool recognized=mod!=null ? mod.Recognizes(a.name) :
                    Regex.IsMatch(r.tag_name,@"\Av\d+\.\d+\.\d+\z") && a.name=="Menyoo-DX12-"+r.tag_name+"-Windows-x64.zip";
                if(!recognized)continue;
                r.communityAsset=a;
                return new LocalModPackage(path,member,r);
            }
        }
        throw new IOException("This ZIP does not match a published file for the selected mod. Choose its original release package.");
    }
    internal void CopyPayload(string destination) {
        if(member==null)File.Copy(path,destination);
        else using(var zip=ZipFile.OpenRead(path)) {
            var entry=zip.GetEntry(member);
            if(entry==null || entry.Length!=Release.communityAsset.size)throw new IOException("The selected file changed. Choose it again.");
            entry.ExtractToFile(destination);
        }
        var a=Release.communityAsset;
        if(new FileInfo(destination).Length!=a.size || !String.Equals(a.digest,"sha256:"+Imports.Hash(destination),StringComparison.OrdinalIgnoreCase))
            throw new IOException("The selected file changed after review. Choose it again.");
    }
}

sealed partial class Launcher {
    async Task ImportModZip(string name) {
        string build=LibraryModBuild;
        if(busy || !Packages.IsVersion(build))return;
        using(var picker=new OpenFileDialog{Filter="Release package (*.zip)|*.zip",Title="Choose the release ZIP for "+name}) {
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            string file=picker.FileName;
            try {
                busy=true;EnabledState();status.Text="Checking "+name+" against its publisher’s release…";
                var package=await Task.Run(()=>LocalModPackage.Review(file,name));
                var mod=StoryMod.Find(name);
                string question="Install "+name+" "+package.Release.tag_name+" for "+build+"? The file matches the publisher’s SHA-256."+
                    (mod==null?"":mod.DependencyNote(build))+" Select it in a preset to play.";
                if(MessageBox.Show(this,question,"Import mod",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK){
                    status.Text="Import canceled.";return;
                }
                await Task.Run(()=>{
                    if(mod==null)Menyoo.Install(root,build,package.Release,package);
                    else mod.Install(root,build,package.Release,Storage.AnyRuntime,package);
                });
                status.Text=name+" is installed for "+build+".";
            } catch(Exception ex){status.Text=ex.Message;}
            finally{busy=false;EnabledState();}
        }
    }
}
