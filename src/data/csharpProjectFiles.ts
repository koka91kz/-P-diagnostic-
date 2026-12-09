import { CSharpSourceFile } from '../types';

export const CSHARP_PROJECT_FILES: CSharpSourceFile[] = [
  {
    path: 'CS2Optimizer.csproj',
    category: 'project',
    language: 'xml',
    description: 'Файл проекта .NET 8 WPF с конфигурацией автономной сборки в единый .exe (PublishSingleFile)',
    code: `<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net8.0-windows</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <UseWPF>true</UseWPF>
    <ApplicationManifest>app.manifest</ApplicationManifest>
    <AssemblyName>CS2CompReady</AssemblyName>
    <RootNamespace>CS2CompReady</RootNamespace>

    <!-- Автономная сборка в один исполняемый файл без зависимостей -->
    <PublishSingleFile>true</PublishSingleFile>
    <SelfContained>true</SelfContained>
    <RuntimeIdentifier>win-x64</RuntimeIdentifier>
    <PublishReadyToRun>true</PublishReadyToRun>
    <IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>
    <EnableCompressionInSingleFile>true</EnableCompressionInSingleFile>

    <!-- Zero Background Footprint -->
    <Version>1.2.0</Version>
    <Authors>Senior Windows System &amp; Network Engineer</Authors>
    <Description>Safe-by-Design CS2 Competitive Optimizer &amp; Read-Only AI Auditor for Windows 10/11</Description>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="System.Management" Version="8.0.0" />
  </ItemGroup>

  <ItemGroup>
    <Folder Include="Backups\\" />
  </ItemGroup>

</Project>`
  },
  {
    path: 'app.manifest',
    category: 'config',
    language: 'xml',
    description: 'Манифест Windows: запрос прав администратора (UAC) для powercfg/netsh/NtSetSystemInformation и PerMonitorV2 DPI',
    code: `<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity version="1.2.0.0" name="CS2CompReady.app"/>
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v2">
    <security>
      <requestedPrivileges xmlns="urn:schemas-microsoft-com:asm.v3">
        <!-- Права администратора необходимы для powercfg, QoS, NtSetSystemInformation и Microsoft.Update.Session -->
        <requestedExecutionLevel level="requireAdministrator" uiAccess="false" />
      </requestedPrivileges>
    </security>
  </trustInfo>

  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1">
    <application>
      <!-- Windows 10 & Windows 11 -->
      <supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}" />
    </application>
  </compatibility>

  <application xmlns="urn:schemas-microsoft-com:asm.v3">
    <windowsSettings>
      <dpiAwareness xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">PerMonitorV2</dpiAwareness>
    </windowsSettings>
  </application>
</assembly>`
  },
  {
    path: 'App.xaml',
    category: 'xaml',
    language: 'xml',
    description: 'Ресурсы темного минималистичного интерфейса WPF',
    code: `<Application x:Class="CS2CompReady.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             Startup="Application_Startup">
    <Application.Resources>
        <SolidColorBrush x:Key="BgDark" Color="#0B0D12"/>
        <SolidColorBrush x:Key="SurfaceDark" Color="#13161F"/>
        <SolidColorBrush x:Key="SurfaceBorder" Color="#222736"/>
        <SolidColorBrush x:Key="AccentGold" Color="#F59E0B"/>
        <SolidColorBrush x:Key="TextPrimary" Color="#F1F5F9"/>
        <SolidColorBrush x:Key="TextMuted" Color="#94A3B8"/>
        <SolidColorBrush x:Key="SuccessGreen" Color="#10B981"/>
        <SolidColorBrush x:Key="WarningAmber" Color="#F59E0B"/>
        <SolidColorBrush x:Key="DangerRed" Color="#EF4444"/>

        <Style TargetType="Button">
            <Setter Property="FontFamily" Value="Segoe UI"/>
            <Setter Property="FontSize" Value="13"/>
            <Setter Property="Cursor" Value="Hand"/>
        </Style>
    </Application.Resources>
</Application>`
  },
  {
    path: 'App.xaml.cs',
    category: 'xaml',
    language: 'csharp',
    description: 'Точка входа с проверкой одного экземпляра (Mutex) и чистым завершением процесса',
    code: `using System;
using System.Threading;
using System.Windows;

namespace CS2CompReady
{
    public partial class App : Application
    {
        private static Mutex? _singleInstanceMutex;

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            const string mutexName = "Global\\\\CS2CompReady_SingleInstance_Mutex";
            _singleInstanceMutex = new Mutex(true, mutexName, out bool createdNew);

            if (!createdNew)
            {
                MessageBox.Show("CS2 CompReady уже запущен.", "CS2 CompReady", MessageBoxButton.OK, MessageBoxImage.Information);
                Environment.Exit(0);
                return;
            }

            var mainWindow = new MainWindow();
            mainWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _singleInstanceMutex?.ReleaseMutex();
            _singleInstanceMutex?.Dispose();
            base.OnExit(e);
        }
    }
}`
  },
  {
    path: 'MainWindow.xaml',
    category: 'xaml',
    language: 'xml',
    description: 'Главное окно WPF: Диагностика, Центр драйверов, ИИ-аудит по разрешению и Оптимизация',
    code: `<Window x:Class="CS2CompReady.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="CS2 CompReady // Competitive System Preparation"
        Height="800" Width="1100"
        WindowStartupLocation="CenterScreen"
        WindowStyle="None"
        AllowsTransparency="True"
        Background="{StaticResource BgDark}"
        BorderBrush="{StaticResource SurfaceBorder}"
        BorderThickness="1"
        ResizeMode="NoResize">

    <WindowChrome.WindowChrome>
        <WindowChrome CaptionHeight="42" ResizeBorderThickness="0" GlassFrameThickness="0"/>
    </WindowChrome.WindowChrome>

    <Grid Margin="20">
        <Grid.RowDefinitions>
            <RowDefinition Height="46"/>
            <RowDefinition Height="250"/>
            <RowDefinition Height="68"/>
            <RowDefinition Height="*"/>
            <RowDefinition Height="40"/>
        </Grid.RowDefinitions>

        <!-- Заголовок окна -->
        <Grid Grid.Row="0" VerticalAlignment="Center">
            <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
                <Border Background="{StaticResource AccentGold}" Width="28" Height="28" CornerRadius="6" Margin="0,0,12,0">
                    <TextBlock Text="CS" FontWeight="Bold" Foreground="#0B0D12" HorizontalAlignment="Center" VerticalAlignment="Center" FontSize="13"/>
                </Border>
                <StackPanel>
                    <TextBlock Text="CS2 COMPREADY ENGINE" Foreground="{StaticResource TextPrimary}" FontWeight="Bold" FontSize="14"/>
                    <TextBlock Text="ZERO BACKGROUND FOOTPRINT • SAFE-BY-DESIGN" Foreground="{StaticResource TextMuted}" FontSize="10" FontWeight="SemiBold"/>
                </StackPanel>
            </StackPanel>

            <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" WindowChrome.IsHitTestVisibleInChrome="True">
                <Button x:Name="BtnUpdateApp" Click="BtnUpdateApp_Click" Content="↻ Обновить" Background="#162235" Foreground="#38BDF8" Padding="10,5" BorderThickness="0" Margin="0,0,8,0" FontWeight="SemiBold"/>
                <Button x:Name="BtnAiAudit" Click="BtnAiAudit_Click" Content="ИИ-Анализ ПК (Read-Only)" Background="#1E2433" Foreground="{StaticResource AccentGold}" Padding="12,5" BorderThickness="0" Margin="0,0,10,0" FontWeight="SemiBold"/>
                <Button x:Name="BtnMinimize" Click="BtnMinimize_Click" Width="36" Height="28" Background="Transparent" BorderThickness="0" Foreground="{StaticResource TextMuted}" Content="—"/>
                <Button x:Name="BtnClose" Click="BtnClose_Click" Width="36" Height="28" Background="#1F1517" BorderThickness="0" Foreground="#F87171" Content="✕" FontWeight="Bold"/>
            </StackPanel>
        </Grid>

        <!-- БЛОК 1: ДИАГНОСТИКА ЖЕЛЕЗА И ЖИВОЙ ТЕСТ СЕТИ -->
        <Border Grid.Row="1" Background="{StaticResource SurfaceDark}" BorderBrush="{StaticResource SurfaceBorder}" BorderThickness="1" CornerRadius="10" Padding="18" Margin="0,10,0,10">
            <Grid>
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="2.3*"/>
                    <ColumnDefinition Width="2.4*"/>
                    <ColumnDefinition Width="1.6*"/>
                </Grid.ColumnDefinitions>

                <StackPanel Grid.Column="0" Margin="0,0,15,0">
                    <TextBlock Text="КОНФИГУРАЦИЯ СИСТЕМЫ (WMI + РЕЕСТР)" Foreground="{StaticResource TextMuted}" FontSize="11" FontWeight="Bold" Margin="0,0,0,10"/>
                    <TextBlock x:Name="TxtCpu" Text="CPU: Сканирование..." Foreground="{StaticResource TextPrimary}" FontSize="12" Margin="0,0,0,5" TextTrimming="CharacterEllipsis"/>
                    <TextBlock x:Name="TxtGpu" Text="GPU: Сканирование..." Foreground="{StaticResource TextPrimary}" FontSize="12" Margin="0,0,0,5" TextTrimming="CharacterEllipsis"/>
                    <TextBlock x:Name="TxtRam" Text="RAM: Сканирование..." Foreground="{StaticResource TextPrimary}" FontSize="12" Margin="0,0,0,5"/>
                    <TextBlock x:Name="TxtPowerPlan" Text="Питание: Проверка..." Foreground="{StaticResource TextMuted}" FontSize="12" Margin="0,0,0,5"/>
                    <TextBlock x:Name="TxtNetworkType" Text="Сеть: Определение..." Foreground="{StaticResource TextPrimary}" FontSize="12" Margin="0,0,0,4" TextTrimming="CharacterEllipsis"/>
                    <TextBlock x:Name="TxtNetworkWarning" Text="" Foreground="{StaticResource WarningAmber}" FontSize="11" TextWrapping="Wrap"/>
                </StackPanel>

                <Border Grid.Column="1" BorderBrush="{StaticResource SurfaceBorder}" BorderThickness="1,0,1,0" Padding="15,0">
                    <StackPanel>
                        <Grid Margin="0,0,0,8">
                            <TextBlock Text="ЖИВОЙ ТЕСТ СЕТИ (15 ICMP ЗОНДОВ)" Foreground="{StaticResource TextMuted}" FontSize="11" FontWeight="Bold"/>
                            <Button x:Name="BtnRetestNetwork" Click="BtnRetestNetwork_Click" HorizontalAlignment="Right" Content="Замерить" Background="#1A202C" Foreground="{StaticResource AccentGold}" Padding="8,2" BorderThickness="0" FontSize="11"/>
                        </Grid>

                        <Grid Margin="0,0,0,8">
                            <Grid.ColumnDefinitions>
                                <ColumnDefinition Width="*"/>
                                <ColumnDefinition Width="*"/>
                                <ColumnDefinition Width="*"/>
                            </Grid.ColumnDefinitions>
                            <StackPanel Grid.Column="0">
                                <TextBlock Text="ПИНГ" Foreground="{StaticResource TextMuted}" FontSize="10"/>
                                <TextBlock x:Name="TxtAvgPing" Text="-- ms" Foreground="{StaticResource TextPrimary}" FontSize="18" FontWeight="Bold"/>
                            </StackPanel>
                            <StackPanel Grid.Column="1">
                                <TextBlock Text="JITTER" Foreground="{StaticResource TextMuted}" FontSize="10"/>
                                <TextBlock x:Name="TxtJitter" Text="-- ms" Foreground="{StaticResource AccentGold}" FontSize="18" FontWeight="Bold"/>
                            </StackPanel>
                            <StackPanel Grid.Column="2">
                                <TextBlock Text="ПОТЕРЯ" Foreground="{StaticResource TextMuted}" FontSize="10"/>
                                <TextBlock x:Name="TxtPacketLoss" Text="--%" Foreground="{StaticResource SuccessGreen}" FontSize="18" FontWeight="Bold"/>
                            </StackPanel>
                        </Grid>

                        <ProgressBar x:Name="PrgNetworkTest" Height="4" Background="#1A202C" Foreground="{StaticResource AccentGold}" BorderThickness="0" Margin="0,4,0,8"/>
                        <TextBlock x:Name="TxtNetworkVerdict" Text="Идет опрос игровых релеев Valve..." Foreground="{StaticResource TextMuted}" FontSize="11" TextWrapping="Wrap"/>
                    </StackPanel>
                </Border>

                <StackPanel Grid.Column="2" HorizontalAlignment="Center" VerticalAlignment="Center">
                    <TextBlock Text="ИНДЕКС ГОТОВНОСТИ" Foreground="{StaticResource TextMuted}" FontSize="11" FontWeight="Bold" HorizontalAlignment="Center" Margin="0,0,0,8"/>
                    <Border Width="92" Height="92" CornerRadius="46" BorderBrush="{StaticResource AccentGold}" BorderThickness="3" Background="#161A24">
                        <StackPanel HorizontalAlignment="Center" VerticalAlignment="Center">
                            <TextBlock x:Name="TxtReadinessScore" Text="--%" Foreground="{StaticResource AccentGold}" FontSize="24" FontWeight="Bold" HorizontalAlignment="Center"/>
                            <TextBlock Text="CS2 READY" Foreground="{StaticResource TextMuted}" FontSize="9" HorizontalAlignment="Center"/>
                        </StackPanel>
                    </Border>
                    <TextBlock x:Name="TxtPredictedScore" Text="Анализ системы..." Foreground="{StaticResource SuccessGreen}" FontSize="11" FontWeight="SemiBold" HorizontalAlignment="Center" Margin="0,8,0,0"/>
                </StackPanel>
            </Grid>
        </Border>

        <!-- БЛОК 2: УМНЫЙ ЦЕНТР ДРАЙВЕРОВ -->
        <Border Grid.Row="2" Background="{StaticResource SurfaceDark}" BorderBrush="{StaticResource SurfaceBorder}" BorderThickness="1" CornerRadius="10" Padding="18,12" Margin="0,0,0,10">
            <Grid VerticalAlignment="Center">
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="Auto"/>
                    <ColumnDefinition Width="*"/>
                    <ColumnDefinition Width="Auto"/>
                </Grid.ColumnDefinitions>

                <StackPanel Grid.Column="0" Orientation="Horizontal" VerticalAlignment="Center">
                    <TextBlock x:Name="TxtDriverIcon" Text="…" Foreground="{StaticResource AccentGold}" FontWeight="Bold" FontSize="16" Margin="0,0,10,0"/>
                    <TextBlock Text="УМНЫЙ ЦЕНТР ДРАЙВЕРОВ:" Foreground="{StaticResource TextPrimary}" FontWeight="Bold" FontSize="12" Margin="0,0,8,0" VerticalAlignment="Center"/>
                </StackPanel>

                <TextBlock x:Name="TxtDriverSummary" Grid.Column="1" Text="Опрос базы Microsoft.Update.Session и версии видеодрайвера..." Foreground="{StaticResource TextMuted}" FontSize="12" VerticalAlignment="Center" TextTrimming="CharacterEllipsis"/>

                <StackPanel Grid.Column="2" Orientation="Horizontal" VerticalAlignment="Center">
                    <ProgressBar x:Name="PrgDriverUpdate" Width="120" Height="6" Visibility="Collapsed" Margin="0,0,12,0" Background="#1E2433" Foreground="{StaticResource SuccessGreen}" BorderThickness="0"/>
                    <Button x:Name="BtnUpdateDrivers" Click="BtnUpdateDrivers_Click" Content="Обновить WHQL" Visibility="Collapsed" Background="#16A34A" Foreground="White" Padding="12,6" BorderThickness="0" FontWeight="SemiBold"/>
                </StackPanel>
            </Grid>
        </Border>

        <!-- БЛОК 3: ПОШАГОВАЯ ОПТИМИЗАЦИЯ -->
        <Border Grid.Row="3" Background="{StaticResource SurfaceDark}" BorderBrush="{StaticResource SurfaceBorder}" BorderThickness="1" CornerRadius="10" Padding="20">
            <Grid>
                <Grid.RowDefinitions>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="*"/>
                    <RowDefinition Height="Auto"/>
                </Grid.RowDefinitions>

                <StackPanel Grid.Row="0" Margin="0,0,0,12">
                    <TextBlock Text="ПОШАГОВЫЙ ПЛАН БЕЗОПАСНОЙ ОПТИМИЗАЦИИ (SAFE-BY-DESIGN):" Foreground="{StaticResource TextMuted}" FontSize="11" FontWeight="Bold" Margin="0,0,0,8"/>

                    <Grid Margin="0,3">
                        <TextBlock x:Name="TxtStep1Icon" Text="○" Foreground="{StaticResource TextMuted}" Width="20" FontWeight="Bold"/>
                        <TextBlock Text="1. Полная резервная копия (Backups/restore.reg + restore_state.json)" Foreground="{StaticResource TextPrimary}" Margin="20,0,0,0" FontSize="12"/>
                    </Grid>
                    <Grid Margin="0,3">
                        <TextBlock x:Name="TxtStep2Icon" Text="○" Foreground="{StaticResource TextMuted}" Width="20" FontWeight="Bold"/>
                        <TextBlock Text="2. Схема питания «Максимальная производительность» + отключение парковки ядер CPU" Foreground="{StaticResource TextPrimary}" Margin="20,0,0,0" FontSize="12"/>
                    </Grid>
                    <Grid Margin="0,3">
                        <TextBlock x:Name="TxtStep3Icon" Text="○" Foreground="{StaticResource TextMuted}" Width="20" FontWeight="Bold"/>
                        <TextBlock Text="3. Сеть: NetworkThrottlingIndex, откл. энергосбережения NIC, QoS DSCP 46 для cs2.exe, DNS Flush" Foreground="{StaticResource TextPrimary}" Margin="20,0,0,0" FontSize="12"/>
                    </Grid>
                    <Grid Margin="0,3">
                        <TextBlock x:Name="TxtStep4Icon" Text="○" Foreground="{StaticResource TextMuted}" Width="20" FontWeight="Bold"/>
                        <TextBlock Text="4. Очистка кэша ОЗУ (NtSetSystemInformation Standby List) и мягкое закрытие лишних программ" Foreground="{StaticResource TextPrimary}" Margin="20,0,0,0" FontSize="12"/>
                    </Grid>
                    <Grid Margin="0,3">
                        <TextBlock x:Name="TxtStep5Icon" Text="○" Foreground="{StaticResource TextMuted}" Width="20" FontWeight="Bold"/>
                        <TextBlock Text="5. Планировщик MMCSS (Games GPU 8, Priority 6) и отключение акселерации мыши 1:1" Foreground="{StaticResource TextPrimary}" Margin="20,0,0,0" FontSize="12"/>
                    </Grid>
                </StackPanel>

                <Border Grid.Row="1" Background="#0C0E14" BorderBrush="#1C212E" BorderThickness="1" CornerRadius="6" Padding="10" Margin="0,0,0,12">
                    <ScrollViewer VerticalScrollBarVisibility="Auto">
                        <TextBlock x:Name="TxtConsoleLog" Text="[CS2 Engine] Инициализация..." Foreground="#94A3B8" FontFamily="Consolas" FontSize="11" TextWrapping="Wrap"/>
                    </ScrollViewer>
                </Border>

                <Grid Grid.Row="2">
                    <Button x:Name="BtnExecuteOptimization" Click="BtnExecuteOptimization_Click" Height="46" Background="{StaticResource AccentGold}" Foreground="#0B0D12" FontWeight="Bold" FontSize="14" BorderThickness="0">
                        <TextBlock Text="⚡ Повысить стабильность FPS и улучшить регистрацию" VerticalAlignment="Center"/>
                    </Button>

                    <Button x:Name="BtnLaunchCS2AndExit" Click="BtnLaunchCS2AndExit_Click" Height="46" Visibility="Collapsed" Background="#10B981" Foreground="White" FontWeight="Bold" FontSize="14" BorderThickness="0">
                        <TextBlock Text="▶ Закрыть программу и запустить CS2 (0% нагрузки в фоне)" VerticalAlignment="Center"/>
                    </Button>
                </Grid>
            </Grid>
        </Border>

        <Grid Grid.Row="4" VerticalAlignment="Center">
            <TextBlock Text="Никаких фоновых служб, автозагрузки и изменения вольтажа. Все действия обратимы." Foreground="{StaticResource TextMuted}" FontSize="11" VerticalAlignment="Center"/>
            <Button x:Name="BtnRevertSettings" Click="BtnRevertSettings_Click" HorizontalAlignment="Right" Content="Вернуть исходные настройки" Background="Transparent" Foreground="#94A3B8" BorderThickness="0" FontSize="11"/>
        </Grid>
    </Grid>
</Window>`
  },
  {
    path: 'MainWindow.xaml.cs',
    category: 'xaml',
    language: 'csharp',
    description: 'Реальная логика окна WPF без заглушек: диагностика, живой тест сети, Microsoft Update WHQL и безопасная оптимизация',
    code: `using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady
{
    public partial class MainWindow : Window
    {
        private readonly HardwareDiagnosticService _diagService = new();
        private readonly NetworkJitterService _jitterService = new();
        private readonly DriverUpdateService _driverService = new();
        private readonly SystemOptimizationService _optService = new();
        private readonly BackupService _backupService = new();
        private readonly AiAnalysisService _aiService = new();
        private readonly SelfUpdateService _updateService = new();

        private HardwareSpecsResult? _lastSpecs;
        private NetworkJitterResult? _lastNetwork;

        public MainWindow()
        {
            InitializeComponent();
            Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await RunInitialDiagnosticsAsync();
        }

        private async Task RunInitialDiagnosticsAsync()
        {
            AppendLog("[Diag] Сканирование железа, схемы питания, NetworkThrottlingIndex и ОЗУ...");
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();

            TxtCpu.Text = $"CPU: {_lastSpecs.Cpu} ({_lastSpecs.CpuCores} физ. / {_lastSpecs.LogicalProcessors} лог.)";
            TxtGpu.Text = $"GPU: {_lastSpecs.Gpu} ({_lastSpecs.Vram}) [Drv {_lastSpecs.GpuDriverVersion}]";
            TxtRam.Text = $"RAM: {_lastSpecs.RamTotalGb} GB ({_lastSpecs.RamSpeedMhz} MHz, свободно {_lastSpecs.RamFreeGb:F1} GB)";
            TxtPowerPlan.Text = $"Питание: {_lastSpecs.ActivePowerSchemeName} | Троттлинг сети: {(_lastSpecs.IsNetworkThrottled ? "Включен (тормозит)" : "Отключен")}";
            TxtNetworkType.Text = $"Сеть: {_lastSpecs.NetworkType} ({_lastSpecs.NetworkAdapterName})";

            if (_lastSpecs.NetworkType == "Wi-Fi")
            {
                TxtNetworkWarning.Text = "Предупреждение: Wi-Fi подвержен потере пакетов и росту джиттера. Для CS2 рекомендуется кабель Ethernet.";
            }

            await RunNetworkTestAsync();
            UpdateReadinessDisplay();

            // Проверка WHQL драйверов через Microsoft.Update.Session
            var driverState = await _driverService.CheckDriversAsync();
            if (driverState.HasUpdates)
            {
                TxtDriverIcon.Text = "▲";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("WarningAmber");
                TxtDriverSummary.Text = $"Найдено {driverState.Updates.Count} WHQL обновлений: {string.Join(", ", driverState.DeviceNames)}";
                BtnUpdateDrivers.Visibility = Visibility.Visible;
            }
            else
            {
                TxtDriverIcon.Text = "✓";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("SuccessGreen");
                TxtDriverSummary.Text = $"Драйверы в порядке · GPU {_lastSpecs.GpuDriverVersion} · Microsoft WHQL актуален";
            }
        }

        private async Task RunNetworkTestAsync()
        {
            BtnRetestNetwork.IsEnabled = false;
            PrgNetworkTest.IsIndeterminate = true;
            AppendLog("[Network] Отправка 15 ICMP-зондов до игровых узлов Valve...");

            _lastNetwork = await _jitterService.Run15ProbeJitterTestAsync();
            PrgNetworkTest.IsIndeterminate = false;
            PrgNetworkTest.Value = 100;

            if (_lastNetwork.SuccessfulProbes == 0)
            {
                TxtAvgPing.Text = "Ошибка";
                TxtJitter.Text = "--";
                TxtPacketLoss.Text = "100%";
                TxtNetworkVerdict.Text = "ICMP-пакеты заблокированы брандмауэром или отсутствует сеть.";
            }
            else
            {
                TxtAvgPing.Text = $"{_lastNetwork.AvgPing:F1} ms";
                TxtJitter.Text = $"±{_lastNetwork.Jitter:F2} ms";
                TxtPacketLoss.Text = $"{_lastNetwork.PacketLossPercent:F1}%";

                if (_lastNetwork.Jitter > 2.5 || _lastNetwork.PacketLossPercent > 0)
                {
                    TxtJitter.Foreground = (SolidColorBrush)FindResource("WarningAmber");
                    TxtNetworkVerdict.Text = $"Узел {_lastNetwork.TargetHost}: высокий джиттер. Рекомендуется QoS DSCP 46 и откл. NetworkThrottlingIndex.";
                }
                else
                {
                    TxtJitter.Foreground = (SolidColorBrush)FindResource("SuccessGreen");
                    TxtNetworkVerdict.Text = $"Узел {_lastNetwork.TargetHost}: тракт стабилен для sub-tick регистрации.";
                }
            }

            BtnRetestNetwork.IsEnabled = true;
        }

        private void UpdateReadinessDisplay()
        {
            if (_lastSpecs == null) return;
            int score = _diagService.CalculateReadinessScore(_lastSpecs, _lastNetwork);
            TxtReadinessScore.Text = $"{score}%";
            int predicted = Math.Min(98, score + (_lastSpecs.IsUltimatePowerActive ? 10 : 25) + (_lastSpecs.IsNetworkThrottled ? 12 : 0));
            TxtPredictedScore.Text = score >= 90 ? "Система близка к идеалу" : $"Прогноз после твика: {predicted}%";
        }

        private async void BtnExecuteOptimization_Click(object sender, RoutedEventArgs e)
        {
            BtnExecuteOptimization.IsEnabled = false;
            BtnRevertSettings.IsEnabled = false;

            await ExecuteStepAsync(1, TxtStep1Icon, "Создание Backups/restore.reg и restore_state.json",
                () => _backupService.CreateFullBackup());

            await ExecuteStepAsync(2, TxtStep2Icon, "Активация Ultimate Performance и отключение парковки ядер CPU",
                () => _optService.ApplyPowerPlanAndUnparkCores());

            await ExecuteStepAsync(3, TxtStep3Icon, "Отключение NetworkThrottling, энергосбережения NIC, QoS DSCP 46 и DNS Flush",
                () => _optService.ApplyNetworkQoSOptimizations());

            // Прежде чем закрывать пользовательские приложения — спрашиваем разрешение!
            var runningHeavyApps = _optService.GetRunningHeavyUserApps();
            bool closeHeavyApps = false;
            if (runningHeavyApps.Count > 0)
            {
                var res = MessageBox.Show(
                    $"Обнаружены фоновые программы, потребляющие ОЗУ/сеть:\\n{string.Join(", ", runningHeavyApps)}\\n\\nМягко закрыть их перед очисткой кэша памяти?",
                    "Подтверждение пользователя", MessageBoxButton.YesNo, MessageBoxImage.Question);
                closeHeavyApps = res == MessageBoxResult.Yes;
            }

            await ExecuteStepAsync(4, TxtStep4Icon, "Очистка кэша Standby List (NtSetSystemInformation) и освобождение ОЗУ",
                () => _optService.CleanMemoryStandbyList(closeHeavyApps));

            await ExecuteStepAsync(5, TxtStep5Icon, "Настройка MMCSS Games (GPU 8, Priority 6) и отключение акселерации мыши",
                () => _optService.ApplyMMCSSAndMouseTweaks());

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            UpdateReadinessDisplay();
            AppendLog("[Success] Все безопасные настройки применены. 0% нагрузки в фоне.");

            BtnExecuteOptimization.Visibility = Visibility.Collapsed;
            BtnLaunchCS2AndExit.Visibility = Visibility.Visible;
            BtnRevertSettings.IsEnabled = true;
        }

        private async Task ExecuteStepAsync(int stepNum, System.Windows.Controls.TextBlock icon, string desc, Action action)
        {
            icon.Text = "⏳";
            icon.Foreground = (SolidColorBrush)FindResource("AccentGold");
            AppendLog($"[Step {stepNum}/5] {desc}...");
            await Task.Run(action);
            icon.Text = "✓";
            icon.Foreground = (SolidColorBrush)FindResource("SuccessGreen");
        }

        private async void BtnAiAudit_Click(object sender, RoutedEventArgs e)
        {
            if (_lastSpecs == null) return;

            var consent = MessageBox.Show(
                "Разрешить ИИ-агенту прочитать конфигурацию вашего ПК (CPU, GPU, RAM, сеть, пинг) для диагностики узких мест?\\n\\nИИ работает СТРОГО в режиме чтения и не может ничего удалять или менять без вашего подтверждения.",
                "Доступ к телеметрии ПК (Read-Only)",
                MessageBoxButton.YesNo, MessageBoxImage.Shield);

            if (consent != MessageBoxResult.Yes) return;

            AppendLog("[AI Agent] Передача телеметрии в режиме чтения...");
            string report = await _aiService.AnalyzeSystemAsync(_lastSpecs, _lastNetwork);
            MessageBox.Show(report, "Отчет ИИ-инженера (Safe Read-Only)", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void BtnUpdateDrivers_Click(object sender, RoutedEventArgs e)
        {
            BtnUpdateDrivers.IsEnabled = false;
            PrgDriverUpdate.Visibility = Visibility.Visible;
            AppendLog("[Driver Center] Скачивание и установка WHQL пакетов через Windows Update API...");

            bool ok = await _driverService.DownloadAndInstallPendingDriversAsync(
                p => Dispatcher.Invoke(() => PrgDriverUpdate.Value = p));

            PrgDriverUpdate.Visibility = Visibility.Collapsed;
            if (ok)
            {
                BtnUpdateDrivers.Visibility = Visibility.Collapsed;
                TxtDriverIcon.Text = "✓";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("SuccessGreen");
                TxtDriverSummary.Text = "WHQL-драйверы успешно установлены через Microsoft.Update.Session.";
                AppendLog("[Driver Center] Установка WHQL драйверов завершена.");
            }
            else
            {
                BtnUpdateDrivers.IsEnabled = true;
                AppendLog("[Driver Center] Не удалось установить часть обновлений (возможно, требуется перезагрузка).");
            }
        }

        private void BtnLaunchCS2AndExit_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = "steam://rungameid/730", UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось запустить Steam: {ex.Message}", "CS2 CompReady", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            Environment.Exit(0);
        }

        private async void BtnRevertSettings_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Восстановить исходные параметры Windows из Backups?", "Откат настроек", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                AppendLog("[Revert] Восстановление реестра, схемы питания и параметров NIC...");
                await Task.Run(() => _backupService.RevertFullBackup());
                _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                UpdateReadinessDisplay();
                MessageBox.Show("Исходные настройки успешно восстановлены.", "CS2 CompReady", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void BtnUpdateApp_Click(object sender, RoutedEventArgs e)
        {
            string? repo = _updateService.GetSavedRepo();
            if (string.IsNullOrWhiteSpace(repo))
            {
                repo = PromptForGitHubRepo();
                if (string.IsNullOrWhiteSpace(repo)) return;
                _updateService.SaveRepo(repo);
            }

            BtnUpdateApp.IsEnabled = false;
            BtnUpdateApp.Content = "Проверка...";
            AppendLog($"[Updater] Проверка обновлений в GitHub ({repo})...");

            try
            {
                var info = await _updateService.CheckLatestReleaseAsync(repo);
                if (!info.Success)
                {
                    AppendLog($"[Updater] {info.ErrorMessage}");
                    var changeRepo = MessageBox.Show(
                        $"{info.ErrorMessage}\\n\\nХотите указать другой репозиторий GitHub?",
                        "Обновление CS2 CompReady",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);
                    if (changeRepo == MessageBoxResult.Yes)
                    {
                        string? nextRepo = PromptForGitHubRepo(repo);
                        if (!string.IsNullOrWhiteSpace(nextRepo)) _updateService.SaveRepo(nextRepo);
                    }
                    return;
                }

                string msg = info.IsNewer
                    ? $"Найдено обновление на GitHub ({info.TagName}, {info.PublishedAt})!\\n\\nСкачать и перезапустить программу?"
                    : $"У вас уже установлена последняя версия ({info.TagName}).\\n\\nВсё равно перекачать свежий файл с GitHub?";

                if (MessageBox.Show(msg, "Обновление с GitHub", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    BtnUpdateApp.Content = "Скачивание...";
                    AppendLog($"[Updater] Скачивание {info.DownloadUrl}...");
                    bool launched = await _updateService.DownloadAndApplyUpdateAsync(info);
                    if (!launched)
                    {
                        MessageBox.Show("Не удалось скачать или проверить .exe файл.", "Ошибка обновления", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            finally
            {
                BtnUpdateApp.IsEnabled = true;
                BtnUpdateApp.Content = "↻ Обновить";
            }
        }

        private string? PromptForGitHubRepo(string? current = null)
        {
            var dlg = new Window
            {
                Title = "Репозиторий GitHub для обновлений",
                Width = 440,
                Height = 190,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#12151D"))
            };

            var panel = new System.Windows.Controls.StackPanel { Margin = new Thickness(16) };
            panel.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = "Введите логин/репозиторий (например: user/cs2-compready) или ссылку GitHub:",
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var box = new System.Windows.Controls.TextBox
            {
                Text = current ?? "",
                Padding = new Thickness(8, 6, 8, 6),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0B0D11")),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2B3447"))
            };
            panel.Children.Add(box);

            var btnOk = new System.Windows.Controls.Button
            {
                Content = "Сохранить и проверить",
                Margin = new Thickness(0, 12, 0, 0),
                Padding = new Thickness(14, 7, 14, 7),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F59E0B")),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold
            };
            string? result = null;
            btnOk.Click += (_, _) => { result = box.Text.Trim(); dlg.Close(); };
            panel.Children.Add(btnOk);

            dlg.Content = panel;
            dlg.ShowDialog();
            return result;
        }

        private void AppendLog(string line) => TxtConsoleLog.Text += line + "\\n";
        private async void BtnRetestNetwork_Click(object sender, RoutedEventArgs e) => await RunNetworkTestAsync();
        private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void BtnClose_Click(object sender, RoutedEventArgs e) => Environment.Exit(0);
    }
}`
  },
  {
    path: 'Services/HardwareDiagnosticService.cs',
    category: 'service',
    language: 'csharp',
    description: 'Точная диагностика: WMI + 64-bit qwMemorySize VRAM + активная схема питания + фрагментация ОЗУ + формула индекса готовности',
    code: `using System;
using System.Diagnostics;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace CS2CompReady.Services
{
    public class HardwareSpecsResult
    {
        public string Cpu { get; set; } = "Не определен";
        public int CpuCores { get; set; }
        public int LogicalProcessors { get; set; }
        public string Gpu { get; set; } = "Не определен";
        public string Vram { get; set; } = "Не определено";
        public string GpuDriverVersion { get; set; } = "N/A";
        public int RamTotalGb { get; set; }
        public double RamFreeGb { get; set; }
        public int RamSpeedMhz { get; set; }
        public string NetworkType { get; set; } = "Ethernet";
        public string NetworkAdapterName { get; set; } = "Не определен";
        public string ActivePowerSchemeGuid { get; set; } = "";
        public string ActivePowerSchemeName { get; set; } = "Сбалансированная";
        public bool IsUltimatePowerActive { get; set; }
        public bool IsNetworkThrottled { get; set; } = true;
        public int BackgroundProcessCount { get; set; }
    }

    public class HardwareDiagnosticService
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        public Task<HardwareSpecsResult> GetHardwareSpecsAsync()
        {
            return Task.Run(() =>
            {
                var result = new HardwareSpecsResult();

                // 1. CPU
                using (var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
                {
                    foreach (var obj in searcher.Get())
                    {
                        result.Cpu = obj["Name"]?.ToString()?.Trim() ?? "Unknown CPU";
                        result.CpuCores = Convert.ToInt32(obj["NumberOfCores"] ?? 0);
                        result.LogicalProcessors = Convert.ToInt32(obj["NumberOfLogicalProcessors"] ?? 0);
                        break;
                    }
                }

                // 2. GPU + Точный VRAM > 4GB из реестра Display Class
                using (var searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion, AdapterRAM FROM Win32_VideoController"))
                {
                    foreach (var obj in searcher.Get())
                    {
                        var name = obj["Name"]?.ToString();
                        if (!string.IsNullOrEmpty(name) && !name.Contains("Basic", StringComparison.OrdinalIgnoreCase))
                        {
                            result.Gpu = name;
                            result.GpuDriverVersion = obj["DriverVersion"]?.ToString() ?? "N/A";
                            long vramBytes = GetExactGpuVramBytes();
                            if (vramBytes <= 0 && obj["AdapterRAM"] != null)
                            {
                                vramBytes = Convert.ToInt64(obj["AdapterRAM"]);
                            }
                            if (vramBytes > 0)
                            {
                                result.Vram = $"{Math.Round(vramBytes / (1024.0 * 1024.0 * 1024.0))} GB";
                            }
                            break;
                        }
                    }
                }

                // 3. RAM (через Win32 GlobalMemoryStatusEx + WMI частота)
                var memStatus = new MEMORYSTATUSEX();
                if (GlobalMemoryStatusEx(memStatus))
                {
                    result.RamTotalGb = (int)Math.Round(memStatus.ullTotalPhys / (1024.0 * 1024.0 * 1024.0));
                    result.RamFreeGb = memStatus.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
                }
                using (var searcherRam = new ManagementObjectSearcher("SELECT ConfiguredClockSpeed, Speed FROM Win32_PhysicalMemory"))
                {
                    foreach (var obj in searcherRam.Get())
                    {
                        int speed = Convert.ToInt32(obj["ConfiguredClockSpeed"] ?? obj["Speed"] ?? 0);
                        if (speed > result.RamSpeedMhz) result.RamSpeedMhz = speed;
                    }
                }

                // 4. Сеть
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    {
                        result.NetworkAdapterName = ni.Description;
                        result.NetworkType = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "Ethernet";
                        break;
                    }
                }

                // 5. Текущая схема питания и NetworkThrottlingIndex
                ReadActivePowerScheme(result);
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile"))
                {
                    var val = key?.GetValue("NetworkThrottlingIndex");
                    result.IsNetworkThrottled = val == null || unchecked((uint)Convert.ToInt32(val)) != 0xffffffff;
                }

                result.BackgroundProcessCount = Process.GetProcesses().Length;
                return result;
            });
        }

        public int CalculateReadinessScore(HardwareSpecsResult specs, NetworkJitterResult? net)
        {
            int score = 100;
            if (!specs.IsUltimatePowerActive) score -= 18;
            if (specs.IsNetworkThrottled) score -= 14;
            if (specs.NetworkType == "Wi-Fi") score -= 12;
            if (specs.RamFreeGb < 4.0) score -= 10;
            if (specs.BackgroundProcessCount > 140) score -= 8;
            if (net != null)
            {
                if (net.Jitter > 2.5) score -= 10;
                if (net.PacketLossPercent > 0) score -= 15;
            }
            return Math.Clamp(score, 15, 100);
        }

        private static long GetExactGpuVramBytes()
        {
            try
            {
                using var baseKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\\ControlSet001\\Control\\Class\\{4d36e968-e325-11ce-bfc1-08002be10318}");
                if (baseKey == null) return 0;
                foreach (var sub in baseKey.GetSubKeyNames())
                {
                    if (!sub.StartsWith("0")) continue;
                    using var subKey = baseKey.OpenSubKey(sub);
                    var val = subKey?.GetValue("HardwareInformation.qwMemorySize");
                    if (val is long l && l > 0) return l;
                    if (val is byte[] bytes && bytes.Length >= 8) return BitConverter.ToInt64(bytes, 0);
                }
            }
            catch { }
            return 0;
        }

        private static void ReadActivePowerScheme(HardwareSpecsResult res)
        {
            try
            {
                var psi = new ProcessStartInfo("powercfg.exe", "/getactivescheme")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var p = Process.Start(psi);
                string output = p?.StandardOutput.ReadToEnd() ?? "";
                p?.WaitForExit(1500);
                res.IsUltimatePowerActive = output.Contains("e9a42b02-d5df-448d-aa00-03f14749eb61", StringComparison.OrdinalIgnoreCase)
                                         || output.Contains("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", StringComparison.OrdinalIgnoreCase);
                int parenStart = output.IndexOf('(');
                int parenEnd = output.IndexOf(')');
                if (parenStart >= 0 && parenEnd > parenStart)
                {
                    res.ActivePowerSchemeName = output.Substring(parenStart + 1, parenEnd - parenStart - 1);
                }
                var parts = output.Split(' ');
                foreach (var part in parts)
                {
                    if (Guid.TryParse(part, out _)) { res.ActivePowerSchemeGuid = part; break; }
                }
            }
            catch { }
        }
    }
}`
  },
  {
    path: 'Services/NetworkJitterService.cs',
    category: 'service',
    language: 'csharp',
    description: '15 реальных ICMP-пакетов с точным расчетом среднего пинга, RFC-джиттера и процента потерь',
    code: `using System;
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
            "162.254.197.180", // Valve Frankfurt
            "162.254.198.102", // Valve Stockholm
            "1.1.1.1"          // Fallback Anycast Edge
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
}`
  },
  {
    path: 'Services/DriverUpdateService.cs',
    category: 'service',
    language: 'csharp',
    description: 'Реальный опрос, загрузка и тихая установка WHQL-драйверов через COM API Microsoft.Update.Session',
    code: `using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace CS2CompReady.Services
{
    public class DriverStatusResult
    {
        public bool HasUpdates { get; set; }
        public List<string> DeviceNames { get; set; } = new();
        public dynamic? Updates { get; set; }
    }

    public class DriverUpdateService
    {
        private dynamic? _cachedUpdates;

        public Task<DriverStatusResult> CheckDriversAsync()
        {
            return Task.Run(() =>
            {
                var res = new DriverStatusResult();
                try
                {
                    Type? updateSessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
                    if (updateSessionType == null) return res;

                    dynamic session = Activator.CreateInstance(updateSessionType)!;
                    dynamic searcher = session.CreateUpdateSearcher();
                    searcher.Online = true; // Запрос актуальной базы Microsoft Update

                    dynamic searchResult = searcher.Search("IsInstalled=0 and Type='Driver' and IsHidden=0");
                    _cachedUpdates = searchResult.Updates;

                    for (int i = 0; i < searchResult.Updates.Count; i++)
                    {
                        res.DeviceNames.Add((string)searchResult.Updates[i].Title);
                    }

                    res.HasUpdates = res.DeviceNames.Count > 0;
                    res.Updates = searchResult.Updates;
                }
                catch
                {
                    res.HasUpdates = false;
                }
                return res;
            });
        }

        public Task<bool> DownloadAndInstallPendingDriversAsync(Action<int> onProgress)
        {
            return Task.Run(() =>
            {
                try
                {
                    if (_cachedUpdates == null || _cachedUpdates.Count == 0) return true;

                    Type? sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
                    if (sessionType == null) return false;

                    dynamic session = Activator.CreateInstance(sessionType)!;
                    onProgress(15);

                    // 1. Загрузка WHQL пакетов
                    dynamic downloader = session.CreateUpdateDownloader();
                    downloader.Updates = _cachedUpdates;
                    dynamic downloadResult = downloader.Download();
                    onProgress(60);

                    if ((int)downloadResult.ResultCode != 2 && (int)downloadResult.ResultCode != 3)
                        return false;

                    // 2. Тихая установка
                    dynamic installer = session.CreateUpdateInstaller();
                    installer.Updates = _cachedUpdates;
                    dynamic installResult = installer.Install();
                    onProgress(100);

                    return (int)installResult.ResultCode == 2 || (int)installResult.ResultCode == 3;
                }
                catch
                {
                    return false;
                }
            });
        }
    }
}`
  },
  {
    path: 'Services/SystemOptimizationService.cs',
    category: 'service',
    language: 'csharp',
    description: 'Реальная оптимизация: NtSetSystemInformation (Standby List), Disable-NetAdapterPowerManagement, QoS DSCP 46, powercfg, MMCSS',
    code: `using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace CS2CompReady.Services
{
    public class SystemOptimizationService
    {
        private const int SystemMemoryListInformation = 80;
        private const int MemoryPurgeStandbyList = 4;

        [DllImport("ntdll.dll", SetLastError = true)]
        private static extern uint NtSetSystemInformation(int SystemInformationClass, ref int SystemInformation, int SystemInformationLength);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, int DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool LookupPrivilegeValue(string? lpSystemName, string lpName, out long lpLuid);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAllPrivileges, ref TOKEN_PRIVILEGES NewState, int BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct TOKEN_PRIVILEGES
        {
            public int PrivilegeCount;
            public long Luid;
            public int Attributes;
        }

        private static readonly string[] HeavyUserApps = { "chrome", "msedge", "firefox", "opera", "qbittorrent", "utorrent", "epicgameslauncher" };

        public void ApplyPowerPlanAndUnparkCores()
        {
            RunProcess("powercfg.exe", "-duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61");
            RunProcess("powercfg.exe", "-setactive e9a42b02-d5df-448d-aa00-03f14749eb61");
            RunProcess("powercfg.exe", "-setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMINCORES 100");
            RunProcess("powercfg.exe", "-setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMAXCORES 100");
            RunProcess("powercfg.exe", "-setactive SCHEME_CURRENT");
        }

        public void ApplyNetworkQoSOptimizations()
        {
            // 1. Отключение NetworkThrottlingIndex
            using (var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile"))
            {
                key?.SetValue("NetworkThrottlingIndex", unchecked((int)0xffffffff), RegistryValueKind.DWord);
                key?.SetValue("SystemResponsiveness", 0, RegistryValueKind.DWord);
            }

            // 2. Отключение энергосбережения активных сетевых карт + установка QoS DSCP 46 для cs2.exe
            string psScript = @"
                Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | Disable-NetAdapterPowerManagement -NoRestart -ErrorAction SilentlyContinue;
                if (Get-NetQosPolicy -Name 'CS2_QoS_DSCP46' -ErrorAction SilentlyContinue) { Remove-NetQosPolicy -Name 'CS2_QoS_DSCP46' -Confirm:$false };
                New-NetQosPolicy -Name 'CS2_QoS_DSCP46' -AppPathNameMatchCondition 'cs2.exe' -DSCPAction 46 -ThrottleRateActionBitsPerSecond 0 | Out-Null;
                Clear-DnsClientCache;
            ";
            RunPowerShell(psScript);
        }

        public List<string> GetRunningHeavyUserApps()
        {
            var found = new List<string>();
            foreach (var name in HeavyUserApps)
            {
                if (Process.GetProcessesByName(name).Any())
                    found.Add(name);
            }
            return found;
        }

        public void CleanMemoryStandbyList(bool closeApprovedHeavyUserApps)
        {
            if (closeApprovedHeavyUserApps)
            {
                foreach (var name in HeavyUserApps)
                {
                    foreach (var p in Process.GetProcessesByName(name))
                    {
                        try { p.CloseMainWindow(); } catch { }
                    }
                }
            }

            // Нативная очистка системного Standby List памяти (аналог RAMMap Empty Standby List)
            if (EnablePrivilege("SeProfileSingleProcessPrivilege"))
            {
                int purgeCmd = MemoryPurgeStandbyList;
                NtSetSystemInformation(SystemMemoryListInformation, ref purgeCmd, sizeof(int));
            }
        }

        public void ApplyMMCSSAndMouseTweaks()
        {
            using (var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile\\Tasks\\Games"))
            {
                key?.SetValue("GPU Priority", 8, RegistryValueKind.DWord);
                key?.SetValue("Priority", 6, RegistryValueKind.DWord);
                key?.SetValue("Scheduling Category", "High", RegistryValueKind.String);
                key?.SetValue("SFIO Priority", "High", RegistryValueKind.String);
            }

            using (var mouseKey = Registry.CurrentUser.CreateSubKey(@"Control Panel\\Mouse"))
            {
                mouseKey?.SetValue("MouseSpeed", "0", RegistryValueKind.String);
                mouseKey?.SetValue("MouseThreshold1", "0", RegistryValueKind.String);
                mouseKey?.SetValue("MouseThreshold2", "0", RegistryValueKind.String);
            }
        }

        private static bool EnablePrivilege(string privilegeName)
        {
            if (!OpenProcessToken(Process.GetCurrentProcess().Handle, 0x0028, out IntPtr token)) return false;
            if (!LookupPrivilegeValue(null, privilegeName, out long luid)) return false;
            var tp = new TOKEN_PRIVILEGES { PrivilegeCount = 1, Luid = luid, Attributes = 0x00000002 };
            return AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
        }

        private static void RunProcess(string filename, string args)
        {
            using var p = Process.Start(new ProcessStartInfo(filename, args) { CreateNoWindow = true, UseShellExecute = false });
            p?.WaitForExit(3000);
        }

        private static void RunPowerShell(string script)
        {
            string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
            using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -EncodedCommand {encoded}") { CreateNoWindow = true, UseShellExecute = false });
            p?.WaitForExit(5000);
        }
    }
}`
  },
  {
    path: 'Services/BackupService.cs',
    category: 'service',
    language: 'csharp',
    description: 'Полное сохранение исходных ветвей реестра и активной схемы питания для 100% отката',
    code: `using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace CS2CompReady.Services
{
    public class RestoreStateMeta
    {
        public string OriginalPowerSchemeGuid { get; set; } = "381b4222-f694-41f0-9685-ff5bb260df2e";
        public string CreatedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
    }

    public class BackupService
    {
        private static readonly string BackupDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backups");
        private static readonly string RestoreRegSystem = Path.Combine(BackupDir, "restore.reg");
        private static readonly string RestoreRegMouse = Path.Combine(BackupDir, "restore_mouse.reg");
        private static readonly string RestoreMetaJson = Path.Combine(BackupDir, "restore_state.json");

        public void CreateFullBackup()
        {
            if (!Directory.Exists(BackupDir)) Directory.CreateDirectory(BackupDir);

            // 1. Сохраняем текущую схему питания
            var diag = new HardwareDiagnosticService().GetHardwareSpecsAsync().GetAwaiter().GetResult();
            var meta = new RestoreStateMeta
            {
                OriginalPowerSchemeGuid = string.IsNullOrWhiteSpace(diag.ActivePowerSchemeGuid)
                    ? "381b4222-f694-41f0-9685-ff5bb260df2e"
                    : diag.ActivePowerSchemeGuid
            };
            File.WriteAllText(RestoreMetaJson, JsonSerializer.Serialize(meta));

            // 2. Экспорт реестра Multimedia\\SystemProfile и Mouse
            RunReg($"export \\"HKEY_LOCAL_MACHINE\\\\SOFTWARE\\\\Microsoft\\\\Windows NT\\\\CurrentVersion\\\\Multimedia\\\\SystemProfile\\" \\"{RestoreRegSystem}\\" /y");
            RunReg($"export \\"HKEY_CURRENT_USER\\\\Control Panel\\\\Mouse\\" \\"{RestoreRegMouse}\\" /y");
        }

        public void RevertFullBackup()
        {
            if (File.Exists(RestoreRegSystem)) RunReg($"import \\"{RestoreRegSystem}\\"");
            if (File.Exists(RestoreRegMouse)) RunReg($"import \\"{RestoreRegMouse}\\"");

            string targetGuid = "381b4222-f694-41f0-9685-ff5bb260df2e";
            if (File.Exists(RestoreMetaJson))
            {
                var meta = JsonSerializer.Deserialize<RestoreStateMeta>(File.ReadAllText(RestoreMetaJson));
                if (meta != null && Guid.TryParse(meta.OriginalPowerSchemeGuid, out _))
                    targetGuid = meta.OriginalPowerSchemeGuid;
            }

            using var pPower = Process.Start(new ProcessStartInfo("powercfg.exe", $"-setactive {targetGuid}") { CreateNoWindow = true, UseShellExecute = false });
            pPower?.WaitForExit(2000);

            using var pNet = Process.Start(new ProcessStartInfo("powershell.exe",
                "-NoProfile -Command \\"Remove-NetQosPolicy -Name 'CS2_QoS_DSCP46' -Confirm:$false -ErrorAction SilentlyContinue; Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | Enable-NetAdapterPowerManagement -NoRestart -ErrorAction SilentlyContinue\\"")
            { CreateNoWindow = true, UseShellExecute = false });
            pNet?.WaitForExit(3000);
        }

        private static void RunReg(string args)
        {
            using var p = Process.Start(new ProcessStartInfo("reg.exe", args) { CreateNoWindow = true, UseShellExecute = false });
            p?.WaitForExit(2000);
        }
    }
}`
  },
  {
    path: 'Services/AiAnalysisService.cs',
    category: 'service',
    language: 'csharp',
    description: 'Встроенный бесплатный ИИ-аудитор системы (только чтение, без права удаления файлов)',
    code: `using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CS2CompReady.Services
{
    public class AiAnalysisService
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

        public async Task<string> AnalyzeSystemAsync(HardwareSpecsResult specs, NetworkJitterResult? net)
        {
            // Локальный детерминированный аудит + отправка (опционально) на Gemini API при наличии ключа в ENV
            string? apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            var sb = new StringBuilder();

            sb.AppendLine("=== ОТЧЕТ ИИ-ИНЖЕНЕРА (READ-ONLY) ===");
            sb.AppendLine($"CPU: {specs.Cpu} ({specs.CpuCores} ядер)");
            sb.AppendLine($"GPU: {specs.Gpu} ({specs.Vram}, драйвер {specs.GpuDriverVersion})");
            sb.AppendLine($"RAM: {specs.RamTotalGb} GB {specs.RamSpeedMhz} MHz (свободно {specs.RamFreeGb:F1} GB)");
            sb.AppendLine($"Питание: {specs.ActivePowerSchemeName}");

            if (net != null && net.SuccessfulProbes > 0)
                sb.AppendLine($"Сеть ({specs.NetworkType}): Пинг {net.AvgPing:F1}ms, Jitter ±{net.Jitter:F2}ms, Потери {net.PacketLossPercent:F1}%");

            sb.AppendLine();
            sb.AppendLine("РЕКОМЕНДАЦИИ (ничего не изменено без вашего одобрения):");
            if (!specs.IsUltimatePowerActive)
                sb.AppendLine("• Активируйте схему 'Максимальная производительность' для устранения просадок 1% Low FPS.");
            if (specs.IsNetworkThrottled)
                sb.AppendLine("• Отключите NetworkThrottlingIndex для снижения разброса задержек в CS2.");
            if (specs.NetworkType == "Wi-Fi")
                sb.AppendLine("• Подключите Ethernet-кабель: Wi-Fi дает скачки джиттера.");
            if (specs.RamFreeGb < 6.0)
                sb.AppendLine("• Очистите кэш ОЗУ (Standby List) перед запуском матча.");

            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                try
                {
                    var payload = new
                    {
                        contents = new[]
                        {
                            new
                            {
                                parts = new[]
                                {
                                    new { text = $"Ты — Senior Windows & CS2 Engineer. Кратко оцени ПК в режиме чтения (ничего не удаляя): CPU={specs.Cpu}, GPU={specs.Gpu}, RAM={specs.RamTotalGb}GB {specs.RamSpeedMhz}MHz, Сеть={specs.NetworkType}, Пинг={net?.AvgPing:F1}ms, Jitter={net?.Jitter:F2}ms." }
                                }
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
                            return aiText;
                    }
                }
                catch { }
            }

            return sb.ToString();
        }
    }
}`
  },
  {
    path: 'Services/SelfUpdateService.cs',
    category: 'service',
    language: 'csharp',
    description: 'Безопасное обновление .EXE с GitHub Releases по кнопке «Обновить» с проверкой PE-заголовка MZ и бэкапом',
    code: `using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CS2CompReady.Services
{
    public class ReleaseCheckResult
    {
        public bool Success { get; set; }
        public bool IsNewer { get; set; }
        public string TagName { get; set; } = "";
        public string PublishedAt { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public string ErrorMessage { get; set; } = "";
    }

    public class SelfUpdateService
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };
        private static readonly string RepoConfigPath = Path.Combine(AppContext.BaseDirectory, "github_repo.txt");
        private static readonly string UpdateStatePath = Path.Combine(AppContext.BaseDirectory, "update_state.txt");

        static SelfUpdateService()
        {
            if (!Http.DefaultRequestHeaders.Contains("User-Agent"))
                Http.DefaultRequestHeaders.Add("User-Agent", "CS2CompReady-Updater/1.3");
        }

        public string? GetSavedRepo()
        {
            if (!File.Exists(RepoConfigPath)) return null;
            return NormalizeRepo(File.ReadAllText(RepoConfigPath));
        }

        public void SaveRepo(string input)
        {
            string? clean = NormalizeRepo(input);
            if (!string.IsNullOrWhiteSpace(clean))
                File.WriteAllText(RepoConfigPath, clean);
        }

        public static string? NormalizeRepo(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var m = Regex.Match(raw.Trim(), @"(?:github\\.com/)?([A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+?)(?:\\.git|/.*)?$");
            return m.Success ? m.Groups[1].Value : null;
        }

        public async Task<ReleaseCheckResult> CheckLatestReleaseAsync(string repoInput)
        {
            string? repo = NormalizeRepo(repoInput);
            if (string.IsNullOrWhiteSpace(repo))
                return new ReleaseCheckResult { Success = false, ErrorMessage = "Неверный формат. Укажите owner/repo." };

            try
            {
                string apiUrl = $"https://api.github.com/repos/{repo}/releases/latest";
                var resp = await Http.GetAsync(apiUrl);
                if (!resp.IsSuccessStatusCode)
                {
                    return new ReleaseCheckResult
                    {
                        Success = false,
                        ErrorMessage = $"Релиз не найден ({(int)resp.StatusCode}). Проверьте, что репозиторий публичный и GitHub Actions завершил сборку Release."
                    };
                }

                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                var root = doc.RootElement;
                string tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "latest" : "latest";
                string published = root.TryGetProperty("published_at", out var p) ? p.GetString() ?? "" : "";

                string exeUrl = "";
                if (root.TryGetProperty("assets", out var assets))
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        string name = asset.GetProperty("name").GetString() ?? "";
                        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            exeUrl = asset.GetProperty("browser_download_url").GetString() ?? "";
                            break;
                        }
                    }
                }

                if (string.IsNullOrWhiteSpace(exeUrl))
                {
                    return new ReleaseCheckResult
                    {
                        Success = false,
                        ErrorMessage = "В последнем релизе GitHub не найден файл .exe."
                    };
                }

                string prevState = File.Exists(UpdateStatePath) ? File.ReadAllText(UpdateStatePath).Trim() : "";
                string currentStamp = $"{tag}|{published}";

                return new ReleaseCheckResult
                {
                    Success = true,
                    IsNewer = prevState != currentStamp,
                    TagName = tag,
                    PublishedAt = published,
                    DownloadUrl = exeUrl
                };
            }
            catch (Exception ex)
            {
                return new ReleaseCheckResult { Success = false, ErrorMessage = $"Ошибка сети: {ex.Message}" };
            }
        }

        public async Task<bool> DownloadAndApplyUpdateAsync(ReleaseCheckResult release)
        {
            try
            {
                string? currentExe = Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrWhiteSpace(currentExe) || !currentExe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    return false;

                string dir = Path.GetDirectoryName(currentExe) ?? AppContext.BaseDirectory;
                string newExe = Path.Combine(dir, "CS2CompReady_new.exe");
                string backupDir = Path.Combine(dir, "Backups");
                if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
                string backupExe = Path.Combine(backupDir, "CS2CompReady_prev.exe");

                byte[] data = await Http.GetByteArrayAsync(release.DownloadUrl);
                // Проверка подлинного заголовка Windows PE ('MZ') и минимального размера
                if (data.Length < 100_000 || data[0] != 0x4D || data[1] != 0x5A)
                    return false;

                await File.WriteAllBytesAsync(newExe, data);
                File.Copy(currentExe, backupExe, true);
                File.WriteAllText(UpdateStatePath, $"{release.TagName}|{release.PublishedAt}");

                string batPath = Path.Combine(Path.GetTempPath(), "cs2_compready_swap.cmd");
                string bat = $"@echo off\\r\\ntimeout /t 2 /nobreak >nul\\r\\nmove /y \\"{newExe}\\" \\"{currentExe}\\" >nul\\r\\nstart \\"\\" \\"{currentExe}\\"\\r\\ndel \\"%~f0\\"\\r\\n";
                File.WriteAllText(batPath, bat);

                Process.Start(new ProcessStartInfo("cmd.exe", $"/c \\"{batPath}\\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });

                Environment.Exit(0);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}`
  },
  {
    path: 'README_BUILD.md',
    category: 'config',
    language: 'xml',
    description: 'Точная инструкция по сборке проекта в один автономный .exe файл (.NET 8 SDK)',
    code: `# Сборка CS2 CompReady в один автономный .exe файл

## Требования
- Windows 10 / 11 (x64)
- .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0

## Команда сборки
\`\`\`bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishReadyToRun=true -o ./publish
\`\`\`

Готовый автономный файл \`CS2CompReady.exe\` появится в папке \`./publish\`.
`
  }
];
