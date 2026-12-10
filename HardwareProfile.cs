using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Security;
using Microsoft.Win32;

sealed class AdapterInfo {
    internal string Name, Vendor, Driver;
    internal long MemoryBytes;
    public override string ToString() {
        string memory = MemoryBytes > 0 ? " · " + (MemoryBytes / 1073741824.0).ToString("0.#") + " GiB" : "";
        return Name + memory;
    }
}

sealed class HardwareProfile {
    internal readonly List<AdapterInfo> Adapters = new List<AdapterInfo>();
    internal string Os = "", Cpu = "";
    internal int RamGiB;
    internal bool WindowsX64;
    internal static bool SupportedOS {
        get {
            string arch=Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") ?? Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE");
            return Environment.OSVersion.Platform==PlatformID.Win32NT && Environment.Is64BitOperatingSystem &&
                String.Equals(arch,"AMD64",StringComparison.OrdinalIgnoreCase);
        }
    }

    static void Query(string fields, Action<ManagementObject> read) {
        try {
            using (var search = new ManagementObjectSearcher(fields))
            using (var rows = search.Get())
                foreach (ManagementObject row in rows) using (row) read(row);
        } catch (ManagementException) {} catch (UnauthorizedAccessException) {}
          catch (System.Runtime.InteropServices.COMException) {} catch (SecurityException) {}
    }
    static long DedicatedMemory(string device) {
        // Win32_VideoController.AdapterRAM is only 32 bits. Use the display driver's 64-bit value.
        try {
            using (var system = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var instance = system.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + device)) {
                string driver = instance == null ? null : instance.GetValue("Driver") as string;
                if (String.IsNullOrEmpty(driver)) return 0;
                using (var key = system.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + driver)) {
                    object bytes = key == null ? null : key.GetValue("HardwareInformation.qwMemorySize");
                    if (bytes is long && (long)bytes > 0) return (long)bytes;
                    var raw = bytes as byte[];
                    if (raw != null && raw.Length == 8) return Math.Max(0L, BitConverter.ToInt64(raw, 0));
                }
            }
        } catch (SecurityException) {} catch (UnauthorizedAccessException) {} catch (IOException) {}
        return 0;
    }
    internal static HardwareProfile Detect() {
        var profile = new HardwareProfile();
        profile.WindowsX64 = SupportedOS;
        Query("SELECT Name, PNPDeviceID, DriverVersion, ConfigManagerErrorCode FROM Win32_VideoController", row => {
            string device = Convert.ToString(row["PNPDeviceID"]).ToUpperInvariant();
            string name = Convert.ToString(row["Name"]);
            if (name.Length == 0 || !device.StartsWith(@"PCI\") || Convert.ToUInt32(row["ConfigManagerErrorCode"]) != 0) return;
            string vendor = device.Contains("VEN_10DE") ? "nvidia" : device.Contains("VEN_1002") ? "amd" : device.Contains("VEN_8086") ? "intel" : "other";
            profile.Adapters.Add(new AdapterInfo {Name=name, Vendor=vendor, Driver=Convert.ToString(row["DriverVersion"]), MemoryBytes=DedicatedMemory(device)});
        });
        Query("SELECT Version FROM Win32_OperatingSystem", row => profile.Os=Convert.ToString(row["Version"]));
        Query("SELECT Name FROM Win32_Processor", row => profile.Cpu=Convert.ToString(row["Name"]).Trim());
        Query("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem", row => profile.RamGiB=(int)Math.Round(Convert.ToUInt64(row["TotalPhysicalMemory"])/1073741824.0));
        return profile;
    }
}
