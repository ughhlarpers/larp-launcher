using System;
using System.Collections.Generic;
using System.IO;

sealed class DebugCheckpoint {
    const string Source = "https://raw.githubusercontent.com/ughhlarpers/larp-launcher/fa1ddbc2a0ca72ca9ade94a6c14b6825880608aa/saves/";
    public readonly string FileName;
    readonly long length;
    readonly string sha256;

    DebugCheckpoint(string line) {
        string[] fields = line.Split('\t');
        FileName = fields[0];
        length = long.Parse(fields[1]);
        sha256 = fields[2];
    }

    internal static IEnumerable<DebugCheckpoint> Catalog() {
        using (var reader = new StreamReader(typeof(DebugCheckpoint).Assembly.GetManifestResourceStream("DebugSaves.tsv"))) {
            string line;
            while ((line = reader.ReadLine()) != null) yield return new DebugCheckpoint(line);
        }
    }

    internal string Install(string root, string title, Func<bool> running) {
        if (running()) throw new IOException("close the game before changing saves");
        string existing = Path.Combine(root,"saves",FileName);
        if (Matches(existing)) return SaveImport.InstallArchive(existing,title,running);
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"larp-checkpoint-"+Guid.NewGuid().ToString("N"))).FullName;
        try {
            string archive = Path.Combine(folder,"checkpoint.zip");
            using (var client = Packages.Client())
                client.DownloadFile(Source + Uri.EscapeDataString(FileName),archive);
            if (!Matches(archive)) throw new IOException("checkpoint download failed verification. try again.");
            return SaveImport.InstallArchive(archive,title,running);
        } finally { Imports.CleanInstallDirectory(folder); }
    }

    bool Matches(string path) {
        return File.Exists(path) && new FileInfo(path).Length == length &&
            String.Equals(Imports.Hash(path),sha256,StringComparison.OrdinalIgnoreCase);
    }
}
