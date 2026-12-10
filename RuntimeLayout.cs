using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// Keep each engine's published filename. Its DLL lookup and graphics driver profile can depend on it.
static class RuntimeLayout {
    internal static readonly string[] EngineNames = { "larp.exe", "larp-nv.exe", "MiniXS.exe", "vodka.exe" };
    internal static bool KnownFile(string name) { return EngineNames.Contains(name,StringComparer.OrdinalIgnoreCase); }

    internal static bool IsStandalone(string build) {
        return Regex.IsMatch(build ?? "", @"\A(?:minixs|vodka)-[0-9]+(?:\.[0-9]+){2,3}\z");
    }

    internal static bool RequiresOwnCache(string build) {
        return IsStandalone(build) || LeonidaRuntime.IsBuild(build);
    }

    internal static string FileName(string build) {
        if(IsStandalone(build))return build.StartsWith("minixs-",StringComparison.Ordinal)?"MiniXS.exe":"vodka.exe";
        if((build??"").StartsWith("leonida-nvidia-",StringComparison.Ordinal))return "larp-nv.exe";
        return "larp.exe";
    }

    internal static string Executable(string root,string build) {
        return Path.Combine(IceAmd.Bin(Path.Combine(root,build)),FileName(build));
    }

    internal static bool Complete(string bin,string build) {
        string engine=FileName(build);
        bool nv=engine=="larp-nv.exe";
        if(!File.Exists(Path.Combine(bin,engine)) ||
            !File.Exists(Path.Combine(bin,nv?"D3D12-nv":"D3D12","D3D12Core.dll")))return false;
        if(engine=="MiniXS.exe")return true; // Replacement shaders are embedded in the published executable.
        string shaders=Path.Combine(bin,nv?"shader-replace-nv":"shader-replace");
        return Directory.Exists(shaders) && Directory.EnumerateFiles(shaders,"*.dxil").Any();
    }

    internal static void InstallStandalone(string root,CuratedBuild build,Release release) {
        string id=release.Folder, dest=Path.Combine(root,id), engine=FileName(id);
        if(Directory.Exists(dest))throw new IOException("This version is already installed.");
        string temp=Directory.CreateDirectory(Path.Combine(root,".install-"+Guid.NewGuid().ToString("N"))).FullName;
        try {
            string payload=Path.Combine(temp,build.Name);
            CuratedCatalog.Download(release,payload);
            string stage=Directory.CreateDirectory(Path.Combine(temp,"runtime")).FullName;
            if(engine=="MiniXS.exe")File.Move(payload,Path.Combine(stage,engine));
            else {
                string unpack=Path.Combine(temp,"package");
                Imports.Extract(payload,unpack);
                File.Copy(Path.Combine(unpack,engine),Path.Combine(stage,engine));
                File.Copy(Path.Combine(unpack,"LICENSE"),Path.Combine(stage,"LICENSE"));
                Packages.CopyTree(Path.Combine(unpack,"shader-replace"),Path.Combine(stage,"shader-replace"));
            }
            Imports.CheckWindowsBinary(Path.Combine(stage,engine));
            if(Imports.Hash(Path.Combine(stage,engine))!=build.BinSha)throw new IOException("The runtime did not match its reviewed executable.");
            CuratedCatalog.InstallLibraries(build,temp,stage);
            if(!Complete(stage,id))throw new IOException("The downloaded runtime is incomplete.");
            Directory.Move(stage,dest);
        } finally { Imports.CleanInstallDirectory(temp); }
    }
}
