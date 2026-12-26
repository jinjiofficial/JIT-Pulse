using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using static JitPulse.Dashboard;

namespace JitPulse;

public partial class MainWindow : Window
{
    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application();
        var window = new MainWindow();
        if (args.Contains("--test") || args.Contains("--test-long"))
        {
            window.Loaded += async (_, _) => await window.Test(args.Contains("--test-long"));
        }
        app.Run(window);
    }
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(nameof(Columns), typeof(int), typeof(MainWindow), new PropertyMetadata(2));
    public int Columns { get => (int)GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }
    readonly Options opt = Options.Load();
    readonly Dashboard vm = new();
    readonly Forms.NotifyIcon tray = new();
    readonly CancellationTokenSource stop = new();
    Task? worker;
    bool closing, finished;
    int page;
    long next;
    string? log;
    const string run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    public MainWindow()
    {
        InitializeComponent();
        DataContext = vm;
        English = opt.English;
        tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        tray.DoubleClick += (_, _) => Restore();
        tray.Visible = true;
        Loaded += (_, _) =>
        {
            Apply();
            worker = Collect();
        };
        SizeChanged += (_, _) => Columns = ActualWidth < 925 ? 1 : 2;
        Closing += async (_, e) =>
        {
            if (finished) return;
            e.Cancel = true;
            if (closing) return;
            closing = true;
            Hide(); tray.Visible = false;
            stop.Cancel();
            if (worker != null) await Task.WhenAny(worker, Task.Delay(5000));
            tray.ContextMenuStrip?.Dispose(); tray.Dispose(); finished = true;
            _ = Dispatcher.BeginInvoke(Close);
        };
    }
    void Restore() { Show(); WindowState = WindowState.Normal; Activate(); }
    void HideClick(object sender, RoutedEventArgs e) => Hide();
    void Message(string s) { Foot.Text = s; Foot.ToolTip = s; }
    static Button ActionButton(string text, Action call)
    {
        var b = new Button { Content = text, Margin = new Thickness(0, 0, 7, 5) };
        b.Click += (_, _) => call(); return b;
    }
    void Apply()
    {
        English = opt.English;
        void Set(string key, string dark, string light) => Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(opt.Light ? light : dark));
        Set("Bg", "#101011", "#F3F3F4"); Set("Rail", "#151516", "#FAFAFA"); Set("Ink", "#F5F5F6", "#161618");
        Set("Panel", "#1B1B1D", "#FFFFFF"); Set("Muted", "#B3B3BA", "#58585E"); Set("Line", "#333336", "#DCDCE0"); Set("Chip", "#303033", "#E4E4E7");
        int dark = opt.Light ? 0 : 1;
        DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(this).Handle, 20, ref dark, 4);
        UpLabel.Text = T("시스템 가동 시간|System uptime");
        TrayButton.Content = T("트레이로 숨기기|Hide to tray");
        Message(log ?? "BUILT WITH AI. INSPIRED BY HUMANITY.");
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(T("열기|Open"), null, (_, _) => Restore());
        menu.Items.Add(T("종료|Exit"), null, (_, _) => Close());
        tray.ContextMenuStrip?.Dispose(); tray.ContextMenuStrip = menu;
        Navigate(page);
    }
    void Navigate(int n)
    {
        page = n; Heading.Text = Names[n];
        Nav.Children.Clear(); Prefs.Children.Clear(); Actions.Children.Clear(); Settings.Children.Clear();
        string[] icons = ["\uE80F", "\uE950", "\uE7F4", "\uE964", "\uEDA2", "\uE9D2", "\uE713"];
        for (int i = 0; i < 7; i++)
        {
            int target = i;
            var b = ActionButton(Names[i], () => Navigate(target));
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            p.Children.Add(new TextBlock { FontFamily = new FontFamily("Segoe Fluent Icons"), Text = icons[i], FontSize = 16, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 13, 0) });
            p.Children.Add(new TextBlock { Text = Names[i], FontWeight = i == page ? FontWeights.SemiBold : FontWeights.Normal });
            b.Content = p; b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Padding = new(13, 12, 10, 12); b.Margin = new(0, i == 5 ? 17 : 0, 0, 4);
            if (page != i) b.Background = Brushes.Transparent;
            (i == 6 ? Prefs : Nav).Children.Add(b);
        }
        if (n == 6) Preferences();
        if (n == 5)
        {
            Actions.Children.Add(ActionButton(T("CSV 내보내기|Export CSV"), Export));
            Actions.Children.Add(ActionButton(log == null ? T("기록 시작|Start logging") : T("기록 중지|Stop logging"), Toggle));
            Actions.Children.Add(ActionButton(T("통계 초기화|Reset stats"), vm.Reset));
        }
        Bind(); Scroll.ScrollToTop();
        if (SystemParameters.ClientAreaAnimation) Body.BeginAnimation(OpacityProperty, new DoubleAnimation(.45, 1, TimeSpan.FromMilliseconds(170)));
    }
    void Bind()
    {
        Tiles.ItemTemplate = (DataTemplate)Resources["summary"];
        Tiles.ItemsSource = page == 0 ? vm.Cards.GroupBy(c => c.Group).Select(g => g.First()).ToList() : null;
        Details.ItemsSource = page is >= 1 and <= 5 ? vm.Cards.Where(c => page == 5 || c.Group == page).ToList() : null;
        RefreshStatus();
    }
    void OpenCard(object sender, MouseButtonEventArgs e) => Navigate(((Card)((Border)sender).DataContext).Group);
    void HeadLoaded(object sender, RoutedEventArgs e)
    {
        var grid = (Grid)sender; grid.Children.Clear();
        int i = 0;
        foreach (var s in new[] { "센서|Sensor", "현재|Now", "최소|Min", "최대|Max", "평균|Avg" })
        {
            var t = new TextBlock { Text = T(s), Style = (Style)Resources["muted"], TextAlignment = i == 0 ? TextAlignment.Left : TextAlignment.Right };
            Grid.SetColumn(t, i++); grid.Children.Add(t);
        }
    }
    void Save()
    {
        try { opt.Save(); } catch (Exception ex) { Message(T("설정 저장 실패 · |Settings error · ") + ex.Message); }
    }
    void Preferences()
    {
        void Section(string label, FrameworkElement input)
        {
            var row = new DockPanel();
            DockPanel.SetDock(input, Dock.Right); row.Children.Add(input);
            row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 12, 0) });
            Settings.Children.Add(new Border { Style = (Style)Resources["panel"], Margin = new(0, 0, 0, 9), Child = row });
        }
        void Choice(string label, string[] choices, int index, Action<int> set)
        {
            var p = new WrapPanel { MaxWidth = Math.Max(250, ActualWidth - 500) };
            for (int i = 0; i < choices.Length; i++)
            {
                int j = i;
                var b = ActionButton(choices[i], () => { set(j); Apply(); Save(); });
                if (i == index) { b.Foreground = (Brush)Resources["Bg"]; b.Background = (Brush)Resources["Ink"]; }
                p.Children.Add(b);
            }
            Section(T(label), p);
        }
        Choice("테마|Theme", [T("다크|Dark"), T("라이트|Light")], opt.Light ? 1 : 0, i => opt.Light = i == 1);
        Choice("언어|Language", ["한국어", "English"], opt.English ? 1 : 0, i => opt.English = i == 1);
        int[] rates = [500, 1000, 2000, 5000], intervals = [1, 2, 5, 10, 30, 60, 300];
        Choice("센서 갱신|Refresh", ["0.5 s", "1 s", "2 s", "5 s"], Array.IndexOf(rates, opt.Refresh), i => opt.Refresh = rates[i]);
        Choice("CSV 기록 간격|CSV interval", intervals.Select(v => v + " s").ToArray(), Array.IndexOf(intervals, opt.Interval), i => { opt.Interval = intervals[i]; next = 0; });
        Section(T("로그 폴더\n|Log folder\n") + opt.Folder, ActionButton(T("변경|Change"), () =>
        {
            var dlg = new OpenFolderDialog { InitialDirectory = opt.Folder };
            if (dlg.ShowDialog(this) == true) { opt.Folder = dlg.FolderName; Save(); Navigate(6); }
        }));
        bool auto = false;
        try { using var key = Registry.CurrentUser.OpenSubKey(run); auto = key?.GetValue("JIT PULSE") is string; } catch { }
        Section(T("Windows 시작 시 자동 실행|Launch at sign-in"), ActionButton(auto ? T("켜짐|On") : T("꺼짐|Off"), () =>
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(run);
                if (auto) key.DeleteValue("JIT PULSE", false); else key.SetValue("JIT PULSE", "\"" + Environment.ProcessPath + "\"");
                Navigate(6);
            }
            catch (Exception e) { Message(e.Message); }
        }));
        Settings.Children.Add(new TextBlock { Style = (Style)Resources["muted"], TextWrapping = TextWrapping.Wrap, Text = T("기록 주기는 센서 갱신보다 빠를 수 없습니다. 폴더 변경은 다음 기록부터 적용됩니다.\nN/A는 현재 읽을 수 없는 값입니다.|Logging follows the refresh rate at most. Folder changes apply to new logs.\nN/A indicates an unavailable reading.") });
    }
    string NewFile(string type) => Path.Combine(opt.Folder, $"Pulse-{type}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.csv");
    async void Export()
    {
        try
        {
            var file = NewFile("summary"); await Dashboard.Write(file, vm.Csv()); Message(file);
        }
        catch (Exception e) { Message(e.Message); }
    }
    void Toggle()
    {
        if (log == null) { log = NewFile("log"); Message(log); next = 0; } else { Message(log); log = null; }
        Navigate(5);
    }
    void RefreshStatus()
    {
        Status.Text = vm.Cards.Count == 0 ? T("센서를 확인하는 중…|Detecting sensors…") :
            (log != null ? T("●  기록 중|●  Recording") : T("●  모니터링 중|●  Live")) + $"    /    {opt.Refresh / 1000d:0.#} s";
    }
    async Task Collect()
    {
        Sensors? reader = null;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                long start = Environment.TickCount64;
                try
                {
                    var data = await Task.Run(() => { if (reader == null) { reader = new Sensors(); reader.Read(); Thread.Sleep(750); start = Environment.TickCount64; } return reader.Read(); });
                    if (closing) break;
                    var now = Environment.TickCount64;
                    if (vm.Accept(data, now)) Bind();
                    RefreshStatus();
                    tray.Text = "JIT PULSE\n" + vm.Tip(1) + "\n" + vm.Tip(2);
                    if (log != null && now >= next)
                    {
                        long period = Math.Max(opt.Refresh, opt.Interval * 1000); next = next == 0 || now - next >= period ? now + period - 75 : next + period;
                        try { await Dashboard.Write(log, vm.Csv()); } catch (Exception e) { log = null; Message(e.Message); Navigate(page); }
                    }
                }
                catch (Exception ex)
                {
                    vm.Accept([], Environment.TickCount64);
                    Status.Text = T("센서 재시도 중|Retrying sensors"); Message(ex.Message);
                }
                await Task.Delay((int)Math.Max(50, opt.Refresh - (Environment.TickCount64 - start)), stop.Token);
            }
        }
        catch (OperationCanceledException) { }
        finally { if (reader != null) await Task.Run(reader.Dispose); }
    }
}


