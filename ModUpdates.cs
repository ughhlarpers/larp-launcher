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
    Action ConfigureModUpdates(ComboBox catalog, Button install, Button check, Button reviewed, Label description) {
        var releases=new Dictionary<string,ModUpdate>();
        var checkedAt=new Dictionary<string,DateTime>();
        var checking=new HashSet<string>();
        var errors=new Dictionary<string,string>();
        Func<string,Release> reviewedPackage=name=>name==StoryMod.ViseMenu.Name?StoryMod.ViseMenu.Latest():null;
        Action render=delegate{
            string name=catalog.SelectedItem as string, build=LibraryModBuild;
            bool valid=name!=null && Packages.IsVersion(build);
            check.Enabled=valid && !busy && !checking.Contains(name);
            install.Enabled=false;reviewed.Visible=false;check.Text="Check for updates";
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
            if(pin!=null)reviewed.Text="Install reviewed "+pin.tag_name;
            reviewed.Enabled=!busy && !loading;
            string loader=item==null?"":item.LoaderFor(root,build);
            description.Text=state+Environment.NewLine+StoryMod.Description(name)+(loader==""?"":" · Includes "+loader)+
                Environment.NewLine+"Default: "+StoryMod.Shortcut(name);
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
        check.Click+=async delegate{await lookup(true);};
        Action show=async delegate{render();await lookup(false);};
        return show;
    }
}
