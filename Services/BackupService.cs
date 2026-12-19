using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace CS2CompReady.Services
{
    public class RestoreStateMeta
    {
        public string OriginalPowerSchemeGuid { get; set; } = "381b4222-f694-41f0-9685-ff5bb260df2e";
        public string CreatedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
    }

    public class BackupService
    {
        private static readonly string BackupDir = AppInstallService.BackupsDir;
        private static readonly string RestoreRegSystem = Path.Combine(BackupDir, "restore.reg");
        private static readonly string RestoreRegMouse = Path.Combine(BackupDir, "restore_mouse.reg");
        private static readonly string RestoreRegPriority = Path.Combine(BackupDir, "restore_priority.reg");
        private static readonly string RestoreMetaJson = Path.Combine(BackupDir, "restore_state.json");

        public bool HasRestoreBackup() =>
            File.Exists(RestoreRegSystem) ||
            File.Exists(RestoreRegMouse) ||
            File.Exists(RestoreRegPriority) ||
            File.Exists(RestoreMetaJson);

        public void CreateFullBackup()
        {
            if (!Directory.Exists(BackupDir)) Directory.CreateDirectory(BackupDir);

            var diag = new HardwareDiagnosticService().GetHardwareSpecsAsync().GetAwaiter().GetResult();
            var meta = new RestoreStateMeta
            {
                OriginalPowerSchemeGuid = string.IsNullOrWhiteSpace(diag.ActivePowerSchemeGuid)
                    ? "381b4222-f694-41f0-9685-ff5bb260df2e"
                    : diag.ActivePowerSchemeGuid
            };
            File.WriteAllText(RestoreMetaJson, JsonSerializer.Serialize(meta));

            RunReg($"export \"HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile\" \"{RestoreRegSystem}\" /y");
            RunReg($"export \"HKEY_CURRENT_USER\\Control Panel\\Mouse\" \"{RestoreRegMouse}\" /y");
            RunReg($"export \"HKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Control\\PriorityControl\" \"{RestoreRegPriority}\" /y");
        }

        public void RevertFullBackup()
        {
            try
            {
                if (File.Exists(RestoreRegSystem)) RunReg($"import \"{RestoreRegSystem}\"");
                if (File.Exists(RestoreRegMouse)) RunReg($"import \"{RestoreRegMouse}\"");
                if (File.Exists(RestoreRegPriority)) RunReg($"import \"{RestoreRegPriority}\"");

                string targetGuid = "381b4222-f694-41f0-9685-ff5bb260df2e";
                if (File.Exists(RestoreMetaJson))
                {
                    var meta = JsonSerializer.Deserialize<RestoreStateMeta>(File.ReadAllText(RestoreMetaJson));
                    if (meta != null && Guid.TryParse(meta.OriginalPowerSchemeGuid, out _))
                        targetGuid = meta.OriginalPowerSchemeGuid;
                }

                using var pPower = Process.Start(new ProcessStartInfo("powercfg.exe", $"-setactive {targetGuid}") { CreateNoWindow = true, UseShellExecute = false });
                pPower?.WaitForExit(2000);

                using var pNet = Process.Start(new ProcessStartInfo("powershell.exe",
                    "-NoProfile -Command \"Remove-NetQosPolicy -Name 'CS2_QoS_DSCP46' -Confirm:$false -ErrorAction SilentlyContinue; Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback|Virtual|Hyper-V|VMware|TAP|TUN|VPN|WireGuard|Bluetooth' } | Enable-NetAdapterPowerManagement -NoRestart -ErrorAction SilentlyContinue; Start-Service -Name WSearch -ErrorAction SilentlyContinue\"")
                { CreateNoWindow = true, UseShellExecute = false });
                pNet?.WaitForExit(3000);
            }
            catch { }
        }

        private static void RunReg(string args)
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo("reg.exe", args) { CreateNoWindow = true, UseShellExecute = false });
                p?.WaitForExit(2000);
            }
            catch { }
        }
    }
}