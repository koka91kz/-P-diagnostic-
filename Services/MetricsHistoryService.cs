using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace CS2CompReady.Services
{
    public sealed class MetricsHistoryEntry
    {
        public string TimestampIso { get; set; } = DateTime.UtcNow.ToString("O");
        public string DisplayTime { get; set; } = DateTime.Now.ToString("dd.MM HH:mm");
        public string Label { get; set; } = "Замер";
        public double PingMs { get; set; }
        public double JitterMs { get; set; }
        public double? BufferbloatDeltaMs { get; set; }
        public string BufferbloatGrade { get; set; } = "";
        public double FreeRamGb { get; set; }
        public int ReadinessScore { get; set; }
    }

    public sealed class MetricsHistoryService
    {
        private const int MaxEntries = 30;
        private readonly string _filePath = AppInstallService.GetAppDataPath("metrics_history.json");

        public List<MetricsHistoryEntry> LoadHistory()
        {
            try
            {
                if (!File.Exists(_filePath)) return new List<MetricsHistoryEntry>();
                var list = JsonSerializer.Deserialize<List<MetricsHistoryEntry>>(File.ReadAllText(_filePath, Encoding.UTF8));
                return list ?? new List<MetricsHistoryEntry>();
            }
            catch
            {
                return new List<MetricsHistoryEntry>();
            }
        }

        public List<MetricsHistoryEntry> RecordSnapshot(MetricsHistoryEntry entry)
        {
            var list = LoadHistory();
            list.Add(entry);
            if (list.Count > MaxEntries)
            {
                list = list.Skip(list.Count - MaxEntries).ToList();
            }

            try
            {
                AppInstallService.EnsureDirectories();
                File.WriteAllText(
                    _filePath,
                    JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true }),
                    Encoding.UTF8);
            }
            catch { }

            return list;
        }

        public void ClearHistory()
        {
            try
            {
                if (File.Exists(_filePath)) File.Delete(_filePath);
            }
            catch { }
        }

        public string FormatCompactSummary(int maxRows = 6)
        {
            var list = LoadHistory();
            if (list.Count == 0)
            {
                return "История замеров пока пуста — запустите буст или тест сети для сохранения первого снимка.";
            }

            var recent = list.AsEnumerable().Reverse().Take(maxRows).ToList();
            var sb = new StringBuilder();
            foreach (var item in recent)
            {
                string bb = !string.IsNullOrWhiteSpace(item.BufferbloatGrade)
                    ? $" | Bloat {item.BufferbloatGrade} (+{item.BufferbloatDeltaMs ?? 0:F1}ms)"
                    : "";
                string pingPart = item.PingMs > 0 ? $"{item.PingMs:F1}ms (±{item.JitterMs:F2}ms)" : "сеть N/A";
                string ramPart = item.FreeRamGb > 0 ? $"{item.FreeRamGb:F1}GB ОЗУ" : "";
                sb.AppendLine($"• [{item.DisplayTime}] {item.Label}: Готовность {item.ReadinessScore}% | {pingPart}{bb}{(string.IsNullOrEmpty(ramPart) ? "" : " | " + ramPart)}");
            }
            return sb.ToString().TrimEnd();
        }
    }
}
