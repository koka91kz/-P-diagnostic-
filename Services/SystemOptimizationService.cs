using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace CS2CompReady.Services
{
    public class SystemOptimizationService
    {
        private const int SystemMemoryListInformation = 80;
        private const int MemoryPurgeStandbyList = 4;

        [DllImport("ntdll.dll", SetLastError = true)]
        private static extern uint NtSetSystemInformation(int SystemInformationClass, ref int SystemInformation, int SystemInformationLength);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, int DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool LookupPrivilegeValue(string? lpSystemName, string lpName, out long lpLuid);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAllPrivileges, ref TOKEN_PRIVILEGES NewState, int BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct TOKEN_PRIVILEGES
        {
            public int PrivilegeCount;
            public long Luid;
            public int Attributes;
        }

        private static readonly string[] HeavyUserApps = { "chrome", "msedge", "firefox", "opera", "qbittorrent", "utorrent", "epicgameslauncher" };

        public void ApplyPowerPlanAndUnparkCores()
        {
            RunProcess("powercfg.exe", "-duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61");
            RunProcess("powercfg.exe", "-setactive e9a42b02-d5df-448d-aa00-03f14749eb61");
            // Фоллбэк для ноутбуков (Modern Standby), где Ultimate Performance скрыта системой
            RunProcess("powercfg.exe", "-setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
            RunProcess("powercfg.exe", "-setactive SCHEME_MIN");
            RunProcess("powercfg.exe", "-setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMINCORES 100");
            RunProcess("powercfg.exe", "-setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMAXCORES 100");
            RunProcess("powercfg.exe", "-setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMIN 100");
            RunProcess("powercfg.exe", "-setactive SCHEME_CURRENT");
        }

        public void FixAllDetectedDefects(bool hasBasicGpuDriver)
        {
            ApplyPowerPlanAndUnparkCores();
            ApplyNetworkQoSOptimizations();
            CleanMemoryStandbyList(false);
            ApplyMMCSSAndMouseTweaks();

            try
            {
                using var gmKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\GameBar");
                gmKey?.SetValue("AutoGameModeEnabled", 1, RegistryValueKind.DWord);
                using var hagsKey = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
                hagsKey?.SetValue("HwSchMode", 2, RegistryValueKind.DWord);
            }
            catch { }

            RunProcess("netsh.exe", "int tcp set global autotuninglevel=normal");
            if (hasBasicGpuDriver)
            {
                RunProcess("pnputil.exe", "/scan-devices");
                RunProcess("UsoClient.exe", "StartScan");
            }
        }

        public void ApplyNetworkQoSOptimizations()
        {
            using (var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile"))
            {
                key?.SetValue("NetworkThrottlingIndex", unchecked((int)0xffffffff), RegistryValueKind.DWord);
                key?.SetValue("SystemResponsiveness", 0, RegistryValueKind.DWord);
            }

            string psScript = @"
                Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | Disable-NetAdapterPowerManagement -NoRestart -ErrorAction SilentlyContinue;
                if (Get-NetQosPolicy -Name 'CS2_QoS_DSCP46' -ErrorAction SilentlyContinue) { Remove-NetQosPolicy -Name 'CS2_QoS_DSCP46' -Confirm:$false };
                New-NetQosPolicy -Name 'CS2_QoS_DSCP46' -AppPathNameMatchCondition 'cs2.exe' -DSCPAction 46 -ThrottleRateActionBitsPerSecond 0 | Out-Null;
                Clear-DnsClientCache;
            ";
            RunPowerShell(psScript);
        }

        public List<string> GetRunningHeavyUserApps()
        {
            var found = new List<string>();
            foreach (var name in HeavyUserApps)
            {
                if (Process.GetProcessesByName(name).Any())
                    found.Add(name);
            }
            return found;
        }

        public void CleanMemoryStandbyList(bool closeApprovedHeavyUserApps)
        {
            if (closeApprovedHeavyUserApps)
            {
                foreach (var name in HeavyUserApps)
                {
                    foreach (var p in Process.GetProcessesByName(name))
                    {
                        try { p.CloseMainWindow(); } catch { }
                    }
                }
            }

            if (EnablePrivilege("SeProfileSingleProcessPrivilege"))
            {
                int purgeCmd = MemoryPurgeStandbyList;
                NtSetSystemInformation(SystemMemoryListInformation, ref purgeCmd, sizeof(int));
            }
        }

        public void ApplyMMCSSAndMouseTweaks()
        {
            using (var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games"))
            {
                key?.SetValue("GPU Priority", 8, RegistryValueKind.DWord);
                key?.SetValue("Priority", 6, RegistryValueKind.DWord);
                key?.SetValue("Scheduling Category", "High", RegistryValueKind.String);
                key?.SetValue("SFIO Priority", "High", RegistryValueKind.String);
            }

            using (var mouseKey = Registry.CurrentUser.CreateSubKey(@"Control Panel\Mouse"))
            {
                mouseKey?.SetValue("MouseSpeed", "0", RegistryValueKind.String);
                mouseKey?.SetValue("MouseThreshold1", "0", RegistryValueKind.String);
                mouseKey?.SetValue("MouseThreshold2", "0", RegistryValueKind.String);
            }

            DisableGameDvr();
        }

        public void DisableGameDvr()
        {
            using (var dvrKey = Registry.CurrentUser.CreateSubKey(@"System\GameConfigStore"))
            {
                dvrKey?.SetValue("GameDVR_Enabled", 0, RegistryValueKind.DWord);
            }
            using (var barKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\GameDVR"))
            {
                barKey?.SetValue("AppCaptureEnabled", 0, RegistryValueKind.DWord);
            }
        }

        private static bool EnablePrivilege(string privilegeName)
        {
            if (!OpenProcessToken(Process.GetCurrentProcess().Handle, 0x0028, out IntPtr token)) return false;
            if (!LookupPrivilegeValue(null, privilegeName, out long luid)) return false;
            var tp = new TOKEN_PRIVILEGES { PrivilegeCount = 1, Luid = luid, Attributes = 0x00000002 };
            return AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
        }

        private static void RunProcess(string filename, string args)
        {
            using var p = Process.Start(new ProcessStartInfo(filename, args) { CreateNoWindow = true, UseShellExecute = false });
            p?.WaitForExit(3000);
        }

        private static void RunPowerShell(string script)
        {
            string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
            using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -EncodedCommand {encoded}") { CreateNoWindow = true, UseShellExecute = false });
            p?.WaitForExit(5000);
        }
    }
}