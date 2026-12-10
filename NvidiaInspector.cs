using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using Microsoft.Win32;

internal static class NvidiaInspector {
    internal const string PackageId = "Orbmu2k.nvidiaProfileInspector";
    internal const string PackageFolder = PackageId + "_Microsoft.Winget.Source_8wekyb3d8bbwe";
    const string Executable = "nvidiaProfileInspector.exe";

    internal static string Find() {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programFolders = new[] {
            Environment.GetEnvironmentVariable("ProgramW6432"),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        }.Where(p => !String.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        var winget = new List<string>();
        if (!String.IsNullOrEmpty(local)) winget.Add(Path.Combine(local, "Microsoft", "WinGet"));
        winget.AddRange(programFolders.Select(p => Path.Combine(p, "WinGet")));
        return FindIn(RegisteredFolders(), winget, programFolders.Select(p => Path.Combine(p, "nvidiaProfileInspector")));
    }

    // WinGet identifies portable installs by package and source. InstallLocation also
    // covers --location and non-default portable package roots without scanning a disk.
    static IEnumerable<string> RegisteredFolders() {
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine }) {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 }) {
                string folder = null;
                try {
                    using (var registry = RegistryKey.OpenBaseKey(hive, view))
                    using (var install = registry.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + PackageFolder)) {
                        if (install != null) folder = install.GetValue("InstallLocation") as string;
                    }
                } catch (SecurityException) {} catch (UnauthorizedAccessException) {} catch (IOException) {}
                if (!String.IsNullOrEmpty(folder)) yield return folder;
            }
        }
    }

    internal static string FindIn(IEnumerable<string> registered, IEnumerable<string> winget, IEnumerable<string> portable) {
        var roots = winget.ToArray();
        foreach (string folder in registered) {
            string path = Existing(folder, Executable);
            if (path != null) return path;
        }
        foreach (string root in roots) {
            string path = Existing(root, "Packages", PackageFolder, Executable);
            if (path != null) return path;
        }
        foreach (string root in roots) {
            string path = Existing(root, "Links", "nvpi.exe") ?? Existing(root, "Links", Executable);
            if (path != null) return path;
        }
        foreach (string folder in portable) {
            string path = Existing(folder, Executable);
            if (path != null) return path;
        }
        return null;
    }

    static string Existing(string folder, params string[] parts) {
        if (String.IsNullOrWhiteSpace(folder)) return null;
        try {
            string full = Path.GetFullPath(folder);
            // Reject drive-relative and current-directory-relative values.
            if (!String.Equals(Path.GetPathRoot(folder), Path.GetPathRoot(full), StringComparison.OrdinalIgnoreCase)) return null;
            string path = parts.Aggregate(full, Path.Combine);
            if (!File.Exists(path)) return null;
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) {
                // A leftover WinGet symlink can exist after its target was removed.
                using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {}
            }
            return path;
        } catch (ArgumentException) {} catch (NotSupportedException) {} catch (SecurityException) {}
          catch (UnauthorizedAccessException) {} catch (IOException) {}
        return null;
    }
}
