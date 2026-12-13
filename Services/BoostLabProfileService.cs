using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace CS2CompReady.Services
{
    public sealed class VfCurvePoint
    {
        public int Mv { get; set; }
        public int Mhz { get; set; }
    }

    public sealed class BoostLabProfile
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Subtitle { get; set; } = "";
        public bool IsCustom { get; set; }
        public int CoreOffsetMhz { get; set; }
        public int PowerLimitPct { get; set; } = 105;
        public List<VfCurvePoint> VfCurve { get; set; } = new();
        public bool AutoBoostEnabled { get; set; } = true;
        public bool AntiLagGuardEnabled { get; set; } = true;
        public bool ThermalProtection99 { get; set; }
        public bool DisableGameDvr { get; set; } = true;
        public string DnsPreset { get; set; } = "cloudflare";

        public BoostLabProfile Clone() => new()
        {
            Id = Id,
            Name = Name,
            Subtitle = Subtitle,
            IsCustom = IsCustom,
            CoreOffsetMhz = CoreOffsetMhz,
            PowerLimitPct = PowerLimitPct,
            VfCurve = VfCurve.Select(p => new VfCurvePoint { Mv = p.Mv, Mhz = p.Mhz }).ToList(),
            AutoBoostEnabled = AutoBoostEnabled,
            AntiLagGuardEnabled = AntiLagGuardEnabled,
            ThermalProtection99 = ThermalProtection99,
            DisableGameDvr = DisableGameDvr,
            DnsPreset = DnsPreset
        };
    }

    public sealed class TelemetrySample
    {
        public int Tick { get; set; }
        public int FpsOptimized { get; set; }
        public int FpsBaseline { get; set; }
        public int GpuTemp { get; set; }
        public int CpuTemp { get; set; }
    }

    public sealed class BoostLabProfileStore
    {
        public string ActiveProfileId { get; set; } = "esports";
        public List<BoostLabProfile> CustomProfiles { get; set; } = new();
        public Dictionary<string, BoostLabProfile> EditedPresets { get; set; } = new();
    }

    public sealed class BoostLabProfileService
    {
        private static readonly string StorePath = Path.Combine(AppInstallService.InstallDir, "boostlab_profiles.json");

        public static List<BoostLabProfile> CreateDefaultPresets() => new()
        {
            new BoostLabProfile
            {
                Id = "esports",
                Name = "Киберспорт",
                Subtitle = "Мин. инпут-лаг · Стабильный 1% Low",
                CoreOffsetMhz = 90,
                PowerLimitPct = 105,
                AutoBoostEnabled = true,
                AntiLagGuardEnabled = true,
                ThermalProtection99 = false,
                DisableGameDvr = true,
                DnsPreset = "cloudflare",
                VfCurve = new List<VfCurvePoint>
                {
                    new() { Mv = 750, Mhz = 1620 },
                    new() { Mv = 800, Mhz = 1920 },
                    new() { Mv = 850, Mhz = 2220 },
                    new() { Mv = 900, Mhz = 2520 },
                    new() { Mv = 950, Mhz = 2745 },
                    new() { Mv = 1000, Mhz = 2820 },
                    new() { Mv = 1050, Mhz = 2835 },
                    new() { Mv = 1100, Mhz = 2835 },
                }
            },
            new BoostLabProfile
            {
                Id = "gaming_oc",
                Name = "Игровой (+OC)",
                Subtitle = "Макс. буст частот GPU/CPU",
                CoreOffsetMhz = 145,
                PowerLimitPct = 112,
                AutoBoostEnabled = true,
                AntiLagGuardEnabled = true,
                ThermalProtection99 = false,
                DisableGameDvr = true,
                DnsPreset = "cloudflare",
                VfCurve = new List<VfCurvePoint>
                {
                    new() { Mv = 750, Mhz = 1680 },
                    new() { Mv = 800, Mhz = 1995 },
                    new() { Mv = 850, Mhz = 2310 },
                    new() { Mv = 900, Mhz = 2610 },
                    new() { Mv = 950, Mhz = 2820 },
                    new() { Mv = 1000, Mhz = 2910 },
                    new() { Mv = 1050, Mhz = 2955 },
                    new() { Mv = 1100, Mhz = 2970 },
                }
            },
            new BoostLabProfile
            {
                Id = "silent",
                Name = "Тихий режим",
                Subtitle = "Андервольт · Минимум шума и °C",
                CoreOffsetMhz = -35,
                PowerLimitPct = 82,
                AutoBoostEnabled = false,
                AntiLagGuardEnabled = false,
                ThermalProtection99 = true,
                DisableGameDvr = true,
                DnsPreset = "auto",
                VfCurve = new List<VfCurvePoint>
                {
                    new() { Mv = 750, Mhz = 1515 },
                    new() { Mv = 800, Mhz = 1785 },
                    new() { Mv = 850, Mhz = 2055 },
                    new() { Mv = 900, Mhz = 2295 },
                    new() { Mv = 950, Mhz = 2430 },
                    new() { Mv = 1000, Mhz = 2460 },
                    new() { Mv = 1050, Mhz = 2460 },
                    new() { Mv = 1100, Mhz = 2460 },
                }
            }
        };

        public BoostLabProfileStore LoadStore()
        {
            try
            {
                if (File.Exists(StorePath))
                {
                    var loaded = JsonSerializer.Deserialize<BoostLabProfileStore>(
                        File.ReadAllText(StorePath, Encoding.UTF8),
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (loaded != null)
                    {
                        loaded.CustomProfiles ??= new List<BoostLabProfile>();
                        loaded.EditedPresets ??= new Dictionary<string, BoostLabProfile>();
                        if (string.IsNullOrWhiteSpace(loaded.ActiveProfileId))
                            loaded.ActiveProfileId = "esports";
                        return loaded;
                    }
                }
            }
            catch { }

            return new BoostLabProfileStore();
        }

        public void SaveStore(BoostLabProfileStore store)
        {
            try
            {
                AppInstallService.EnsureDirectories();
                File.WriteAllText(
                    StorePath,
                    JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true }),
                    new UTF8Encoding(false));
            }
            catch { }
        }

        public List<BoostLabProfile> GetAllProfiles(BoostLabProfileStore store)
        {
            var result = new List<BoostLabProfile>();
            foreach (var preset in CreateDefaultPresets())
            {
                if (store.EditedPresets.TryGetValue(preset.Id, out var edited) && edited.VfCurve.Count >= 4)
                {
                    var clone = edited.Clone();
                    clone.Id = preset.Id;
                    clone.IsCustom = false;
                    result.Add(clone);
                }
                else
                {
                    result.Add(preset);
                }
            }

            foreach (var custom in store.CustomProfiles)
            {
                if (!string.IsNullOrWhiteSpace(custom.Id) && custom.VfCurve.Count >= 4)
                {
                    var clone = custom.Clone();
                    clone.IsCustom = true;
                    result.Add(clone);
                }
            }

            return result;
        }

        public static BoostLabProfile GetDefaultPresetById(string id)
        {
            return CreateDefaultPresets().FirstOrDefault(p => p.Id == id)?.Clone()
                   ?? CreateDefaultPresets()[0];
        }

        public static int EstimateBaseFps(HardwareSpecsResult? specs)
        {
            if (specs == null) return 260;
            string tier = new Cs2ConfigService().ClassifyHardwareTier(specs);
            return tier switch
            {
                "High-End / Pro" => 360,
                "Low-End" => 150,
                _ => 260
            };
        }

        public static int EstimateBaseWatts(HardwareSpecsResult? specs)
        {
            if (specs == null) return 190;
            if (specs.IsLaptop) return 115;
            string tier = new Cs2ConfigService().ClassifyHardwareTier(specs);
            return tier switch
            {
                "High-End / Pro" => 240,
                "Low-End" => 135,
                _ => 195
            };
        }
    }
}
