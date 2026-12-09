using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CS2CompReady.Windows
{
    public class MousePollingWindow : Window
    {
        private readonly Action<int, int, int> _onComplete;
        private readonly TextBlock _txtMouseRes;
        private readonly TextBlock _txtFrameRes;

        private bool _testingMouse;
        private long _lastTick;
        private readonly List<double> _mouseIntervalsMs = new();
        private int _measuredMouseHz;

        private bool _testingFrames;
        private long _frameStartTick;
        private long _lastFrameTick;
        private readonly List<double> _frameTimesMs = new();
        private int _avgFps;
        private int _low1Fps;

        public MousePollingWindow(Action<int, int, int> onComplete)
        {
            _onComplete = onComplete;
            Title = "CS2 CompReady // Тесты Мыши (Hz) и Frame-Pacing (FPS)";
            Width = 560;
            Height = 420;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var stack = new StackPanel { Margin = new Thickness(18) };

            var arena = new Border
            {
                Height = 160,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x18, 0x24)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 12)
            };
            _txtMouseRes = new TextBlock
            {
                Text = "Нажмите 'Старт тест мыши' и быстро водите курсором по этой зоне 2 сек",
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(16)
            };
            arena.Child = _txtMouseRes;
            arena.MouseMove += Arena_MouseMove;
            stack.Children.Add(arena);

            _txtFrameRes = new TextBlock
            {
                Text = "Frame-Pacing тест: нажмите кнопку ниже для замера реального FPS и 1% Low",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 14),
                TextWrapping = TextWrapping.Wrap
            };
            stack.Children.Add(_txtFrameRes);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnMouse = new Button
            {
                Content = "🎯 Старт тест мыши (Hz)",
                Background = new SolidColorBrush(Color.FromRgb(0x02, 0x84, 0xC7)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(12, 8, 12, 8),
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 8, 0)
            };
            btnMouse.Click += (_, _) => StartMouseTest();

            var btnFrames = new Button
            {
                Content = "⚡ Замер Frame-Pacing (1.5с)",
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(12, 8, 12, 8),
                BorderThickness = new Thickness(0)
            };
            btnFrames.Click += (_, _) => StartFrameTest();

            btnRow.Children.Add(btnMouse);
            btnRow.Children.Add(btnFrames);
            stack.Children.Add(btnRow);

            Content = stack;
        }

        private void StartMouseTest()
        {
            _mouseIntervalsMs.Clear();
            _lastTick = 0;
            _testingMouse = true;
            _txtMouseRes.Text = "Двигайте мышью быстро по кругу...";
        }

        private void Arena_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_testingMouse) return;
            long now = Stopwatch.GetTimestamp();
            if (_lastTick > 0)
            {
                double dtMs = (now - _lastTick) * 1000.0 / Stopwatch.Frequency;
                if (dtMs > 0.05 && dtMs < 50)
                    _mouseIntervalsMs.Add(dtMs);
            }
            _lastTick = now;

            if (_mouseIntervalsMs.Count >= 180)
            {
                _testingMouse = false;
                double avgDt = _mouseIntervalsMs.Average();
                _measuredMouseHz = (int)Math.Round(1000.0 / Math.Max(0.1, avgDt));
                _txtMouseRes.Text = $"Частота опроса мыши: {_measuredMouseHz} Hz (ср. интервал {avgDt:F2} ms, замеров {_mouseIntervalsMs.Count})";
                _onComplete(_measuredMouseHz, _avgFps, _low1Fps);
            }
        }

        private void StartFrameTest()
        {
            if (_testingFrames) return;
            _frameTimesMs.Clear();
            _frameStartTick = Stopwatch.GetTimestamp();
            _lastFrameTick = _frameStartTick;
            _testingFrames = true;
            _txtFrameRes.Text = "Замер кадров (1.5 сек)...";
            CompositionTarget.Rendering += OnCompositionRendering;
        }

        private void OnCompositionRendering(object? sender, EventArgs e)
        {
            long now = Stopwatch.GetTimestamp();
            double dtMs = (now - _lastFrameTick) * 1000.0 / Stopwatch.Frequency;
            _lastFrameTick = now;
            if (dtMs > 0.2) _frameTimesMs.Add(dtMs);

            double elapsedSec = (now - _frameStartTick) / (double)Stopwatch.Frequency;
            if (elapsedSec >= 1.5 && _frameTimesMs.Count > 10)
            {
                CompositionTarget.Rendering -= OnCompositionRendering;
                _testingFrames = false;

                double avgDt = _frameTimesMs.Average();
                _avgFps = (int)Math.Round(1000.0 / avgDt);
                var sorted = _frameTimesMs.OrderByDescending(x => x).ToList();
                double worst1Pct = sorted[Math.Max(0, sorted.Count / 100)];
                _low1Fps = (int)Math.Round(1000.0 / Math.Max(0.5, worst1Pct));

                _txtFrameRes.Text = $"Результат: Средний FPS/Hz: {_avgFps} | 1% Low: {_low1Fps} FPS (худший кадр {sorted[0]:F1} ms)";
                _onComplete(_measuredMouseHz, _avgFps, _low1Fps);
            }
        }
    }
}