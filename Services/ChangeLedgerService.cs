using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace CS2CompReady.Services
{
    public sealed class ChangeLedgerEntry
    {
        public string TimestampLabel { get; set; } = "";
        public string Area { get; set; } = "pc";
        public string Setting { get; set; } = "";
        public string BeforeValue { get; set; } = "";
        public string AfterValue { get; set; } = "";
        public bool Reverted { get; set; }
    }

    public sealed class ChangeLedgerService
    {
        private const int MaxEntries = 60;
        private readonly string _filePath = AppInstallService.GetAppDataPath("change_ledger.json");

        public List<ChangeLedgerEntry> LoadEntries()
        {
            try
            {
                if (!File.Exists(_filePath)) return new List<ChangeLedgerEntry>();
                string json = File.ReadAllText(_filePath);
                var items = JsonSerializer.Deserialize<List<ChangeLedgerEntry>>(json);
                return items ?? new List<ChangeLedgerEntry>();
            }
            catch
            {
                return new List<ChangeLedgerEntry>();
            }
        }

        public List<ChangeLedgerEntry> RecordChange(
            string area,
            string setting,
            string beforeValue,
            string afterValue,
            bool reverted = false)
        {
            var list = LoadEntries();
            list.Add(new ChangeLedgerEntry
            {
                TimestampLabel = DateTime.Now.ToString("dd.MM HH:mm"),
                Area = area,
                Setting = setting,
                BeforeValue = beforeValue,
                AfterValue = afterValue,
                Reverted = reverted
            });

            if (list.Count > MaxEntries)
            {
                list = list.Skip(list.Count - MaxEntries).ToList();
            }

            SaveEntries(list);
            return list;
        }

        public void Clear()
        {
            try
            {
                if (File.Exists(_filePath)) File.Delete(_filePath);
            }
            catch { }
        }

        public string FormatCompactSummary(int maxLines = 10)
        {
            var items = LoadEntries();
            if (items.Count == 0)
            {
                return "Журнал пуст — здесь автоматически фиксируется каждое реальное изменение («Было → Стало»).";
            }

            var recent = items.AsEnumerable().Reverse().Take(maxLines);
            return string.Join(
                Environment.NewLine,
                recent.Select(e =>
                {
                    string tag = e.Reverted ? "↺ Откат" : e.Area.ToUpperInvariant();
                    return $"[{e.TimestampLabel}] [{tag}] {e.Setting}: {e.BeforeValue}  →  {e.AfterValue}";
                }));
        }

        private void SaveEntries(List<ChangeLedgerEntry> items)
        {
            try
            {
                AppInstallService.EnsureDirectories();
                var json = JsonSerializer.Serialize(items, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_filePath, json);
            }
            catch { }
        }
    }
}
