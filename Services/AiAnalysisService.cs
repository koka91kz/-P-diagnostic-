using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CS2CompReady.Services
{
    public class AiAnalysisService
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

        public string BuildLocalReport(HardwareSpecsResult? specs, NetworkJitterResult? net, List<DetectedDeviceInfo>? devices = null)
        {
            if (specs == null) return "Диагностика еще не завершена.";
            var sb = new StringBuilder();
            sb.AppendLine("=== ПЕРСОНАЛЬНЫЙ ИИ-ПОМОЩНИК ПК И CS2 (SAFE-BY-DESIGN) ===");
            sb.AppendLine($"CPU: {specs.Cpu} ({specs.CpuCores} физ. / {specs.LogicalProcessors} лог.)");
            sb.AppendLine($"GPU: {specs.Gpu} ({specs.Vram}, Drv {specs.GpuDriverVersion})");
            sb.AppendLine($"RAM: {specs.RamTotalGb} GB @ {specs.RamSpeedMhz} MHz (свободно {specs.RamFreeGb:F1} GB) | Диск C: свободно {specs.SystemDriveFreeGb} GB");
            sb.AppendLine($"Плата: {specs.Motherboard} | BIOS: {specs.BiosVersion}");
            sb.AppendLine($"Windows: Питание={specs.ActivePowerSchemeName} | GameDVR={(specs.GameDvrEnabled ? "ВКЛ" : "Выкл")} | HAGS={(specs.HagsEnabled ? "ВКЛ" : "Выкл")}");

            if (net != null && net.SuccessfulProbes > 0)
                sb.AppendLine($"Сеть ({specs.NetworkType}): Пинг {net.AvgPing:F1}ms | Jitter ±{net.Jitter:F2}ms | Потери {net.PacketLossPercent:F1}%");

            if (devices != null && devices.Count > 0)
            {
                var broken = devices.Where(d => d.NeedsAttention).ToList();
                sb.AppendLine($"Распознано PnP-устройств (от мыши до монитора): {devices.Count} | Требуют внимания: {broken.Count}");
                foreach (var d in broken.Take(4))
                    sb.AppendLine($"  • [{d.Category}] {d.DeviceName} (ID: {d.HardwareId}) -> {d.StatusLabel}");
            }

            sb.AppendLine();
            sb.AppendLine("ЧТО Я УМЕЮ (напишите простым языком ниже):");
            sb.AppendLine("• Настройки ПК: «устрани все дефекты», «очисти мусор», «проверь автозагрузку», «проверь целостность windows»");
            sb.AppendLine("• Установка только полезного/чистого ПО: «установи directx», «установи c++», «установи 7zip», «установи hwmonitor», «покажи полезные программы»");
            sb.AppendLine("• Удаление лишнего: «список программ», «удали <название программы>»");
            sb.AppendLine("• Драйверы: «не могу найти драйвер», «помоги с nvidia/мышкой/монитором»");
            sb.AppendLine("• Защита: майнеры, вирусы, взломы и левые сайты ЗАБЛОКИРОВАНЫ на уровне ядра программы.");
            return sb.ToString();
        }

        public async Task<(string Reply, SafeCommandProposal? Suggested)> AskInteractiveAsync(
            string question,
            HardwareSpecsResult? specs,
            NetworkJitterResult? net,
            SafeCommandService cmdService,
            List<DetectedDeviceInfo>? devices = null)
        {
            string lower = question.ToLowerInvariant();
            string? violation = cmdService.CheckSafetyViolation(question);
            if (violation != null)
            {
                return ($"[ЗАЩИТА SAFE-BY-DESIGN]: {violation}", null);
            }

            string? savedKey = System.IO.File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, "gemini_key.txt"))
                ? System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "gemini_key.txt")).Trim()
                : null;
            string? apiKey = !string.IsNullOrWhiteSpace(savedKey) ? savedKey : Environment.GetEnvironmentVariable("GEMINI_API_KEY");

            SafeCommandProposal? proposal = null;
            bool isDriverHelp = lower.Contains("драйвер") || lower.Contains("не могу найти") || lower.Contains("помог")
                             || lower.Contains("мыш") || lower.Contains("монитор") || lower.Contains("видео");

            if (isDriverHelp && !lower.StartsWith("установ") && !lower.StartsWith("удал") && !lower.Contains("настройк"))
            {
                var gpuIssue = devices?.FirstOrDefault(d => d.NeedsAttention && d.Category == "Видеокарта");
                string devDetails = "";
                if (devices != null && devices.Count > 0)
                {
                    var relevant = devices.Where(d => d.NeedsAttention || d.Category == "Видеокарта" || d.Category == "Монитор" || d.Category == "Мышь / Клавиатура").Take(6);
                    devDetails = "\nНайденные устройства на вашем ПК:\n" + string.Join("\n", relevant.Select(d => $"- [{d.Category}] {d.DeviceName} (ID: {d.HardwareId}, Версия: {d.DriverVersion}) — {d.StatusLabel}"));
                }

                if (gpuIssue != null && !string.IsNullOrWhiteSpace(gpuIssue.SuggestedWingetId))
                {
                    proposal = new SafeCommandProposal
                    {
                        Title = $"Установить официальный драйвер ({gpuIssue.SuggestedWingetId})",
                        Description = $"Обнаружено устройство {gpuIssue.DeviceName} ({gpuIssue.HardwareId}). Установка через официальный каталог Winget.",
                        CommandPreview = $"winget install --id {gpuIssue.SuggestedWingetId} -e --silent",
                        PowerShellCommand = $"winget install --id {gpuIssue.SuggestedWingetId} -e --accept-package-agreements --accept-source-agreements"
                    };
                }
                else
                {
                    proposal = new SafeCommandProposal
                    {
                        Title = "Сканировать оборудование и проверить WHQL-драйверы Windows",
                        Description = "Запускает pnputil /scan-devices и поиск драйверов в Центре обновлений Windows.",
                        CommandPreview = "pnputil /scan-devices; UsoClient StartScan",
                        PowerShellCommand = "pnputil /scan-devices; UsoClient StartScan; Start-Process 'ms-settings:windowsupdate'; Write-Output 'Сканирование драйверов запущено. Также нажмите кнопку [Все драйверы] на главном окне!'"
                    };
                }

                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    return ($"Я проанализировал все устройства вашего ПК.{devDetails}\n\nНиже готова безопасная кнопка запуска. Также откройте «🔍 Все драйверы (от мыши до монитора)» на главном окне для установки всех драйверов из интернета!", proposal);
                }
            }
            else
            {
                proposal = cmdService.InterpretUserPrompt(question, specs, net);
            }

            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                try
                {
                    string context = BuildLocalReport(specs, net, devices);
                    string sysPrompt =
                        "Ты — персональный системный администратор Windows и CS2-инженер для пользователя.\n" +
                        "Твоя задача: помогать настраивать ПК, находить драйверы, устанавливать ТОЛЬКО официальные полезные программы и безопасно удалять лишнее.\n" +
                        "ЖЕСТКОЕ ПРАВИЛО БЕЗОПАСНОСТИ: категорически ЗАПРЕЩЕНО предлагать майнеры, скрипты с неизвестных сайтов (curl/iwr/Invoke-Expression), кряки, отключение Защитника Windows/брандмауэра или удаление системных папок. Для установки ПО разрешен ТОЛЬКО официальный winget install --id <ID> или системные команды Windows (sfc, powercfg, ms-settings).\n" +
                        "Если нужна команда для выполнения на ПК пользователя, в конце ответа напиши РОВНО ОДНУ команду внутри тега [CMD]...[/CMD].\n\n" +
                        $"Контекст ПК:\n{context}\n\nЗапрос пользователя: {question}";

                    var payload = new
                    {
                        contents = new[]
                        {
                            new
                            {
                                parts = new[] { new { text = sysPrompt } }
                            }
                        }
                    };
                    var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                    var resp = await Http.PostAsync($"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key={apiKey}", content);
                    if (resp.IsSuccessStatusCode)
                    {
                        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                        string? aiText = doc.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString();
                        if (!string.IsNullOrWhiteSpace(aiText))
                        {
                            var match = Regex.Match(aiText, @"\[CMD\](.*?)\[/CMD\]", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                            if (match.Success)
                            {
                                string rawCmd = match.Groups[1].Value.Trim();
                                var checkedProposal = cmdService.ValidateExternalCommand("Команда, предложенная ИИ-помощником", rawCmd);
                                string cleanText = Regex.Replace(aiText, @"\[CMD\].*?\[/CMD\]", "", RegexOptions.Singleline | RegexOptions.IgnoreCase).Trim();
                                if (checkedProposal != null && checkedProposal.IsBlocked)
                                    return ($"{cleanText}\n\n[Защита]: {checkedProposal.Description}", null);
                                return (cleanText, checkedProposal ?? proposal);
                            }
                            return (aiText, proposal != null && !proposal.IsInfoOnly ? proposal : null);
                        }
                    }
                }
                catch { }
            }

            if (proposal != null && proposal.IsBlocked)
                return (proposal.Description, null);

            if (proposal != null && proposal.IsInfoOnly)
                return ($"{proposal.Title}:\n{proposal.Description}", null);

            return ($"Подготовлено безопасное действие: {proposal?.Title}\n{proposal?.Description}\nНажмите кнопку «▶ Выполнить команду» ниже (ничего не запустится без вашего нажатия).", proposal);
        }
    }
}