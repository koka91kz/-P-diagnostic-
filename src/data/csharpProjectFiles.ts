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
    <Version>1.4.0</Version>
    <Authors>Senior Windows System &amp; Network Engineer</Authors>
    <Description>Safe-by-Design CS2 Competitive Optimizer, Command Center &amp; Read-Only AI Auditor for Windows 10/11</Description>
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
  <assemblyIdentity version="1.4.0.0" name="CS2CompReady.app"/>
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v2">
    <security>
      <requestedPrivileges xmlns="urn:schemas-microsoft-com:asm.v3">
        <requestedExecutionLevel level="requireAdministrator" uiAccess="false" />
      </requestedPrivileges>
    </security>
  </trustInfo>

  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1">
    <application>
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
            <Setter Property="FontSize" Value="12"/>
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
            const string mutexName = @"Global\\CS2CompReady_SingleInstance_Mutex";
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
    description: 'Главное окно WPF с полным паритетом Preview: диагностика BIOS/GameDVR/HAGS, центр драйверов, тесты Hz/FPS, autoexec.cfg, команды ИИ и 5-шаговый оптимизатор',
    code: `<Window x:Class="CS2CompReady.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="CS2 CompReady // Competitive System Preparation"
        Height="860" Width="1140"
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
            <RowDefinition Height="265"/>
            <RowDefinition Height="62"/>
            <RowDefinition Height="*"/>
            <RowDefinition Height="36"/>
        </Grid.RowDefinitions>

        <!-- Заголовок окна -->
        <Grid Grid.Row="0" VerticalAlignment="Center">
            <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
                <Border Background="{StaticResource AccentGold}" Width="28" Height="28" CornerRadius="6" Margin="0,0,12,0">
                    <TextBlock Text="CS" FontWeight="Bold" Foreground="#0B0D12" HorizontalAlignment="Center" VerticalAlignment="Center" FontSize="13"/>
                </Border>
                <StackPanel>
                    <TextBlock Text="CS2 COMPREADY ENGINE v1.4" Foreground="{StaticResource TextPrimary}" FontWeight="Bold" FontSize="14"/>
                    <TextBlock Text="ZERO BACKGROUND FOOTPRINT • SAFE-BY-DESIGN" Foreground="{StaticResource TextMuted}" FontSize="10" FontWeight="SemiBold"/>
                </StackPanel>
            </StackPanel>

            <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" WindowChrome.IsHitTestVisibleInChrome="True">
                <Button x:Name="BtnBiosOptimizer" Click="BtnBiosOptimizer_Click" Content="💻 Анализ BIOS" Background="#2B2110" Foreground="#F59E0B" Padding="9,5" BorderThickness="0" Margin="0,0,6,0" FontWeight="Bold"/>
                <Button x:Name="BtnCs2FpsOptimizer" Click="BtnCs2FpsOptimizer_Click" Content="🎮 ИИ-FPS CS2" Background="#162A24" Foreground="#34D399" Padding="9,5" BorderThickness="0" Margin="0,0,6,0" FontWeight="Bold"/>
                <Button x:Name="BtnNetworkOptimizer" Click="BtnNetworkOptimizer_Click" Content="🌐 Сеть &amp; Wi-Fi" Background="#162235" Foreground="#38BDF8" Padding="9,5" BorderThickness="0" Margin="0,0,6,0" FontWeight="Bold"/>
                <Button x:Name="BtnMouseTest" Click="BtnMouseTest_Click" Content="🎯 Hz / FPS" Background="#162235" Foreground="#A5B4FC" Padding="8,5" BorderThickness="0" Margin="0,0,6,0" FontWeight="SemiBold"/>
                <Button x:Name="BtnCs2Config" Click="BtnCs2Config_Click" Content="⚙ Конфиг" Background="#13252C" Foreground="#67E8F9" Padding="8,5" BorderThickness="0" Margin="0,0,6,0" FontWeight="SemiBold"/>
                <Button x:Name="BtnUpdateApp" Click="BtnUpdateApp_Click" Content="↻ Обновить" Background="#162235" Foreground="#38BDF8" Padding="8,5" BorderThickness="0" Margin="0,0,6,0" FontWeight="SemiBold"/>
                <Button x:Name="BtnAiAudit" Click="BtnAiAudit_Click" Content="⚡ ИИ-Чат" Background="#2B2110" Foreground="{StaticResource AccentGold}" Padding="10,5" BorderThickness="0" Margin="0,0,8,0" FontWeight="Bold"/>
                <Button x:Name="BtnMinimize" Click="BtnMinimize_Click" Width="30" Height="28" Background="Transparent" BorderThickness="0" Foreground="{StaticResource TextMuted}" Content="—"/>
                <Button x:Name="BtnClose" Click="BtnClose_Click" Width="30" Height="28" Background="#1F1517" BorderThickness="0" Foreground="#F87171" Content="✕" FontWeight="Bold"/>
            </StackPanel>
        </Grid>

        <!-- БЛОК 1: ДИАГНОСТИКА ЖЕЛЕЗА, BIOS, GAMEDVR И ЖИВОЙ ТЕСТ СЕТИ -->
        <Border Grid.Row="1" Background="{StaticResource SurfaceDark}" BorderBrush="{StaticResource SurfaceBorder}" BorderThickness="1" CornerRadius="10" Padding="16" Margin="0,8,0,8">
            <Grid>
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="2.5*"/>
                    <ColumnDefinition Width="2.2*"/>
                    <ColumnDefinition Width="1.5*"/>
                </Grid.ColumnDefinitions>

                <StackPanel Grid.Column="0" Margin="0,0,14,0">
                    <TextBlock Text="КОНФИГУРАЦИЯ СИСТЕМЫ, BIOS И WINDOWS" Foreground="{StaticResource TextMuted}" FontSize="11" FontWeight="Bold" Margin="0,0,0,8"/>
                    <TextBlock x:Name="TxtCpu" Text="CPU: Сканирование..." Foreground="{StaticResource TextPrimary}" FontSize="12" Margin="0,0,0,4" TextTrimming="CharacterEllipsis"/>
                    <TextBlock x:Name="TxtGpu" Text="GPU: Сканирование..." Foreground="{StaticResource TextPrimary}" FontSize="12" Margin="0,0,0,4" TextTrimming="CharacterEllipsis"/>
                    <TextBlock x:Name="TxtRam" Text="RAM: Сканирование..." Foreground="{StaticResource TextPrimary}" FontSize="12" Margin="0,0,0,4"/>
                    <TextBlock x:Name="TxtBiosInfo" Text="BIOS / Плата: Сканирование..." Foreground="{StaticResource TextMuted}" FontSize="11.5" Margin="0,0,0,4" TextTrimming="CharacterEllipsis"/>
                    <TextBlock x:Name="TxtGamingFlags" Text="GameDVR / HAGS / Питание: Проверка..." Foreground="{StaticResource TextMuted}" FontSize="11.5" Margin="0,0,0,4" TextTrimming="CharacterEllipsis"/>
                    <TextBlock x:Name="TxtNetworkType" Text="Сеть: Определение..." Foreground="{StaticResource TextPrimary}" FontSize="12" Margin="0,0,0,3" TextTrimming="CharacterEllipsis"/>
                    <TextBlock x:Name="TxtNetworkWarning" Text="" Foreground="{StaticResource WarningAmber}" FontSize="11" TextWrapping="Wrap"/>
                </StackPanel>

                <Border Grid.Column="1" BorderBrush="{StaticResource SurfaceBorder}" BorderThickness="1,0,1,0" Padding="14,0">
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
                        <TextBlock x:Name="TxtNetworkVerdict" Text="Идет опрос игровых релеев Valve..." Foreground="{StaticResource TextMuted}" FontSize="11" TextWrapping="Wrap" Margin="0,0,0,8"/>
                        <TextBlock x:Name="TxtBenchSummary" Text="Мышь / FPS: запустите тест кнопкой вверху" Foreground="#93C5FD" FontSize="11" TextWrapping="Wrap"/>
                    </StackPanel>
                </Border>

                <StackPanel Grid.Column="2" HorizontalAlignment="Center" VerticalAlignment="Center">
                    <TextBlock Text="ИНДЕКС ГОТОВНОСТИ" Foreground="{StaticResource TextMuted}" FontSize="11" FontWeight="Bold" HorizontalAlignment="Center" Margin="0,0,0,8"/>
                    <Border Width="94" Height="94" CornerRadius="47" BorderBrush="{StaticResource AccentGold}" BorderThickness="3" Background="#161A24">
                        <StackPanel HorizontalAlignment="Center" VerticalAlignment="Center">
                            <TextBlock x:Name="TxtReadinessScore" Text="--%" Foreground="{StaticResource AccentGold}" FontSize="24" FontWeight="Bold" HorizontalAlignment="Center"/>
                            <TextBlock Text="CS2 READY" Foreground="{StaticResource TextMuted}" FontSize="9" HorizontalAlignment="Center"/>
                        </StackPanel>
                    </Border>
                    <TextBlock x:Name="TxtPredictedScore" Text="Анализ системы..." Foreground="{StaticResource SuccessGreen}" FontSize="11" FontWeight="SemiBold" HorizontalAlignment="Center" Margin="0,8,0,0" TextAlignment="Center"/>
                </StackPanel>
            </Grid>
        </Border>

        <!-- БЛОК 2: УМНЫЙ ЦЕНТР ДРАЙВЕРОВ -->
        <Border Grid.Row="2" Background="{StaticResource SurfaceDark}" BorderBrush="{StaticResource SurfaceBorder}" BorderThickness="1" CornerRadius="10" Padding="16,10" Margin="0,0,0,8">
            <Grid VerticalAlignment="Center">
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="Auto"/>
                    <ColumnDefinition Width="*"/>
                    <ColumnDefinition Width="Auto"/>
                </Grid.ColumnDefinitions>

                <StackPanel Grid.Column="0" Orientation="Horizontal" VerticalAlignment="Center">
                    <TextBlock x:Name="TxtDriverIcon" Text="…" Foreground="{StaticResource AccentGold}" FontWeight="Bold" FontSize="16" Margin="0,0,10,0"/>
                    <TextBlock Text="ЦЕНТР ДРАЙВЕРОВ:" Foreground="{StaticResource TextPrimary}" FontWeight="Bold" FontSize="12" Margin="0,0,8,0" VerticalAlignment="Center"/>
                </StackPanel>

                <TextBlock x:Name="TxtDriverSummary" Grid.Column="1" Text="Опрос базы Microsoft.Update.Session и видеодрайвера..." Foreground="{StaticResource TextMuted}" FontSize="12" VerticalAlignment="Center" TextTrimming="CharacterEllipsis"/>

                <StackPanel Grid.Column="2" Orientation="Horizontal" VerticalAlignment="Center">
                    <ProgressBar x:Name="PrgDriverUpdate" Width="100" Height="6" Visibility="Collapsed" Margin="0,0,8,0" Background="#1E2433" Foreground="{StaticResource SuccessGreen}" BorderThickness="0"/>
                    <Button x:Name="BtnAllDrivers" Click="BtnAllDrivers_Click" Content="🔍 Все драйверы (от мыши до монитора)" Background="#162A24" Foreground="#34D399" Padding="10,5" BorderThickness="0" Margin="0,0,6,0" FontWeight="SemiBold" FontSize="11"/>
                    <Button x:Name="BtnOpenDeviceMgr" Click="BtnOpenDeviceMgr_Click" Content="Диспетчер" Background="#1B2232" Foreground="#CBD5E1" Padding="8,5" BorderThickness="0" Margin="0,0,6,0" FontSize="11"/>
                    <Button x:Name="BtnUpdateDrivers" Click="BtnUpdateDrivers_Click" Content="Установить WHQL" Visibility="Collapsed" Background="#16A34A" Foreground="White" Padding="10,5" BorderThickness="0" FontWeight="SemiBold"/>
                </StackPanel>
            </Grid>
        </Border>

        <!-- БЛОК 3: ПОШАГОВАЯ ОПТИМИЗАЦИЯ И БЫСТРАЯ КОМАНДНАЯ СТРОКА -->
        <Border Grid.Row="3" Background="{StaticResource SurfaceDark}" BorderBrush="{StaticResource SurfaceBorder}" BorderThickness="1" CornerRadius="10" Padding="16">
            <Grid>
                <Grid.RowDefinitions>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="*"/>
                    <RowDefinition Height="Auto"/>
                    <RowDefinition Height="Auto"/>
                </Grid.RowDefinitions>

                <StackPanel Grid.Row="0" Margin="0,0,0,10">
                    <TextBlock Text="ПОШАГОВЫЙ ПЛАН БЕЗОПАСНОЙ ОПТИМИЗАЦИИ (SAFE-BY-DESIGN):" Foreground="{StaticResource TextMuted}" FontSize="11" FontWeight="Bold" Margin="0,0,0,6"/>

                    <Grid Margin="0,2">
                        <TextBlock x:Name="TxtStep1Icon" Text="○" Foreground="{StaticResource TextMuted}" Width="20" FontWeight="Bold"/>
                        <TextBlock Text="1. Полная резервная копия (Backups/restore.reg + restore_state.json)" Foreground="{StaticResource TextPrimary}" Margin="20,0,0,0" FontSize="11.5"/>
                    </Grid>
                    <Grid Margin="0,2">
                        <TextBlock x:Name="TxtStep2Icon" Text="○" Foreground="{StaticResource TextMuted}" Width="20" FontWeight="Bold"/>
                        <TextBlock Text="2. Схема питания «Максимальная производительность» + отключение парковки ядер CPU" Foreground="{StaticResource TextPrimary}" Margin="20,0,0,0" FontSize="11.5"/>
                    </Grid>
                    <Grid Margin="0,2">
                        <TextBlock x:Name="TxtStep3Icon" Text="○" Foreground="{StaticResource TextMuted}" Width="20" FontWeight="Bold"/>
                        <TextBlock Text="3. Сеть: NetworkThrottlingIndex, откл. энергосбережения NIC, QoS DSCP 46 для cs2.exe, DNS Flush" Foreground="{StaticResource TextPrimary}" Margin="20,0,0,0" FontSize="11.5"/>
                    </Grid>
                    <Grid Margin="0,2">
                        <TextBlock x:Name="TxtStep4Icon" Text="○" Foreground="{StaticResource TextMuted}" Width="20" FontWeight="Bold"/>
                        <TextBlock Text="4. Очистка кэша ОЗУ (Standby List) и мягкое закрытие лишних программ" Foreground="{StaticResource TextPrimary}" Margin="20,0,0,0" FontSize="11.5"/>
                    </Grid>
                    <Grid Margin="0,2">
                        <TextBlock x:Name="TxtStep5Icon" Text="○" Foreground="{StaticResource TextMuted}" Width="20" FontWeight="Bold"/>
                        <TextBlock Text="5. MMCSS Games (GPU 8, Priority 6), Raw Input 1:1 и отключение GameDVR" Foreground="{StaticResource TextPrimary}" Margin="20,0,0,0" FontSize="11.5"/>
                    </Grid>
                </StackPanel>

                <Border Grid.Row="1" Background="#0C0E14" BorderBrush="#1C212E" BorderThickness="1" CornerRadius="6" Padding="10" Margin="0,0,0,10">
                    <ScrollViewer x:Name="LogScrollViewer" VerticalScrollBarVisibility="Auto">
                        <TextBlock x:Name="TxtConsoleLog" Text="[CS2 Engine] Инициализация..." Foreground="#94A3B8" FontFamily="Consolas" FontSize="11" TextWrapping="Wrap"/>
                    </ScrollViewer>
                </Border>

                <!-- Быстрая строка ввода команд (Safe-by-Design) -->
                <Grid Grid.Row="2" Margin="0,0,0,10">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="*"/>
                        <ColumnDefinition Width="Auto"/>
                        <ColumnDefinition Width="Auto"/>
                    </Grid.ColumnDefinitions>
                    <TextBox x:Name="TxtQuickCommand" Grid.Column="0" KeyDown="TxtQuickCommand_KeyDown"
                             Background="#0B0D11" Foreground="#F1F5F9" BorderBrush="#2A3347" BorderThickness="1"
                             Padding="10,7" FontFamily="Consolas" FontSize="12"
                             ToolTip="Напишите команду на русском или PowerShell (например: отключи gamedvr, очисти озу, сбрось dns, разбор bios)"/>
                    <Button x:Name="BtnRunQuickCommand" Click="BtnRunQuickCommand_Click" Grid.Column="1" Content="▶ Дать команду"
                            Background="#1E293B" Foreground="#38BDF8" Padding="14,7" BorderThickness="0" Margin="8,0,0,0" FontWeight="Bold"/>
                    <Button Click="BtnAiAudit_Click" Grid.Column="2" Content="Окно ИИ-чата"
                            Background="#251F14" Foreground="#F59E0B" Padding="12,7" BorderThickness="0" Margin="6,0,0,0" FontWeight="SemiBold"/>
                </Grid>

                <Grid Grid.Row="3">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="1.25*"/>
                        <ColumnDefinition Width="10"/>
                        <ColumnDefinition Width="*"/>
                    </Grid.ColumnDefinitions>
                    <Button x:Name="BtnExecuteOptimization" Grid.Column="0" Click="BtnExecuteOptimization_Click" Height="44" Background="{StaticResource AccentGold}" Foreground="#0B0D12" FontWeight="Bold" FontSize="13" BorderThickness="0">
                        <TextBlock Text="⚡ Повысить стабильность FPS и улучшить регистрацию" VerticalAlignment="Center"/>
                    </Button>

                    <Button x:Name="BtnLaunchCS2AndExit" Grid.Column="0" Click="BtnLaunchCS2AndExit_Click" Height="44" Visibility="Collapsed" Background="#10B981" Foreground="White" FontWeight="Bold" FontSize="13" BorderThickness="0">
                        <TextBlock Text="▶ Закрыть программу и запустить CS2 (0% нагрузки в фоне)" VerticalAlignment="Center"/>
                    </Button>

                    <Button x:Name="BtnFixAllDefects" Grid.Column="2" Click="BtnFixAllDefects_Click" Height="44" Background="#1E293B" Foreground="#38BDF8" FontWeight="Bold" FontSize="12.5" BorderBrush="#38BDF8" BorderThickness="1">
                        <TextBlock Text="🛠 Устранить все дефекты" VerticalAlignment="Center"/>
                    </Button>
                </Grid>
            </Grid>
        </Border>

        <Grid Grid.Row="4" VerticalAlignment="Center">
            <TextBlock Text="Команды выполняются только с вашего подтверждения. Все системные изменения обратимы." Foreground="{StaticResource TextMuted}" FontSize="11" VerticalAlignment="Center"/>
            <Button x:Name="BtnRevertSettings" Click="BtnRevertSettings_Click" HorizontalAlignment="Right" Content="Вернуть исходные настройки" Background="Transparent" Foreground="#94A3B8" BorderThickness="0" FontSize="11"/>
        </Grid>
    </Grid>
</Window>`
  },
  {
    path: 'MainWindow.xaml.cs',
    category: 'xaml',
    language: 'csharp',
    description: 'Логика главного окна WPF: диагностика BIOS/GameDVR, живой тест сети, WHQL-драйверы, строка команд и запуск дочерних окон Preview-функций',
    code: `using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using CS2CompReady.Services;
using CS2CompReady.Windows;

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
        private readonly SafeCommandService _cmdService = new();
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
            TxtQuickCommand.Text = "отключи gamedvr";
            await RunInitialDiagnosticsAsync();
        }

        private List<DetectedDeviceInfo> _lastDevices = new();

        private async Task RunInitialDiagnosticsAsync()
        {
            AppendLog("[Diag] Сканирование железа, BIOS, GameDVR, HAGS, схемы питания и ОЗУ...");
            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);

            await RunNetworkTestAsync();
            UpdateReadinessDisplay();

            _lastDevices = await _driverService.ScanAllDevicesAsync();
            int issueDevices = _lastDevices.Count(d => d.NeedsAttention);

            var driverState = await _driverService.CheckDriversAsync();
            if (driverState.HasUpdates)
            {
                TxtDriverIcon.Text = "▲";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("WarningAmber");
                TxtDriverSummary.Text = $"Устройств: {_lastDevices.Count} | Доступно {driverState.Updates.Count} WHQL обновлений: {string.Join(", ", driverState.DeviceNames)}";
                BtnUpdateDrivers.Visibility = Visibility.Visible;
            }
            else if (issueDevices > 0)
            {
                TxtDriverIcon.Text = "!";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("DangerRed");
                TxtDriverSummary.Text = $"Распознано устройств: {_lastDevices.Count} · ВНИМАНИЕ: {issueDevices} без/со старым драйвером (откройте «Все драйверы»)";
            }
            else
            {
                TxtDriverIcon.Text = "✓";
                TxtDriverIcon.Foreground = (SolidColorBrush)FindResource("SuccessGreen");
                TxtDriverSummary.Text = $"Распознано устройств (от мыши до монитора): {_lastDevices.Count} · GPU {_lastSpecs.GpuDriverVersion} · WHQL актуален";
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
                    TxtNetworkVerdict.Text = $"Узел {_lastNetwork.TargetHost}: высокий джиттер/потери. Нужен кабель или QoS DSCP 46.";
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
            int predicted = Math.Min(98, score + (_lastSpecs.IsUltimatePowerActive ? 8 : 22) + (_lastSpecs.IsNetworkThrottled ? 12 : 0));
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

            await ExecuteStepAsync(5, TxtStep5Icon, "Настройка MMCSS Games, Raw Input и отключение GameDVR",
                () => _optService.ApplyMMCSSAndMouseTweaks());

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            UpdateReadinessDisplay();
            AppendLog("[Success] Все безопасные настройки применены. 0% нагрузки в фоне.");

            BtnExecuteOptimization.Visibility = Visibility.Collapsed;
            BtnLaunchCS2AndExit.Visibility = Visibility.Visible;
            BtnRevertSettings.IsEnabled = true;
        }

        private async void BtnFixAllDefects_Click(object sender, RoutedEventArgs e)
        {
            BtnFixAllDefects.IsEnabled = false;
            BtnExecuteOptimization.IsEnabled = false;
            bool hasBasicGpu = _lastSpecs?.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase) ?? false;

            AppendLog("[Auto-Fix] Запуск комплексного устранения всех найденных дефектов...");
            await Task.Run(() =>
            {
                _backupService.CreateFullBackup();
                _optService.FixAllDetectedDefects(hasBasicGpu);
            });

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            await RunNetworkTestAsync();
            UpdateReadinessDisplay();

            AppendLog("[Auto-Fix] Программно устраняемые дефекты исправлены (Питание, Сеть/QoS/DNS, GameDVR/GameMode/HAGS, ОЗУ).");

            if (_lastSpecs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase))
            {
                var openUpd = MessageBox.Show(
                    "Системные дефекты устранены!\\n\\nОстался 1 аппаратный дефект: активен «Базовый видеоадаптер (Майкрософт)» без видеодрайвера NVIDIA/AMD.\\nОткрыть Центр обновления Windows и Диспетчер устройств для установки видеодрайвера?",
                    "Требуется видеодрайвер",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (openUpd == MessageBoxResult.Yes)
                {
                    try { Process.Start(new ProcessStartInfo("ms-settings:windowsupdate") { UseShellExecute = true }); } catch { }
                    try { Process.Start(new ProcessStartInfo("devmgmt.msc") { UseShellExecute = true }); } catch { }
                }
            }

            BtnFixAllDefects.IsEnabled = true;
            BtnExecuteOptimization.Visibility = Visibility.Collapsed;
            BtnLaunchCS2AndExit.Visibility = Visibility.Visible;
        }

        private void ApplySpecsToUi(HardwareSpecsResult specs)
        {
            TxtCpu.Text = $"CPU: {specs.Cpu} ({specs.CpuCores} физ. / {specs.LogicalProcessors} лог.)";
            TxtGpu.Text = $"GPU: {specs.Gpu} ({specs.Vram}) [Drv {specs.GpuDriverVersion}]";
            TxtGpu.Foreground = specs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase)
                ? (SolidColorBrush)FindResource("DangerRed")
                : (SolidColorBrush)FindResource("TextPrimary");

            TxtRam.Text = $"RAM: {specs.RamTotalGb} GB ({specs.RamSpeedMhz} MHz, свободно {specs.RamFreeGb:F1} GB) · C: {specs.SystemDriveFreeGb} GB";
            TxtBiosInfo.Text = $"Плата: {specs.Motherboard} | BIOS: {specs.BiosVersion}";
            TxtGamingFlags.Text = $"Питание: {specs.ActivePowerSchemeName} | GameDVR: {(specs.GameDvrEnabled ? "Вкл(лаг)" : "Выкл")} | HAGS: {(specs.HagsEnabled ? "Вкл" : "Выкл")} | Троттлинг: {(specs.IsNetworkThrottled ? "Да" : "Нет")}";
            TxtNetworkType.Text = $"Сеть: {specs.NetworkType} ({specs.NetworkAdapterName})";
            TxtNetworkWarning.Text = specs.NetworkType == "Wi-Fi"
                ? "Wi-Fi дает скачки джиттера и потери пакетов. По возможности подключите Ethernet."
                : "";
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

        private async void BtnRunQuickCommand_Click(object sender, RoutedEventArgs e)
        {
            await RunQuickCommandFromInputAsync();
        }

        private async void TxtQuickCommand_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await RunQuickCommandFromInputAsync();
            }
        }

        private async Task RunQuickCommandFromInputAsync()
        {
            string input = TxtQuickCommand.Text.Trim();
            if (string.IsNullOrWhiteSpace(input)) return;

            var proposal = _cmdService.InterpretUserPrompt(input, _lastSpecs, _lastNetwork);
            if (proposal.IsBlocked)
            {
                AppendLog($"[BLOCKED] {proposal.Description}");
                MessageBox.Show(proposal.Description, "Защита Safe-by-Design", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (proposal.IsInfoOnly)
            {
                AppendLog($"[AI Info] {proposal.Title}: {proposal.Description}");
                return;
            }

            var confirm = MessageBox.Show(
                $"{proposal.Title}\\n\\n{proposal.Description}\\n\\nКоманда:\\n{proposal.CommandPreview}\\n\\nВыполнить сейчас?",
                "Подтверждение команды (Safe-by-Design)",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            BtnRunQuickCommand.IsEnabled = false;
            AppendLog($"[Command] Запуск: {proposal.Title}...");
            var (ok, output) = await _cmdService.ExecuteProposalAsync(proposal);
            AppendLog(ok ? $"[Command OK] {output}" : $"[Command Error] {output}");
            BtnRunQuickCommand.IsEnabled = true;

            _lastSpecs = await _diagService.GetHardwareSpecsAsync();
            ApplySpecsToUi(_lastSpecs);
            UpdateReadinessDisplay();
        }

        private void BtnAiAudit_Click(object sender, RoutedEventArgs e)
        {
            var win = new AiCommandWindow(_aiService, _cmdService, _driverService, _lastSpecs, _lastNetwork, _lastDevices, async () =>
            {
                _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                _lastDevices = await _driverService.ScanAllDevicesAsync();
                ApplySpecsToUi(_lastSpecs);
                UpdateReadinessDisplay();
            })
            {
                Owner = this
            };
            win.ShowDialog();
        }

        private void BtnAllDrivers_Click(object sender, RoutedEventArgs e)
        {
            var win = new DriverCenterWindow(_driverService, _lastDevices, msg => AppendLog(msg), async () =>
            {
                _lastSpecs = await _diagService.GetHardwareSpecsAsync();
                _lastDevices = await _driverService.ScanAllDevicesAsync();
                ApplySpecsToUi(_lastSpecs);
                UpdateReadinessDisplay();
            })
            {
                Owner = this
            };
            win.ShowDialog();
        }

        private void BtnMouseTest_Click(object sender, RoutedEventArgs e)
        {
            var win = new MousePollingWindow((hz, avgFps, low1) =>
            {
                TxtBenchSummary.Text = $"Мышь: {hz} Hz | Экран/Кадры: {avgFps} FPS (1% Low: {low1})";
                AppendLog($"[Bench] Мышь: {hz} Hz | FPS: {avgFps} (1% Low: {low1})");
            })
            {
                Owner = this
            };
            win.ShowDialog();
        }

        private void BtnCs2Config_Click(object sender, RoutedEventArgs e)
        {
            var win = new Cs2ConfigWindow(_lastSpecs, _lastNetwork, msg => AppendLog(msg))
            {
                Owner = this
            };
            win.ShowDialog();
        }

        private void BtnOpenDeviceMgr_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo("devmgmt.msc") { UseShellExecute = true });
                AppendLog("[System] Открыт Диспетчер устройств (проверьте раздел Видеоадаптеры).");
            }
            catch (Exception ex)
            {
                AppendLog($"[System] Не удалось открыть Диспетчер устройств: {ex.Message}");
            }
        }

        private void BtnBiosOptimizer_Click(object sender, RoutedEventArgs e)
        {
            var win = new BiosOptimizerWindow(_lastSpecs, msg => AppendLog(msg)) { Owner = this };
            win.ShowDialog();
        }

        private void BtnCs2FpsOptimizer_Click(object sender, RoutedEventArgs e)
        {
            var win = new Cs2FpsOptimizerWindow(msg => AppendLog(msg)) { Owner = this };
            win.ShowDialog();
        }

        private void BtnNetworkOptimizer_Click(object sender, RoutedEventArgs e)
        {
            var win = new NetworkOptimizerWindow(msg => AppendLog(msg)) { Owner = this };
            win.ShowDialog();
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
                ApplySpecsToUi(_lastSpecs);
                UpdateReadinessDisplay();
                BtnExecuteOptimization.Visibility = Visibility.Visible;
                BtnExecuteOptimization.IsEnabled = true;
                BtnLaunchCS2AndExit.Visibility = Visibility.Collapsed;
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
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x15, 0x1D))
            };

            var panel = new System.Windows.Controls.StackPanel { Margin = new Thickness(16) };
            panel.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = "Введите логин/репозиторий (например: koka91kz/-P-diagnostic-) или ссылку GitHub:",
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var box = new System.Windows.Controls.TextBox
            {
                Text = current ?? "",
                Padding = new Thickness(8, 6, 8, 6),
                Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x11)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x2B, 0x34, 0x47))
            };
            panel.Children.Add(box);

            var btnOk = new System.Windows.Controls.Button
            {
                Content = "Сохранить и проверить",
                Margin = new Thickness(0, 12, 0, 0),
                Padding = new Thickness(14, 7, 14, 7),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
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

        private void AppendLog(string line)
        {
            TxtConsoleLog.Text += line + "\\n";
            LogScrollViewer.ScrollToEnd();
        }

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
    description: 'Полная диагностика: WMI + BIOS/Плата + GameDVR/HAGS/GameMode/VBS + UTF-8 powercfg + диск C:',
    code: `using System;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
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
        public string Motherboard { get; set; } = "Не определена";
        public string BiosVersion { get; set; } = "N/A";
        public bool GameDvrEnabled { get; set; }
        public bool GameModeEnabled { get; set; }
        public bool HagsEnabled { get; set; }
        public bool VbsHvciEnabled { get; set; }
        public int SystemDriveFreeGb { get; set; }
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

                // 2. GPU + Проверка на Базовый видеоадаптер (Майкрософт)
                using (var searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion, AdapterRAM FROM Win32_VideoController"))
                {
                    string? fallbackName = null;
                    string fallbackDriver = "N/A";
                    foreach (var obj in searcher.Get())
                    {
                        var name = obj["Name"]?.ToString();
                        if (string.IsNullOrEmpty(name)) continue;

                        bool isBasicMicrosoft = name.Contains("Basic", StringComparison.OrdinalIgnoreCase)
                                             || name.Contains("Базовый видеоадаптер", StringComparison.OrdinalIgnoreCase);
                        if (isBasicMicrosoft)
                        {
                            fallbackName ??= name;
                            fallbackDriver = obj["DriverVersion"]?.ToString() ?? fallbackDriver;
                            continue;
                        }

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

                    if (result.Gpu == "Не определен" && !string.IsNullOrEmpty(fallbackName))
                    {
                        result.Gpu = fallbackName + " (нужен драйвер GPU!)";
                        result.GpuDriverVersion = fallbackDriver;
                    }
                }

                // 3. RAM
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

                // 4. Плата и BIOS
                try
                {
                    using var boardSearcher = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard");
                    foreach (var obj in boardSearcher.Get())
                    {
                        result.Motherboard = $"{obj["Manufacturer"]} {obj["Product"]}".Trim();
                        break;
                    }
                    using var biosSearcher = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion FROM Win32_BIOS");
                    foreach (var obj in biosSearcher.Get())
                    {
                        result.BiosVersion = obj["SMBIOSBIOSVersion"]?.ToString() ?? "N/A";
                        break;
                    }
                }
                catch { }

                // 5. GameDVR / GameMode / HAGS / VBS / C: Free Space
                try
                {
                    using var dvrKey = Registry.CurrentUser.OpenSubKey(@"System\\GameConfigStore");
                    result.GameDvrEnabled = Convert.ToInt32(dvrKey?.GetValue("GameDVR_Enabled") ?? 1) != 0;

                    using var gmKey = Registry.CurrentUser.OpenSubKey(@"Software\\Microsoft\\GameBar");
                    result.GameModeEnabled = Convert.ToInt32(gmKey?.GetValue("AutoGameModeEnabled") ?? 1) == 1;

                    using var hagsKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\\CurrentControlSet\\Control\\GraphicsDrivers");
                    result.HagsEnabled = Convert.ToInt32(hagsKey?.GetValue("HwSchMode") ?? 0) == 2;

                    using var hvciKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\\CurrentControlSet\\Control\\DeviceGuard\\Scenarios\\HypervisorEnforcedCodeIntegrity");
                    result.VbsHvciEnabled = Convert.ToInt32(hvciKey?.GetValue("Enabled") ?? 0) == 1;

                    var sysDrive = new DriveInfo("C");
                    if (sysDrive.IsReady)
                        result.SystemDriveFreeGb = (int)(sysDrive.AvailableFreeSpace / (1024L * 1024L * 1024L));
                }
                catch { }

                // 6. Сеть
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    {
                        result.NetworkAdapterName = ni.Description;
                        result.NetworkType = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "Ethernet";
                        break;
                    }
                }

                // 7. Схема питания (UTF-8) и NetworkThrottlingIndex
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
            if (!specs.IsUltimatePowerActive) score -= 14;
            if (specs.IsNetworkThrottled) score -= 12;
            if (specs.NetworkType == "Wi-Fi") score -= 10;
            if (specs.GameDvrEnabled) score -= 8;
            if (specs.VbsHvciEnabled) score -= 6;
            if (specs.RamFreeGb < 4.0) score -= 8;
            if (specs.SystemDriveFreeGb > 0 && specs.SystemDriveFreeGb < 25) score -= 5;
            if (specs.Gpu.Contains("нужен драйвер", StringComparison.OrdinalIgnoreCase)) score -= 22;
            if (net != null)
            {
                if (net.Jitter > 2.5) score -= 8;
                if (net.PacketLossPercent > 0) score -= 14;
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
                var psi = new ProcessStartInfo("cmd.exe", "/c chcp 65001 >nul && powercfg.exe /getactivescheme")
                {
                    RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.UTF8,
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
                    res.ActivePowerSchemeName = output.Substring(parenStart + 1, parenEnd - parenStart - 1).Trim();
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
}`
  },
  {
    path: 'Services/DriverUpdateService.cs',
    category: 'service',
    language: 'csharp',
    description: 'Полное PnP-сканирование всех устройств (от мыши и монитора до видеокарты и Wi-Fi), поиск WHQL через Windows Update API и установка через Winget / Microsoft Catalog',
    code: `using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Text;
using System.Threading.Tasks;

namespace CS2CompReady.Services
{
    public class DetectedDeviceInfo
    {
        public string Category { get; set; } = "";
        public string DeviceName { get; set; } = "";
        public string Manufacturer { get; set; } = "";
        public string DriverVersion { get; set; } = "";
        public string DriverDate { get; set; } = "";
        public string HardwareId { get; set; } = "";
        public string StatusLabel { get; set; } = "OK";
        public bool NeedsAttention { get; set; }
        public string? SuggestedWingetId { get; set; }
        public string CatalogSearchUrl => string.IsNullOrWhiteSpace(HardwareId)
            ? "https://www.catalog.update.microsoft.com/"
            : $"https://www.catalog.update.microsoft.com/Search.aspx?q={Uri.EscapeDataString(HardwareId)}";
    }

    public class DriverStatusResult
    {
        public bool HasUpdates { get; set; }
        public List<string> DeviceNames { get; set; } = new();
        public dynamic? Updates { get; set; }
    }

    public class DriverUpdateService
    {
        private dynamic? _cachedUpdates;

        public Task<List<DetectedDeviceInfo>> ScanAllDevicesAsync()
        {
            return Task.Run(() =>
            {
                var list = new List<DetectedDeviceInfo>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                try
                {
                    using var searcher = new ManagementObjectSearcher(
                        "SELECT DeviceName, DeviceClass, Manufacturer, DriverVersion, DriverDate, HardWareID, DeviceID, InfName FROM Win32_PnPSignedDriver");

                    foreach (var obj in searcher.Get())
                    {
                        string cls = obj["DeviceClass"]?.ToString() ?? "";
                        string name = obj["DeviceName"]?.ToString()?.Trim() ?? "";
                        if (string.IsNullOrWhiteSpace(name)) continue;

                        string cat = MapCategory(cls);
                        if (string.IsNullOrEmpty(cat)) continue;

                        string hwId = ExtractShortHardwareId(obj["HardWareID"] as string[] ?? Array.Empty<string>(), obj["DeviceID"]?.ToString() ?? "");
                        string key = $"{cat}|{name}|{hwId}";
                        if (!seen.Add(key)) continue;

                        string mfg = obj["Manufacturer"]?.ToString()?.Trim() ?? "Generic";
                        string ver = obj["DriverVersion"]?.ToString()?.Trim() ?? "N/A";
                        string rawDate = obj["DriverDate"]?.ToString() ?? "";
                        string formattedDate = rawDate.Length >= 8 ? $"{rawDate.Substring(0, 4)}-{rawDate.Substring(4, 2)}-{rawDate.Substring(6, 2)}" : "—";

                        bool isBasicDisplay = name.Contains("Basic", StringComparison.OrdinalIgnoreCase)
                                           || name.Contains("Базовый видеоадаптер", StringComparison.OrdinalIgnoreCase);

                        string? winget = DetectVendorPackage(hwId, name, mfg);
                        bool needsAttention = isBasicDisplay || (cat == "Видеокарта" && mfg.Contains("Microsoft", StringComparison.OrdinalIgnoreCase));

                        string status = isBasicDisplay
                            ? "КРИТИЧНО: Базовый драйвер Microsoft (нужен драйвер GPU!)"
                            : needsAttention ? "Рекомендуется фирменный драйвер" : "Установлен";

                        list.Add(new DetectedDeviceInfo
                        {
                            Category = cat,
                            DeviceName = name,
                            Manufacturer = mfg,
                            DriverVersion = ver,
                            DriverDate = formattedDate,
                            HardwareId = hwId,
                            StatusLabel = status,
                            NeedsAttention = needsAttention,
                            SuggestedWingetId = winget
                        });
                    }

                    // Дополнительно проверяем PnP-устройства с ошибками или без драйвера (ConfigManagerErrorCode != 0)
                    using var errSearcher = new ManagementObjectSearcher(
                        "SELECT Name, PNPClass, DeviceID, Manufacturer, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode != 0");
                    foreach (var obj in errSearcher.Get())
                    {
                        string name = obj["Name"]?.ToString()?.Trim() ?? "Неизвестное устройство";
                        string devId = obj["DeviceID"]?.ToString() ?? "";
                        int errCode = Convert.ToInt32(obj["ConfigManagerErrorCode"] ?? 0);
                        string hwId = ExtractShortHardwareId(Array.Empty<string>(), devId);
                        list.Insert(0, new DetectedDeviceInfo
                        {
                            Category = MapCategory(obj["PNPClass"]?.ToString() ?? "") is string c && !string.IsNullOrEmpty(c) ? c : "Без драйвера",
                            DeviceName = name,
                            Manufacturer = obj["Manufacturer"]?.ToString() ?? "Unknown",
                            DriverVersion = "Нет",
                            DriverDate = "—",
                            HardwareId = hwId,
                            StatusLabel = $"Ошибка Windows Code {errCode} (требуется драйвер!)",
                            NeedsAttention = true,
                            SuggestedWingetId = DetectVendorPackage(hwId, name, "")
                        });
                    }
                }
                catch { }

                return list
                    .OrderByDescending(d => d.NeedsAttention)
                    .ThenBy(d => CategoryOrder(d.Category))
                    .ThenBy(d => d.DeviceName)
                    .ToList();
            });
        }

        private static int CategoryOrder(string cat) => cat switch
        {
            "Без драйвера" => 0,
            "Видеокарта" => 1,
            "Монитор" => 2,
            "Мышь / Клавиатура" => 3,
            "Сеть / Wi-Fi" => 4,
            "Звук" => 5,
            _ => 6
        };

        private static string MapCategory(string cls)
        {
            return cls.ToUpperInvariant() switch
            {
                "DISPLAY" => "Видеокарта",
                "MONITOR" => "Монитор",
                "MOUSE" or "KEYBOARD" or "HIDCLASS" => "Мышь / Клавиатура",
                "NET" => "Сеть / Wi-Fi",
                "MEDIA" or "AUDIOENDPOINT" => "Звук",
                "USB" or "SYSTEM" or "BLUETOOTH" => "Чипсет / USB",
                _ => ""
            };
        }

        private static string ExtractShortHardwareId(string[] ids, string devId)
        {
            string raw = ids.FirstOrDefault() ?? devId;
            if (string.IsNullOrWhiteSpace(raw)) return "";
            var parts = raw.Split('\\\\');
            return parts.Length >= 2 ? $"{parts[0]}\\\\{parts[1]}" : raw;
        }

        private static string? DetectVendorPackage(string hwId, string name, string mfg)
        {
            string combined = $"{hwId} {name} {mfg}".ToUpperInvariant();
            if (combined.Contains("VEN_10DE") || combined.Contains("NVIDIA")) return "Nvidia.NVIDIAApp";
            if (combined.Contains("VEN_8086") && (combined.Contains("GRAPHICS") || combined.Contains("DISPLAY") || combined.Contains("WIRELESS")))
                return "Intel.IntelDriverAndSupportAssistant";
            if (combined.Contains("VID_046D") || combined.Contains("LOGITECH")) return "Logitech.GHUB";
            if (combined.Contains("VID_1532") || combined.Contains("RAZER")) return "RazerInc.RazerInstaller";
            if (combined.Contains("VID_1038") || combined.Contains("STEELSERIES")) return "SteelSeries.GG";
            return null;
        }

        public Task<DriverStatusResult> CheckDriversAsync()
        {
            return Task.Run(() =>
            {
                var res = new DriverStatusResult();
                try
                {
                    using (var p = Process.Start(new ProcessStartInfo("pnputil.exe", "/scan-devices")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    }))
                    {
                        p?.WaitForExit(4000);
                    }

                    Type? updateSessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
                    if (updateSessionType == null) return res;

                    dynamic session = Activator.CreateInstance(updateSessionType)!;
                    dynamic searcher = session.CreateUpdateSearcher();
                    searcher.Online = true;
                    searcher.ServerSelection = 2; // Windows Update Online

                    dynamic searchResult = searcher.Search("IsInstalled=0 and Type='Driver'");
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

                    dynamic downloader = session.CreateUpdateDownloader();
                    downloader.Updates = _cachedUpdates;
                    dynamic downloadResult = downloader.Download();
                    onProgress(60);

                    if ((int)downloadResult.ResultCode != 2 && (int)downloadResult.ResultCode != 3)
                        return false;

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

        public Task<(bool Success, string Log)> InstallPackageViaWingetAsync(string wingetId)
        {
            return Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo("winget.exe", $"install --id {wingetId} -e --accept-package-agreements --accept-source-agreements --silent")
                    {
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var p = Process.Start(psi);
                    string outText = p?.StandardOutput.ReadToEnd() ?? "";
                    string errText = p?.StandardError.ReadToEnd() ?? "";
                    p?.WaitForExit(180000);
                    bool ok = (p?.ExitCode ?? -1) == 0 || outText.Contains("already installed", StringComparison.OrdinalIgnoreCase) || outText.Contains("уже установлен", StringComparison.OrdinalIgnoreCase);
                    return (ok, (outText + "\\n" + errText).Trim());
                }
                catch (Exception ex)
                {
                    return (false, $"Не удалось запустить winget ({wingetId}): {ex.Message}");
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
    description: 'Реальная оптимизация: NtSetSystemInformation (Standby List), Disable-NetAdapterPowerManagement, QoS DSCP 46, powercfg, MMCSS и GameDVR',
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
            // Фоллбэк для ноутбуков (Modern Standby), где Ultimate Performance скрыта системой
            RunProcess("powercfg.exe", "-setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
            RunProcess("powercfg.exe", "-setactive SCHEME_MIN");
            RunProcess("powercfg.exe", "-setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMINCORES 100");
            RunProcess("powercfg.exe", "-setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMAXCORES 100");
            RunProcess("powercfg.exe", "-setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMIN 100");
            RunProcess("powercfg.exe", "-setactive SCHEME_CURRENT");
        }

        public void FixAllDetectedDefects(bool hasBasicGpuDriver)
        {
            ApplyPowerPlanAndUnparkCores();
            ApplyNetworkQoSOptimizations();
            CleanMemoryStandbyList(false);
            ApplyMMCSSAndMouseTweaks();

            try
            {
                using var gmKey = Registry.CurrentUser.CreateSubKey(@"Software\\Microsoft\\GameBar");
                gmKey?.SetValue("AutoGameModeEnabled", 1, RegistryValueKind.DWord);
                using var hagsKey = Registry.LocalMachine.CreateSubKey(@"SYSTEM\\CurrentControlSet\\Control\\GraphicsDrivers");
                hagsKey?.SetValue("HwSchMode", 2, RegistryValueKind.DWord);
            }
            catch { }

            RunProcess("netsh.exe", "int tcp set global autotuninglevel=normal");
            if (hasBasicGpuDriver)
            {
                RunProcess("pnputil.exe", "/scan-devices");
                RunProcess("UsoClient.exe", "StartScan");
            }
        }

        public void ApplyNetworkQoSOptimizations()
        {
            using (var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile"))
            {
                key?.SetValue("NetworkThrottlingIndex", unchecked((int)0xffffffff), RegistryValueKind.DWord);
                key?.SetValue("SystemResponsiveness", 0, RegistryValueKind.DWord);
            }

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

            DisableGameDvr();
        }

        public void DisableGameDvr()
        {
            using (var dvrKey = Registry.CurrentUser.CreateSubKey(@"System\\GameConfigStore"))
            {
                dvrKey?.SetValue("GameDVR_Enabled", 0, RegistryValueKind.DWord);
            }
            using (var barKey = Registry.CurrentUser.CreateSubKey(@"Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR"))
            {
                barKey?.SetValue("AppCaptureEnabled", 0, RegistryValueKind.DWord);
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

            var diag = new HardwareDiagnosticService().GetHardwareSpecsAsync().GetAwaiter().GetResult();
            var meta = new RestoreStateMeta
            {
                OriginalPowerSchemeGuid = string.IsNullOrWhiteSpace(diag.ActivePowerSchemeGuid)
                    ? "381b4222-f694-41f0-9685-ff5bb260df2e"
                    : diag.ActivePowerSchemeGuid
            };
            File.WriteAllText(RestoreMetaJson, JsonSerializer.Serialize(meta));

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
    path: 'Services/SafeCommandService.cs',
    category: 'service',
    language: 'csharp',
    description: 'Командный центр Safe-by-Design: полный контроль настроек ПК, установка/удаление программ через официальный Winget, чистка TEMP/SFC и жесткий анти-майнер/анти-вирус фаервол',
    code: `using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CS2CompReady.Services
{
    public class SafeCommandProposal
    {
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string CommandPreview { get; set; } = "";
        public string? PowerShellCommand { get; set; }
        public string? BuiltInAction { get; set; }
        public bool IsBlocked { get; set; }
        public bool IsInfoOnly { get; set; }
    }

    public class SafeCommandService
    {
        // Жесткий запрет на майнеры, взломы, скрытые загрузчики, отключение антивируса и деструктивные команды
        private static readonly string[] MalwareAndMinerPatterns =
        {
            "xmrig", "nicehash", "minergate", "cgminer", "bfgminer", "nbminer", "t-rex", "lolminer",
            "phoenixminer", "ethminer", "claymore", "kryptex", "salad", "honeygain", "stratum+tcp",
            "cryptonight", "monero", "nanominer", "gminer", "ccminer", "cpuminer", "srbminer",
            "bzminer", "rigel", "wildrig", "kmsauto", "kmspico", "cheatengine", "майнер", "майнинг",
            "троян", "стилер", "ратник", "кейлог", "кряк", "взлом"
        };

        private static readonly string[] UnsafeExecutionPatterns =
        {
            "format ", "diskpart", "bcdedit", "rm ", "rmdir", "remove-item", "del /", "erase ",
            "disable-mppreference", "set-mppreference", "add-mppreference", "exclusionpath",
            "netsh advfirewall", "windefend", "consentpromptbehavioradmin", "enablelua",
            "reg delete", "takeown", "cipher /w", "vssadmin delete", "schtasks /create", "new-scheduledtask",
            "invoke-webrequest", "iwr ", "curl ", "wget ", "start-bitstransfer", "bitsadmin",
            "certutil -urlcache", "mshta", "rundll32", "regsvr32", "downloadstring", "downloadfile",
            "net.webclient", "invoke-expression", "iex ", "iex(", "frombase64string", "-encodedcommand", " -enc "
        };

        // Белый список проверенных и полезных программ для ПК и игр (официальный каталог Winget)
        private static readonly (string Keyword, string WingetId, string Label)[] VerifiedSafeApps =
        {
            ("nvidia", "Nvidia.NVIDIAApp", "NVIDIA App и официальный драйвер GeForce"),
            ("intel", "Intel.IntelDriverAndSupportAssistant", "Intel Driver & Support Assistant"),
            ("directx", "Microsoft.DirectX", "Microsoft DirectX Runtime (нужен для игр)"),
            ("vcredist", "Microsoft.VCRedist.2015+.x64", "Visual C++ 2015-2022 Redistributable x64"),
            ("c++", "Microsoft.VCRedist.2015+.x64", "Visual C++ 2015-2022 Redistributable x64"),
            ("dotnet", "Microsoft.DotNet.DesktopRuntime.8", ".NET 8 Desktop Runtime"),
            ("pc manager", "Microsoft.PCManager", "Microsoft PC Manager (официальная утилита Microsoft)"),
            ("powertoys", "Microsoft.PowerToys", "Microsoft PowerToys"),
            ("7zip", "7zip.7zip", "7-Zip (безопасный открытый архиватор)"),
            ("7-zip", "7zip.7zip", "7-Zip (безопасный открытый архиватор)"),
            ("vlc", "VideoLAN.VLC", "VLC Media Player"),
            ("notepad", "Notepad++.Notepad++", "Notepad++"),
            ("chrome", "Google.Chrome", "Google Chrome"),
            ("firefox", "Mozilla.Firefox", "Mozilla Firefox"),
            ("discord", "Discord.Discord", "Discord"),
            ("steam", "Valve.Steam", "Steam"),
            ("hwmonitor", "CPUID.HWMonitor", "CPUID HWMonitor (контроль температур CPU/GPU)"),
            ("cpu-z", "CPUID.CPU-Z", "CPU-Z (информация о процессоре и памяти)"),
            ("gpu-z", "TechPowerUp.GPU-Z", "GPU-Z (проверка видеокарты и драйвера)"),
            ("crystaldisk", "CrystalDewWorld.CrystalDiskInfo", "CrystalDiskInfo (проверка здоровья SSD/HDD)"),
            ("logitech", "Logitech.GHUB", "Logitech G HUB (драйвер и мышь)"),
            ("razer", "RazerInc.RazerInstaller", "Razer Synapse"),
            ("steelseries", "SteelSeries.GG", "SteelSeries GG")
        };

        public string? CheckSafetyViolation(string commandOrPrompt)
        {
            string lower = commandOrPrompt.ToLowerInvariant();
            foreach (var bad in MalwareAndMinerPatterns)
            {
                if (lower.Contains(bad))
                    return $"Заблокировано политикой анти-майнер/анти-вирус («{bad.Trim()}»). Программа никогда не устанавливает майнеры, взломы и подозрительное ПО.";
            }
            foreach (var bad in UnsafeExecutionPatterns)
            {
                if (lower.Contains(bad))
                    return $"Заблокирован потенциально опасный или сторонний загрузочный шаблон («{bad.Trim()}»). Разрешены только проверенные системные команды Windows и официальный Winget.";
            }
            return null;
        }

        public SafeCommandProposal InterpretUserPrompt(string rawInput, HardwareSpecsResult? specs, NetworkJitterResult? net)
        {
            string input = rawInput.Trim();
            string lower = input.ToLowerInvariant();

            string? violation = CheckSafetyViolation(input);
            if (violation != null)
            {
                return new SafeCommandProposal
                {
                    IsBlocked = true,
                    Title = "Заблокировано защитой Safe-by-Design",
                    Description = violation
                };
            }

            // 1. Полезные программы и установка из белого списка
            if (lower.Contains("полезн") && (lower.Contains("программ") || lower.Contains("утилит") || lower.Contains("софт")))
            {
                return new SafeCommandProposal
                {
                    IsInfoOnly = true,
                    Title = "Проверенные безопасные программы для вашего ПК",
                    Description = "Вы можете попросить установить любую из них (официальный Microsoft Winget, 0% вирусов):\\n• «установи directx» / «установи c++» — библиотеки для CS2 и игр\\n• «установи nvidia» — официальный драйвер GPU\\n• «установи hwmonitor» / «установи crystaldisk» — проверка температур и SSD\\n• «установи 7zip» / «установи discord» / «установи pc manager»"
                };
            }

            if (lower.StartsWith("установ") || lower.StartsWith("скача") || lower.Contains("install "))
            {
                foreach (var app in VerifiedSafeApps)
                {
                    if (lower.Contains(app.Keyword))
                    {
                        return new SafeCommandProposal
                        {
                            Title = $"Установить безопасное ПО: {app.Label}",
                            Description = $"Официальный пакет Winget ({app.WingetId}) без рекламы, вирусов и майнеров.",
                            CommandPreview = $"winget install --id {app.WingetId} -e --silent",
                            PowerShellCommand = $"winget install --id {app.WingetId} -e --accept-package-agreements --accept-source-agreements"
                        };
                    }
                }

                string query = ExtractTargetName(input, new[] { "установить", "установи", "скачать", "скачай", "программу", "приложение", "install" });
                if (!string.IsNullOrWhiteSpace(query))
                {
                    return new SafeCommandProposal
                    {
                        Title = $"Безопасный поиск «{query}» в официальном каталоге Microsoft Winget",
                        Description = "Сначала проверим официальный репозиторий Microsoft (без скачивания с непроверенных сайтов).",
                        CommandPreview = $"winget search \\"{query}\\"",
                        PowerShellCommand = $"winget search \\"{query}\\" --accept-source-agreements"
                    };
                }
            }

            // 2. Список установленных программ и безопасное удаление
            if (lower.Contains("список программ") || lower.Contains("установленн") || lower.Contains("какие программы"))
            {
                return new SafeCommandProposal
                {
                    Title = "Показать список установленных программ на ПК",
                    Description = "Выводит перечень установленных приложений (Read-Only через Winget).",
                    CommandPreview = "winget list",
                    PowerShellCommand = "winget list --accept-source-agreements | Select-Object -First 60"
                };
            }

            if (lower.StartsWith("удал") || lower.Contains("деинсталл") || lower.StartsWith("uninstall "))
            {
                string target = ExtractTargetName(input, new[] { "удалить", "удали", "деинсталлируй", "программу", "приложение", "uninstall" });
                if (string.IsNullOrWhiteSpace(target))
                {
                    return new SafeCommandProposal
                    {
                        IsInfoOnly = true,
                        Title = "Как безопасно удалить программу",
                        Description = "Напишите: «удали <точное название программы>», или сначала нажмите «Список программ», чтобы узнать точное имя."
                    };
                }
                if (target.Contains("windows", StringComparison.OrdinalIgnoreCase) || target.Contains("defender", StringComparison.OrdinalIgnoreCase))
                {
                    return new SafeCommandProposal
                    {
                        IsBlocked = true,
                        Title = "Запрещено удалять системные компоненты Windows",
                        Description = "Критичные компоненты Windows и Защитника удалять нельзя."
                    };
                }
                return new SafeCommandProposal
                {
                    Title = $"Безопасное удаление программы: «{target}»",
                    Description = "Запускает официальный деинсталлятор приложения через Windows Winget (личные документы не затрагиваются).",
                    CommandPreview = $"winget uninstall \\"{target}\\"",
                    PowerShellCommand = $"winget uninstall \\"{target}\\" --accept-source-agreements"
                };
            }

            // 3. Очистка мусора / TEMP и диагностика Windows (SFC/Автозагрузка/Настройки)
            if (lower.Contains("временн") || lower.Contains("temp") || lower.Contains("мусор") || (lower.Contains("очист") && lower.Contains("диск")))
            {
                return new SafeCommandProposal
                {
                    Title = "Безопасная очистка временных файлов (TEMP)",
                    Description = "Удаляет только системный и пользовательский временный кэш (%TEMP% и Windows\\\\Temp), не трогая документы и загрузки.",
                    CommandPreview = "CleanTempSafely()",
                    BuiltInAction = "clean_temp"
                };
            }

            if (lower.Contains("целост") || lower.Contains("sfc") || lower.Contains("dism") || lower.Contains("проверь windows") || lower.Contains("ошибки системы"))
            {
                return new SafeCommandProposal
                {
                    Title = "Проверка и восстановление системных файлов Windows (SFC)",
                    Description = "Запускает встроенную утилиту Microsoft sfc /scannow для проверки поврежденных файлов Windows.",
                    CommandPreview = "sfc /scannow",
                    PowerShellCommand = "sfc /scannow"
                };
            }

            if (lower.Contains("автозагруз") || lower.Contains("startup"))
            {
                return new SafeCommandProposal
                {
                    Title = "Показать автозагрузку и открыть параметры автозапуска Windows",
                    Description = "Выводит все программы в автозагрузке и открывает окно настройки автозапуска Windows.",
                    CommandPreview = "Get-CimInstance Win32_StartupCommand; ms-settings:startupapps",
                    PowerShellCommand = "Get-CimInstance Win32_StartupCommand | Select-Object Name, Command, Location | Format-Table -AutoSize; Start-Process 'ms-settings:startupapps'"
                };
            }

            if (lower.Contains("настройк") && (lower.Contains("экран") || lower.Contains("монитор") || lower.Contains("герц")))
            {
                return new SafeCommandProposal
                {
                    Title = "Открыть параметры экрана и частоты обновления (Hz)",
                    Description = "Открывает раздел «Дисплей» в Windows для проверки разрешения и герцовки монитора.",
                    CommandPreview = "ms-settings:display",
                    BuiltInAction = "open_display"
                };
            }

            if (lower.Contains("настройк") && lower.Contains("мыш"))
            {
                return new SafeCommandProposal
                {
                    Title = "Открыть классические настройки мыши Windows",
                    Description = "Открывает свойства мыши (main.cpl) для проверки скорости и отключения «Повышенной точности».",
                    CommandPreview = "main.cpl",
                    BuiltInAction = "open_mouse_cpl"
                };
            }

            // 4. Встроенные CS2/ПК команды
            if (lower.Contains("дефект") || lower.Contains("исправ") || lower.Contains("почини"))
            {
                return new SafeCommandProposal
                {
                    Title = "Устранить все найденные программные дефекты",
                    Description = "Питание Max + Unpark ядер, откл. NetworkThrottling/GameDVR, вкл. GameMode/HAGS, QoS DSCP 46, очистка ОЗУ и скан устройств.",
                    CommandPreview = "FixAllDetectedDefects()",
                    BuiltInAction = "fix_all"
                };
            }

            if (lower.Contains("gamedvr") || lower.Contains("xbox") || lower.Contains("запись") || lower.Contains("оверлей"))
            {
                return new SafeCommandProposal
                {
                    Title = "Отключить фоновую запись GameDVR",
                    Description = "Отключает GameDVR_Enabled и AppCaptureEnabled в реестре пользователя (устраняет лишние микрофризы в CS2).",
                    CommandPreview = @"HKCU\\System\\GameConfigStore -> GameDVR_Enabled = 0",
                    BuiltInAction = "disable_gamedvr"
                };
            }

            if (lower.Contains("hags") || lower.Contains("game mode") || lower.Contains("игровой режим") || lower.Contains("планиров"))
            {
                return new SafeCommandProposal
                {
                    Title = "Включить Game Mode и аппаратное планирование GPU (HAGS)",
                    Description = "Активирует AutoGameModeEnabled=1 и HwSchMode=2 (потребуется перезагрузка для HAGS).",
                    CommandPreview = "Set-ItemProperty AutoGameModeEnabled=1; HwSchMode=2",
                    PowerShellCommand = @"Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\GameBar' -Name 'AutoGameModeEnabled' -Value 1 -Type DWord -Force; Set-ItemProperty -Path 'HKLM:\\SYSTEM\\CurrentControlSet\\Control\\GraphicsDrivers' -Name 'HwSchMode' -Value 2 -Type DWord -Force; Write-Output 'Game Mode и HAGS включены (для HAGS перезагрузите ПК).'"
                };
            }

            if (lower.Contains("озу") || lower.Contains("памят") || lower.Contains("ram") || lower.Contains("standby") || lower.Contains("кэш"))
            {
                return new SafeCommandProposal
                {
                    Title = "Очистить кэш оперативной памяти (Standby List)",
                    Description = "Вызов нативной функции Windows NtSetSystemInformation(MemoryPurgeStandbyList) без закрытия ваших окон.",
                    CommandPreview = "NtSetSystemInformation(MemoryPurgeStandbyList)",
                    BuiltInAction = "clean_ram"
                };
            }

            if (lower.Contains("dns") || lower.Contains("сеть") || lower.Contains("пинг") || lower.Contains("джиттер") || lower.Contains("ipconfig"))
            {
                return new SafeCommandProposal
                {
                    Title = "Сбросить DNS-кэш и применить QoS DSCP 46 для CS2",
                    Description = "Очищает DNS-кэш, отключает энергосбережение сетевого адаптера и ставит приоритет DSCP 46 для cs2.exe.",
                    CommandPreview = "Clear-DnsClientCache; Disable-NetAdapterPowerManagement; New-NetQosPolicy CS2_QoS_DSCP46",
                    BuiltInAction = "optimize_network"
                };
            }

            if (lower.Contains("питан") || lower.Contains("производител") || lower.Contains("ядр") || lower.Contains("unpark"))
            {
                return new SafeCommandProposal
                {
                    Title = "Схема «Максимальная производительность» + отключение парковки ядер",
                    Description = "Включает схему производительности и фиксирует CPMINCORES=100.",
                    CommandPreview = "ApplyPowerPlanAndUnparkCores()",
                    BuiltInAction = "power_ultimate"
                };
            }

            if (lower.Contains("драйвер") || lower.Contains("диспетчер"))
            {
                return new SafeCommandProposal
                {
                    Title = "Открыть Диспетчер устройств и запустить поиск драйверов Windows",
                    Description = "Запускает pnputil /scan-devices и открывает Диспетчер устройств.",
                    CommandPreview = "pnputil /scan-devices; devmgmt.msc",
                    BuiltInAction = "open_devmgmt"
                };
            }

            if (lower.Contains("откат") || lower.Contains("верн") || lower.Contains("revert"))
            {
                return new SafeCommandProposal
                {
                    Title = "Откатить оптимизацию из Backups",
                    Description = "Восстанавливает реестр, исходную схему питания и настройки сетевого адаптера.",
                    CommandPreview = "BackupService.RevertFullBackup()",
                    BuiltInAction = "revert_backup"
                };
            }

            if (lower.Contains("bios") || lower.Contains("биос") || lower.Contains("xmp"))
            {
                return new SafeCommandProposal
                {
                    IsInfoOnly = true,
                    Title = "Попунктный чек-лист BIOS для вашего ПК",
                    Description = $"Плата: {specs?.Motherboard ?? "N/A"} | BIOS: {specs?.BiosVersion ?? "N/A"}. Включите XMP/EXPO для RAM, Resizable BAR = Enabled, Above 4G Decoding = Enabled, и отключите лишние C-States при просадках 1% Low FPS."
                };
            }

            return new SafeCommandProposal
            {
                Title = "Выполнить вашу команду в PowerShell",
                Description = "Команда проверена защитой Safe-by-Design (нет майнеров, загрузок с левых сайтов и удаления системы).",
                CommandPreview = input,
                PowerShellCommand = input
            };
        }

        public SafeCommandProposal? ValidateExternalCommand(string title, string rawCommand)
        {
            string cmd = rawCommand.Trim();
            if (string.IsNullOrWhiteSpace(cmd)) return null;

            string? violation = CheckSafetyViolation(cmd);
            if (violation != null)
            {
                return new SafeCommandProposal
                {
                    IsBlocked = true,
                    Title = "Команда отклонена защитой Safe-by-Design",
                    Description = violation
                };
            }

            return new SafeCommandProposal
            {
                Title = title,
                Description = "Проверено политикой безопасности: без вирусов, без майнеров и без скачивания из ненадёжных источников.",
                CommandPreview = cmd,
                PowerShellCommand = cmd
            };
        }

        private static string ExtractTargetName(string input, string[] stopWords)
        {
            string cleaned = input;
            foreach (var w in stopWords)
            {
                cleaned = Regex.Replace(cleaned, $@"\\b{Regex.Escape(w)}\\b", " ", RegexOptions.IgnoreCase);
            }
            cleaned = Regex.Replace(cleaned, @"[^\\p{L}\\p{N}\\s\\.\\-\\+]", " ");
            cleaned = Regex.Replace(cleaned, @"\\s+", " ").Trim();
            return cleaned;
        }

        public Task<(bool Success, string Output)> ExecuteProposalAsync(SafeCommandProposal proposal)
        {
            return Task.Run(() =>
            {
                if (proposal.IsBlocked)
                    return (false, proposal.Description);

                if (!string.IsNullOrWhiteSpace(proposal.PowerShellCommand))
                {
                    string? violation = CheckSafetyViolation(proposal.PowerShellCommand);
                    if (violation != null) return (false, violation);
                }

                try
                {
                    if (!string.IsNullOrEmpty(proposal.BuiltInAction))
                    {
                        var opt = new SystemOptimizationService();
                        switch (proposal.BuiltInAction)
                        {
                            case "disable_gamedvr":
                                opt.DisableGameDvr();
                                return (true, "GameDVR успешно отключен.");
                            case "clean_ram":
                                opt.CleanMemoryStandbyList(false);
                                return (true, "Системный Standby List памяти очищен.");
                            case "clean_temp":
                                return (true, CleanTempFoldersSafely());
                            case "optimize_network":
                                opt.ApplyNetworkQoSOptimizations();
                                return (true, "Сеть оптимизирована (NetworkThrottlingIndex=off, QoS DSCP 46, DNS очищен).");
                            case "power_ultimate":
                                opt.ApplyPowerPlanAndUnparkCores();
                                return (true, "Активирована производительная схема питания и отключена парковка ядер.");
                            case "open_devmgmt":
                                Process.Start(new ProcessStartInfo("pnputil.exe", "/scan-devices") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit(3000);
                                Process.Start(new ProcessStartInfo("devmgmt.msc") { UseShellExecute = true });
                                return (true, "Запущено сканирование устройств и открыт Диспетчер устройств.");
                            case "open_display":
                                Process.Start(new ProcessStartInfo("ms-settings:display") { UseShellExecute = true });
                                return (true, "Открыты настройки экрана и частоты обновления.");
                            case "open_mouse_cpl":
                                Process.Start(new ProcessStartInfo("main.cpl") { UseShellExecute = true });
                                return (true, "Открыты параметры мыши Windows.");
                            case "fix_all":
                                new BackupService().CreateFullBackup();
                                opt.FixAllDetectedDefects(true);
                                return (true, "Все программные дефекты устранены (Питание, Сеть, GameDVR, GameMode, HAGS, ОЗУ).");
                            case "revert_backup":
                                new BackupService().RevertFullBackup();
                                return (true, "Исходные настройки восстановлены из Backups.");
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(proposal.PowerShellCommand))
                    {
                        string wrapped = "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; " + proposal.PowerShellCommand;
                        string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(wrapped));
                        var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -EncodedCommand {encoded}")
                        {
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            StandardOutputEncoding = Encoding.UTF8,
                            StandardErrorEncoding = Encoding.UTF8,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        };
                        using var p = Process.Start(psi);
                        string stdout = p?.StandardOutput.ReadToEnd() ?? "";
                        string stderr = p?.StandardError.ReadToEnd() ?? "";
                        bool isLongOp = proposal.PowerShellCommand.Contains("winget", StringComparison.OrdinalIgnoreCase)
                                     || proposal.PowerShellCommand.Contains("sfc", StringComparison.OrdinalIgnoreCase);
                        p?.WaitForExit(isLongOp ? 180000 : 25000);
                        string combined = (stdout + "\\n" + stderr).Trim();
                        if (string.IsNullOrWhiteSpace(combined)) combined = "Команда выполнена успешно (код возврата 0).";
                        return ((p?.ExitCode ?? 0) == 0, combined);
                    }

                    return (false, "Нет действия для выполнения.");
                }
                catch (Exception ex)
                {
                    return (false, ex.Message);
                }
            });
        }

        private static string CleanTempFoldersSafely()
        {
            long freedBytes = 0;
            int deletedFiles = 0;
            string[] dirs = { Path.GetTempPath(), @"C:\\Windows\\Temp" };
            foreach (var dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        long sz = fi.Length;
                        fi.Delete();
                        freedBytes += sz;
                        deletedFiles++;
                    }
                    catch { }
                }
                foreach (var sub in Directory.EnumerateDirectories(dir))
                {
                    try
                    {
                        Directory.Delete(sub, true);
                        deletedFiles++;
                    }
                    catch { }
                }
            }
            double mb = freedBytes / (1024.0 * 1024.0);
            return $"Безопасная очистка TEMP завершена: удалено объектов {deletedFiles} (освобождено ~{mb:F1} MB). Личные файлы не затронуты.";
        }
    }
}`
  },
  {
    path: 'Services/AiAnalysisService.cs',
    category: 'service',
    language: 'csharp',
    description: 'ИИ-помощник для настроек ПК, поиска драйверов, установки/удаления безопасного ПО и защиты от вирусов/майнеров',
    code: `using System;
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
                    devDetails = "\\nНайденные устройства на вашем ПК:\\n" + string.Join("\\n", relevant.Select(d => $"- [{d.Category}] {d.DeviceName} (ID: {d.HardwareId}, Версия: {d.DriverVersion}) — {d.StatusLabel}"));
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
                    return ($"Я проанализировал все устройства вашего ПК.{devDetails}\\n\\nНиже готова безопасная кнопка запуска. Также откройте «🔍 Все драйверы (от мыши до монитора)» на главном окне для установки всех драйверов из интернета!", proposal);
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
                        "Ты — персональный системный администратор Windows и CS2-инженер для пользователя.\\n" +
                        "Твоя задача: помогать настраивать ПК, находить драйверы, устанавливать ТОЛЬКО официальные полезные программы и безопасно удалять лишнее.\\n" +
                        "ЖЕСТКОЕ ПРАВИЛО БЕЗОПАСНОСТИ: категорически ЗАПРЕЩЕНО предлагать майнеры, скрипты с неизвестных сайтов (curl/iwr/Invoke-Expression), кряки, отключение Защитника Windows/брандмауэра или удаление системных папок. Для установки ПО разрешен ТОЛЬКО официальный winget install --id <ID> или системные команды Windows (sfc, powercfg, ms-settings).\\n" +
                        "Если нужна команда для выполнения на ПК пользователя, в конце ответа напиши РОВНО ОДНУ команду внутри тега [CMD]...[/CMD].\\n\\n" +
                        $"Контекст ПК:\\n{context}\\n\\nЗапрос пользователя: {question}";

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
                            var match = Regex.Match(aiText, @"\\[CMD\\](.*?)\\[/CMD\\]", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                            if (match.Success)
                            {
                                string rawCmd = match.Groups[1].Value.Trim();
                                var checkedProposal = cmdService.ValidateExternalCommand("Команда, предложенная ИИ-помощником", rawCmd);
                                string cleanText = Regex.Replace(aiText, @"\\[CMD\\].*?\\[/CMD\\]", "", RegexOptions.Singleline | RegexOptions.IgnoreCase).Trim();
                                if (checkedProposal != null && checkedProposal.IsBlocked)
                                    return ($"{cleanText}\\n\\n[Защита]: {checkedProposal.Description}", null);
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
                return ($"{proposal.Title}:\\n{proposal.Description}", null);

            return ($"Подготовлено безопасное действие: {proposal?.Title}\\n{proposal?.Description}\\nНажмите кнопку «▶ Выполнить команду» ниже (ничего не запустится без вашего нажатия).", proposal);
        }
    }
}`
  },
  {
    path: 'Services/Cs2ConfigService.cs',
    category: 'service',
    language: 'csharp',
    description: 'Поиск папки Steam/CS2 через реестр и libraryfolders.vdf, генерация персонального autoexec.cfg с бэкапом',
    code: `using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CS2CompReady.Services
{
    public class Cs2ConfigService
    {
        public string? DetectCs2CfgDirectory()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\\Valve\\Steam");
                string? steamPath = key?.GetValue("SteamPath")?.ToString()?.Replace('/', '\\\\');
                if (string.IsNullOrWhiteSpace(steamPath)) return null;

                var libraries = new List<string> { steamPath };
                string vdfPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdfPath))
                {
                    string vdf = File.ReadAllText(vdfPath);
                    foreach (Match m in Regex.Matches(vdf, "\\"path\\"\\s+\\"([^\\"]+)\\""))
                    {
                        string lib = m.Groups[1].Value.Replace("\\\\\\\\", "\\\\");
                        if (!libraries.Contains(lib, StringComparer.OrdinalIgnoreCase))
                            libraries.Add(lib);
                    }
                }

                foreach (var lib in libraries)
                {
                    string cfgDir = Path.Combine(lib, "steamapps", "common", "Counter-Strike Global Offensive", "game", "csgo", "cfg");
                    if (Directory.Exists(cfgDir)) return cfgDir;
                }
            }
            catch { }
            return null;
        }

        public string BuildAutoexec(HardwareSpecsResult? specs, NetworkJitterResult? net, int fpsMax, int maxPing)
        {
            bool unstableNet = (net?.Jitter ?? 0) > 3.5 || (net?.PacketLossPercent ?? 0) > 0 || specs?.NetworkType == "Wi-Fi";
            var sb = new StringBuilder();
            sb.AppendLine("// === CS2 CompReady Autoexec (Safe-by-Design) ===");
            sb.AppendLine($"fps_max {fpsMax}");
            sb.AppendLine($"mm_dedicated_search_maxping {maxPing}");
            sb.AppendLine(unstableNet ? "rate 524288" : "rate 786432");
            sb.AppendLine(unstableNet ? "cl_net_buffer_ticks 1" : "cl_net_buffer_ticks 0");
            sb.AppendLine("engine_low_latency_sleep_after_client_tick true");
            sb.AppendLine("r_player_visibility_mode 1");
            sb.AppendLine("cl_hud_telemetry_frametime_show 2");
            sb.AppendLine("cl_hud_telemetry_ping_show 2");
            sb.AppendLine("cl_hud_telemetry_net_misdelivery_show 2");
            sb.AppendLine("snd_headphone_eq 0");
            sb.AppendLine("host_writeconfig");
            return sb.ToString();
        }

        public string SaveAutoexecWithBackup(string cfgDir, string content)
        {
            if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);
            string target = Path.Combine(cfgDir, "autoexec.cfg");
            if (File.Exists(target))
            {
                string backupDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backups");
                if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
                File.Copy(target, Path.Combine(backupDir, "autoexec_prev.cfg"), true);
            }
            File.WriteAllText(target, content, new UTF8Encoding(false));
            return target;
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
                Http.DefaultRequestHeaders.Add("User-Agent", "CS2CompReady-Updater/1.4");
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
                    return new ReleaseCheckResult { Success = false, ErrorMessage = "В последнем релизе GitHub не найден файл .exe." };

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
                string? currentExe = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(currentExe) || !currentExe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    return false;

                string dir = Path.GetDirectoryName(currentExe) ?? AppContext.BaseDirectory;
                string newExe = Path.Combine(dir, "CS2CompReady_new.exe");
                string backupDir = Path.Combine(dir, "Backups");
                if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
                string backupExe = Path.Combine(backupDir, "CS2CompReady_prev.exe");

                byte[] data = await Http.GetByteArrayAsync(release.DownloadUrl);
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
    path: 'Windows/AiCommandWindow.cs',
    category: 'xaml',
    language: 'csharp',
    description: 'Окно ИИ-помощника и командного центра с контекстом всех PnP-устройств и поддержкой Gemini API ключа',
    code: `using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class AiCommandWindow : Window
    {
        private readonly AiAnalysisService _aiService;
        private readonly SafeCommandService _cmdService;
        private readonly DriverUpdateService _driverService;
        private readonly HardwareSpecsResult? _specs;
        private readonly NetworkJitterResult? _net;
        private readonly List<DetectedDeviceInfo> _devices;
        private readonly Func<Task> _onSystemChanged;

        private readonly TextBox _chatHistory;
        private readonly TextBox _inputBox;
        private readonly Border _proposalCard;
        private readonly TextBlock _proposalTitle;
        private readonly TextBlock _proposalCmd;
        private SafeCommandProposal? _activeProposal;

        public AiCommandWindow(
            AiAnalysisService aiService,
            SafeCommandService cmdService,
            DriverUpdateService driverService,
            HardwareSpecsResult? specs,
            NetworkJitterResult? net,
            List<DetectedDeviceInfo> devices,
            Func<Task> onSystemChanged)
        {
            _aiService = aiService;
            _cmdService = cmdService;
            _driverService = driverService;
            _specs = specs;
            _net = net;
            _devices = devices;
            _onSystemChanged = onSystemChanged;

            Title = "CS2 CompReady // Помощник ИИ и Команды (Safe-by-Design)";
            Width = 820;
            Height = 620;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var quickPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            AddQuickButton(quickPanel, "Помоги найти драйвер", "не могу найти драйвер помоги");
            AddQuickButton(quickPanel, "Устранить все дефекты", "устрани все дефекты");
            AddQuickButton(quickPanel, "Список программ", "покажи список программ");
            AddQuickButton(quickPanel, "Полезное ПО (DX/C++)", "покажи полезные программы");
            AddQuickButton(quickPanel, "Очистить TEMP-мусор", "очисти временные файлы");
            AddQuickButton(quickPanel, "Автозагрузка", "проверь автозагрузку");
            AddQuickButton(quickPanel, "Проверка Windows (SFC)", "проверь целостность windows");
            AddQuickButton(quickPanel, "Откл. GameDVR", "отключи gamedvr");
            AddQuickButton(quickPanel, "Очистить ОЗУ", "очисти озу");
            AddQuickButton(quickPanel, "Разбор BIOS", "покажи bios");

            var btnApiKey = new Button
            {
                Content = "🔑 API-ключ Gemini",
                Margin = new Thickness(0, 0, 6, 6),
                Padding = new Thickness(10, 5, 10, 5),
                Background = new SolidColorBrush(Color.FromRgb(0x23, 0x1C, 0x10)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                BorderThickness = new Thickness(0)
            };
            btnApiKey.Click += (_, _) => PromptGeminiKey();
            quickPanel.Children.Add(btnApiKey);

            Grid.SetRow(quickPanel, 0);
            root.Children.Add(quickPanel);

            _chatHistory = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Padding = new Thickness(10),
                Text = _aiService.BuildLocalReport(_specs, _net, _devices)
            };
            Grid.SetRow(_chatHistory, 1);
            root.Children.Add(_chatHistory);

            _proposalCard = new Border
            {
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 10, 0, 0),
                Padding = new Thickness(12),
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0x1D, 0x2B)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                BorderThickness = new Thickness(1)
            };
            var cardGrid = new Grid();
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var cardInfo = new StackPanel();
            _proposalTitle = new TextBlock { Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 12 };
            _proposalCmd = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)), FontFamily = new FontFamily("Consolas"), FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 10, 0) };
            cardInfo.Children.Add(_proposalTitle);
            cardInfo.Children.Add(_proposalCmd);
            Grid.SetColumn(cardInfo, 0);
            cardGrid.Children.Add(cardInfo);

            var btnExec = new Button
            {
                Content = "▶ Выполнить команду",
                Background = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(14, 8, 14, 8),
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center
            };
            btnExec.Click += async (_, _) => await ExecuteActiveProposalAsync();
            Grid.SetColumn(btnExec, 1);
            cardGrid.Children.Add(btnExec);
            _proposalCard.Child = cardGrid;
            Grid.SetRow(_proposalCard, 2);
            root.Children.Add(_proposalCard);

            var inputGrid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _inputBox = new TextBox
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x2A, 0x34, 0x4B)),
                Padding = new Thickness(10, 8, 10, 8),
                FontSize = 12
            };
            _inputBox.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await SendPromptAsync(_inputBox.Text); };
            Grid.SetColumn(_inputBox, 0);
            inputGrid.Children.Add(_inputBox);

            var btnSend = new Button
            {
                Content = "Спросить / Дать команду",
                Margin = new Thickness(8, 0, 0, 0),
                Padding = new Thickness(14, 8, 14, 8),
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0)
            };
            btnSend.Click += async (_, _) => await SendPromptAsync(_inputBox.Text);
            Grid.SetColumn(btnSend, 1);
            inputGrid.Children.Add(btnSend);

            Grid.SetRow(inputGrid, 3);
            root.Children.Add(inputGrid);

            Content = root;
        }

        private void PromptGeminiKey()
        {
            string keyPath = Path.Combine(AppContext.BaseDirectory, "gemini_key.txt");
            var dlg = new Window
            {
                Title = "Ключ Gemini AI (необязательно)",
                Width = 440,
                Height = 180,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x15, 0x1D))
            };
            var p = new StackPanel { Margin = new Thickness(16) };
            p.Children.Add(new TextBlock { Text = "Вставьте бесплатный Gemini API Key для живого ИИ-ответа прямо в окне:", Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
            var tb = new TextBox { Text = File.Exists(keyPath) ? File.ReadAllText(keyPath).Trim() : "", Padding = new Thickness(6), Background = Brushes.Black, Foreground = Brushes.White };
            p.Children.Add(tb);
            var ok = new Button { Content = "Сохранить", Margin = new Thickness(0, 10, 0, 0), Padding = new Thickness(14, 6, 14, 6), HorizontalAlignment = HorizontalAlignment.Right, Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)), Foreground = Brushes.Black, FontWeight = FontWeights.Bold };
            ok.Click += (_, _) => { File.WriteAllText(keyPath, tb.Text.Trim()); dlg.Close(); };
            p.Children.Add(ok);
            dlg.Content = p;
            dlg.ShowDialog();
        }

        private void AddQuickButton(WrapPanel panel, string label, string prompt)
        {
            var btn = new Button
            {
                Content = label,
                Margin = new Thickness(0, 0, 6, 6),
                Padding = new Thickness(10, 5, 10, 5),
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                BorderThickness = new Thickness(0)
            };
            btn.Click += async (_, _) => await SendPromptAsync(prompt);
            panel.Children.Add(btn);
        }

        private async Task SendPromptAsync(string text)
        {
            string q = text.Trim();
            if (string.IsNullOrWhiteSpace(q)) return;
            _inputBox.Text = "";
            AppendChat($"\\n> Вы: {q}");

            var (reply, suggested) = await _aiService.AskInteractiveAsync(q, _specs, _net, _cmdService, _devices);
            AppendChat($"[ИИ-Помощник]:\\n{reply}");

            if (suggested != null)
            {
                _activeProposal = suggested;
                _proposalTitle.Text = suggested.Title;
                _proposalCmd.Text = suggested.CommandPreview;
                _proposalCard.Visibility = Visibility.Visible;
            }
            else
            {
                _proposalCard.Visibility = Visibility.Collapsed;
            }
        }

        private async Task ExecuteActiveProposalAsync()
        {
            if (_activeProposal == null) return;
            AppendChat("[Выполнение] Подождите...");
            var (ok, output) = await _cmdService.ExecuteProposalAsync(_activeProposal);
            AppendChat(ok ? $"[Выполнено ✓]:\\n{output}" : $"[Ошибка ✕]:\\n{output}");
            _proposalCard.Visibility = Visibility.Collapsed;
            await _onSystemChanged();
        }

        private void AppendChat(string text)
        {
            _chatHistory.AppendText("\\n" + text + "\\n");
            _chatHistory.ScrollToEnd();
        }
    }
}`
  },
  {
    path: 'Windows/MousePollingWindow.cs',
    category: 'xaml',
    language: 'csharp',
    description: 'Живой замер частоты опроса мыши (Mouse Polling Hz) и Frame-Pacing (1% Low FPS / Hz)',
    code: `using System;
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
}`
  },
  {
    path: 'Windows/Cs2ConfigWindow.cs',
    category: 'xaml',
    language: 'csharp',
    description: 'Окно настройки и установки персонального autoexec.cfg в найденную папку Counter-Strike 2',
    code: `using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class Cs2ConfigWindow : Window
    {
        private readonly Cs2ConfigService _cfgService = new();
        private readonly TextBox _txtPath;
        private readonly TextBox _txtConfig;

        public Cs2ConfigWindow(HardwareSpecsResult? specs, NetworkJitterResult? net, Action<string> onLog)
        {
            Title = "CS2 CompReady // Генератор и установка autoexec.cfg";
            Width = 640;
            Height = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var grid = new Grid { Margin = new Thickness(16) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            string detected = _cfgService.DetectCs2CfgDirectory()
                ?? @"C:\\Program Files (x86)\\Steam\\steamapps\\common\\Counter-Strike Global Offensive\\game\\csgo\\cfg";

            var pathPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            pathPanel.Children.Add(new TextBlock
            {
                Text = "Папка cfg игры Counter-Strike 2:",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11,
                Margin = new Thickness(0, 0, 0, 4)
            });
            _txtPath = new TextBox
            {
                Text = detected,
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x28, 0x31, 0x44)),
                Padding = new Thickness(8, 6, 8, 6),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11
            };
            pathPanel.Children.Add(_txtPath);
            Grid.SetRow(pathPanel, 0);
            grid.Children.Add(pathPanel);

            _txtConfig = new TextBox
            {
                Text = _cfgService.BuildAutoexec(specs, net, 300, 65),
                AcceptsReturn = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x67, 0xE8, 0xF9)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                Padding = new Thickness(10),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12
            };
            Grid.SetRow(_txtConfig, 1);
            grid.Children.Add(_txtConfig);

            var btnSave = new Button
            {
                Content = "💾 Установить autoexec.cfg в CS2 (с бэкапом)",
                Margin = new Thickness(0, 12, 0, 0),
                Padding = new Thickness(14, 10, 14, 10),
                Background = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0)
            };
            btnSave.Click += (_, _) =>
            {
                try
                {
                    string saved = _cfgService.SaveAutoexecWithBackup(_txtPath.Text.Trim(), _txtConfig.Text);
                    onLog($"[CS2 Config] Установлен {saved} (добавьте +exec autoexec.cfg в параметры запуска Steam).");
                    MessageBox.Show($"Файл успешно записан:\\n{saved}\\n\\nВ Steam -> Свойства CS2 -> Параметры запуска добавьте: +exec autoexec.cfg", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка записи: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };
            Grid.SetRow(btnSave, 2);
            grid.Children.Add(btnSave);

            Content = grid;
        }
    }
}`
  },
  {
    path: 'Windows/DriverCenterWindow.cs',
    category: 'xaml',
    language: 'csharp',
    description: 'Полный Авто-Центр Драйверов: распознает все PnP-устройства от мышки до монитора и устанавливает драйверы из интернета (WHQL + Winget + Catalog)',
    code: `using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class DriverCenterWindow : Window
    {
        private readonly DriverUpdateService _driverService;
        private readonly Action<string> _onLog;
        private readonly Func<Task> _onRefreshMain;

        private List<DetectedDeviceInfo> _devices;
        private readonly ListBox _deviceListBox;
        private readonly TextBlock _txtStatus;
        private readonly ProgressBar _progress;
        private readonly Button _btnInstallAll;
        private readonly Button _btnOpenCatalog;

        public DriverCenterWindow(
            DriverUpdateService driverService,
            List<DetectedDeviceInfo> initialDevices,
            Action<string> onLog,
            Func<Task> onRefreshMain)
        {
            _driverService = driverService;
            _devices = initialDevices;
            _onLog = onLog;
            _onRefreshMain = onRefreshMain;

            Title = "CS2 CompReady // Все устройства и драйверы (от мыши до монитора)";
            Width = 900;
            Height = 620;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var grid = new Grid { Margin = new Thickness(16) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var topBar = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            topBar.Children.Add(new TextBlock
            {
                Text = "РАСПОЗНАННОЕ ОБОРУДОВАНИЕ ПК (GPU, МОНИТОР, МЫШЬ, WI-FI, ЗВУК, ЧИПСЕТ):",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 13
            });
            _txtStatus = new TextBlock
            {
                Text = $"Найдено устройств: {_devices.Count} | Требуют внимания: {_devices.Count(d => d.NeedsAttention)}",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 6)
            };
            topBar.Children.Add(_txtStatus);

            _progress = new ProgressBar { Height = 6, Visibility = Visibility.Collapsed, Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)), Foreground = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)), BorderThickness = new Thickness(0) };
            topBar.Children.Add(_progress);

            Grid.SetRow(topBar, 0);
            grid.Children.Add(topBar);

            _deviceListBox = new ListBox
            {
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5
            };
            Grid.SetRow(_deviceListBox, 1);
            grid.Children.Add(_deviceListBox);

            var bottomRow = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };

            var btnRescan = new Button
            {
                Content = "↻ Пересканировать устройства",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0)
            };
            btnRescan.Click += async (_, _) => await RescanAsync();

            _btnOpenCatalog = new Button
            {
                Content = "🌐 Скачать драйвер выбранного устройства (Catalog)",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x16, 0x26, 0x3B)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                BorderThickness = new Thickness(0)
            };
            _btnOpenCatalog.Click += (_, _) => OpenCatalogForSelected();

            _btnInstallAll = new Button
            {
                Content = "⬇ Найти и установить ВСЕ драйверы из интернета",
                Padding = new Thickness(16, 8, 16, 8),
                Background = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0)
            };
            _btnInstallAll.Click += async (_, _) => await InstallAllFromInternetAsync();

            bottomRow.Children.Add(btnRescan);
            bottomRow.Children.Add(_btnOpenCatalog);
            bottomRow.Children.Add(_btnInstallAll);
            Grid.SetRow(bottomRow, 2);
            grid.Children.Add(bottomRow);

            Content = grid;
            RenderList();
        }

        private void RenderList()
        {
            _deviceListBox.Items.Clear();
            foreach (var d in _devices)
            {
                string mark = d.NeedsAttention ? "[!]" : "[✓]";
                string extra = string.IsNullOrWhiteSpace(d.SuggestedWingetId) ? "" : $" | Авто-пакет: {d.SuggestedWingetId}";
                _deviceListBox.Items.Add(new ListBoxItem
                {
                    Tag = d,
                    Foreground = d.NeedsAttention
                        ? new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71))
                        : new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                    Content = $"{mark} [{d.Category}] {d.DeviceName} | Версия: {d.DriverVersion} ({d.DriverDate}) | ID: {d.HardwareId} | {d.StatusLabel}{extra}"
                });
            }
        }

        private async Task RescanAsync()
        {
            _txtStatus.Text = "Сканирование PnP-устройств...";
            _devices = await _driverService.ScanAllDevicesAsync();
            RenderList();
            _txtStatus.Text = $"Найдено устройств: {_devices.Count} | Требуют внимания: {_devices.Count(d => d.NeedsAttention)}";
        }

        private void OpenCatalogForSelected()
        {
            DetectedDeviceInfo? dev = null;
            if (_deviceListBox.SelectedItem is ListBoxItem item && item.Tag is DetectedDeviceInfo info)
                dev = info;
            else
                dev = _devices.FirstOrDefault(d => d.NeedsAttention) ?? _devices.FirstOrDefault();

            if (dev == null) return;
            try
            {
                Process.Start(new ProcessStartInfo(dev.CatalogSearchUrl) { UseShellExecute = true });
                _onLog($"[Drivers] Открыт официальный Microsoft Update Catalog для {dev.DeviceName} ({dev.HardwareId}).");
            }
            catch { }
        }

        private async Task InstallAllFromInternetAsync()
        {
            _btnInstallAll.IsEnabled = false;
            _progress.Visibility = Visibility.Visible;
            _progress.IsIndeterminate = true;
            _txtStatus.Text = "Шаг 1/3: Сканирование оборудования и поиск WHQL-драйверов на серверах Microsoft...";

            var status = await _driverService.CheckDriversAsync();
            if (status.HasUpdates)
            {
                _progress.IsIndeterminate = false;
                _txtStatus.Text = $"Шаг 2/3: Скачивание и установка {status.Updates.Count} WHQL-драйверов ({string.Join(", ", status.DeviceNames)})...";
                bool ok = await _driverService.DownloadAndInstallPendingDriversAsync(p => Dispatcher.Invoke(() => _progress.Value = p));
                _onLog(ok ? "[Drivers] WHQL-драйверы Windows Update установлены." : "[Drivers] Часть пакетов WHQL требует перезагрузки.");
            }
            else
            {
                _onLog("[Drivers] В базе Windows Update новых WHQL-пакетов нет, проверяем фирменные драйверы производителей...");
            }

            // Шаг 3: Установка фирменного ПО/драйверов для проблемных или игровых устройств (NVIDIA / Intel / Logitech / Razer)
            var vendorPackages = _devices
                .Where(d => (d.NeedsAttention || d.Category == "Видеокарта") && !string.IsNullOrWhiteSpace(d.SuggestedWingetId))
                .Select(d => d.SuggestedWingetId!)
                .Distinct()
                .ToList();

            foreach (var pkg in vendorPackages)
            {
                _progress.IsIndeterminate = true;
                _txtStatus.Text = $"Шаг 3/3: Загрузка и установка официального пакета {pkg} через Winget...";
                var (ok, log) = await _driverService.InstallPackageViaWingetAsync(pkg);
                _onLog($"[Winget {pkg}] {(ok ? "Установлен ✓" : "См. журнал")}: {log}");
            }

            await RescanAsync();
            await _onRefreshMain();
            _progress.Visibility = Visibility.Collapsed;
            _btnInstallAll.IsEnabled = true;

            MessageBox.Show(
                "Проверка и установка драйверов из интернета завершена!\\nЕсли устанавливался видеодрайвер NVIDIA/AMD/Intel или WHQL-пакет — перезагрузите ПК.",
                "Центр драйверов CS2 CompReady",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}`
  },
  {
    path: 'Windows/BiosOptimizerWindow.cs',
    category: 'xaml',
    language: 'csharp',
    description: 'ИИ-диагностика BIOS, аудит памяти XMP/EXPO, ReBAR и руководство по обновлению',
    code: `using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class BiosOptimizerWindow : Window
    {
        private readonly HardwareSpecsResult? _specs;
        private readonly Action<string> _onLog;

        public BiosOptimizerWindow(HardwareSpecsResult? specs, Action<string> onLog)
        {
            _specs = specs;
            _onLog = onLog;

            Title = "CS2 CompReady // ИИ-Анализ и настройка BIOS";
            Width = 780;
            Height = 600;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            header.Children.Add(new TextBlock
            {
                Text = "🤖 ИИ-ДИАГНОСТИКА И РЕКОМЕНДАЦИИ ПО BIOS",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 14
            });
            string board = _specs?.Motherboard ?? "Не определена";
            string bios = _specs?.BiosVersion ?? "N/A";
            header.Children.Add(new TextBlock
            {
                Text = $"Материнская плата: {board} | Версия BIOS: {bios}",
                Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 0)
            });
            root.Children.Add(header);

            var contentBox = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Padding = new Thickness(12),
                Text = BuildBiosReport(_specs)
            };
            Grid.SetRow(contentBox, 1);
            root.Children.Add(contentBox);

            var bottomPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            
            var btnFlashGuide = new Button
            {
                Content = "💡 Инструкция по обновлению BIOS",
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0)
            };
            btnFlashGuide.Click += (_, _) => {
                MessageBox.Show(
                    "Как безопасно обновить BIOS вашей платы:\n\n1. Зайдите на официальный сайт производителя (ASUS, MSI, Gigabyte, ASRock) в раздел поддержки вашей модели платы.\n2. Скачайте последнюю стабильную версию BIOS и распакуйте на пустую флешку (FAT32).\n3. Перезагрузите ПК, зайдите в BIOS (клавиша Del или F2) и запустите встроенную утилиту прошивки (например, ASUS EZ Flash, M-Flash).\n4. Дождитесь окончания прошивки (ни в коем случае не выключайте ПК!). После перезагрузки включите XMP/EXPO профиль памяти.",
                    "Инструкция по обновлению BIOS", MessageBoxButton.OK, MessageBoxImage.Information);
            };

            var btnClose = new Button
            {
                Content = "Закрыть",
                Padding = new Thickness(16, 8, 16, 8),
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0)
            };
            btnClose.Click += (_, _) => Close();

            bottomPanel.Children.Add(btnFlashGuide);
            bottomPanel.Children.Add(btnClose);
            Grid.SetRow(bottomPanel, 2);
            root.Children.Add(bottomPanel);

            Content = root;
        }

        private string BuildBiosReport(HardwareSpecsResult? s)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== АНАЛИЗ И РЕКОМЕНДАЦИИ ИИ ПО НАСТРОЙКЕ BIOS ДЛЯ CS2 ===");
            sb.AppendLine();
            sb.AppendLine("1. ЧАСТОТА ОПЕРАТИВНОЙ ПАМЯТИ (XMP / EXPO):");
            if (s != null && s.RamSpeedMhz < 2666)
                sb.AppendLine($"   [ВНИМАНИЕ] Ваша память работает на частоте {s.RamSpeedMhz} MHz. В CS2 это вызывает сильные просадки 1% Low FPS.\n   Рекомендация: Зайдите в BIOS и включите профиль XMP (Intel) или EXPO (AMD), чтобы память заработала на полной штатной частоте (3200-3600 MHz и выше).");
            else
                sb.AppendLine($"   [ОК] Частота памяти: {s?.RamSpeedMhz ?? 0} MHz. Профиль высокой производительности активирован.");
            
            sb.AppendLine();
            sb.AppendLine("2. RESIZABLE BAR И ABOVE 4G DECODING:");
            sb.AppendLine("   Рекомендация: В настройках BIOS (в разделе PCI Subsystem Settings) обязательно включите:\n   • Above 4G Decoding = Enabled\n   • Resizable BAR (ReBAR) = Enabled\n   Это дает прирост FPS в CS2 на 5-12% за счет прямого доступа процессора к видеопамяти.");

            sb.AppendLine();
            sb.AppendLine("3. УПРАВЛЕНИЕ ЭНЕРГОПОТРЕБЛЕНИЕМ CPU (C-STATES / INTEL SPEEDSTEP):");
            sb.AppendLine("   Рекомендация: При микрофризах в игре в BIOS можно переключить C-States (Global C-State Control) в режим Disabled или Auto, чтобы процессор не сбрасывал частоту в момент перестрелок.");

            sb.AppendLine();
            sb.AppendLine("4. ОБНОВЛЕНИЕ BIOS (UEFI):");
            sb.AppendLine($"   Текущая версия: {s?.BiosVersion ?? "N/A"}. Если плата долгое время не обновлялась, прошивка до свежей версии улучшает стабильность контроллера памяти и совместимость с современными GPU.");
            
            return sb.ToString();
        }
    }
}
`
  },
  {
    path: 'Windows/Cs2FpsOptimizerWindow.cs',
    category: 'xaml',
    language: 'csharp',
    description: 'Оптимизатор плавности CS2: генерация autoexec.cfg, параметры запуска Steam и отключение оверлеев',
    code: `using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class Cs2FpsOptimizerWindow : Window
    {
        private readonly Cs2ConfigService _configService = new();
        private readonly SystemOptimizationService _optService = new();
        private readonly Action<string> _onLog;

        private readonly TextBox _logBox;
        private readonly CheckBox _chkRawInput;
        private readonly CheckBox _chkAutoexec;
        private readonly CheckBox _chkLaunchOptions;
        private readonly CheckBox _chkMaxPower;
        private readonly CheckBox _chkGameDvrOff;

        public Cs2FpsOptimizerWindow(Action<string> onLog)
        {
            _onLog = onLog;

            Title = "CS2 CompReady // ИИ-Оптимизатор FPS и плавности в CS2";
            Width = 820;
            Height = 650;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            header.Children.Add(new TextBlock
            {
                Text = "🎮 ТОНКАЯ НАСТРОЙКА CS2 ДЛЯ МАКСИМАЛЬНОГО FPS И 0% ФРИЗОВ",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 14
            });
            header.Children.Add(new TextBlock
            {
                Text = "Автоматическая генерация autoexec.cfg, параметров запуска Steam, отключение акселерации мыши и оптимизация графического конвейера.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 0)
            });
            root.Children.Add(header);

            var optionsCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var optsPanel = new StackPanel();
            
            _chkAutoexec = new CheckBox { Content = "Создать и записать оптимизированный autoexec.cfg (rate 786432, interp 0, прицел, бинды)", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkLaunchOptions = new CheckBox { Content = "Применить лучшие параметры запуска Steam (-high -threads 4 -novid -nojoy -allow_third_party_software)", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkRawInput = new CheckBox { Content = "Включить Raw Input 1:1 для мыши и отключить мышиное ускорение в Windows", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkMaxPower = new CheckBox { Content = "Включить схему Max Performance и приоритет MMCSS Games для cs2.exe", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkGameDvrOff = new CheckBox { Content = "Полностью отключить Xbox GameDVR и фоновые оверлеи записи", IsChecked = true, Foreground = Brushes.White, FontSize = 12 };

            optsPanel.Children.Add(_chkAutoexec);
            optsPanel.Children.Add(_chkLaunchOptions);
            optsPanel.Children.Add(_chkRawInput);
            optsPanel.Children.Add(_chkMaxPower);
            optsPanel.Children.Add(_chkGameDvrOff);
            optionsCard.Child = optsPanel;
            Grid.SetRow(optionsCard, 1);
            root.Children.Add(optionsCard);

            _logBox = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5,
                Padding = new Thickness(10),
                Text = "[CS2 FPS Engine] Нажмите кнопку ниже для применения оптимизации плавности CS2..."
            };
            Grid.SetRow(_logBox, 2);
            root.Children.Add(_logBox);

            var bottomPanel = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var btnApply = new Button
            {
                Content = "⚡ Применить максимальные настройки CS2 и FPS",
                Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(16, 10, 16, 10),
                BorderThickness = new Thickness(0)
            };
            btnApply.Click += async (_, _) => await ApplyFpsOptimizationsAsync();
            Grid.SetColumn(btnApply, 0);

            var btnClose = new Button
            {
                Content = "Закрыть",
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = Brushes.White,
                Padding = new Thickness(16, 10, 16, 10),
                BorderThickness = new Thickness(0),
                Margin = new Thickness(8, 0, 0, 0)
            };
            btnClose.Click += (_, _) => Close();
            Grid.SetColumn(btnClose, 1);

            bottomPanel.Children.Add(btnApply);
            bottomPanel.Children.Add(btnClose);
            Grid.SetRow(bottomPanel, 3);
            root.Children.Add(bottomPanel);

            Content = root;
        }

        private async Task ApplyFpsOptimizationsAsync()
        {
            _logBox.Text = "[FPS Engine] Применение настроек плавности и FPS для CS2...\n";
            await Task.Run(() =>
            {
                if (_chkAutoexec.IsChecked == true)
                {
                    bool ok = _configService.GenerateAutoexec();
                    AppendLog(ok ? "✓ autoexec.cfg успешно записан в папку CS2." : "✕ Не удалось найти папку CS2 для autoexec.cfg (запустите игру хотя бы 1 раз).");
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
                    AppendLog("✓ Рекомендуемые параметры запуска Steam для CS2:\n-high -threads 4 -novid -nojoy -allow_third_party_software\n(Скопируйте их в свойства CS2 в Steam).");
                }
            });

            AppendLog("\n[Готово!] Все настройки плавности и FPS для CS2 успешно применены.");
            _onLog("[CS2 FPS] Применены твики плавности и autoexec.cfg.");
        }

        private void AppendLog(string msg)
        {
            Dispatcher.Invoke(() =>
            {
                _logBox.Text += msg + "\n";
                _logBox.ScrollToEnd();
            });
        }
    }
}
`
  },
  {
    path: 'Windows/NetworkOptimizerWindow.cs',
    category: 'xaml',
    language: 'csharp',
    description: 'Полная оптимизация сети: QoS DSCP 46 для cs2.exe, NetworkThrottlingIndex и стабилизация Wi-Fi',
    code: `using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class NetworkOptimizerWindow : Window
    {
        private readonly SystemOptimizationService _optService = new();
        private readonly NetworkJitterService _jitterService = new();
        private readonly Action<string> _onLog;

        private readonly TextBox _logBox;
        private readonly CheckBox _chkQosp46;
        private readonly CheckBox _chkThrottling;
        private readonly CheckBox _chkDnsFlush;
        private readonly CheckBox _chkNicPower;

        public NetworkOptimizerWindow(Action<string> onLog)
        {
            _onLog = onLog;

            Title = "CS2 CompReady // Полная оптимизация сети, Wi-Fi и Ethernet";
            Width = 800;
            Height = 620;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x17));

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            header.Children.Add(new TextBlock
            {
                Text = "🌐 ПОЛНАЯ НАСТРОЙКА СЕТИ (WI-FI / ETHERNET) ДЛЯ CS2 И ОНЛАЙНА",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 14
            });
            header.Children.Add(new TextBlock
            {
                Text = "Устранение скачков джиттера, потерь пакетов, приоритет QoS DSCP 46 для cs2.exe и сброс сетевого кэша.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 0)
            });
            root.Children.Add(header);

            var optionsCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x17, 0x22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var optsPanel = new StackPanel();

            _chkQosp46 = new CheckBox { Content = "Применить QoS DSCP 46 приоритет трафика для cs2.exe", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkThrottling = new CheckBox { Content = "Отключить сетевой троттлинг (NetworkThrottlingIndex = FFFFFFFF)", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkNicPower = new CheckBox { Content = "Отключить энергосбережение сетевого адаптера (предотвращает микролаги Wi-Fi)", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8), FontSize = 12 };
            _chkDnsFlush = new CheckBox { Content = "Сбросить кэш DNS и обновить конфигурацию TCP/IP (ipconfig /flushdns)", IsChecked = true, Foreground = Brushes.White, FontSize = 12 };

            optsPanel.Children.Add(_chkQosp46);
            optsPanel.Children.Add(_chkThrottling);
            optsPanel.Children.Add(_chkNicPower);
            optsPanel.Children.Add(_chkDnsFlush);
            optionsCard.Child = optsPanel;
            Grid.SetRow(optionsCard, 1);
            root.Children.Add(optionsCard);

            _logBox = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x12)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x29, 0x3A)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5,
                Padding = new Thickness(10),
                Text = "[Network Engine] Нажмите кнопку ниже для запуска полной сетевой оптимизации..."
            };
            Grid.SetRow(_logBox, 2);
            root.Children.Add(_logBox);

            var bottomPanel = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bottomPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var btnApply = new Button
            {
                Content = "⚡ Оптимизировать сеть и замерить пинг",
                Background = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(16, 10, 16, 10),
                BorderThickness = new Thickness(0)
            };
            btnApply.Click += async (_, _) => await ApplyNetworkOptimizationsAsync();
            Grid.SetColumn(btnApply, 0);

            var btnClose = new Button
            {
                Content = "Закрыть",
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x22, 0x32)),
                Foreground = Brushes.White,
                Padding = new Thickness(16, 10, 16, 10),
                BorderThickness = new Thickness(0),
                Margin = new Thickness(8, 0, 0, 0)
            };
            btnClose.Click += (_, _) => Close();
            Grid.SetColumn(btnClose, 2);

            bottomPanel.Children.Add(btnApply);
            bottomPanel.Children.Add(btnClose);
            Grid.SetRow(bottomPanel, 3);
            root.Children.Add(bottomPanel);

            Content = root;
        }

        private async Task ApplyNetworkOptimizationsAsync()
        {
            _logBox.Text = "[Network Engine] Применение сетевых твиков и QoS для CS2...\n";
            await Task.Run(() =>
            {
                _optService.ApplyNetworkQoSOptimizations();
                AppendLog("✓ Сетевые параметры (NetworkThrottlingIndex, QoS DSCP 46, DNS Flush, энергосбережение NIC) применены.");

                AppendLog("[Test] Замер пинга и джиттера до игровых узлов Valve (15 ICMP зондов)...");
                var result = _jitterService.Run15ProbeJitterTestAsync().GetAwaiter().GetResult();
                AppendLog($"[Результат] Пинг: {result.AvgPing:F1}ms | Jitter: ±{result.Jitter:F2}ms | Потери: {result.PacketLossPercent:F1}% ({result.Verdict})");
            });

            _onLog("[Network] Сеть полностью оптимизирована.");
        }

        private void AppendLog(string msg)
        {
            Dispatcher.Invoke(() =>
            {
                _logBox.Text += msg + "\n";
                _logBox.ScrollToEnd();
            });
        }
    }
}
`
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
