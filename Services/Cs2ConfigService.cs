using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CS2CompReady.Services
{
    public class Cs2ConfigService
    {
        public string? DetectCs2CfgDirectory()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                string? steamPath = key?.GetValue("SteamPath")?.ToString()?.Replace('/', '\\');
                if (string.IsNullOrWhiteSpace(steamPath)) return null;

                var libraries = new List<string> { steamPath };
                string vdfPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdfPath))
                {
                    string vdf = File.ReadAllText(vdfPath);
                    foreach (Match m in Regex.Matches(vdf, "\"path\"\\s+\"([^\"]+)\""))
                    {
                        string lib = m.Groups[1].Value.Replace("\\\\", "\\");
                        if (!libraries.Contains(lib, StringComparer.OrdinalIgnoreCase))
                            libraries.Add(lib);
                    }
                }

                foreach (var lib in libraries)
                {
                    string cfgDir = Path.Combine(lib, "steamapps", "common", "Counter-Strike Global Offensive", "game", "csgo", "cfg");
                    if (Directory.Exists(cfgDir)) return cfgDir;
                }
            }
            catch { }
            return null;
        }

        public string BuildAutoexec(HardwareSpecsResult? specs, NetworkJitterResult? net, int fpsMax, int maxPing)
        {
            bool unstableNet = (net?.Jitter ?? 0) > 3.5 || (net?.PacketLossPercent ?? 0) > 0 || specs?.NetworkType == "Wi-Fi";
            var sb = new StringBuilder();
            sb.AppendLine("// === CS2 CompReady Autoexec (Safe-by-Design) ===");
            sb.AppendLine($"fps_max {fpsMax}");
            sb.AppendLine($"mm_dedicated_search_maxping {maxPing}");
            sb.AppendLine(unstableNet ? "rate 524288" : "rate 786432");
            sb.AppendLine(unstableNet ? "cl_net_buffer_ticks 1" : "cl_net_buffer_ticks 0");
            sb.AppendLine("engine_low_latency_sleep_after_client_tick true");
            sb.AppendLine("r_player_visibility_mode 1");
            sb.AppendLine("cl_hud_telemetry_frametime_show 2");
            sb.AppendLine("cl_hud_telemetry_ping_show 2");
            sb.AppendLine("cl_hud_telemetry_net_misdelivery_show 2");
            sb.AppendLine("snd_headphone_eq 0");
            sb.AppendLine("host_writeconfig");
            return sb.ToString();
        }

        public string SaveAutoexecWithBackup(string cfgDir, string content)
        {
            if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);
            string target = Path.Combine(cfgDir, "autoexec.cfg");
            if (File.Exists(target))
            {
                string backupDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backups");
                if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
                File.Copy(target, Path.Combine(backupDir, "autoexec_prev.cfg"), true);
            }
            File.WriteAllText(target, content, new UTF8Encoding(false));
            return target;
        }
    }
}