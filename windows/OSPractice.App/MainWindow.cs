using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OSPractice.Core;

namespace OSPractice.App;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/KernelLab;component/Theme.xaml"),
        });
        var smokeMode = args.Length == 2 && args[0] == "--screenshots";
        var logPath = smokeMode ? Path.Combine(args[1], "smoke-history.json") : null;
        var window = new MainWindow(new PracticeLog(logPath));
        // KernelLab.exe --screenshots <folder> renders each screen to PNG and exits (smoke test and PR screenshots).
        if (smokeMode)
            window.ContentRendered += (_, _) => window.CaptureScreens(args[1]);
        app.Run(window);
    }
}

/// <summary>The sidebar, top bar, bottom bar, dashboard, and lecture area from PracticeView in macos/PracticeApp.swift.</summary>
public sealed class MainWindow : Window
{
    private enum Page { Home, History, Practice }

    private readonly PracticeLog log;
    private readonly Dictionary<Lecture, (ScrollViewer Scroll, PracticeScreen Screen)> screens = [];
    private readonly ScrollViewer dashboardScroll;
    private readonly StackPanel navItems = new();
    private readonly Grid topBar = new();
    private readonly Border bottomBar;
    private readonly Grid bottomBarContent = new();
    private Page page = Page.Home;
    private Lecture lecture = Lecture.Scheduling;
    private DashboardView? activeDashboard;

    public MainWindow(PracticeLog? practiceLog = null)
    {
        log = practiceLog ?? new PracticeLog();
        log.Changed += () =>
        {
            if (page != Page.Practice) activeDashboard?.Render();
            else RenderBottomBar();
        };

        Title = "KernelLab";
        Width = 1240;
        Height = 880;
        MinWidth = 980;
        MinHeight = 670;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = Theme.Sans;
        Foreground = Theme.Brush(Theme.Ink);
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/KernelLab;component/Assets/AppIcon.ico"));
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        screens[Lecture.Scheduling] = Wrap(new SchedulingPractice(log));
        screens[Lecture.Deadlock] = Wrap(new DeadlockPractice(log));
        screens[Lecture.IoDevices] = Wrap(new IODevicesPractice(log));

        dashboardScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };

        var contentArea = new Grid { Background = Theme.Brush(Theme.Paper) };
        foreach (var (scroll, _) in screens.Values) contentArea.Children.Add(scroll);
        contentArea.Children.Add(dashboardScroll);

        var top = new Border
        {
            Child = topBar,
            Background = Brushes.White,
            BorderBrush = Theme.Brush(Theme.LineColor),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(28, 0, 28, 0),
        };

        bottomBar = new Border
        {
            Child = bottomBarContent,
            Height = 36,
            Background = Brushes.White,
            BorderBrush = Theme.Brush(Theme.LineColor),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 0, 20, 0),
        };

        var main = new Grid();
        main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(54) });
        main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        main.Children.Add(top);
        Grid.SetRow(contentArea, 1);
        main.Children.Add(contentArea);
        Grid.SetRow(bottomBar, 2);
        main.Children.Add(bottomBar);

        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(208) });
        root.ColumnDefinitions.Add(new ColumnDefinition());
        root.Children.Add(Sidebar());
        Grid.SetColumn(main, 1);
        root.Children.Add(main);
        Content = root;

        ShowPage(Page.Home);
    }

    private static (ScrollViewer, PracticeScreen) Wrap(PracticeScreen screen)
    {
        screen.MaxWidth = 1220;
        screen.Margin = new Thickness(30, 20, 30, 20);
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
            Source = new BitmapImage(new Uri("pack://application:,,,/KernelLab;component/Assets/AppIcon.png")),
            Width = 43,
            Height = 43,
        };
        System.Windows.Automation.AutomationProperties.SetName(logo, "KernelLab icon with the university crest");
        RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
        var brand = Ui.H(10, logo, Ui.Text("KernelLab", 19, FontWeights.Bold, Colors.White)).Margin(6, 0, 0, 28);

        var divider = new Border { Height = 1, Background = Theme.Brush(Colors.White, 0.12), Margin = new Thickness(0, 0, 0, 5) };
        var howToUse = NavButton("How to use", Glyphs.Video, false, OpenHowToUse);
        howToUse.ToolTip = "Watch the step-by-step video guide on YouTube";
        var about = NavButton("About", Glyphs.Info, false, ShowAbout);
        var footer = new StackPanel();
        footer.Children.Add(divider);
        footer.Children.Add(howToUse);
        footer.Children.Add(about);

        var sidebar = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(brand, Dock.Top);
        DockPanel.SetDock(navItems, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        sidebar.Children.Add(brand);
        sidebar.Children.Add(navItems);
        sidebar.Children.Add(footer);

        var bg = new LinearGradientBrush(Theme.SidebarTop, Theme.Ink, new Point(0.5, 0), new Point(0.5, 1));
        return new Border { Child = sidebar, Background = bg, Padding = new Thickness(15, 24, 15, 13) };
    }

    private static Button NavButton(string name, string glyph, bool selected, Action action)
    {
        var row = new Border
        {
            Height = 41,
            Padding = new Thickness(12, 0, 12, 0),
            CornerRadius = new CornerRadius(9),
            Background = selected ? Theme.Brush(Colors.White, 0.15) : Brushes.Transparent,
            Child = Ui.H(11,
                Ui.Glyph(glyph, 14, Colors.White).Width(18),
                Ui.Text(name, 13, selected ? FontWeights.SemiBold : FontWeights.Medium, Colors.White)),
            Margin = new Thickness(0, 0, 0, 5),
        };
        row.Child.Opacity = selected ? 1 : 0.76;
        var button = Ui.Plain(row, action, automation: name);
        if (selected) System.Windows.Automation.AutomationProperties.SetItemStatus(button, "Selected");
        return button;
    }

    private void RenderSidebarItems()
    {
        navItems.Children.Clear();
        navItems.Children.Add(NavButton("Home", Glyphs.Home, page == Page.Home, () => ShowPage(Page.Home)));
        navItems.Children.Add(NavButton("Practice history", Glyphs.History, page == Page.History, () => ShowPage(Page.History)));
        navItems.Children.Add(Ui.Caption("MODULES", Colors.White, 0.52).Margin(12, 21, 0, 6));
        foreach (var item in LectureInfo.All)
            navItems.Children.Add(NavButton(item.Name(), item.Glyph(), page == Page.Practice && item == lecture, () => Open(item)));
    }

    private void ShowPage(Page target)
    {
        page = target;
        foreach (var (key, (scroll, _)) in screens)
            scroll.Visibility = page == Page.Practice && key == lecture ? Visibility.Visible : Visibility.Collapsed;

        if (page != Page.Practice)
        {
            activeDashboard = new DashboardView(
                log,
                history: page == Page.History,
                open: Open,
                questions: item =>
                {
                    Open(item);
                    screens[item].Screen.ShowLectureQuestions();
                },
                resume: Resume,
                showAll: () => ShowPage(Page.History))
            {
                MaxWidth = 1220,
                Margin = new Thickness(30, 20, 30, 20),
            };
            activeDashboard.Render();
            dashboardScroll.Content = activeDashboard;
            dashboardScroll.ScrollToTop();
            dashboardScroll.Visibility = Visibility.Visible;
        }
        else
        {
            dashboardScroll.Visibility = Visibility.Collapsed;
        }

        bottomBar.Visibility = page == Page.Practice ? Visibility.Visible : Visibility.Collapsed;
        RenderSidebarItems();
        RenderTopBar();
        if (page == Page.Practice) RenderBottomBar();
    }

    private void Open(Lecture item)
    {
        lecture = item;
        ShowPage(Page.Practice);
    }

    private void Resume(PracticeRecord record, bool retry)
    {
        Open(record.Attempt.Lecture);
        screens[record.Attempt.Lecture].Screen.Restore(record, retry);
    }

    private void RenderTopBar()
    {
        topBar.Children.Clear();
        var homeButton = Ui.Plain(
            Ui.H(6, Ui.Glyph(Glyphs.Home, 13, Theme.Muted), Ui.Text("Home", 13, color: Theme.Muted)),
            () => ShowPage(Page.Home),
            automation: "Home");

        var items = new List<object?> { homeButton };
        if (page != Page.Home)
        {
            items.Add(Ui.Glyph(Glyphs.ChevronRight, 9, Theme.Muted));
            items.Add(Ui.Text(page == Page.Practice ? lecture.Name() : "Practice history", 13, FontWeights.SemiBold));
        }
        items.Add(Ui.Spacer);
        if (page == Page.Practice)
        {
            var screen = screens[lecture].Screen;
            items.Add(Ui.Primary(screen.LectureQuestionsTitle, Glyphs.Cards, screen.ShowLectureQuestions, accent: lecture.Accent()));
        }
        else if (page == Page.Home)
        {
            items.Add(Ui.Text(DateTime.Now.ToString("dddd, MMMM d", CultureInfo.CurrentCulture), 13, color: Theme.Muted));
        }

        topBar.Children.Add(Ui.H(10, items.ToArray()));
    }

    private void RenderBottomBar()
    {
        bottomBarContent.Children.Clear();
        var left = log.SaveFailed
            ? Ui.H(6, Ui.Glyph(Glyphs.Warning, 12, Theme.Red), Ui.Text("History unavailable on this PC", 12, color: Theme.Red))
            : Ui.H(6, Ui.Glyph(lecture.Glyph(), 12, Theme.Muted), Ui.Text(lecture.Name(), 12, color: Theme.Muted));

        var presentFace = new Border
        {
            Height = 30,
            Padding = new Thickness(8, 0, 8, 0),
            Background = Brushes.Transparent,
            Child = Ui.H(6,
                Ui.Glyph(Glyphs.Present, 12, lecture.Accent()),
                Ui.Text("Presentation mode", 12, FontWeights.SemiBold, lecture.Accent())),
        };
        var presentButton = Ui.Plain(
            presentFace,
            () => PresentationWindow.Show(screens[lecture].Screen.Snapshot()),
            automation: "Presentation mode");
        presentButton.ToolTip = $"Present the current {lecture.Name()} problem in full screen";

        bottomBarContent.Children.Add(Ui.H(0, left, Ui.Spacer, presentButton));
    }

    public void CaptureScreens(string folder)
    {
        Directory.CreateDirectory(folder);
        ShowPage(Page.Home);
        Save(Path.Combine(folder, "home.png"));

        foreach (var item in LectureInfo.All)
        {
            Open(item);
            var (scroll, _) = screens[item];
            var slug = item.Name().Replace("/", "").Replace(' ', '-').ToLowerInvariant();
            Save(Path.Combine(folder, $"{slug}.png"));
            // Also capture the full scrolling page so every panel is visible.
            var area = (FrameworkElement)scroll.Content;
            area.Measure(new Size(scroll.ViewportWidth, double.PositiveInfinity));
            area.Arrange(new Rect(area.DesiredSize));
            Save(Path.Combine(folder, $"{slug}-full.png"), area, Theme.Paper);
            scroll.InvalidateMeasure();
        }

        // Scripted exercise flows. Failures are written to smoke.txt and set the exit code.
        var failures = new List<string>();
        void Run(Lecture item, Func<Action<string>, List<string>> smoke)
        {
            Open(item);
            var (scroll, _) = screens[item];
            try
            {
                failures.AddRange(smoke(name =>
                {
                    var area = (FrameworkElement)scroll.Content;
                    area.Measure(new Size(scroll.ViewportWidth, double.PositiveInfinity));
                    area.Arrange(new Rect(area.DesiredSize));
                    Save(Path.Combine(folder, name + ".png"), area, Theme.Paper);
                    scroll.InvalidateMeasure();
                }));
            }
            catch (Exception error)
            {
                failures.Add($"{item.Name()}: {error}");
            }
        }
        Run(Lecture.Scheduling, capture => ((SchedulingPractice)screens[Lecture.Scheduling].Screen).Smoke(capture));
        Run(Lecture.Deadlock, capture => ((DeadlockPractice)screens[Lecture.Deadlock].Screen).Smoke(capture));
        Run(Lecture.IoDevices, capture => ((IODevicesPractice)screens[Lecture.IoDevices].Screen).Smoke(capture));

        ShowPage(Page.History);
        Save(Path.Combine(folder, "history.png"));
        if (log.Records.Count == 0) failures.Add("PracticeLog: expected saved attempts after smoke runs");

        File.WriteAllLines(Path.Combine(folder, "smoke.txt"), failures.Count == 0 ? ["All smoke flows passed."] : failures);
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

    private const string HowToUseUrl = "https://youtu.be/uCohih3geqc";

    private void OpenHowToUse() => OpenLink(HowToUseUrl);

    private void OpenLink(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, $"Could not open your browser. Copy this address:\n\n{url}",
                "KernelLab", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void ShowAbout()
    {
        var panel = new StackPanel { Margin = new Thickness(28) };
        panel.Children.Add(Ui.Text("KernelLab", 24, FontWeights.Bold));
        panel.Children.Add(Ui.Text("Operating systems practice", 14).Margin(0, 3, 0, 18));
        panel.Children.Add(Ui.Text("Created by", 13, FontWeights.SemiBold));

        void AddLink(string label, string url)
        {
            var link = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(label))
                { NavigateUri = new Uri(url), ToolTip = url };
            link.Click += (_, _) => OpenLink(url);
            var text = new TextBlock { Margin = new Thickness(0, 8, 0, 0), FontSize = 14 };
            text.Inlines.Add(link);
            panel.Children.Add(text);
        }

        AddLink("Hasan Mohamed Othman · @HasanElakad", "https://github.com/HasanElakad");
        AddLink("Kamal Fathalla · @kamalfathalla2005-art", "https://github.com/kamalfathalla2005-art");
        panel.Children.Add(new Separator { Margin = new Thickness(0, 16, 0, 4) });
        AddLink("View KernelLab on GitHub", "https://github.com/HasanElakad/os-practice");
        new Window
        {
            Owner = this, Title = "About KernelLab", Content = panel, ShowInTaskbar = false,
            SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Brushes.White
        }.ShowDialog();
    }
}
