using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using OSPractice.Core;

namespace OSPractice.App;

/// <summary>Colors and fonts from macos/PracticeApp.swift and macos/Dashboard.swift.</summary>
public static class Theme
{
    public static readonly Color Ink = Rgb(0.08, 0.13, 0.23);
    public static readonly Color Muted = Rgb(0.33, 0.39, 0.49);
    public static readonly Color LineColor = Rgb(0.87, 0.90, 0.94);
    public static readonly Color Paper = Rgb(0.95, 0.96, 0.98);
    public static readonly Color Blue = Rgb(0.15, 0.31, 0.83);
    public static readonly Color Purple = Rgb(0.45, 0.22, 0.78);
    public static readonly Color Teal = Rgb(0.0, 0.47, 0.43);
    public static readonly Color Cyan = Rgb(0.20, 0.78, 0.96);
    public static readonly Color Indigo = Rgb(0.35, 0.34, 0.84);
    public static readonly Color Red = Rgb(0.70, 0.12, 0.20);
    public static readonly Color Green = Rgb(0.08, 0.42, 0.30);
    public static readonly Color SidebarTop = Rgb(0.085, 0.15, 0.29);
    public static readonly Color HeroLeft = Rgb(0.08, 0.16, 0.39);
    public static readonly Color ChipDepth = Rgb(0.10, 0.18, 0.63);
    public static readonly Color[] ProcessColors =
    [
        Rgb(0.14, 0.29, 0.73), Rgb(0.05, 0.44, 0.39), Rgb(0.48, 0.23, 0.71), Rgb(0.59, 0.33, 0.06),
    ];

    public static readonly FontFamily Sans = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas");
    public static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static Color Rgb(double r, double g, double b) =>
        Color.FromRgb((byte)Math.Round(r * 255), (byte)Math.Round(g * 255), (byte)Math.Round(b * 255));

    public static SolidColorBrush Brush(Color color, double opacity = 1)
    {
        var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * opacity), color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    public static Color Tint(int process) => process < 0 ? Muted : ProcessColors[process % ProcessColors.Length];
}

public static class LectureUi
{
    public static Color Accent(this Lecture lecture) => lecture switch
    {
        Lecture.Scheduling => Theme.Blue,
        Lecture.Deadlock => Theme.Purple,
        _ => Theme.Teal,
    };

    public static string Glyph(this Lecture lecture) => lecture switch
    {
        Lecture.Scheduling => Glyphs.Chart,
        Lecture.Deadlock => Glyphs.Lock,
        _ => Glyphs.Drive,
    };
}

/// <summary>Segoe Fluent Icons / Segoe MDL2 Assets glyphs standing in for the SF Symbols used on macOS.</summary>
public static class Glyphs
{
    public const string Shuffle = "\uE8B1";
    public const string Pencil = "\uE70F";
    public const string Sliders = "\uE9E9";
    public const string Undo = "\uE7A7";
    public const string Reset = "\uE72C";
    public const string Lightbulb = "\uEA80";
    public const string Eye = "\uE7B3";
    public const string Back = "\uE72B";
    public const string CheckCircle = "\uE930";
    public const string Check = "\uE73E";
    public const string Error = "\uE783";
    public const string Cross = "\uEA39";
    public const string Plus = "\uE710";
    public const string Minus = "\uE738";
    public const string ChevronLeft = "\uE76B";
    public const string ChevronRight = "\uE76C";
    public const string Info = "\uE946";
    public const string Cards = "\uE8FD";
    public const string Chart = "\uE9D2";
    public const string Lock = "\uE72E";
    public const string Drive = "\uEDA2";
    public const string Forward = "\uE893";
    public const string Arrow = "\uE72A";
    public const string ArrowLeft = "\uE72B";
    public const string ArrowUp = "\uE74A";
    public const string ArrowDown = "\uE74B";
    public const string Home = "\uE80F";
    public const string History = "\uE81C";
    public const string Play = "\uE768";
    public const string Present = "\uE786";
    public const string Clock = "\uE823";
    public const string Hourglass = "\uE916";
    public const string Layers = "\uE81E";
    public const string Scope = "\uE81D";
    public const string LeftRight = "\uE8AB";
    public const string Tray = "\uE7B8";
    public const string ListBullet = "\uE8FD";
    public const string Trash = "\uE74D";
    public const string Warning = "\uE7BA";
    public const string Video = "\uE714";
}

/// <summary>Small builders that keep the WPF screens close to the SwiftUI layout code.</summary>
public static class Ui
{
    public static readonly object Spacer = new();

    public static Style Style(string key) => (Style)Application.Current.Resources[key];

    public static TextBlock Text(string text, double size = 13, FontWeight? weight = null, Color? color = null,
        bool mono = false, bool wrap = false, double opacity = 1)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = weight ?? FontWeights.Normal,
            FontFamily = mono ? Theme.Mono : Theme.Sans,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (color is Color c) block.Foreground = Theme.Brush(c, opacity);
        return block;
    }

    public static TextBlock Mono(string text, double size = 12, FontWeight? weight = null, Color? color = null) =>
        Text(text, size, weight ?? FontWeights.Medium, color, mono: true);

    /// <summary>captionLabel() in macos/PracticeApp.swift.</summary>
    public static TextBlock Caption(string text, Color? color = null, double opacity = 1) =>
        Text(text.ToUpperInvariant(), 10, FontWeights.Bold, color ?? Theme.Muted, mono: true, opacity: opacity);

    public static TextBlock Glyph(string glyph, double size = 12, Color? color = null)
    {
        var block = new TextBlock { Text = glyph, FontFamily = Theme.Icons, FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        if (color is Color c) block.Foreground = Theme.Brush(c);
        return block;
    }

    /// <summary>panel() in macos/PracticeApp.swift.</summary>
    public static Border Panel(UIElement child, double padding = 17) => new()
    {
        Child = child,
        Padding = new Thickness(padding),
        Background = Brushes.White,
        BorderBrush = Theme.Brush(Theme.LineColor),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(16),
        Effect = new DropShadowEffect { Color = Theme.Ink, Opacity = 0.035, BlurRadius = 8, ShadowDepth = 3, Direction = 270 },
    };

    public static Border Box(UIElement? child, Color background, double opacity = 1, double radius = 8, Thickness? padding = null) => new()
    {
        Child = child,
        Background = Theme.Brush(background, opacity),
        CornerRadius = new CornerRadius(radius),
        Padding = padding ?? new Thickness(0),
    };

    public static Border Divider() => new()
    {
        Height = 1,
        Background = Theme.Brush(Theme.LineColor),
        Margin = new Thickness(0, 1, 0, 1),
    };

    public static object Label(string text, string? glyph)
    {
        if (glyph is null) return text;
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock { Text = glyph, FontFamily = Theme.Icons, FontSize = 12, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    public static Button Primary(string text, string? glyph, Action onClick, bool enabled = true, string? tip = null, string? automation = null, Color? accent = null)
    {
        var button = MakeButton("PrimaryButton", text, glyph, onClick, enabled, tip, automation);
        if (accent is Color c) button.Background = Theme.Brush(c);
        return button;
    }

    public static Button Outline(string text, string? glyph, Action onClick, bool enabled = true, string? tip = null, string? automation = null) =>
        MakeButton("OutlineButton", text, glyph, onClick, enabled, tip, automation);

    private static Button MakeButton(string style, string text, string? glyph, Action onClick, bool enabled, string? tip, string? automation)
    {
        var button = new Button { Style = Style(style), Content = Label(text, glyph), IsEnabled = enabled };
        if (tip is not null) { button.ToolTip = tip; ToolTipService.SetShowOnDisabled(button, true); }
        System.Windows.Automation.AutomationProperties.SetName(button, automation ?? text);
        button.Click += (_, _) => onClick();
        return button;
    }

    public static Button Plain(UIElement content, Action onClick, bool enabled = true, string? automation = null, string style = "PlainButton")
    {
        var button = new Button { Style = Style(style), Content = content, IsEnabled = enabled };
        if (automation is not null) System.Windows.Automation.AutomationProperties.SetName(button, automation);
        button.Click += (_, _) => onClick();
        return button;
    }

    public static CheckBox Check(string text, bool isChecked, Action<bool> onChange, bool enabled = true, string? tip = null)
    {
        var box = new CheckBox { Content = text, IsChecked = isChecked, IsEnabled = enabled, VerticalAlignment = VerticalAlignment.Center };
        if (tip is not null) { box.ToolTip = tip; ToolTipService.SetShowOnDisabled(box, true); }
        box.Click += (_, _) => onChange(box.IsChecked == true);
        return box;
    }

    /// <summary>An HStack: items laid out left to right with a gap. Spacer fills the remaining width.</summary>
    public static Grid H(double spacing, params object?[] items) => Stack(Orientation.Horizontal, spacing, items);

    /// <summary>A VStack with left alignment.</summary>
    public static Grid V(double spacing, params object?[] items) => Stack(Orientation.Vertical, spacing, items);

    private static Grid Stack(Orientation orientation, double spacing, object?[] items)
    {
        var grid = new Grid();
        var index = 0;
        foreach (var item in Flatten(items))
        {
            var spacer = ReferenceEquals(item, Spacer);
            var element = spacer ? new FrameworkElement() : (UIElement)item;
            var margin = index == 0 ? new Thickness(0)
                : orientation == Orientation.Horizontal ? new Thickness(spacing, 0, 0, 0) : new Thickness(0, spacing, 0, 0);
            if (element is FrameworkElement fe)
            {
                var m = fe.Margin;
                fe.Margin = new Thickness(m.Left + margin.Left, m.Top + margin.Top, m.Right, m.Bottom);
                if (orientation == Orientation.Horizontal && fe.ReadLocalValue(FrameworkElement.VerticalAlignmentProperty) == DependencyProperty.UnsetValue)
                    fe.VerticalAlignment = VerticalAlignment.Center;
                if (orientation == Orientation.Vertical && !spacer
                    && fe.ReadLocalValue(FrameworkElement.HorizontalAlignmentProperty) == DependencyProperty.UnsetValue
                    && fe is TextBlock or Button or CheckBox)
                    fe.HorizontalAlignment = HorizontalAlignment.Left;
            }
            var length = spacer ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
            if (orientation == Orientation.Horizontal)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = length });
                Grid.SetColumn(element, index);
            }
            else
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = length });
                Grid.SetRow(element, index);
            }
            grid.Children.Add(element);
            index++;
        }
        return grid;
    }

    private static IEnumerable<object> Flatten(IEnumerable items)
    {
        foreach (var item in items)
        {
            switch (item)
            {
                case null: continue;
                case UIElement or not IEnumerable:
                    yield return item;
                    break;
                case string text:
                    yield return Text(text);
                    break;
                default:
                    foreach (var nested in Flatten((IEnumerable)item)) yield return nested;
                    break;
            }
        }
    }

    /// <summary>A horizontal row that wraps onto more lines when it runs out of width.</summary>
    public static WrapPanel Wrap(double spacing, IEnumerable<UIElement> items)
    {
        var panel = new WrapPanel();
        foreach (var item in items)
        {
            if (item is FrameworkElement fe) fe.Margin = new Thickness(0, 0, spacing, spacing);
            panel.Children.Add(item);
        }
        return panel;
    }

    /// <summary>A SwiftUI Stepper: a label with − and + buttons.</summary>
    public static Grid Stepper(string label, int value, int min, int max, Action<int> changed, string? tip = null)
    {
        Button Small(string glyph, int delta, string name)
        {
            var button = new Button
            {
                Style = Style("OutlineButton"), Height = 24, Width = 26, Padding = new Thickness(0),
                Content = Glyph(glyph, 10), IsEnabled = value + delta >= min && value + delta <= max,
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            System.Windows.Automation.AutomationProperties.SetName(button, name);
            button.Click += (_, _) => changed(value + delta);
            return button;
        }
        var row = H(6, Mono(label, 11), H(0, Small(Glyphs.Minus, -1, "Decrease"), Small(Glyphs.Plus, 1, "Increase")));
        if (tip is not null) row.ToolTip = tip;
        return row;
    }

    public static ScrollViewer HorizontalScroll(UIElement content) => new()
    {
        Content = content,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };

    public static T With<T>(this T element, Action<T> configure) where T : UIElement
    {
        configure(element);
        return element;
    }

    public static T Width<T>(this T element, double width, HorizontalAlignment alignment = HorizontalAlignment.Left) where T : FrameworkElement
    {
        element.Width = width;
        element.HorizontalAlignment = alignment;
        return element;
    }

    public static T Margin<T>(this T element, double left, double top, double right, double bottom) where T : FrameworkElement
    {
        element.Margin = new Thickness(left, top, right, bottom);
        return element;
    }

    public static T Named<T>(this T element, string name) where T : UIElement
    {
        System.Windows.Automation.AutomationProperties.SetName(element, name);
        return element;
    }

    /// <summary>The Shake effect from macos/PracticeApp.swift.</summary>
    public static void Shake(FrameworkElement element)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var transform = new TranslateTransform();
        element.RenderTransform = transform;
        var animation = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(360) };
        for (var i = 0; i <= 12; i++)
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(7 * Math.Sin(i / 12.0 * Math.PI * 6), KeyTime.FromPercent(i / 12.0)));
        transform.BeginAnimation(TranslateTransform.XProperty, animation);
    }

    /// <summary>A modal sheet styled like the macOS sheets.</summary>
    public static Window Sheet(string title, UIElement content, double width, Color background)
    {
        var window = new Window
        {
            Title = title,
            Content = content,
            Width = width,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            Background = Theme.Brush(background),
            Foreground = Theme.Brush(Theme.Ink),
            FontFamily = Theme.Sans,
            Owner = Application.Current.MainWindow,
        };
        window.KeyDown += (_, e) => { if (e.Key == Key.Escape) window.Close(); };
        return window;
    }
}

/// <summary>
/// A screen that rebuilds its content from state, like a SwiftUI body. Focused text boxes keep focus across rebuilds.
/// </summary>
public abstract class RebuildingControl : ContentControl
{
    public const string FocusPrefix = "focus:";

    protected RebuildingControl()
    {
        Foreground = Theme.Brush(Theme.Ink);
        FontFamily = Theme.Sans;
        Focusable = false;
    }

    protected abstract UIElement Build();

    /// <summary>A text box that keeps keyboard focus when the screen rebuilds.</summary>
    protected static TextBox Field(string key, string text, Action<string> changed, string automation, double width = double.NaN, bool center = false)
    {
        var box = new TextBox { Text = text, Tag = FocusPrefix + key, Width = width, MinHeight = 26 };
        if (center) box.TextAlignment = TextAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetName(box, automation);
        box.TextChanged += (_, _) => changed(box.Text);
        return box;
    }

    public void Render()
    {
        var focused = Keyboard.FocusedElement as TextBox;
        var key = focused?.Tag as string;
        var caret = focused?.CaretIndex ?? 0;
        Content = Build();
        if (key is null || !key.StartsWith(FocusPrefix, StringComparison.Ordinal)) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (Find(this, key) is TextBox box)
            {
                box.Focus();
                box.CaretIndex = Math.Min(caret, box.Text.Length);
            }
        });
    }

    private static DependencyObject? Find(DependencyObject root, string key)
    {
        if (root is FrameworkElement { Tag: string tag } && tag == key) return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (Find(VisualTreeHelper.GetChild(root, i), key) is { } found) return found;
        return null;
    }
}

/// <summary>A lecture screen with its own Lecture questions button, saved-attempt snapshot, and restore support.</summary>
public abstract class PracticeScreen : RebuildingControl
{
    public abstract Lecture Lecture { get; }
    public virtual string LectureQuestionsTitle => "Lecture questions";
    public abstract void ShowLectureQuestions();
    public abstract Attempt Snapshot();
    public abstract void Restore(PracticeRecord record, bool retry);
}

/// <summary>Sheet content that rebuilds from its own state.</summary>
public sealed class SheetContent(Func<SheetContent, UIElement> build) : RebuildingControl
{
    protected override UIElement Build() => build(this);
    public static TextBox TextField(string key, string text, Action<string> changed, string automation, double width = double.NaN, bool center = false) =>
        Field(key, text, changed, automation, width, center);
}

/// <summary>A Canvas-like element that redraws whenever its size changes, like SwiftUI's Canvas.</summary>
public sealed class DrawingSurface(Action<DrawingContext, Size> draw) : FrameworkElement
{
    protected override void OnRender(DrawingContext context) => draw(context, RenderSize);

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        InvalidateVisual();
    }

    public static FormattedText Label(string text, double size, Color color, FontWeight? weight = null, bool mono = false, double pixelsPerDip = 1) =>
        new(text, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(mono ? Theme.Mono : Theme.Sans, FontStyles.Normal, weight ?? FontWeights.SemiBold, FontStretches.Normal),
            size, Theme.Brush(color), pixelsPerDip);

    public double Dip => VisualTreeHelper.GetDpi(this).PixelsPerDip;
}

/// <summary>A simple dropdown menu button, like the SwiftUI Menu used for the algorithm picker.</summary>
public static class MenuButton
{
    public static Button Create(string title, IEnumerable<(string Title, bool Selected, Action Select)> items, bool enabled = true, string? tip = null)
    {
        var content = Ui.H(6, Ui.Glyph(Glyphs.Sliders, 12), Ui.Text(title, 13, FontWeights.SemiBold), Ui.Glyph("\uE70D", 9, Theme.Muted));
        var button = new Button { Style = Ui.Style("OutlineButton"), Content = content, IsEnabled = enabled };
        if (tip is not null) button.ToolTip = tip;
        System.Windows.Automation.AutomationProperties.SetName(button, title);
        var menu = new ContextMenu { Placement = PlacementMode.Bottom, PlacementTarget = button };
        foreach (var (itemTitle, selected, select) in items)
        {
            var item = new MenuItem { Header = itemTitle, IsChecked = selected, FontSize = 13 };
            item.Click += (_, _) => select();
            menu.Items.Add(item);
        }
        button.ContextMenu = menu;
        button.Click += (_, _) => menu.IsOpen = true;
        return button;
    }
}
