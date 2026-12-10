private async Task ApplyNetworkOptimizationsAsync()
{
    _logBox.Text = "[Network Engine] Применение сетевых твиков и QoS для CS2...\n";

    await Task.Run(() =>
    {
        _optService.ApplyNetworkQoSOptimizations();
        AppendLog("✓ Сетевые параметры (NetworkThrottlingIndex, QoS DSCP 46, DNS Flush, энергосбережение NIC) применены.");

        AppendLog("[Test] Замер пинга и джиттера до игровых узлов Valve (15 ICMP зондов)...");

        var result = _jitterService
            .Run15ProbeJitterTestAsync()
            .GetAwaiter()
            .GetResult();

        string verdict;

        if (result.SuccessfulProbes == 0)
        {
            verdict = "Нет успешных ICMP-ответов";
        }
        else if (result.PacketLossPercent > 0)
        {
            verdict = "Есть потери пакетов";
        }
        else if (result.Jitter > 2.5)
        {
            verdict = "Повышенный джиттер";
        }
        else
        {
            verdict = "Стабильное соединение";
        }

        AppendLog(
            $"[Результат] Пинг: {result.AvgPing:F1}ms | " +
            $"Jitter: ±{result.Jitter:F2}ms | " +
            $"Потери: {result.PacketLossPercent:F1}% ({verdict})");
    });

    _onLog("[Network] Сеть полностью оптимизирована.");
}