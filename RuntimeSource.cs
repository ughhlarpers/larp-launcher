using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

sealed class RuntimeSource {
    internal readonly string Id, Adapter, Repository, Label, Description;
    internal readonly bool BuiltIn;
    internal bool IsGitHub { get { return new Uri(Repository).Host == "github.com"; } }
    internal string Api {
        get {
            var uri = new Uri(Repository);
            return (IsGitHub ? "https://api.github.com" : uri.GetLeftPart(UriPartial.Authority) + "/api/v1") + "/repos" + uri.AbsolutePath;
        }
    }
    internal bool HasChannels { get { return Adapter == "larpcity" || Adapter == "leonida" || Adapter == "legacy"; } }
    internal static readonly RuntimeSource[] Catalog = ReadCatalog();
    internal static RuntimeSource Official { get { return Catalog.First(s => s.Adapter == "larpcity"); } }
    internal static RuntimeSource ByAdapter(string kind) { return Catalog.First(s => s.Adapter == kind); }

    RuntimeSource(string id, string adapter, string repo, string label, string description, bool builtIn) {
        Id=id; Adapter=adapter; Repository=repo; Label=label; Description=description; BuiltIn=builtIn;
    }
    public override string ToString() { return Label; }

    static RuntimeSource[] ReadCatalog() {
        var sources=new List<RuntimeSource>();
        using(var input=typeof(RuntimeSource).Assembly.GetManifestResourceStream("SourceCatalog.tsv"))
        using(var reader=new StreamReader(input)) {
            reader.ReadLine();
            string line;
            while((line=reader.ReadLine())!=null) {
                if(String.IsNullOrWhiteSpace(line))continue;
                var row=line.Split('\t');
                if(row.Length!=5 || !Regex.IsMatch(row[0],@"\A[a-z0-9-]+\z") ||
                    !new[]{"larpcity","legacy","dilih","ice-amd","standalone","zip","leonida"}.Contains(row[1]) ||
                    !Regex.IsMatch(row[2],@"\Ahttps://[a-z0-9.-]+/[A-Za-z0-9_-]+/[A-Za-z0-9_-][A-Za-z0-9._-]*\z") ||
                    sources.Any(s=>s.Id==row[0] || String.Equals(s.Repository,row[2],StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("invalid runtime source catalog entry");
                sources.Add(new RuntimeSource(row[0],row[1],row[2],row[3],row[4],true));
            }
        }
        return sources.ToArray();
    }
    internal static bool KnownHost(string host) {
        return host=="github.com" || host=="git.larpcity.xyz" || host=="git.gtahub.st" || Catalog.Any(s=>new Uri(s.Repository).Host==host);
    }
    internal static RuntimeSource Parse(string input, out string tag) {
        tag="";
        string value=(input??"").Trim();
        Uri uri;
        if(!Uri.TryCreate(value,UriKind.Absolute,out uri) || uri.Scheme!="https" || !uri.IsDefaultPort ||
            uri.UserInfo!="" || !KnownHost(uri.Host) || uri.Query!="")return null;
        string path=uri.AbsolutePath.TrimEnd('/');
        if(uri.Host=="git.larpcity.xyz" && path.Length==0)return Official;
        var m=Regex.Match(path,@"\A/(?<owner>[A-Za-z0-9_-]+)/(?<repo>[A-Za-z0-9_-][A-Za-z0-9._-]*?)(?:\.git)?(?:/releases(?:/tag/(?<tag>[A-Za-z0-9._+-]+))?)?\z",RegexOptions.IgnoreCase);
        if(!m.Success)return null;
        tag=m.Groups["tag"].Value;
        if(tag.Length==0 && path.EndsWith("/releases",StringComparison.OrdinalIgnoreCase)){
            var fragment=Regex.Match(uri.Fragment,@"\A#release-([A-Za-z0-9._+-]+)\z");
            if(fragment.Success)tag=fragment.Groups[1].Value;
        }
        string repoPath=m.Groups["owner"].Value+"/"+m.Groups["repo"].Value;
        string url=uri.GetLeftPart(UriPartial.Authority)+"/"+repoPath;
        if(uri.Host=="git.larpcity.xyz")return repoPath.Equals("larpcity/larp",StringComparison.OrdinalIgnoreCase)?Official:null;
        if(uri.Host=="github.com" && (repoPath.Equals("larpcity/larp",StringComparison.OrdinalIgnoreCase) ||
            repoPath.Equals("gamingwithhomie/larp",StringComparison.OrdinalIgnoreCase)))return Official;
        if(uri.Host=="github.com" && repoPath.Equals("DelusionalWizard/DelusionFix",StringComparison.OrdinalIgnoreCase))return Catalog.First(s=>s.Id=="delusionfix");
        var known=Catalog.FirstOrDefault(s=>s.Repository.Equals(url,StringComparison.OrdinalIgnoreCase));
        return known??new RuntimeSource(url,"zip",url,uri.Host+" / "+repoPath,
            "Custom source · review the publisher and choose its Windows runtime ZIP.",false);
    }
    internal static RuntimeSource FromSetting(string text) {
        var known=Catalog.FirstOrDefault(s=>s.Id.Equals(text,StringComparison.OrdinalIgnoreCase) ||
            s.Label.Equals(text,StringComparison.OrdinalIgnoreCase));
        if(known!=null)return known;
        if(String.Equals(text,"GitHub",StringComparison.OrdinalIgnoreCase))return Official;
        if(String.Equals(text,"GitHub · RicerBoy / DropItLikeItsHot",StringComparison.OrdinalIgnoreCase))return ByAdapter("dilih");
        string tag;
        return Parse(text!=null && text.StartsWith("https://",StringComparison.OrdinalIgnoreCase)?text:"https://github.com/"+text,out tag);
    }
    internal IEnumerable<Release> PublishedReleases() {
        var json=new JavaScriptSerializer{MaxJsonLength=16000000};
        int size=IsGitHub?100:20;
        string endpoint=Api+"/releases?"+(IsGitHub?"per_page=":"limit=")+size+"&page=";
        using(var client=Packages.Client()){
            for(int page=1;;page++){
                var rows=json.Deserialize<Release[]>(client.DownloadString(endpoint+page));
                foreach(var row in rows)if(row!=null && !row.draft && !String.IsNullOrEmpty(row.tag_name) && row.assets!=null)yield return row;
                if(rows.Length<size)yield break;
            }
        }
    }
    internal bool OwnsAsset(Release release, Asset asset) {
        Uri uri;
        if(asset==null || String.IsNullOrEmpty(asset.name) || asset.name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
            asset.size<=0 || asset.size>4L*1024*1024*1024 ||
            !Uri.TryCreate(asset.browser_download_url,UriKind.Absolute,out uri) || uri.Query!="" || uri.Fragment!="" ||
            uri.UserInfo!="" || uri.GetLeftPart(UriPartial.Authority)!=new Uri(Repository).GetLeftPart(UriPartial.Authority))return false;
        string path=Uri.UnescapeDataString(uri.AbsolutePath);
        string repoPath=new Uri(Repository).AbsolutePath;
        return path.StartsWith(repoPath,IsGitHub?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal) &&
            path.Substring(repoPath.Length)=="/releases/download/"+release.tag_name+"/"+asset.name;
    }
}
