using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

static class TestEntry {
    public static int Main(string[] args) {
        try {
            var launcher=Assembly.LoadFrom(args[0]);
            AppDomain.CurrentDomain.AssemblyResolve+=(sender,e)=>e.Name==launcher.FullName?launcher:null;
            RuntimeFeedTests.Run(launcher);
            return 0;
        }
        catch (Exception ex) {Console.Error.WriteLine(ex);return 1;}
    }
}

public static class RuntimeFeedTests {
    const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static MethodInfo classify;
    static Array reviewed;
    static Dictionary<string,object> sources;

    static object Read(object value, string member) {
        var type = value.GetType();
        var field = type.GetField(member, Members);
        return field == null ? type.GetProperty(member, Members).GetValue(value, null) : field.GetValue(value);
    }

    static void Check(bool ok, string message) {
        if (!ok) throw new InvalidDataException(message);
        Console.WriteLine("PASS " + message);
    }

    static Asset Package(string name) {
        return new Asset {name=name, size=123456, digest="sha256:" + new string('a', 64)};
    }

    static Release Published(string id, string tag, params Asset[] assets) {
        string repo=(string)Read(sources[id], "Repository");
        foreach (var asset in assets)
            asset.browser_download_url=repo + "/releases/download/" + tag + "/" + Uri.EscapeDataString(asset.name);
        return new Release {tag_name=tag, html_url=repo+"/releases/tag/"+tag, assets=assets};
    }

    // Model the public response: both GPU entries share a release, and Leonida shares one asset too.
    static Release[] PinnedFeed(string id) {
        return reviewed.Cast<object>().Where(row => (string)Read(Read(row,"Source"),"Id")==id)
            .GroupBy(row => (string)Read(row,"Tag")).Select(tag => Published(id,tag.Key,
                tag.GroupBy(row => (string)Read(row,"Name")).Select(asset => new Asset {
                    name=asset.Key, size=(long)Read(asset.First(),"Bytes"),
                    digest="sha256:" + (string)Read(asset.First(),"Sha")
                }).ToArray())).ToArray();
    }

    static object[] Results(string id, IEnumerable<Release> releases) {
        return ((IEnumerable)classify.Invoke(null,new object[]{sources[id],reviewed,releases})).Cast<object>().ToArray();
    }

    static object ExpectChannel(object[] results, string gpu, string state) {
        object row=results.Single(result => (string)Read(result,"Gpu")==gpu);
        string found=Read(row,"State").ToString();
        Check(found==state, Read(Read(row,"Source"),"Id")+" "+gpu+" expected "+state+", found "+found);
        return row;
    }

    static IEnumerable<Release> InterruptedAfter(Release row) {
        yield return row;
        throw new IOException("simulated failure of the next publisher page");
    }

    sealed class FeedCase {
        internal readonly string Source,Tag,Version;
        internal readonly string[] Gpus,Assets;
        internal FeedCase(string source,string gpus,string tag,string version,params string[] assets) {
            Source=source;Gpus=gpus.Split(',');Tag=tag;Version=version;Assets=assets;
        }
    }

    public static void Run(Assembly assembly) {
        var catalog=assembly.GetType("CuratedCatalog",true);
        reviewed=(Array)catalog.GetProperty("ReviewedBuilds",Members).GetValue(null,null);
        classify=assembly.GetType("RuntimeFeed",true).GetMethod("Classify",Members);
        sources=reviewed.Cast<object>().Select(row => Read(row,"Source")).Distinct()
            .ToDictionary(source => (string)Read(source,"Id"));

        var official=sources["larpcity"];
        var srcType=official.GetType();
        Check((string)Read(official,"Api")=="https://api.github.com/repos/larpcity/larp","LarpCity uses GitHub's official API");
        var parseLarpCity=srcType.GetMethod("Parse",Members);
        foreach(var host in new[]{"github.com","git.larpcity.xyz"}) {
            var args=new object[]{"https://"+host+"/larpcity/larp/releases/tag/v1.3.1",null};
            Check(Object.ReferenceEquals(parseLarpCity.Invoke(null,args),official) && (string)args[1]=="v1.3.1","Canonical LarpCity tag link from "+host);
        }
        var unrelated=new object[]{"https://git.larpcity.xyz/other/other/releases",null};
        Check(parseLarpCity.Invoke(null,unrelated)==null,"Old publisher host is not a general trust exception");
        var mixed=Published("larpcity","v1.3.1",new[]{
            "larp-v1.3.1-windows-FULL.zip","larp-v1.3.1-windows-UPDATE.zip",
            "larp-v1.3.1-amd-windows-amd-FULL.zip","larp-v1.3.1-amd-windows-amd-UPDATE.zip",
            "larp-v1.3.1-arc-windows-arc-FULL.zip","larp-v1.3.1-arc-windows-arc-UPDATE.zip",
            "larp-v1.3.1-linux-linux-FULL.zip","larp-v1.3.1-linux-linux-UPDATE.zip","SHA256SUMS.txt"
        }.Select(Package).ToArray());
        var cityMixed=Results("larpcity",PinnedFeed("larpcity").Concat(new[]{mixed}));
        foreach(var gpu in new[]{"nvidia","amd"}){
            var result=ExpectChannel(cityMixed,gpu,"NewVersion");
            var selected=(Asset)Read(result,"PublisherAsset");
            Check(selected!=null && selected.name== (gpu=="amd"?"larp-v1.3.1-amd-windows-amd-FULL.zip":"larp-v1.3.1-windows-FULL.zip"),"Only the matching GitHub Windows FULL ZIP is selected: "+gpu);
        }

        var cases=new[]{
            new FeedCase("larpcity","nvidia,amd","v1.4.0","1.4.0","larp-v1.4.0-windows-FULL.zip","larp-v1.4.0-amd-windows-amd-FULL.zip"),
            new FeedCase("dilih","nvidia","v1.10.0","1.10.0","Larp-dilih-1.10.0.zip"),
            new FeedCase("ice-amd","amd","amd-4.10.0","4.10.0","larp-amd-4.10.0.zip"),
            new FeedCase("delusionfix","nvidia+amd","v1.8.0","1.8.0","Delusion.zip","Delusion-8GB.zip","GPU-Fixer.zip"),
            new FeedCase("minixs","nvidia+amd","v2.10.0","2.10.0","MiniXS.exe"),
            new FeedCase("vodka","nvidia","v0.10.0","0.10.0","vodka-win64.zip"),
            new FeedCase("leonida","nvidia,amd","v1.4","1.4","LEONIDA-LARP-CITY-ALL-IN-ONE-v1.4.zip")
        };
        Check(cases.Select(c=>c.Source).OrderBy(id=>id).SequenceEqual(sources.Keys.OrderBy(id=>id)),
            "fixtures cover every supported runtime publisher");
        var verify=catalog.GetMethod("Verify",Members);
        foreach (var c in cases) {
            var pins=PinnedFeed(c.Source);
            var current=Results(c.Source,pins);
            Check(current.Length==c.Gpus.Length,c.Source+" has one result per supported channel");
            var release=Published(c.Source,c.Tag,c.Assets.Select(Package).ToArray());
            var results=Results(c.Source,pins.Concat(new[]{release}));
            foreach (string gpu in c.Gpus) {
                ExpectChannel(current,gpu,"Current");
                var update=ExpectChannel(results,gpu,"NewVersion");
                Check(((string)Read(update,"VersionLabel")).Contains(c.Version),c.Source+" displays the package version");
                Check((string)Read(update,"PageUrl")==release.html_url,c.Source+" points to its own release");
                Check(ReferenceEquals(Read(update,"PublisherRelease"),release) && Read(update,"PublisherAsset")!=null,
                    c.Source+" exposes its matching "+gpu+" package for a deliberate publisher install");
            }
            object row=reviewed.Cast<object>().First(build=>(string)Read(Read(build,"Source"),"Id")==c.Source);
            var attempted=(Release)row.GetType().GetMethod("Release",Members).Invoke(row,null);
            attempted.tag_name=c.Tag;
            attempted.assets=new[]{release.assets[0]};
            typeof(Release).GetField("manualInstallConfirmed",Members).SetValue(attempted,true);
            bool rejected=false;
            try {verify.Invoke(null,new object[]{attempted});}
            catch (TargetInvocationException ex) {
                if (!(ex.InnerException is IOException) || !ex.InnerException.Message.Contains("outside the tested build catalog")) throw;
                rejected=true;
            }
            Check(rejected,c.Source+" discovery does not authorize installation of an unreviewed asset");
        }

        var city=PinnedFeed("larpcity").ToList();
        var amdOnly=Published("larpcity","v1.5.0",Package("larp-v1.5.0-amd-windows-amd-FULL.zip"),
                            Package("larp-v1.5.0-linux-x64.zip"),Package("larp-v1.5.0-windows-UPDATE.zip"));
        city.Add(amdOnly);
        var partial=Results("larpcity",city);
        ExpectChannel(partial,"amd","NewVersion");
        ExpectChannel(partial,"nvidia","Current");
        var renamed=Published("minixs","v2.10.0",Package("MiniXS-win64-runtime.zip"));
        var unknown=ExpectChannel(Results("minixs",PinnedFeed("minixs").Concat(new[]{renamed})),"nvidia+amd","NewVersion");
        Check(Read(unknown,"PublisherAsset")==null,"unknown packaging does not offer an install button");
        Check((string)Read(unknown,"PageUrl")==renamed.html_url && !(bool)Read(unknown,"ReviewedAssetChanged") &&
              ((string)Read(unknown,"Detail")).IndexOf("review",StringComparison.OrdinalIgnoreCase)>=0,
            "a publisher's unfamiliar packaging announces the release for review without disabling the reviewed version");

        var leonida=PinnedFeed("leonida").Single();
        var altered=Published("leonida",leonida.tag_name,Package("LEONIDA-LARP-CITY-ALL-IN-ONE-v1.3.zip"));
        foreach (var gpu in new[]{"nvidia","amd"}) {
            var replaced=ExpectChannel(Results("leonida",new[]{altered}),gpu,"Replaced");
            Check((bool)Read(replaced,"ReviewedAssetChanged"),gpu+" reports the reviewed download was removed");
        }
        var later=Published("leonida","v1.4",Package("LEONIDA-LARP-CITY-ALL-IN-ONE-v1.4.zip"));
        foreach (var gpu in new[]{"nvidia","amd"}) {
            var newer=ExpectChannel(Results("leonida",new[]{altered,later}),gpu,"NewVersion");
            Check((bool)Read(newer,"ReviewedAssetChanged"),gpu+" still detects the broken pin when a newer version exists");
        }
        var reusedTag=Published("leonida",leonida.tag_name,Package("LEONIDA-LARP-CITY-ALL-IN-ONE-v1.4-.zip"));
        foreach (var gpu in new[]{"nvidia","amd"}) {
            var newer=ExpectChannel(Results("leonida",new[]{reusedTag}),gpu,"NewVersion");
            Check((string)Read(newer,"VersionLabel")=="v1.4" && (string)Read(newer,"PageUrl")==reusedTag.html_url,
                gpu+" reports the package version and the correct link even when the publisher reuses a tag");
        }
        var sameName=PinnedFeed("minixs").Single();
        sameName.assets[0].digest="sha256:"+new string('0',64);
        ExpectChannel(Results("minixs",new[]{sameName}),"nvidia+amd","Replaced");
        var duplicateWindowsZip=Published("vodka","v0.10.0",Package("vodka-win64.zip"),Package("vodka-win64.zip"));
        Check(Read(ExpectChannel(Results("vodka",new[]{duplicateWindowsZip}),"nvidia","NewVersion"),"PublisherAsset")==null,
            "two matching publisher packages cannot be installed by guessing");
        var unsignedDigest=Published("vodka","v0.10.0",Package("vodka-win64.zip"));
        unsignedDigest.assets[0].digest=null;
        Check(Read(ExpectChannel(Results("vodka",new[]{unsignedDigest}),"nvidia","NewVersion"),"PublisherAsset")==null,
            "a stable release without a publisher checksum stays informational");
        unsignedDigest.assets[0].digest="sha256:"+new string('a',64);
        unsignedDigest.body=new string('b',64)+"  vodka-win64.zip";
        Check(Read(ExpectChannel(Results("vodka",new[]{unsignedDigest}),"nvidia","NewVersion"),"PublisherAsset")==null,
            "conflicting checksums cannot qualify as an opt-in publisher download");
        var sameDigest=PinnedFeed("vodka").Single();
        sameDigest.assets[0].size++;
        ExpectChannel(Results("vodka",new[]{sameDigest}),"nvidia","Replaced");
        var noHash=PinnedFeed("minixs").Single();
        noHash.assets[0].digest=null;
        ExpectChannel(Results("minixs",new[]{noHash}),"nvidia+amd","Current");
        noHash.body="MiniXS.exe "+new string('a',64)+"\nMiniXS.exe "+new string('b',64);
        var conflict=ExpectChannel(Results("minixs",new[]{noHash}),"nvidia+amd","Unavailable");
        Check(!(bool)Read(conflict,"ReviewedAssetChanged"),"conflicting checksums cannot prove a reviewed asset was replaced");

        var ambiguous=Published("leonida","v1.4",Package("LEONIDA-LARP-CITY-ALL-IN-ONE-v1.4.zip"),
                                Package("LEONIDA-LARP-CITY-ALL-IN-ONE-v1.4-.zip"));
        var uncertain=Results("leonida",new[]{leonida,ambiguous});
        foreach (var gpu in new[]{"nvidia","amd"}) {
            var announcement=ExpectChannel(uncertain,gpu,"NewVersion");
            Check(((string)Read(announcement,"Detail")).IndexOf("review",StringComparison.OrdinalIgnoreCase)>=0,
                  gpu+" announces a newer ambiguous release for review without choosing a file");
        }
        var ambiguousCurrent=Published("leonida","v1.3",Package("LEONIDA-LARP-CITY-ALL-IN-ONE-v1.3.zip"),
                                        Package("LEONIDA-LARP-CITY-ALL-IN-ONE-v1.3-.zip"));
        foreach (var gpu in new[]{"nvidia","amd"})
            ExpectChannel(Results("leonida",new[]{ambiguousCurrent}),gpu,"Unavailable");

        var noUpdates=PinnedFeed("dilih").ToList();
        var draft=Published("dilih","v9.0.0",Package("Larp-dilih-9.0.0.zip"));draft.draft=true;
        var preview=Published("dilih","v8.0.0",Package("Larp-dilih-8.0.0.zip"));preview.prerelease=true;
        var foreign=Published("dilih","v7.0.0",Package("Larp-dilih-7.0.0.zip"));
        foreign.assets[0].browser_download_url=foreign.assets[0].browser_download_url.Replace("github.com","example.org");
        noUpdates.AddRange(new[]{draft,preview,foreign});
        ExpectChannel(Results("dilih",noUpdates),"nvidia","Current");
        var oldest=noUpdates.Single(row=>row.tag_name=="v1.2.4.2");
        ExpectChannel(Results("dilih",new[]{oldest}),"nvidia","Unavailable");

        var broken=Results("leonida",InterruptedAfter(leonida));
        foreach (var gpu in new[]{"nvidia","amd"}) {
            var error=ExpectChannel(broken,gpu,"Error");
            Check(!(bool)Read(error,"ReviewedAssetChanged"),gpu+" failed publisher request is not proof the installed package changed");
        }
        ExpectChannel(Results("dilih",PinnedFeed("dilih")),"nvidia","Current");

        var installed=catalog.GetMethod("InstalledBuild",Members);
        var upgrades=catalog.GetMethod("AutomaticUpgrades",Members);
        var trials=(IList)catalog.GetField("trials",Members).GetValue(null);
        var savedTrials=trials.Cast<object>().ToArray();
        try {
            // These records exist only in this test process.
            trials.Clear();
            var old=installed.Invoke(null,new object[]{"1.2.4.2-dilih"});
            Check(old!=null && !((IEnumerable)upgrades.Invoke(null,new[]{old})).Cast<object>().Any(),
                "installation-only evidence does not auto-update a saved DILIH selection");
            var parse=assembly.GetType("BuildTrial",true).GetMethod("Parse",Members);
            foreach (var row in reviewed) {
                string[] receipt={(string)Read(row,"ReceiptKey"),"gameplay","2026-01-01","Test GPU","12","driver","os","cpu","32",
                                  "1920x1080","fixture","1","1","","","synthetic"};
                trials.Add(parse.Invoke(null,new object[]{receipt}));
            }
            var upgradeList=((IEnumerable)upgrades.Invoke(null,new[]{old})).Cast<Release>().ToArray();
            string newestTag=PinnedFeed("dilih").OrderByDescending(r=>Version.Parse(r.tag_name.Substring(1))).First().tag_name;
            Check(upgradeList.Length>=2 && upgradeList[0].tag_name==newestTag &&
                  upgradeList.All(r=>Read(r,"source")==sources["dilih"] && !(bool)Read(r,"amdChannel")),
                  "automatic update selects the newer gameplay-reviewed DILIH build from the installed fork");
            var newest=installed.Invoke(null,new object[]{(string)Read(upgradeList[0],"Folder")});
            Check(!((IEnumerable)upgrades.Invoke(null,new[]{newest})).Cast<object>().Any(),
                "the latest installed DILIH build never downgrades to an older reviewed version");
            Check(!((IEnumerable)upgrades.Invoke(null,new object[]{null})).Cast<object>().Any(),
                "an unknown installed fork never gets an automatic replacement");
        } finally {
            trials.Clear();
            foreach (var trial in savedTrials) trials.Add(trial);
        }
    }
}
