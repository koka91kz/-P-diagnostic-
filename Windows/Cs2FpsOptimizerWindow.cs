private async Task ApplyFpsOptimizationsAsync()
{
    _logBox.Text = "[FPS Engine] Применение настроек плавности и FPS для CS2...\n";

    await Task.Run(() =>
    {
        if (_chkAutoexec.IsChecked == true)
        {
            string? cfgDir = _configService.DetectCs2CfgDirectory();

            if (string.IsNullOrWhiteSpace(cfgDir))
            {
                AppendLog("✕ Не удалось найти папку CS2 для autoexec.cfg.");
            }
            else
            {
                string content = _configService.BuildAutoexec(
                    specs: null,
                    net: null,
                    fpsMax: 300,
                    maxPing: 80);

                string savedPath = _configService.SaveAutoexecWithBackup(cfgDir, content);
                AppendLog($"✓ autoexec.cfg успешно сохранён: {savedPath}");
            }
        }

        if (_chkRawInput.IsChecked == true)
        {
            _optService.ApplyMMCSSAndMouseTweaks();
            AppendLog("✓ Raw Input 1:1 применен, мышиное ускорение отключено.");
        }

        if (_chkMaxPower.IsChecked == true)
        {
            _optService.ApplyPowerPlanAndUnparkCores();
            _optService.ApplyMMCSSAndMouseTweaks();
            AppendLog("✓ Производительность CPU и MMCSS Games (приоритет CS2) активированы.");
        }

        if (_chkGameDvrOff.IsChecked == true)
        {
            _optService.DisableGameDvr();
            AppendLog("✓ Фоновая запись GameDVR полностью отключена (устранены микрофризы).");
        }

        if (_chkLaunchOptions.IsChecked == true)
        {
            AppendLog(
                "✓ Рекомендуемые параметры запуска Steam для CS2:\n" +
                "-high -threads 4 -novid -nojoy -allow_third_party_software");
        }
    });

    AppendLog("\n[Готово!] Настройки плавности и FPS для CS2 применены.");
    _onLog("[CS2 FPS] Применены твики плавности и autoexec.cfg.");
}