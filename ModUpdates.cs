using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Only the selected mod's publisher can supply its package. Release metadata
// is checked here; the installers also verify the size and SHA-256 of the bytes.
sealed class ModUpdate {
    internal readonly Release Publisher;
    internal readonly Release Package;
    internal readonly bool Reviewed;

    ModUpdate(Release publisher, Release package, bool reviewed) {
        Publisher=publisher;
        Package=package;
        Reviewed=reviewed;
    }

    internal static string Repository(string name) {
        if(name=="Menyoo")return "joeplenty/menyoo-dx12";
        var mod=StoryMod.Find(name);
        if(mod==null)throw new IOException("Choose a supported mod.");
        return mod.Repository;
    }

    internal static ModUpdate Check(string name) {
        string api="https://api.github.com/repos/"+Repository(name)+"/releases";
        var json=new JavaScriptSerializer();
        using(var client=Packages.Client()) {
            Release published;
            if(name=="Meritline") {
                // This publisher distributes the mod as prereleases.
                var rows=json.Deserialize<Release[]>(client.DownloadString(api+"?per_page=20"));
                published=(rows??new Release[0]).FirstOrDefault(r=>r!=null && !r.draft);
            } else published=json.Deserialize<Release>(client.DownloadString(api+"/latest"));
            return Inspect(name,published);
        }
    }

    internal static ModUpdate Inspect(string name, Release published) {
        string repo=Repository(name);
        var mod=StoryMod.Find(name);
        if(published==null || published.draft || (published.prerelease && name!="Meritline") ||
           !Regex.IsMatch(published.tag_name??"", @"\A[a-zA-Z0-9][a-zA-Z0-9._-]{0,60}\z"))
            throw new IOException("No supported release was reported by "+repo+".");
        string tag=published.tag_name;
        var candidates=(published.assets??new Asset[0]).Where(a=>a!=null && a.name!=null && a.size>0 &&
            a.size<=256L*1024*1024 && a.browser_download_url=="https://github.com/"+repo+"/releases/download/"+tag+"/"+a.name &&
            Regex.IsMatch(a.digest??"", @"\Asha256:[0-9a-fA-F]{64}\z") &&
            (mod==null ? Regex.IsMatch(tag,@"\Av\d+\.\d+\.\d+\z") && a.name=="Menyoo-DX12-"+tag+"-Windows-x64.zip" :
             mod==StoryMod.ViseMenu ? Regex.IsMatch(tag,@"\Av\d+\.\d+\.\d+\z") && a.name=="VISE-Runner-Bundle-"+tag.Substring(1)+"-windows-x64.zip" :
             mod.Recognizes(a.name))).Take(2).ToArray();
        if(candidates.Length!=1)return new ModUpdate(published,null,false);
        var candidate=candidates[0];
        // Replacing the bytes of an already-reviewed tag is not an update.
        if(mod==StoryMod.ViseMenu) {
            var pin=mod.Latest();
            if(pin.tag_name==tag) {
                bool exact=candidate.size==pin.communityAsset.size && String.Equals(candidate.digest,pin.communityAsset.digest,StringComparison.OrdinalIgnoreCase);
                return new ModUpdate(published,exact?pin:null,exact);
            }
        }
        published.communityAsset=candidate;
        return new ModUpdate(published,published,false);
    }

    internal Release SupportedPackage() {
        if(Package==null)throw new IOException("Publisher "+Publisher.tag_name+" has no matching Windows package with a verified download.");
        return Package;
    }

    internal static Release Exact(string name,string tag) {
        if(!Regex.IsMatch(tag??"", @"\A[a-zA-Z0-9][a-zA-Z0-9._-]{0,60}\z"))
            throw new IOException("The installed mod has no recognized version.");
        if(name==StoryMod.ViseMenu.Name){
            var reviewed=StoryMod.ReviewedViseBundles().FirstOrDefault(r=>r.tag_name==tag);
            if(reviewed!=null)return reviewed;
        }
        string repo=Repository(name);
        var source=RuntimeSource.Parse("https://github.com/"+repo,out repo);
        string address="https://api.github.com/repos/"+Repository(name)+"/releases/tags/"+Uri.EscapeDataString(tag);
        using(var client=Packages.Client()){
            var found=new JavaScriptSerializer().Deserialize<Release>(client.DownloadString(address));
            if(found==null || found.tag_name!=tag || found.draft)
                throw new IOException("The publisher no longer offers "+name+" "+tag+".");
            var mod=StoryMod.Find(name);
            var candidates=(found.assets??new Asset[0]).Where(a=>a!=null && source.OwnsAsset(found,a) &&
                a.size>0 && a.size<=256L*1024*1024 && Regex.IsMatch(a.digest??"", @"\Asha256:[0-9a-fA-F]{64}\z") &&
                (mod==null?Regex.IsMatch(tag,@"\Av\d+\.\d+\.\d+\z") &&
                a.name=="Menyoo-DX12-"+tag+"-Windows-x64.zip":mod.Recognizes(a.name))).Take(2).ToArray();
            if(candidates.Length!=1)throw new IOException("No unambiguous publisher package was found for "+name+" "+tag+".");
            found.communityAsset=candidates[0];return found;
        }
    }
    internal static bool InCache(string root,Release release) {
        var asset=release.communityAsset;
        if(asset==null || !Regex.IsMatch(asset.digest??"", @"\Asha256:[0-9a-fA-F]{64}\z"))return false;
        string name=asset.digest.Substring(7).ToLowerInvariant();
        string path=VodkaSetup.Target(root,"profile/package-cache/mods/"+name+".payload");
        return File.Exists(path) && new FileInfo(path).Length==asset.size &&
            String.Equals(name,Imports.Hash(path),StringComparison.OrdinalIgnoreCase);
    }
    // Verified release payloads live independently of runtime clones and presets.
    // Losing the cache must not change the selected version or overwrite a mod.
    internal static void CopyVerifiedPayload(string root,Release release,string destination,LocalModPackage local=null) {
        var asset=release.communityAsset;
        if(asset==null || asset.size<=0 || asset.size>256L*1024*1024 ||
           !Regex.IsMatch(asset.digest??"", @"\Asha256:[0-9a-fA-F]{64}\z"))
            throw new IOException("The mod package is missing a pinned size or SHA-256.");
        string digest=asset.digest.Substring(7).ToLowerInvariant();
        string cached=VodkaSetup.Target(root,"profile/package-cache/mods/"+digest+".payload");
        Func<string,bool> valid=file=>File.Exists(file) && new FileInfo(file).Length==asset.size &&
            String.Equals(digest,Imports.Hash(file),StringComparison.OrdinalIgnoreCase);
        if(valid(cached))File.Copy(cached,destination);
        else if(local!=null)local.CopyPayload(destination);
        else using(var client=Packages.Client())client.DownloadFile(asset.browser_download_url,destination);
        if(!valid(destination))throw new IOException("Mod package failed verification.");
        if(!File.Exists(cached)){
            Directory.CreateDirectory(Path.GetDirectoryName(cached));
            string temporary=cached+"."+Guid.NewGuid().ToString("N")+".part";
            try{
                File.Copy(destination,temporary);
                try{File.Move(temporary,cached);}catch(IOException){if(!valid(cached))throw;}
            }finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
    }
    internal static bool Newer(string installed,string available) {
        if(String.IsNullOrEmpty(installed))return true;
        if(String.Equals(installed,available,StringComparison.OrdinalIgnoreCase))return false;
        // Covers both semver (v0.10.2-alpha) and Swap's alpha-2.1 tags.
        var pattern=@"\d+(?:\.\d+){1,3}";
        Version oldVersion,newVersion;
        if(Version.TryParse(Regex.Match(installed,pattern).Value,out oldVersion) &&
           Version.TryParse(Regex.Match(available,pattern).Value,out newVersion) && newVersion!=oldVersion)
            return newVersion>oldVersion;
        return true;
    }
}

sealed partial class Launcher {
    static bool CanUpdateExistingMod(string root,string id,string name,string offered){
        var mod=StoryMod.Find(name);
        if(CuratedCatalog.InstalledBuild(id)==null && !VodkaSetup.Supported(id))return false;
        string installed=mod==null?Menyoo.Installed(root,id):mod.Installed(root,id);
        return !String.IsNullOrEmpty(installed) && ModUpdate.Newer(installed,offered);
    }
    Action ConfigureModUpdates(ComboBox catalog, Button install, Button check, Button reviewed, Button updateAll, Label description, DataGridView table) {
        var releases=new Dictionary<string,ModUpdate>();
        var checkedAt=new Dictionary<string,DateTime>();
        var checking=new HashSet<string>();
        var errors=new Dictionary<string,string>();
        Func<string,Release> reviewedPackage=name=>name==StoryMod.ViseMenu.Name?StoryMod.ViseMenu.Latest():null;
        Action render=delegate{
            foreach(DataGridViewRow entry in table.Rows){
                string itemName=entry.Cells[0].Value as string;
                var listed=StoryMod.Find(itemName);
                string chosen=LibraryModBuild;
                bool hasBuild=Packages.IsVersion(chosen);
                string tag=hasBuild?(listed==null?Menyoo.Installed(root,chosen):listed.Installed(root,chosen)):null;
                ModUpdate reported;releases.TryGetValue(itemName,out reported);
                var available=reported==null?reviewedPackage(itemName):reported.Package;
                bool isInstalled=!String.IsNullOrEmpty(tag);
                bool update=isInstalled&&available!=null&&ModUpdate.Newer(tag,available.tag_name);
                entry.Cells[2].Value=isInstalled?tag:"—";
                entry.Cells[3].Value=!hasBuild?"Choose a build":checking.Contains(itemName)?"Checking":update?"Update available":
                    isInstalled?"Installed":available==null?"Not installed":"Available";
                LibraryStatus(entry.Cells[3],isInstalled,update);
            }
            string name=catalog.SelectedItem as string, build=LibraryModBuild;
            bool valid=name!=null && Packages.IsVersion(build);
            check.Enabled=valid && !busy && !checking.Contains(name);
            install.Enabled=false;reviewed.Visible=false;updateAll.Visible=false;check.Text="Check for updates";
            if(!valid){description.Text="Choose an installed build and a mod.";install.Text="Install";return;}
            var item=StoryMod.Find(name);
            string installed=item==null?Menyoo.Installed(root,build):item.Installed(root,build);
            var pin=reviewedPackage(name);
            ModUpdate result;releases.TryGetValue(name,out result);
            string error;errors.TryGetValue(name,out error);
            bool loading=checking.Contains(name);
            if(loading)check.Text="Checking…";
            var offer=result==null?pin:result.Package;
            string state=String.IsNullOrEmpty(installed)?"Not installed":"Installed "+installed;
            if(result!=null){
                state+=" · Publisher "+result.Publisher.tag_name+(result.Publisher.prerelease?" (prerelease)":"");
                if(offer==null)state+=" · No matching verified package";
            }
            if(error!=null)state+=Environment.NewLine+"Update check failed: "+error;
            if(offer!=null){
                bool upgrade=ModUpdate.Newer(installed,offer.tag_name);
                install.Text=upgrade?(String.IsNullOrEmpty(installed)?"Install ":"Update to ")+offer.tag_name:"Up to date";
                install.Enabled=!busy && !loading && upgrade;
                if(!upgrade && installed!=offer.tag_name)install.Text="Installed version is newer";
                if(offer==pin && result==null && installed==pin.tag_name)install.Text="Reviewed version installed";
            }else install.Text=result==null?"Install":"Unavailable";
            reviewed.Visible=pin!=null && result!=null && (result.Package==null || result.Package.tag_name!=pin.tag_name)
                && ModUpdate.Newer(installed,pin.tag_name);
            if(offer!=null){
                updateAll.Visible=version.Items.Cast<string>().Any(id=>CanUpdateExistingMod(root,id,name,offer.tag_name));
                updateAll.Enabled=!busy && !loading;
            }
            if(pin!=null)reviewed.Text="Install reviewed "+pin.tag_name;
            reviewed.Enabled=!busy && !loading;
            string loader=item==null?"":item.LoaderFor(root,build);
            description.Text=state+Environment.NewLine+StoryMod.Description(name)+(loader==""?"":" · Includes "+loader)+
                Environment.NewLine+"Publisher: "+ModUpdate.Repository(name)+"  |  Shortcut: "+StoryMod.Shortcut(name)+
                Environment.NewLine+(offer!=null && offer==pin?"Reviewed package; check that the selected build matches the mod's requirements.":
                    "Publisher download checked by SHA-256. This does not verify gameplay or safety.");
        };
        Func<bool,Task> lookup=async force=>{
            string name=catalog.SelectedItem as string;
            if(IsDisposed || !modPage.Visible || name==null || !Packages.IsVersion(LibraryModBuild) || checking.Contains(name))return;
            DateTime until;
            if(!force && checkedAt.TryGetValue(name,out until) && DateTime.UtcNow<until)return;
            checking.Add(name);errors.Remove(name);render();
            try{
                releases[name]=await Task.Run(()=>ModUpdate.Check(name));
                checkedAt[name]=DateTime.UtcNow.AddMinutes(15);
            }catch(Exception ex){
                releases.Remove(name);errors[name]=ex.Message;checkedAt[name]=DateTime.UtcNow.AddMinutes(1);
            }finally{
                checking.Remove(name);if(!IsDisposed && !Disposing)render();
            }
        };
        Func<bool,Task> download=async preferReviewed=>{
            if(busy || !Packages.IsVersion(LibraryModBuild))return;
            string build=LibraryModBuild,name=catalog.SelectedItem as string;
            if(name==null)return;
            ModUpdate current;releases.TryGetValue(name,out current);
            var choice=preferReviewed || current==null?reviewedPackage(name):current.Package;
            if(choice==null)return;
            try{
                busy=true;EnabledState();render();
                await DownloadPresetMod(build,name,this,choice);
                if(!IsDisposed)status.Text=name+" "+choice.tag_name+" is ready for "+BuildCaption(build)+".";
            }catch(OperationCanceledException){status.Text="Mod installation canceled.";}
            catch(Exception ex){status.Text=ex.Message;}
            finally{busy=false;if(!IsDisposed && !Disposing){EnabledState();render();}}
        };
        install.Click+=async delegate{await download(false);};
        reviewed.Click+=async delegate{await download(true);};
        updateAll.Click+=async delegate{
            if(busy)return;
            string name=catalog.SelectedItem as string;if(name==null)return;
            ModUpdate result;releases.TryGetValue(name,out result);
            var offer=result==null?reviewedPackage(name):result.Package;if(offer==null)return;
            var ids=version.Items.Cast<string>().ToArray();
            var targets=ids.Where(id=>CanUpdateExistingMod(root,id,name,offer.tag_name)).ToArray();
            if(targets.Length==0)return;
            if(Storage.AnyRuntime() || FindGameSessions(game.Text,HasPackage()?PackageExe:null).Count!=0){
                status.Text="Close the game before updating mods.";return;
            }
            if(MessageBox.Show(this,"Update "+name+" to "+offer.tag_name+" in:\n"+String.Join("\n",targets.Select(BuildCaption))+
                "\n\nOne verified package download is shared. Builds without an older installed copy or a reviewed layout are skipped."+
                "\nPublisher: "+ModUpdate.Repository(name)+"\nThis installs third-party code.",
                "Update installed copies",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
            busy=true;EnabledState();render();
            var successes=new List<string>();var skipped=new List<string>();
            try{
                foreach(string id in targets){
                    status.Text="Updating "+name+" for "+BuildCaption(id)+".";
                    try {
                        await Task.Run(()=>{
                            var mod=StoryMod.Find(name);
                            if(mod==null)Menyoo.Install(root,id,offer);
                            else mod.Install(root,id,offer,Storage.AnyRuntime);
                        });
                        successes.Add(BuildCaption(id));
                    }catch(Exception ex){skipped.Add(BuildCaption(id)+": "+ex.Message);}
                }
                status.Text=(successes.Count==0?"No copies updated.":"Updated: "+String.Join(", ",successes)+".")+
                    (skipped.Count==0?"":" Skipped: "+String.Join("; ",skipped));
            }finally{busy=false;if(!IsDisposed && !Disposing){EnabledState();render();}}
        };
        check.Click+=async delegate{await lookup(true);};
        Action show=async delegate{render();await lookup(false);};
        return show;
    }
}
