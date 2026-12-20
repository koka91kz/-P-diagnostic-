using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;

namespace CS2CompReady.Services
{
    public class NetworkJitterResult
    {
        public string TargetHost { get; set; } = "162.254.197.180";
        public double AvgPing { get; set; }
        public double Jitter { get; set; }
        public double PacketLossPercent { get; set; }
        public int SuccessfulProbes { get; set; }
        public List<double> ProbeLatencies { get; set; } = new();
    }

    public sealed class ValveRelayPingItem
    {
        public string RegionName { get; set; } = "";
        public string Host { get; set; } = "";
        public double? PingMs { get; set; }
        public bool Reachable => PingMs.HasValue;
    }

    public sealed class BufferbloatAndRelaysResult
    {
        public double IdlePingMs { get; set; }
        public double LoadedPingMs { get; set; }
        public double DeltaMs { get; set; }
        public string Grade { get; set; } = "A";
        public string Summary { get; set; } = "";
        public int RecommendedMaxPing { get; set; } = 65;
        public List<ValveRelayPingItem> Relays { get; set; } = new();
    }

    public sealed class MtrHopItem
    {
        public int Hop { get; set; }
        public string Host { get; set; } = "*";
        public double LossPercent { get; set; }
        public double? AvgMs { get; set; }
        public double? MaxMs { get; set; }
        public string Status { get; set; } = "ok";
    }

    public sealed class MtrRouteReport
    {
        public string RegionKey { get; set; } = "frankfurt";
        public string RegionName { get; set; } = "Frankfurt (DE)";
        public string TargetHost { get; set; } = "162.254.197.180";
        public List<MtrHopItem> Hops { get; set; } = new();
        public string Verdict { get; set; } = "";
        public string SuspectScope { get; set; } = "clean";
    }

    public class NetworkJitterService
    {
        private static readonly string[] ValveCs2Relays = new[]
        {
            "162.254.197.180",
            "162.254.198.102",
            "1.1.1.1"
        };

        private static readonly (string Name, string Host)[] ValveSdrEuRelays = new[]
        {
            ("Stockholm (SE)", "162.254.199.181"),
            ("Frankfurt (DE)", "162.254.197.180"),
            ("Vienna (AT)", "146.66.155.1"),
            ("Helsinki (FI)", "185.25.181.1"),
            ("Warsaw (PL)", "155.133.248.34"),
        };

        public async Task<NetworkJitterResult> Run15ProbeJitterTestAsync()
        {
            string activeTarget = await PickReachableRelayAsync();
            var latencies = new List<double>();
            int lostPackets = 0;
            const int totalProbes = 15;

            using var ping = new Ping();

            for (int i = 0; i < totalProbes; i++)
            {
                try
                {
                    var sw = Stopwatch.StartNew();
                    var reply = await ping.SendPingAsync(activeTarget, 800);
                    sw.Stop();

                    if (reply.Status == IPStatus.Success)
                    {
                        double rtt = reply.RoundtripTime > 0 ? reply.RoundtripTime : sw.Elapsed.TotalMilliseconds;
                        latencies.Add(rtt);
                    }
                    else
                    {
                        lostPackets++;
                    }
                }
                catch
                {
                    lostPackets++;
                }

                await Task.Delay(75);
            }

            var result = new NetworkJitterResult
            {
                TargetHost = activeTarget,
                ProbeLatencies = latencies,
                SuccessfulProbes = latencies.Count,
                PacketLossPercent = (double)lostPackets / totalProbes * 100.0
            };

            if (latencies.Count > 0)
            {
                result.AvgPing = latencies.Average();
                double sumSq = latencies.Sum(v => (v - result.AvgPing) * (v - result.AvgPing));
                result.Jitter = Math.Sqrt(sumSq / latencies.Count);
            }

            return result;
        }

        public async Task<BufferbloatAndRelaysResult> RunBufferbloatAndSdrRelayTestAsync()
        {
            var res = new BufferbloatAndRelaysResult();

            // 1. Параллельный пинг ретрансляторов Valve SDR
            var relayTasks = ValveSdrEuRelays.Select(async item =>
            {
                var samples = new List<double>();
                using var p = new Ping();
                for (int i = 0; i < 3; i++)
                {
                    try
                    {
                        var sw = Stopwatch.StartNew();
                        var r = await p.SendPingAsync(item.Host, 900);
                        sw.Stop();
                        if (r.Status == IPStatus.Success)
                        {
                            samples.Add(r.RoundtripTime > 0 ? r.RoundtripTime : sw.Elapsed.TotalMilliseconds);
                        }
                    }
                    catch { }
                    await Task.Delay(35);
                }

                return new ValveRelayPingItem
                {
                    RegionName = item.Name,
                    Host = item.Host,
                    PingMs = samples.Count > 0 ? Math.Round(samples.Average(), 1) : null
                };
            }).ToArray();

            var relayResults = await Task.WhenAll(relayTasks);
            res.Relays = relayResults
                .OrderBy(r => r.PingMs ?? 9999)
                .ToList();

            var bestRelay = res.Relays.FirstOrDefault(r => r.PingMs.HasValue);
            res.RecommendedMaxPing = bestRelay?.PingMs.HasValue == true
                ? Math.Clamp((int)Math.Ceiling(bestRelay.PingMs.Value + 20.0), 40, 150)
                : 65;

            // 2. Bufferbloat: сравниваем пинг до 1.1.1.1 в покое vs под параллельной загрузкой потока
            string probeHost = "1.1.1.1";
            var idleSamples = await MeasurePingSeriesAsync(probeHost, 5);
            double idleAvg = idleSamples.Count > 0 ? idleSamples.Average() : 0;

            var loadedSamples = new List<double>();
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3.5)))
            {
                Task loadTask = Task.Run(async () =>
                {
                    try
                    {
                        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
                        string[] urls =
                        {
                            "https://speed.cloudflare.com/__down?bytes=15000000",
                            "https://proof.ovh.net/files/10Mb.dat"
                        };
                        foreach (var url in urls)
                        {
                            if (cts.IsCancellationRequested) break;
                            try
                            {
                                using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                                if (!resp.IsSuccessStatusCode) continue;
                                using var stream = await resp.Content.ReadAsStreamAsync(cts.Token);
                                var buffer = new byte[65536];
                                while (!cts.IsCancellationRequested)
                                {
                                    int read = await stream.ReadAsync(buffer, 0, buffer.Length, cts.Token);
                                    if (read <= 0) break;
                                }
                                break;
                            }
                            catch { }
                        }
                    }
                    catch { }
                });

                await Task.Delay(350);
                loadedSamples = await MeasurePingSeriesAsync(probeHost, 7);
                cts.Cancel();
                try { await loadTask; } catch { }
            }

            double loadedAvg = loadedSamples.Count > 0 ? loadedSamples.Average() : idleAvg;
            double delta = Math.Max(0, loadedAvg - idleAvg);
            res.IdlePingMs = Math.Round(idleAvg, 1);
            res.LoadedPingMs = Math.Round(loadedAvg, 1);
            res.DeltaMs = Math.Round(delta, 1);

            if (idleAvg <= 0)
            {
                res.Grade = "N/A";
                res.Summary = "ICMP 1.1.1.1 не ответил (проверьте брандмауэр).";
            }
            else if (delta < 5.0)
            {
                res.Grade = "A+";
                res.Summary = $"Отлично! Почти нулевой Bufferbloat (+{res.DeltaMs:F1} мс под нагрузкой). Канал стабилен даже при фоновом трафике.";
            }
            else if (delta < 15.0)
            {
                res.Grade = "A";
                res.Summary = $"Хорошо (+{res.DeltaMs:F1} мс под нагрузкой). Лёгкий рост задержки допустим для Premier/FACEIT.";
            }
            else if (delta < 45.0)
            {
                res.Grade = "B";
                res.Summary = $"Умеренный Bufferbloat (+{res.DeltaMs:F1} мс). Закрывайте браузеры/торренты перед матчем или включите SQM/QoS на роутере.";
            }
            else
            {
                res.Grade = "C";
                res.Summary = $"Сильный Bufferbloat (+{res.DeltaMs:F1} мс под нагрузкой)! Любое фоновое обновление вызовет скачки пинга — обязательно включайте Anti-Lag Guard и SQM на роутере.";
            }

            return res;
        }

        private static async Task<List<double>> MeasurePingSeriesAsync(string host, int count)
        {
            var list = new List<double>();
            using var ping = new Ping();
            for (int i = 0; i < count; i++)
            {
                try
                {
                    var sw = Stopwatch.StartNew();
                    var reply = await ping.SendPingAsync(host, 900);
                    sw.Stop();
                    if (reply.Status == IPStatus.Success)
                    {
                        list.Add(reply.RoundtripTime > 0 ? reply.RoundtripTime : sw.Elapsed.TotalMilliseconds);
                    }
                }
                catch { }
                await Task.Delay(120);
            }
            return list;
        }

        public async Task<MtrRouteReport> RunMtrToValveRelayAsync(string regionKey)
        {
            string normalized = (regionKey ?? "frankfurt").Trim().ToLowerInvariant();
            (string Name, string Host) target = normalized switch
            {
                "stockholm" => ("Stockholm (SE)", "162.254.199.181"),
                "vienna" => ("Vienna (AT)", "146.66.155.1"),
                "helsinki" => ("Helsinki (FI)", "185.25.181.1"),
                "warsaw" => ("Warsaw (PL)", "155.133.248.34"),
                _ => ("Frankfurt (DE)", "162.254.197.180"),
            };
            if (normalized != "stockholm" && normalized != "vienna" && normalized != "helsinki" && normalized != "warsaw")
            {
                normalized = "frankfurt";
            }

            var report = new MtrRouteReport
            {
                RegionKey = normalized,
                RegionName = target.Name,
                TargetHost = target.Host
            };

            byte[] payload = new byte[32];
            using var ping = new Ping();
            const int maxHops = 14;
            const int probesPerHop = 3;

            for (int ttl = 1; ttl <= maxHops; ttl++)
            {
                var rtts = new List<double>();
                int lost = 0;
                string hopHost = "*";
                bool reachedTarget = false;
                var options = new PingOptions(ttl, true);

                for (int p = 0; p < probesPerHop; p++)
                {
                    try
                    {
                        var sw = Stopwatch.StartNew();
                        var reply = await ping.SendPingAsync(target.Host, 700, payload, options);
                        sw.Stop();

                        if (reply.Status == IPStatus.Success || reply.Status == IPStatus.TtlExpired)
                        {
                            double ms = reply.RoundtripTime > 0 ? reply.RoundtripTime : sw.Elapsed.TotalMilliseconds;
                            rtts.Add(ms);
                            if (reply.Address != null) hopHost = reply.Address.ToString();
                            if (reply.Status == IPStatus.Success || hopHost == target.Host) reachedTarget = true;
                        }
                        else
                        {
                            lost++;
                        }
                    }
                    catch
                    {
                        lost++;
                    }
                    await Task.Delay(25);
                }

                double lossPct = Math.Round((double)lost / probesPerHop * 100.0, 0);
                double? avgMs = rtts.Count > 0 ? Math.Round(rtts.Average(), 1) : null;
                double? maxMs = rtts.Count > 0 ? Math.Round(rtts.Max(), 1) : null;
                string status = rtts.Count == 0
                    ? "timeout"
                    : lossPct >= 25.0
                        ? "loss"
                        : (maxMs ?? 0) > 120.0
                            ? "warn"
                            : "ok";

                report.Hops.Add(new MtrHopItem
                {
                    Hop = ttl,
                    Host = hopHost,
                    LossPercent = lossPct,
                    AvgMs = avgMs,
                    MaxMs = maxMs,
                    Status = status
                });

                if (reachedTarget) break;
            }

            var hop1 = report.Hops.FirstOrDefault(h => h.Hop == 1);
            var ispProblem = report.Hops.FirstOrDefault(h =>
                h.Hop >= 2 && h.Host != "*" && (h.LossPercent >= 25.0 || (h.MaxMs ?? 0) > 150.0));

            if (hop1 != null && (hop1.LossPercent >= 25.0 || (hop1.AvgMs ?? 0) > 25.0))
            {
                report.SuspectScope = "local";
                report.Verdict = $"⚠ Подозрение на роутер / Wi-Fi (узел #1 {hop1.Host}: {hop1.AvgMs?.ToString("F1") ?? "—"} ms, потери {hop1.LossPercent:F0}%). Проверьте кабель Ethernet и помехи.";
            }
            else if (ispProblem != null)
            {
                report.SuspectScope = "isp";
                report.Verdict = $"⚠ Просадка на узле провайдера (#{ispProblem.Hop} {ispProblem.Host}: пик {ispProblem.MaxMs?.ToString("F1") ?? "—"} ms, потери {ispProblem.LossPercent:F0}%).";
            }
            else if (report.Hops.Any(h => h.Host != "*"))
            {
                report.SuspectScope = "clean";
                report.Verdict = $"✓ Маршрут до {target.Name} ({target.Host}) чистый: критических потерь на узлах не обнаружено.";
            }
            else
            {
                report.SuspectScope = "unavailable";
                report.Verdict = "ICMP-ответы заблокированы роутером или брандмауэром Windows.";
            }

            return report;
        }

        private static async Task<string> PickReachableRelayAsync()
        {
            using var ping = new Ping();
            foreach (var host in ValveCs2Relays)
            {
                try
                {
                    var r = await ping.SendPingAsync(host, 450);
                    if (r.Status == IPStatus.Success) return host;
                }
                catch { }
            }
            return ValveCs2Relays[0];
        }
    }
}