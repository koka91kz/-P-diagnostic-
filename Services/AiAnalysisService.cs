using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CS2CompReady.Services
{
    public enum AiAssistantMode
    {
        BuiltIn,
        Claude
    }

    public sealed class AiProviderSettings
    {
        public AiAssistantMode AssistantMode { get; set; } = AiAssistantMode.BuiltIn;

        public bool GeminiEnabled { get; set; } = true;
        public string GeminiApiKey { get; set; } = "";
        public string GeminiModel { get; set; } = "gemini-2.5-flash";

        public string ClaudeApiKey { get; set; } = "";
        public string ClaudeModel { get; set; } = "claude-sonnet-4-5";

        public bool OpenAiEnabled { get; set; } = false;
        public string OpenAiApiKey { get; set; } = "";
        public string OpenAiBaseUrl { get; set; } = "https://api.openai.com/v1";
        public string OpenAiModel { get; set; } = "gpt-4o-mini";

        public bool OllamaEnabled { get; set; } = false;
        public string OllamaBaseUrl { get; set; } = "http://localhost:11434";
        public string OllamaModel { get; set; } = "llama3.2";
    }

    public class AiAnalysisService
    {
        private static readonly HttpClient Http = new()
        {
            Timeout = TimeSpan.FromSeconds(20)
        };

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };

        private static string SettingsDirectory =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CS2CompReady");

        private static string SettingsFilePath =>
            Path.Combine(SettingsDirectory, "ai-providers.json");

        public static AiProviderSettings LoadProviderSettings()
        {
            AiProviderSettings settings = new();

            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath);
                    settings = JsonSerializer.Deserialize<AiProviderSettings>(json, JsonOptions)
                               ?? new AiProviderSettings();
                }
            }
            catch
            {
                settings = new AiProviderSettings();
            }

            // Сохраняем совместимость со старой версией приложения,
            // которая записывала ключ в gemini_key.txt рядом с программой.
            if (string.IsNullOrWhiteSpace(settings.GeminiApiKey))
            {
                try
                {
                    string legacyKeyPath = Path.Combine(AppContext.BaseDirectory, "gemini_key.txt");
                    if (File.Exists(legacyKeyPath))
                    {
                        settings.GeminiApiKey = File.ReadAllText(legacyKeyPath).Trim();
                    }
                }
                catch
                {
                    // Если старый файл недоступен, пробуем переменную окружения ниже.
                }
            }

            settings.GeminiApiKey = FirstNonEmpty(
                settings.GeminiApiKey,
                Environment.GetEnvironmentVariable("GEMINI_API_KEY"));

            settings.OpenAiApiKey = FirstNonEmpty(
                settings.OpenAiApiKey,
                Environment.GetEnvironmentVariable("OPENAI_API_KEY"));

            settings.OpenAiBaseUrl = FirstNonEmpty(
                Environment.GetEnvironmentVariable("OPENAI_BASE_URL"),
                settings.OpenAiBaseUrl,
                "https://api.openai.com/v1");

            settings.OpenAiModel = FirstNonEmpty(
                Environment.GetEnvironmentVariable("OPENAI_MODEL"),
                settings.OpenAiModel,
                "gpt-4o-mini");

            settings.OllamaBaseUrl = FirstNonEmpty(
                Environment.GetEnvironmentVariable("OLLAMA_BASE_URL"),
                settings.OllamaBaseUrl,
                "http://localhost:11434");

            settings.OllamaModel = FirstNonEmpty(
                Environment.GetEnvironmentVariable("OLLAMA_MODEL"),
                settings.OllamaModel,
                "llama3.2");

            settings.GeminiModel = FirstNonEmpty(settings.GeminiModel, "gemini-4-hydrogen");
            if (IsDeprecatedGeminiModel(settings.GeminiModel))
            {
                settings.GeminiModel = "gemini-4-hydrogen";
            }

            if (!Enum.IsDefined(settings.AssistantMode))
                settings.AssistantMode = AiAssistantMode.BuiltIn;

            settings.ClaudeApiKey = FirstNonEmpty(
                settings.ClaudeApiKey,
                Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY"));
            settings.ClaudeModel = FirstNonEmpty(settings.ClaudeModel, "claude-sonnet-4-5");

            return settings;
        }

        private static bool IsDeprecatedGeminiModel(string? model)
        {
            if (string.IsNullOrWhiteSpace(model)) return true;
            string m = model.Trim().ToLowerInvariant();
            return m.StartsWith("gemini-1.") ||
                   m.StartsWith("gemini-2.0") ||
                   m.StartsWith("gemini-2.5") ||
                   m == "gemini-pro";
        }

        public async Task<AppearanceThemePalette> GenerateAppearanceThemeAsync(string description)
        {
            string request = description.Trim();
            if (request.Length == 0)
                throw new ArgumentException("Опишите желаемый стиль темы.", nameof(description));
            if (request.Length > 500)
                request = request[..500];

            AiProviderSettings settings = LoadProviderSettings();
            string systemPrompt =
                "Создай контрастную палитру для тёмного игрового приложения Windows. " +
                "Верни только один JSON-объект без Markdown и пояснений с полями: " +
                "name, description, background, surface, border, text, muted, accent, " +
                "success, warning, danger. Все цвета строго в формате #RRGGBB. " +
                "Текст должен быть хорошо читаемым на background и surface. " +
                "name — короткое имя на русском, description — краткое описание на русском.";

            var errors = new List<string>();
            if (settings.AssistantMode == AiAssistantMode.Claude)
            {
                if (string.IsNullOrWhiteSpace(settings.ClaudeApiKey))
                {
                    errors.Add("Claude выбран, но не указан Anthropic API-ключ.");
                }
                else
                {
                    try
                    {
                        string? response = await AskClaudeAsync(
                            settings.ClaudeApiKey,
                            settings.ClaudeModel,
                            systemPrompt,
                            $"Создай тему по этому описанию: {request}");
                        if (!string.IsNullOrWhiteSpace(response))
                            return ParseAppearanceTheme(response);
                        errors.Add("Claude: пустой ответ");
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"Claude: {GetShortError(ex)}");
                    }
                }
            }

            if (settings.AssistantMode == AiAssistantMode.BuiltIn &&
                settings.GeminiEnabled &&
                !string.IsNullOrWhiteSpace(settings.GeminiApiKey))
            {
                var models = new[]
                {
                    FirstNonEmpty(settings.GeminiModel, "gemini-4-hydrogen"),
                    "gemini-4-hydrogen",
                    "gemini-3.8-flash",
                    "gemini-3.5-flash-lite",
                    "gemini-flash-latest"
                }.Distinct(StringComparer.OrdinalIgnoreCase);

                foreach (string model in models)
                {
                    try
                    {
                        string? response = await AskGeminiAsync(
                            settings.GeminiApiKey,
                            model,
                            systemPrompt,
                            $"Создай тему по этому описанию: {request}");
                        if (!string.IsNullOrWhiteSpace(response))
                            return ParseAppearanceTheme(response);
                        errors.Add($"Gemini ({model}): пустой ответ");
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"Gemini ({model}): {GetShortError(ex)}");
                    }
                }
            }

            if (settings.AssistantMode == AiAssistantMode.BuiltIn &&
                settings.OpenAiEnabled &&
                !string.IsNullOrWhiteSpace(settings.OpenAiApiKey))
            {
                try
                {
                    string? response = await AskOpenAiCompatibleAsync(
                        settings.OpenAiBaseUrl,
                        settings.OpenAiApiKey,
                        settings.OpenAiModel,
                        systemPrompt,
                        $"Создай тему по этому описанию: {request}");
                    if (!string.IsNullOrWhiteSpace(response))
                        return ParseAppearanceTheme(response);
                    errors.Add("OpenAI-совместимый API: пустой ответ");
                }
                catch (Exception ex)
                {
                    errors.Add($"OpenAI-совместимый API: {GetShortError(ex)}");
                }
            }

            if (settings.AssistantMode == AiAssistantMode.BuiltIn && settings.OllamaEnabled)
            {
                try
                {
                    string? response = await AskOpenAiCompatibleAsync(
                        settings.OllamaBaseUrl,
                        "",
                        settings.OllamaModel,
                        systemPrompt,
                        $"Создай тему по этому описанию: {request}");
                    if (!string.IsNullOrWhiteSpace(response))
                        return ParseAppearanceTheme(response);
                    errors.Add("Ollama: пустой ответ");
                }
                catch (Exception ex)
                {
                    errors.Add($"Ollama: {GetShortError(ex)}");
                }
            }

            string details = errors.Count == 0
                ? "Не настроен ни один ИИ-провайдер. Добавьте API-ключ в настройках ИИ."
                : string.Join("; ", errors);
            throw new InvalidOperationException($"Не удалось создать тему: {details}");
        }

        private static AppearanceThemePalette ParseAppearanceTheme(string response)
        {
            int start = response.IndexOf('{');
            int end = response.LastIndexOf('}');
            if (start < 0 || end <= start)
                throw new InvalidDataException("ИИ вернул не JSON-палитру.");

            AppearanceThemePalette? palette =
                JsonSerializer.Deserialize<AppearanceThemePalette>(
                    response[start..(end + 1)],
                    JsonOptions);

            if (palette == null ||
                !palette.IsValid() ||
                string.IsNullOrWhiteSpace(palette.Name) ||
                string.IsNullOrWhiteSpace(palette.Description))
                throw new InvalidDataException("ИИ вернул неполную или некорректную палитру.");

            palette.Name = LimitText(palette.Name.Trim(), 60);
            palette.Description = LimitText(palette.Description.Trim(), 240);
            return palette;
        }

        public static void SaveProviderSettings(AiProviderSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            Directory.CreateDirectory(SettingsDirectory);
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(SettingsFilePath, json, new UTF8Encoding(false));
        }

        public string BuildLocalReport(
            HardwareSpecsResult? specs,
            NetworkJitterResult? net,
            List<DetectedDeviceInfo>? devices = null)
        {
            if (specs == null)
            {
                return "Диагностика еще не завершена.";
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== ПЕРСОНАЛЬНЫЙ ИИ-ПОМОЩНИК ПК И CS2 (SAFE-BY-DESIGN) ===");
            sb.AppendLine($"CPU: {specs.Cpu} ({specs.CpuCores} физ. / {specs.LogicalProcessors} лог.)");
            sb.AppendLine($"GPU: {specs.Gpu} ({specs.Vram}, Drv {specs.GpuDriverVersion})");
            sb.AppendLine(
                $"RAM: {specs.RamTotalGb} GB @ {specs.RamSpeedMhz} MHz " +
                $"(свободно {specs.RamFreeGb:F1} GB) | Диск C: свободно {specs.SystemDriveFreeGb} GB");
            sb.AppendLine($"Плата: {specs.Motherboard} | BIOS: {specs.BiosVersion}");
            sb.AppendLine(
                $"Windows: Питание={specs.ActivePowerSchemeName} | " +
                $"GameDVR={(specs.GameDvrEnabled ? "ВКЛ" : "Выкл")} | " +
                $"HAGS={(specs.HagsEnabled ? "ВКЛ" : "Выкл")}");

            if (net != null && net.SuccessfulProbes > 0)
            {
                sb.AppendLine(
                    $"Сеть ({specs.NetworkType}): Пинг {net.AvgPing:F1}ms | " +
                    $"Jitter ±{net.Jitter:F2}ms | Потери {net.PacketLossPercent:F1}%");
            }

            if (devices != null && devices.Count > 0)
            {
                List<DetectedDeviceInfo> broken = devices
                    .Where(d => d.NeedsAttention)
                    .ToList();

                sb.AppendLine(
                    $"Распознано PnP-устройств (от мыши до монитора): {devices.Count} | " +
                    $"Требуют внимания: {broken.Count}");

                foreach (DetectedDeviceInfo device in broken.Take(4))
                {
                    sb.AppendLine(
                        $"  • [{device.Category}] {device.DeviceName} " +
                        $"(ID: {device.HardwareId}) -> {device.StatusLabel}");
                }
            }

            sb.AppendLine();
            sb.AppendLine("ЧТО Я УМЕЮ (напишите простым языком ниже):");
            sb.AppendLine(
                "• Настройки ПК: «устрани все дефекты», «очисти мусор», " +
                "«проверь автозагрузку», «проверь целостность windows»");
            sb.AppendLine(
                "• Установка только полезного/чистого ПО: «установи directx», " +
                "«установи c++», «установи 7zip», «установи hwmonitor», " +
                "«покажи полезные программы»");
            sb.AppendLine("• Удаление лишнего: «список программ», «удали <название программы>»");
            sb.AppendLine("• Драйверы: «не могу найти драйвер», «помоги с nvidia/мышкой/монитором»");
            sb.AppendLine(
                "• Защита: майнеры, вирусы, взломы и левые сайты ЗАБЛОКИРОВАНЫ " +
                "на уровне ядра программы.");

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

            AiProviderSettings settings = LoadProviderSettings();
            SafeCommandProposal? proposal = null;
            string driverDetails = "";

            bool requestsBestCs2Settings =
                (lower.Contains("cs2") ||
                 lower.Contains("конфиг") ||
                 lower.Contains("autoexec") ||
                 Regex.IsMatch(lower, @"\b(кс2?|игр[ауые]?)\b")) &&
                (lower.Contains("настрой") ||
                 lower.Contains("конфиг") ||
                 lower.Contains("оптим") ||
                 lower.Contains("луч"));

            if (requestsBestCs2Settings)
            {
                var configService = new Cs2ConfigService();
                string? configDirectory = configService.DetectCs2CfgDirectory();
                if (string.IsNullOrWhiteSpace(configDirectory))
                {
                    proposal = new SafeCommandProposal
                    {
                        IsInfoOnly = true,
                        Title = "Папка настроек CS2 не найдена",
                        Description = "Не удалось определить папку cfg CS2. Запустите игру один раз через Steam и повторите запрос."
                    };
                }
                else
                {
                    proposal = new SafeCommandProposal
                    {
                        Title = "Применить персональный autoexec.cfg для этого ПК",
                        Description = "Создаёт резервную копию существующего autoexec.cfg и сохраняет новый соревновательный пресет с учётом оборудования и сети. Изменится только файл конфигурации CS2.",
                        CommandPreview = Path.Combine(configDirectory, "autoexec.cfg"),
                        BuiltInAction = "save_best_cs2_settings",
                        ActionPayload = configService.BuildBestForPcAutoexec(specs, net)
                    };
                }
            }

            bool isDriverHelp =
                lower.Contains("драйвер") ||
                lower.Contains("не могу найти") ||
                lower.Contains("помог") ||
                lower.Contains("мыш") ||
                lower.Contains("монитор") ||
                lower.Contains("видео");

            if (proposal == null && isDriverHelp &&
                !lower.StartsWith("установ", StringComparison.Ordinal) &&
                !lower.StartsWith("удал", StringComparison.Ordinal) &&
                !lower.Contains("настройк"))
            {
                DetectedDeviceInfo? gpuIssue = devices?.FirstOrDefault(
                    d => d.NeedsAttention && d.Category == "Видеокарта");

                if (devices != null && devices.Count > 0)
                {
                    IEnumerable<DetectedDeviceInfo> relevant = devices
                        .Where(d =>
                            d.NeedsAttention ||
                            d.Category == "Видеокарта" ||
                            d.Category == "Монитор" ||
                            d.Category == "Мышь / Клавиатура")
                        .Take(6);

                    driverDetails =
                        "\nНайденные устройства на вашем ПК:\n" +
                        string.Join(
                            "\n",
                            relevant.Select(
                                d => $"- [{d.Category}] {d.DeviceName} " +
                                     $"(ID: {d.HardwareId}, Версия: {d.DriverVersion}) — {d.StatusLabel}"));
                }

                if (gpuIssue != null &&
                    !string.IsNullOrWhiteSpace(gpuIssue.SuggestedWingetId))
                {
                    proposal = new SafeCommandProposal
                    {
                        Title = $"Установить официальный драйвер ({gpuIssue.SuggestedWingetId})",
                        Description =
                            $"Обнаружено устройство {gpuIssue.DeviceName} ({gpuIssue.HardwareId}). " +
                            "Установка будет предложена через официальный каталог Winget.",
                        CommandPreview =
                            $"winget install --id {gpuIssue.SuggestedWingetId} -e --silent",
                        PowerShellCommand =
                            $"winget install --id {gpuIssue.SuggestedWingetId} -e " +
                            "--accept-package-agreements --accept-source-agreements"
                    };
                }
                else
                {
                    proposal = new SafeCommandProposal
                    {
                        Title = "Сканировать оборудование и проверить WHQL-драйверы Windows",
                        Description =
                            "Запускает pnputil /scan-devices и поиск драйверов " +
                            "в Центре обновлений Windows.",
                        CommandPreview = "pnputil /scan-devices; UsoClient StartScan",
                        PowerShellCommand =
                            "pnputil /scan-devices; UsoClient StartScan; " +
                            "Start-Process 'ms-settings:windowsupdate'; " +
                            "Write-Output 'Сканирование драйверов запущено'"
                    };
                }
            }
            else if (proposal == null)
            {
                proposal = cmdService.InterpretUserPrompt(question, specs, net);
            }

            string context = BuildLocalReport(specs, net, devices);

            string systemPrompt =
                "Ты — персональный системный администратор Windows и CS2-инженер для пользователя.\n" +
                "Помогай объяснять диагностику, настройки ПК, драйверы и официальное ПО.\n" +
                "ЖЕСТКОЕ ПРАВИЛО БЕЗОПАСНОСТИ: не предлагай майнеры, вирусы, взломы, " +
                "скрытые загрузчики, отключение антивируса, удаление системных файлов, " +
                "загрузку и запуск скриптов с неизвестных сайтов.\n" +
                "Не утверждай, что команда безопасна, если не уверен. Не проси раскрыть секреты, " +
                "пароли или API-ключи.\n" +
                "Если нужна команда для выполнения на ПК пользователя, добавь в конце ответа " +
                "ровно один блок [CMD]команда[/CMD]. Команда должна быть короткой и понятной. " +
                "Если команда не нужна, не выводи блок [CMD].\n\n" +
                $"Контекст ПК:\n{context}\n\n" +
                $"Найденные устройства:\n{driverDetails}\n\n" +
                $"Запрос пользователя: {question}";

            var providerErrors = new List<string>();

            if (settings.AssistantMode == AiAssistantMode.Claude)
            {
                if (string.IsNullOrWhiteSpace(settings.ClaudeApiKey))
                {
                    providerErrors.Add("Claude выбран, но не указан Anthropic API-ключ. Откройте «ИИ-провайдеры».");
                }
                else
                {
                    try
                    {
                        string? response = await AskClaudeAsync(
                            settings.ClaudeApiKey,
                            settings.ClaudeModel,
                            systemPrompt,
                            question);
                        if (!string.IsNullOrWhiteSpace(response))
                            return ProcessAiResponse(response, proposal, cmdService);

                        providerErrors.Add("Claude: пустой ответ");
                    }
                    catch (Exception ex)
                    {
                        providerErrors.Add($"Claude: {GetShortError(ex)}");
                    }
                }
            }

            if (settings.AssistantMode == AiAssistantMode.BuiltIn && settings.GeminiEnabled)
            {
                if (string.IsNullOrWhiteSpace(settings.GeminiApiKey))
                {
                    providerErrors.Add("Google Gemini (основной): не указан API-ключ — нажмите «⚙ ИИ-провайдеры» и вставьте ключ Gemini");
                }
                else
                {
                    var geminiModels = new List<string>();
                    string primaryModel = FirstNonEmpty(settings.GeminiModel, "gemini-4-hydrogen");
                    if (!IsDeprecatedGeminiModel(primaryModel))
                    {
                        geminiModels.Add(primaryModel);
                    }
                    foreach (string fallback in new[] { "gemini-4-hydrogen", "gemini-3.8-flash", "gemini-3.5-flash-lite", "gemini-flash-latest" })
                    {
                        if (!geminiModels.Contains(fallback, StringComparer.OrdinalIgnoreCase))
                            geminiModels.Add(fallback);
                    }

                    foreach (string candidateModel in geminiModels)
                    {
                        try
                        {
                            string? response = await AskGeminiAsync(
                                settings.GeminiApiKey,
                                candidateModel,
                                systemPrompt,
                                question);

                            if (!string.IsNullOrWhiteSpace(response))
                            {
                                var processed = ProcessAiResponse(response, proposal, cmdService);
                                if (!string.Equals(candidateModel, primaryModel, StringComparison.OrdinalIgnoreCase))
                                {
                                    return (
                                        $"[Авто-переключение Gemini: {primaryModel} → {candidateModel}]\n\n{processed.Reply}",
                                        processed.Suggested);
                                }
                                return processed;
                            }

                            providerErrors.Add($"Gemini ({candidateModel}): пустой ответ");
                        }
                        catch (Exception ex)
                        {
                            providerErrors.Add($"Gemini ({candidateModel}): {GetShortError(ex)}");
                        }
                    }
                }
            }

            if (settings.AssistantMode == AiAssistantMode.BuiltIn &&
                settings.OpenAiEnabled &&
                !string.IsNullOrWhiteSpace(settings.OpenAiApiKey))
            {
                try
                {
                    string? response = await AskOpenAiCompatibleAsync(
                        settings.OpenAiBaseUrl,
                        settings.OpenAiApiKey,
                        settings.OpenAiModel,
                        systemPrompt,
                        question);

                    if (!string.IsNullOrWhiteSpace(response))
                    {
                        return ProcessAiResponse(response, proposal, cmdService);
                    }

                    providerErrors.Add("OpenAI-совместимый API: пустой ответ");
                }
                catch (Exception ex)
                {
                    providerErrors.Add($"OpenAI-совместимый API: {GetShortError(ex)}");
                }
            }

            if (settings.AssistantMode == AiAssistantMode.BuiltIn && settings.OllamaEnabled)
            {
                try
                {
                    string? response = await AskOpenAiCompatibleAsync(
                        settings.OllamaBaseUrl,
                        "",
                        settings.OllamaModel,
                        systemPrompt,
                        question);

                    if (!string.IsNullOrWhiteSpace(response))
                    {
                        return ProcessAiResponse(response, proposal, cmdService);
                    }

                    providerErrors.Add("Ollama: пустой ответ");
                }
                catch (Exception ex)
                {
                    providerErrors.Add($"Ollama: {GetShortError(ex)}");
                }
            }

            if (proposal != null && proposal.IsBlocked)
            {
                return (proposal.Description, null);
            }

            if (proposal != null && proposal.IsInfoOnly)
            {
                return ($"{proposal.Title}:\n{proposal.Description}", null);
            }

            string providerStatus = providerErrors.Count > 0
                ? "\n\nПровайдеры ИИ недоступны: " + string.Join("; ", providerErrors)
                : "\n\nНе настроен ни один доступный провайдер. " +
                  "Проверьте параметры кнопкой «⚙ ИИ-провайдеры».";

            if (proposal != null)
            {
                return (
                    $"Подготовлено безопасное действие: {proposal.Title}\n" +
                    $"{proposal.Description}\n" +
                    "Нажмите кнопку «▶ Выполнить команду», чтобы выполнить действие." +
                    providerStatus,
                    proposal);
            }

            return (
                "Не удалось получить ответ от настроенных ИИ-провайдеров." +
                providerStatus,
                null);
        }

        private static async Task<string?> AskGeminiAsync(
            string apiKey,
            string model,
            string systemPrompt,
            string question)
        {
            string selectedModel = FirstNonEmpty(model, "gemini-2.5-flash");
            string url =
                "https://generativelanguage.googleapis.com/v1beta/models/" +
                Uri.EscapeDataString(selectedModel) +
                ":generateContent?key=" +
                Uri.EscapeDataString(apiKey);

            var payload = new
            {
                systemInstruction = new
                {
                    parts = new[]
                    {
                        new { text = systemPrompt }
                    }
                },
                contents = new[]
                {
                    new
                    {
                        role = "user",
                        parts = new[]
                        {
                            new { text = question }
                        }
                    }
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(payload),
                    Encoding.UTF8,
                    "application/json")
            };

            using HttpResponseMessage response = await Http.SendAsync(request);
            string responseText = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"HTTP {(int)response.StatusCode}: {LimitText(responseText, 240)}");
            }

            using JsonDocument document = JsonDocument.Parse(responseText);

            if (!document.RootElement.TryGetProperty("candidates", out JsonElement candidates) ||
                candidates.ValueKind != JsonValueKind.Array ||
                candidates.GetArrayLength() == 0)
            {
                throw new InvalidOperationException("Gemini не вернул candidates.");
            }

            JsonElement candidate = candidates[0];

            if (!candidate.TryGetProperty("content", out JsonElement content) ||
                !content.TryGetProperty("parts", out JsonElement parts) ||
                parts.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("В ответе Gemini отсутствует текст.");
            }

            var text = new StringBuilder();

            foreach (JsonElement part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("text", out JsonElement textElement) &&
                    textElement.ValueKind == JsonValueKind.String)
                {
                    text.AppendLine(textElement.GetString());
                }
            }

            string result = text.ToString().Trim();
            return string.IsNullOrWhiteSpace(result) ? null : result;
        }

        private static async Task<string?> AskClaudeAsync(
            string apiKey,
            string model,
            string systemPrompt,
            string question)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new ArgumentException("Для Claude нужен Anthropic API-ключ.", nameof(apiKey));

            var payload = new
            {
                model = FirstNonEmpty(model, "claude-sonnet-4-5"),
                max_tokens = 1600,
                system = systemPrompt,
                messages = new[]
                {
                    new
                    {
                        role = "user",
                        content = question
                    }
                }
            };

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://api.anthropic.com/v1/messages")
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(payload),
                    Encoding.UTF8,
                    "application/json")
            };
            request.Headers.Add("x-api-key", apiKey.Trim());
            request.Headers.Add("anthropic-version", "2023-06-01");

            using HttpResponseMessage response = await Http.SendAsync(request);
            string responseText = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"Anthropic API вернул HTTP {(int)response.StatusCode}: {LimitText(responseText, 240)}");
            }

            using JsonDocument document = JsonDocument.Parse(responseText);
            if (!document.RootElement.TryGetProperty("content", out JsonElement content) ||
                content.ValueKind != JsonValueKind.Array)
                throw new InvalidOperationException("Claude не вернул content.");

            var text = new StringBuilder();
            foreach (JsonElement block in content.EnumerateArray())
            {
                if (block.TryGetProperty("type", out JsonElement type) &&
                    type.GetString() == "text" &&
                    block.TryGetProperty("text", out JsonElement textElement) &&
                    textElement.ValueKind == JsonValueKind.String)
                    text.AppendLine(textElement.GetString());
            }

            string result = text.ToString().Trim();
            return string.IsNullOrWhiteSpace(result) ? null : result;
        }

        private static async Task<string?> AskOpenAiCompatibleAsync(
            string baseUrl,
            string apiKey,
            string model,
            string systemPrompt,
            string question)
        {
            string selectedModel = FirstNonEmpty(model, "gpt-4o-mini");
            string url = BuildChatCompletionsUrl(baseUrl);

            var payload = new
            {
                model = selectedModel,
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = systemPrompt
                    },
                    new
                    {
                        role = "user",
                        content = question
                    }
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(payload),
                    Encoding.UTF8,
                    "application/json")
            };

            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", apiKey.Trim());
            }

            using HttpResponseMessage response = await Http.SendAsync(request);
            string responseText = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"HTTP {(int)response.StatusCode}: {LimitText(responseText, 240)}");
            }

            using JsonDocument document = JsonDocument.Parse(responseText);

            if (!document.RootElement.TryGetProperty("choices", out JsonElement choices) ||
                choices.ValueKind != JsonValueKind.Array ||
                choices.GetArrayLength() == 0)
            {
                throw new InvalidOperationException("API не вернул choices.");
            }

            JsonElement choice = choices[0];

            if (!choice.TryGetProperty("message", out JsonElement message) ||
                !message.TryGetProperty("content", out JsonElement content))
            {
                throw new InvalidOperationException("В ответе API отсутствует message.content.");
            }

            string? result = ReadMessageContent(content);
            return string.IsNullOrWhiteSpace(result) ? null : result.Trim();
        }

        private static string BuildChatCompletionsUrl(string baseUrl)
        {
            string value = FirstNonEmpty(baseUrl, "https://api.openai.com/v1")
                .Trim()
                .TrimEnd('/');

            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new InvalidOperationException(
                    "Адрес API должен быть абсолютным HTTP- или HTTPS-URL.");
            }

            if (value.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }

            if (value.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
            {
                return value + "/chat/completions";
            }

            return value + "/v1/chat/completions";
        }

        private static string? ReadMessageContent(JsonElement content)
        {
            if (content.ValueKind == JsonValueKind.String)
            {
                return content.GetString();
            }

            // Поддерживаем API, которые возвращают content как массив текстовых частей.
            if (content.ValueKind == JsonValueKind.Array)
            {
                var result = new StringBuilder();

                foreach (JsonElement item in content.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        result.AppendLine(item.GetString());
                    }
                    else if (item.ValueKind == JsonValueKind.Object &&
                             item.TryGetProperty("text", out JsonElement text) &&
                             text.ValueKind == JsonValueKind.String)
                    {
                        result.AppendLine(text.GetString());
                    }
                }

                return result.ToString().Trim();
            }

            return null;
        }

        private static (string Reply, SafeCommandProposal? Suggested) ProcessAiResponse(
            string aiText,
            SafeCommandProposal? existingProposal,
            SafeCommandService cmdService)
        {
            Match match = Regex.Match(
                aiText,
                @"\[CMD\](.*?)\[/CMD\]",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);

            if (match.Success)
            {
                string rawCommand = match.Groups[1].Value.Trim();
                string cleanText = Regex.Replace(
                    aiText,
                    @"\[CMD\].*?\[/CMD\]",
                    "",
                    RegexOptions.Singleline | RegexOptions.IgnoreCase).Trim();

                if (existingProposal?.BuiltInAction != null)
                {
                    return (cleanText, existingProposal);
                }

                SafeCommandProposal? checkedProposal =
                    cmdService.ValidateExternalCommand(
                        "Команда, предложенная ИИ-помощником",
                        rawCommand);

                if (checkedProposal != null && checkedProposal.IsBlocked)
                {
                    return (
                        $"{cleanText}\n\n[Защита]: {checkedProposal.Description}",
                        null);
                }

                return (cleanText, checkedProposal ?? existingProposal);
            }

            return (
                aiText,
                existingProposal != null && !existingProposal.IsInfoOnly
                    ? existingProposal
                    : null);
        }

        private static string GetShortError(Exception exception)
        {
            string message = exception.Message;

            if (string.IsNullOrWhiteSpace(message))
            {
                message = exception.GetType().Name;
            }

            return LimitText(message.Replace('\r', ' ').Replace('\n', ' '), 240);
        }

        private static string LimitText(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            {
                return value;
            }

            return value.Substring(0, maxLength) + "...";
        }

        private static string FirstNonEmpty(params string?[] values)
        {
            foreach (string? value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }

            return "";
        }
    }
}