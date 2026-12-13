using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text;

namespace CS2CompReady.Services
{
    public sealed class AgentSelfTestService
    {
        public string Run(
            HardwareSpecsResult? specs,
            NetworkJitterResult? network,
            System.Collections.Generic.List<DetectedDeviceInfo>? devices)
        {
            var report = new StringBuilder();
            int passed = 0;
            int warnings = 0;
            int failed = 0;

            void AddCheck(string name, bool success, string details, bool isWarning = false)
            {
                string marker = success ? "✓" : isWarning ? "!" : "✕";
                report.AppendLine($"{marker} {name}: {details}");
                if (success) passed++;
                else if (isWarning) warnings++;
                else failed++;
            }

            string? processPath = Environment.ProcessPath;
            AddCheck(
                "Файл приложения",
                !string.IsNullOrWhiteSpace(processPath) && File.Exists(processPath),
                string.IsNullOrWhiteSpace(processPath) ? "путь процесса не определён" : processPath);

            string dataDirectory = AppInstallService.InstallDir;
            try
            {
                Directory.CreateDirectory(dataDirectory);
                Directory.CreateDirectory(AppInstallService.BackupsDir);
                Directory.CreateDirectory(AppInstallService.DownloadsDir);

                string probePath = Path.Combine(dataDirectory, $".self-test-{Guid.NewGuid():N}.tmp");
                try
                {
                    File.WriteAllText(probePath, "ok");
                    File.Delete(probePath);
                    AddCheck("Папка приложения и запись", true, "папки доступны для чтения и записи");
                }
                finally
                {
                    if (File.Exists(probePath))
                        File.Delete(probePath);
                }
            }
            catch (Exception ex)
            {
                AddCheck("Папка приложения и запись", false, ex.Message);
            }

            string appearancePath = Path.Combine(dataDirectory, "appearance.json");
            if (!File.Exists(appearancePath))
            {
                AddCheck("Настройки оформления", true, "используются настройки по умолчанию");
            }
            else
            {
                try
                {
                    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(appearancePath));
                    AddCheck("Настройки оформления", document.RootElement.ValueKind == JsonValueKind.Object,
                        document.RootElement.ValueKind == JsonValueKind.Object ? "JSON-файл читается" : "ожидался JSON-объект");
                }
                catch (Exception ex)
                {
                    AddCheck("Настройки оформления", false, $"файл повреждён: {ex.Message}");
                }
            }

            AddCheck(
                "Диагностика оборудования",
                specs != null,
                specs == null ? "данные ещё не получены" : $"CPU: {specs.Cpu}; GPU: {specs.Gpu}",
                isWarning: specs == null);

            AddCheck(
                "Проверка сети",
                network?.SuccessfulProbes > 0,
                network?.SuccessfulProbes > 0
                    ? $"получено ответов: {network.SuccessfulProbes}, потери: {network.PacketLossPercent:F1}%"
                    : "результат замера отсутствует; запустите проверку сети",
                isWarning: network == null || network.SuccessfulProbes <= 0);

            AddCheck(
                "Проверка устройств",
                devices != null && devices.Count > 0,
                devices == null || devices.Count == 0
                    ? "список устройств не получен"
                    : $"найдено: {devices.Count}, требуют внимания: {devices.Count(device => device.NeedsAttention)}",
                isWarning: devices == null || devices.Count == 0);

            string? cs2ConfigDirectory = new Cs2ConfigService().DetectCs2CfgDirectory();
            AddCheck(
                "Конфигурация CS2",
                !string.IsNullOrWhiteSpace(cs2ConfigDirectory),
                cs2ConfigDirectory ?? "папка cfg не найдена; запустите CS2 один раз через Steam",
                isWarning: string.IsNullOrWhiteSpace(cs2ConfigDirectory));

            string crashLogPath = Path.Combine(dataDirectory, "crash_log.txt");
            if (File.Exists(crashLogPath))
            {
                string recentErrors = string.Join(
                    Environment.NewLine,
                    File.ReadLines(crashLogPath).TakeLast(8));
                report.AppendLine();
                report.AppendLine("Последние записи журнала ошибок (только просмотр):");
                report.AppendLine(recentErrors.Length > 1600 ? recentErrors[^1600..] : recentErrors);
            }

            report.AppendLine();
            report.Append($"Итог: {passed} проверок пройдено, {warnings} предупреждений, {failed} ошибок.");
            if (failed > 0)
                report.AppendLine("\nДля попытки безопасного исправления попросите агента: «устрани найденные дефекты».");
            return report.ToString();
        }
    }
}
