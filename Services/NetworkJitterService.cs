using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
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

    public class NetworkJitterService
    {
        private static readonly string[] ValveCs2Relays = new[]
        {
            "162.254.197.180",
            "162.254.198.102",
            "1.1.1.1"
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