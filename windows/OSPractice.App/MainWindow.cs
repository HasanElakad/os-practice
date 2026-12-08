using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OSPractice.App;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/OSPractice;component/Theme.xaml"),
        });
        var window = new MainWindow();
        // OSPractice.exe --screenshots <folder> renders each lecture screen to PNG and exits (smoke test and PR screenshots).
        if (args.Length == 2 && args[0] == "--screenshots")
            window.ContentRendered += (_, _) => window.CaptureScreens(args[1]);
        app.Run(window);
    }
}

/// <summary>The sidebar, top bar, and lecture area from PracticeView in macos/PracticeApp.swift.</summary>
public sealed class MainWindow : Window
{
    private sealed record Lecture(string Name, string Glyph);

    private static readonly Lecture Scheduling = new("CPU Scheduling", Glyphs.Chart);
    private static readonly Lecture Deadlock = new("Deadlock", Glyphs.Lock);
    private static readonly Lecture IoDevices = new("I/O Devices", Glyphs.Drive);
    private static readonly Lecture[] All = [Scheduling, Deadlock, IoDevices];

    private readonly Dictionary<Lecture, (ScrollViewer Scroll, PracticeScreen Screen)> screens = [];
    private readonly StackPanel lectureButtons = new();
    private readonly Grid topBar = new();
    private Lecture lecture = Scheduling;

    public MainWindow()
    {
        Title = "OS Practice";
        Width = 1240;
        Height = 880;
        MinWidth = 980;
        MinHeight = 670;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = Theme.Sans;
        Foreground = Theme.Brush(Theme.Ink);
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/OSPractice;component/Assets/AppIcon.ico"));
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        screens[Scheduling] = Wrap(new SchedulingPractice());
        screens[Deadlock] = Wrap(new DeadlockPractice());
        screens[IoDevices] = Wrap(new IODevicesPractice());

        var lectureArea = new Grid { Background = Theme.Brush(Theme.Paper) };
        foreach (var (scroll, _) in screens.Values) lectureArea.Children.Add(scroll);

        var main = new Grid();
        main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(59) });
        main.RowDefinitions.Add(new RowDefinition());
        var top = new Border
        {
            Child = topBar,
            Background = Brushes.White,
            BorderBrush = Theme.Brush(Theme.LineColor),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(30, 0, 30, 0),
        };
        main.Children.Add(top);
        Grid.SetRow(lectureArea, 1);
        main.Children.Add(lectureArea);

        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(208) });
        root.ColumnDefinitions.Add(new ColumnDefinition());
        root.Children.Add(Sidebar());
        Grid.SetColumn(main, 1);
        root.Children.Add(main);
        Content = root;
        Select(Scheduling);
    }

    private static (ScrollViewer, PracticeScreen) Wrap(PracticeScreen screen)
    {
        screen.MaxWidth = 1220;
        screen.Margin = new Thickness(30, 25, 30, 25);
        screen.Render();
        var scroll = new ScrollViewer
        {
            Content = screen,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };
        return (scroll, screen);
    }

    private UIElement Sidebar()
    {
        var logo = new Image
        {
            Source = new BitmapImage(new Uri("pack://application:,,,/OSPractice;component/Assets/AppIcon.png")),
            Width = 48,
            Height = 48,
        };
        System.Windows.Automation.AutomationProperties.SetName(logo, "OS Practice icon with the university crest");
        RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
        var brand = Ui.H(11, logo, Ui.Text("OS Practice", 20, FontWeights.Bold, Colors.White)).Margin(6, 0, 0, 0);

        lectureButtons.Children.Add(Ui.Caption("Lectures", Colors.White, 0.52).Margin(12, 0, 0, 9));
        var about = Ui.Plain(
            new Border
            {
                Height = 36,
                Padding = new Thickness(12, 0, 12, 0),
                Background = Brushes.Transparent,
                Child = Ui.H(8, Ui.Glyph(Glyphs.Info, 13, Colors.White), Ui.Text("About", 13, FontWeights.Medium, Colors.White, opacity: 0.75)),
            },
            ShowAbout, automation: "About OS Practice");

        var sidebar = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(brand, Dock.Top);
        DockPanel.SetDock(lectureButtons, Dock.Top);
        DockPanel.SetDock(about, Dock.Bottom);
        lectureButtons.Margin = new Thickness(0, 24, 0, 0);
        sidebar.Children.Add(brand);
        sidebar.Children.Add(lectureButtons);
        sidebar.Children.Add(about);
        return new Border { Child = sidebar, Background = Theme.Brush(Theme.Ink), Padding = new Thickness(17, 24, 17, 17) };
    }

    private void RenderSidebarItems()
    {
        while (lectureButtons.Children.Count > 1) lectureButtons.Children.RemoveAt(1);
        foreach (var item in All)
        {
            var selected = item == lecture;
            var row = new Border
            {
                Height = 41,
                Padding = new Thickness(12, 0, 12, 0),
                CornerRadius = new CornerRadius(8),
                Background = selected ? Theme.Brush(Theme.SidebarSelection) : Brushes.Transparent,
                Child = Ui.H(10,
                    Ui.Glyph(item.Glyph, 14, Colors.White).Width(18),
                    Ui.Text(item.Name, 13, FontWeights.Medium, Colors.White)),
                Margin = new Thickness(0, 0, 0, 6),
            };
            row.Child.Opacity = selected ? 1 : 0.72;
            var button = Ui.Plain(row, () => Select(item), automation: item.Name);
            if (selected) System.Windows.Automation.AutomationProperties.SetItemStatus(button, "Selected");
            lectureButtons.Children.Add(button);
        }
    }

    private void Select(Lecture item)
    {
        lecture = item;
        foreach (var (key, (scroll, _)) in screens) scroll.Visibility = key == item ? Visibility.Visible : Visibility.Collapsed;
        RenderSidebarItems();
        RenderTopBar();
    }

    private void RenderTopBar()
    {
        var screen = screens[lecture].Screen;
        topBar.Children.Clear();
        topBar.Children.Add(Ui.H(9,
            Ui.Text("Operating Systems", 13, color: Theme.Muted),
            Ui.Glyph(Glyphs.ChevronRight, 9, Theme.Muted),
            Ui.Text(lecture.Name, 13, FontWeights.SemiBold),
            Ui.Spacer,
            Ui.Primary(screen.LectureQuestionsTitle, Glyphs.Cards, screen.ShowLectureQuestions)));
    }

    public void CaptureScreens(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var item in All)
        {
            Select(item);
            var (scroll, screen) = screens[item];
            Save(System.IO.Path.Combine(folder, $"{item.Name.Replace("/", "").Replace(' ', '-').ToLowerInvariant()}.png"));
            // Also capture the full scrolling page so every panel is visible.
            var area = (FrameworkElement)scroll.Content;
            area.Measure(new Size(scroll.ViewportWidth, double.PositiveInfinity));
            area.Arrange(new Rect(area.DesiredSize));
            Save(System.IO.Path.Combine(folder, $"{item.Name.Replace("/", "").Replace(' ', '-').ToLowerInvariant()}-full.png"), area, Theme.Paper);
            scroll.InvalidateMeasure();
        }

        // Scripted exercise flows. Failures are written to smoke.txt and set the exit code.
        var failures = new List<string>();
        void Run(Lecture item, Func<Action<string>, List<string>> smoke)
        {
            Select(item);
            var (scroll, screen) = screens[item];
            try
            {
                failures.AddRange(smoke(name =>
                {
                    var area = (FrameworkElement)scroll.Content;
                    area.Measure(new Size(scroll.ViewportWidth, double.PositiveInfinity));
                    area.Arrange(new Rect(area.DesiredSize));
                    Save(System.IO.Path.Combine(folder, name + ".png"), area, Theme.Paper);
                    scroll.InvalidateMeasure();
                }));
            }
            catch (Exception error)
            {
                failures.Add($"{item.Name}: {error}");
            }
        }
        Run(Scheduling, capture => ((SchedulingPractice)screens[Scheduling].Screen).Smoke(capture));
        Run(Deadlock, capture => ((DeadlockPractice)screens[Deadlock].Screen).Smoke(capture));
        Run(IoDevices, capture => ((IODevicesPractice)screens[IoDevices].Screen).Smoke(capture));
        File.WriteAllLines(System.IO.Path.Combine(folder, "smoke.txt"), failures.Count == 0 ? ["All smoke flows passed."] : failures);
        Application.Current.Shutdown(failures.Count == 0 ? 0 : 1);
    }

    private void Save(string path, FrameworkElement? element = null, Color? background = null)
    {
        element ??= (FrameworkElement)Content;
        UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(this);
        var width = element.ActualWidth;
        var height = element.ActualHeight;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width * dpi.DpiScaleX), (int)Math.Ceiling(height * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(Theme.Brush(background ?? Colors.White), null, new Rect(0, 0, width, height));
            context.DrawRectangle(new VisualBrush(element), null, new Rect(0, 0, width, height));
        }
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private void ShowAbout() => MessageBox.Show(this,
        "OS Practice\n\nMade by Hasan Mohamed Othman and Kamal Ahmed for the OS course.",
        "About OS Practice", MessageBoxButton.OK, MessageBoxImage.Information);
}
