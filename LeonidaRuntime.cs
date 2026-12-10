using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

static class LeonidaRuntime {
    const string ArchiveBin = "LEONIDA LARP CITY ALL-IN-ONE/larp/bin/";
    internal static bool IsBuild(string id) {
        return Regex.IsMatch(id??"", @"\Aleonida-(?:amd|nvidia)-[0-9]+(?:\.[0-9]+){1,3}\z");
    }
    internal static string Version(string asset) {
        // The replacement v1.3 attachment adds a dash before .zip; existing presets use the numeric version.
        var m=Regex.Match(asset??"", @"\ALEONIDA-LARP-CITY-ALL-IN-ONE-v([0-9]+(?:\.[0-9]+){1,3})-?\.zip\z");
        if(!m.Success)throw new InvalidDataException("Unknown Leonida package.");
        return m.Groups[1].Value;
    }
    internal static string Folder(Release r) {
        return "leonida-"+(r.amdChannel?"amd":"nvidia")+"-"+Version(r.assets[0].name);
    }
    internal static string ShaderDirectory(bool amd) {return amd?"shader-replace":"shader-replace-nv";}
    internal static void Configure(ProcessStartInfo info,string root,string build) {
        if(!IsBuild(build))return;
        bool amd=build.StartsWith("leonida-amd-",StringComparison.Ordinal);
        info.EnvironmentVariables["LARP_SHADER_REPLACE"]=Path.Combine(root,build,ShaderDirectory(amd));
        // The NVIDIA engine otherwise attempts to write its own driver profile on startup.
        if(!amd)info.EnvironmentVariables["LARP_NVPROFILE"]="0";
    }
    internal static void Extract(CuratedBuild build,string file,string stage) {
        var release=build.Release();
        string engine=RuntimeLayout.FileName(release.Folder);
        using(var archive=ZipFile.OpenRead(file))
        using(var resource=typeof(LeonidaRuntime).Assembly.GetManifestResourceStream("RuntimeFiles.gz"))
        using(var zip=new GZipStream(resource,CompressionMode.Decompress))
        using(var reader=new StreamReader(zip)) {
            bool found=false;
            string row;
            while((row=reader.ReadLine())!=null) {
                var v=row.Split('\t');if(v.Length!=4 || v[0]!=build.BinSha)continue;
                var parts=v[1].Split('/');long size;
                if(parts.Any(p=>p.Length==0 || p=="." || p==".." || p.IndexOfAny(Path.GetInvalidFileNameChars())>=0) ||
                    !Int64.TryParse(v[2],out size) || size<0 || !CuratedCatalog.Hash(v[3]))throw new InvalidDataException("Invalid Leonida file receipt.");
                var entry=archive.GetEntry(ArchiveBin+v[1]);
                if(entry==null || entry.Length!=size)throw new InvalidDataException("Missing reviewed Leonida file: "+v[1]);
                string dest=Path.Combine(stage,Path.Combine(parts));Directory.CreateDirectory(Path.GetDirectoryName(dest));
                entry.ExtractToFile(dest);
                if(Imports.Hash(dest)!=v[3])throw new InvalidDataException("Leonida file did not match its receipt: "+v[1]);
                if(v[1]==engine && v[3]==build.BinSha)found=true;
            }
            if(!found)throw new InvalidDataException("Missing reviewed Leonida engine.");
        }
        Imports.CheckWindowsBinary(Path.Combine(stage,engine));
        if(!RuntimeLayout.Complete(stage,release.Folder))throw new InvalidDataException("Missing Leonida graphics libraries or shaders.");
    }
}
