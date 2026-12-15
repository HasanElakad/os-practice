using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using OSPractice.Core;
using static OSPractice.App.Ui;

namespace OSPractice.App;

/// <summary>Metrics bar, hero dashboard, and practice history. Port of macos/Dashboard.swift.</summary>
public static class MetricsBar
{
    public static UIElement Create(Lecture lecture, params (string Glyph, string Label, string Value)[] items)
    {
        var accent = lecture.Accent();
        var grid = new Grid();
        var column = 0;
        for (var i = 0; i < items.Length; i++)
        {
            if (i > 0)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var sep = new Border { Width = 1, Height = 30, Background = Theme.Brush(Theme.LineColor), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(sep, column++);
                grid.Children.Add(sep);
            }
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var (glyph, label, value) = items[i];
            var iconBadge = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(10),
                Background = Theme.Brush(accent, 0.10),
                Child = Glyph(glyph, 16, accent).With(g => { g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; }),
            };
            var valueText = Text(value, 16, FontWeights.SemiBold, Theme.Ink, mono: true);
            valueText.TextTrimming = TextTrimming.CharacterEllipsis;
            var cell = H(10, iconBadge, V(3, Text(label, 12, FontWeights.Medium, Theme.Muted), valueText), Spacer)
                .Margin(16, 0, 16, 0);
            Grid.SetColumn(cell, column++);
            grid.Children.Add(cell);
        }
        return new Border
        {
            Child = grid,
            Padding = new Thickness(0, 12, 0, 12),
            Background = Theme.Brush(accent, 0.055),
            BorderBrush = Theme.Brush(accent, 0.13),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
        };
    }
}

public sealed class DashboardView : RebuildingControl
{
    private readonly PracticeLog log;
    private readonly bool history;
    private readonly Action<Lecture> open;
    private readonly Action<Lecture> questions;
    private readonly Action<PracticeRecord, bool> resume;
    private readonly Action showAll;
    private Lecture? filter;
    private Guid? expanded;

    public DashboardView(
        PracticeLog log,
        bool history,
        Action<Lecture> open,
        Action<Lecture> questions,
        Action<PracticeRecord, bool> resume,
        Action showAll)
    {
        this.log = log;
        this.history = history;
        this.open = open;
        this.questions = questions;
        this.resume = resume;
        this.showAll = showAll;
    }

    private List<PracticeRecord> Rows =>
        !history
            ? log.Records.Take(3).ToList()
            : log.Records.Where(r => filter is null || filter == r.Attempt.Lecture).ToList();

    protected override UIElement Build()
    {
        var rows = Rows;
        var items = new List<UIElement?>();
        if (history)
        {
            items.Add(Text("Practice history", 32, FontWeights.Bold));
            items.Add(MetricsBar.Create(
                Lecture.Scheduling,
                (Glyphs.ListBullet, "Attempts", rows.Count.ToString(CultureInfo.InvariantCulture)),
                (Glyphs.CheckCircle, "Completed", rows.Count(r => r.Solved).ToString(CultureInfo.InvariantCulture)),
                (Glyphs.Clock, "In progress", rows.Count(r => !r.Solved).ToString(CultureInfo.InvariantCulture))));
            items.Add(FilterBar());
        }
        else
        {
            items.Add(HeroBanner());
            items.Add(Text("Practice modules", 21, FontWeights.Bold));
            var cards = new UniformGrid2(3, 16);
            foreach (var item in LectureInfo.All)
                cards.Add(ModuleCard(item));
            items.Add(cards);
        }

        if (rows.Count == 0 && !history)
        {
            items.Add(Text("Lecture questions", 21, FontWeights.Bold));
            var list = new StackPanel();
            for (var i = 0; i < LectureInfo.All.Length; i++)
            {
                var item = LectureInfo.All[i];
                if (i > 0) list.Children.Add(Divider());
                var row = H(12,
                    Badge(item),
                    Text(item.Name(), 13, FontWeights.SemiBold),
                    Spacer,
                    Text($"{item.Questions()} questions", 13, color: Theme.Muted),
                    Glyph(Glyphs.ChevronRight, 11, Theme.Muted)).Margin(0, 11, 0, 11);
                var button = Plain(row, () => questions(item), automation: $"{item.Name()}, {item.Questions()} questions");
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                list.Children.Add(button);
            }
            items.Add(new Border
            {
                Child = list,
                Padding = new Thickness(16, 0, 16, 0),
                Background = Brushes.White,
                CornerRadius = new CornerRadius(14),
            });
        }
        else if (rows.Count == 0)
        {
            var empty = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            empty.Children.Add(Glyph(Glyphs.History, 32, Theme.Muted).With(g => { g.HorizontalAlignment = HorizontalAlignment.Center; g.Margin = new Thickness(0, 0, 0, 10); }));
            empty.Children.Add(Text("No attempts yet", 17, FontWeights.Bold).With(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 0, 0, 4); }));
            empty.Children.Add(Text("Start an exercise to save your progress here.", 13, color: Theme.Muted).With(t => t.HorizontalAlignment = HorizontalAlignment.Center));
            items.Add(new Grid { MinHeight = 230, Children = { empty } });
        }
        else
        {
            items.Add(H(0,
                Text(history ? "Saved attempts" : "Recent practice", 21, FontWeights.Bold),
                Spacer,
                history
                    ? (UIElement)Text("Last 100 attempts on this PC", 13, color: Theme.Muted)
                    : Plain(Text("View history", 13, FontWeights.Medium, Theme.Blue), showAll, automation: "View history")));

            var list = new StackPanel();
            for (var i = 0; i < rows.Count; i++)
            {
                if (i > 0) list.Children.Add(Divider());
                list.Children.Add(AttemptRow(rows[i]));
            }
            items.Add(new Border
            {
                Child = list,
                Padding = new Thickness(16, 0, 16, 0),
                Background = Brushes.White,
                CornerRadius = new CornerRadius(14),
            });
        }

        return V(20, items);
    }

    private UIElement FilterBar()
    {
        var options = new (string Label, Lecture? Value)[]
        {
            ("All modules", null),
            (Lecture.Scheduling.Name(), Lecture.Scheduling),
            (Lecture.Deadlock.Name(), Lecture.Deadlock),
            (Lecture.IoDevices.Name(), Lecture.IoDevices),
        };
        var grid = new Grid();
        for (var i = 0; i < options.Length; i++)
        {
            var (label, value) = options[i];
            var selected = filter == value;
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var pill = new Border
            {
                Height = 30,
                CornerRadius = new CornerRadius(7),
                Background = selected ? Brushes.White : Brushes.Transparent,
                Effect = selected ? new DropShadowEffect { Color = Theme.Ink, Opacity = 0.08, BlurRadius = 4, ShadowDepth = 1, Direction = 270 } : null,
                Child = Text(label, 12, selected ? FontWeights.SemiBold : FontWeights.Medium, selected ? Theme.Ink : Theme.Muted)
                    .With(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; }),
            };
            var button = Plain(pill, () => { filter = value; Render(); }, automation: label);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            Grid.SetColumn(button, i);
            grid.Children.Add(button);
        }
        return new Border
        {
            Child = grid,
            Padding = new Thickness(3),
            Background = Theme.Brush(Theme.LineColor, 0.7),
            CornerRadius = new CornerRadius(9),
        };
    }

    private UIElement HeroBanner()
    {
        var pending = log.Records.FirstOrDefault(r => !r.Solved);
        UIElement subtitle;
        if (pending is not null)
        {
            var capsule = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(14, 9, 14, 9),
                Child = H(6,
                    Glyph(Glyphs.Play, 11, Theme.Blue),
                    Text($"Resume {pending.Attempt.Method}", 13, FontWeights.SemiBold, Theme.Blue).With(t => t.TextTrimming = TextTrimming.CharacterEllipsis)),
            };
            var resumeButton = Plain(capsule, () => resume(pending, false), automation: $"Resume {pending.Attempt.Method}");
            resumeButton.HorizontalAlignment = HorizontalAlignment.Left;
            resumeButton.Margin = new Thickness(0, 4, 0, 0);
            subtitle = resumeButton;
        }
        else
        {
            subtitle = Text("Choose a module or try a question from the slides.", 14, color: Colors.White, opacity: 0.84, wrap: true);
        }

        var textStack = V(9,
            Text("OPERATING SYSTEMS", 11, FontWeights.Bold, Theme.Cyan, mono: true),
            Text("Practice dashboard", 32, FontWeights.Bold, Colors.White),
            subtitle);
        textStack.Margin = new Thickness(28, 0, 300, 0);
        textStack.VerticalAlignment = VerticalAlignment.Center;

        var art = new DrawingSurface(DrawChipArt) { IsHitTestVisible = false };
        var content = new Grid { Height = 166 };
        content.Children.Add(art);
        content.Children.Add(textStack);

        return new Border
        {
            Height = 166,
            CornerRadius = new CornerRadius(18),
            ClipToBounds = true,
            Background = new LinearGradientBrush(Theme.HeroLeft, Theme.Blue, new Point(0, 0.5), new Point(1, 0.5)),
            Child = content,
        };
    }

    private FrameworkElement ModuleCard(Lecture lecture)
    {
        var accent = lecture.Accent();
        var artScale = new ScaleTransform(1, 1);
        var art = new DrawingSurface((c, s) => DrawModuleArt(c, s, lecture))
        {
            Height = 104,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = artScale,
        };
        var artWrap = new Border
        {
            Height = 104,
            ClipToBounds = true,
            Background = Theme.Brush(accent, 0.085),
            Child = art,
        };
        var detail = Text(lecture.Detail(), 13, color: Theme.Muted, wrap: true);
        detail.MinHeight = 36;
        var body = V(9,
            H(0, Text(lecture.Name(), 18, FontWeights.Bold), Spacer, Glyph(Glyphs.Arrow, 14, accent)),
            detail,
            Text($"{lecture.Methods()} methods   ·   {lecture.Questions()} questions", 12, FontWeights.SemiBold, accent));
        body.Margin = new Thickness(16);

        var stack = new StackPanel();
        stack.Children.Add(artWrap);
        stack.Children.Add(body);

        var cardLift = new TranslateTransform(0, 0);
        var shadow = new DropShadowEffect { Color = Theme.Ink, Opacity = 0.035, BlurRadius = 10, ShadowDepth = 3, Direction = 270 };
        var card = new Border
        {
            Child = stack,
            Background = Brushes.White,
            BorderBrush = Theme.Brush(Theme.LineColor),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            ClipToBounds = true,
            RenderTransform = cardLift,
            Effect = shadow,
        };

        var button = Plain(card, () => open(lecture), automation: lecture.Name());
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.MouseEnter += (_, _) =>
        {
            card.BorderBrush = Theme.Brush(accent);
            shadow.Opacity = 0.10;
            if (!SystemParameters.ClientAreaAnimation) return;
            var duration = TimeSpan.FromMilliseconds(200);
            artScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.09, duration));
            artScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.09, duration));
            cardLift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-3, duration));
        };
        button.MouseLeave += (_, _) =>
        {
            card.BorderBrush = Theme.Brush(Theme.LineColor);
            shadow.Opacity = 0.035;
            if (!SystemParameters.ClientAreaAnimation) return;
            var duration = TimeSpan.FromMilliseconds(200);
            artScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, duration));
            artScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, duration));
            cardLift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, duration));
        };
        return button;
    }

    private static Border Badge(Lecture item)
    {
        var accent = item.Accent();
        return new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new CornerRadius(9),
            Background = Theme.Brush(accent, 0.09),
            Child = Glyph(item.Glyph(), 15, accent).With(g => { g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; }),
        };
    }

    private UIElement AttemptRow(PracticeRecord record)
    {
        var title = Text(record.Attempt.Title, 12, color: Theme.Muted);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        var status = Text(
            record.Solved ? (record.Assisted ? "Guided" : "Completed") : record.Progress,
            13,
            FontWeights.Medium,
            record.Solved ? Theme.Green : Theme.Blue);
        status.HorizontalAlignment = HorizontalAlignment.Right;
        var timestamp = Text(record.Date.ToLocalTime().ToString("MMM d, yyyy, h:mm tt", CultureInfo.CurrentCulture), 11, color: Theme.Muted);
        timestamp.HorizontalAlignment = HorizontalAlignment.Right;

        var statusCol = V(4, status, timestamp);
        statusCol.HorizontalAlignment = HorizontalAlignment.Right;

        var actionButton = Outline(record.Solved ? "Retry" : "Resume", null, () => resume(record, record.Solved));
        var rowItems = new List<object?>
        {
            Badge(record.Attempt.Lecture),
            V(4, Text(record.Attempt.Method, 13, FontWeights.SemiBold), title),
            Spacer,
            statusCol,
            actionButton,
        };
        if (history)
        {
            var infoBtn = Plain(Glyph(Glyphs.Info, 15, Theme.Muted).Margin(4, 0, 4, 0), () =>
            {
                expanded = expanded == record.Id ? null : record.Id;
                Render();
            }, automation: "Attempt details");
            infoBtn.ToolTip = "Attempt details";
            var deleteBtn = Plain(Glyph(Glyphs.Trash, 15, Theme.Muted).Margin(4, 0, 0, 0), () =>
            {
                var confirm = MessageBox.Show(
                    Application.Current.MainWindow,
                    "This removes the saved attempt from practice history.",
                    "Delete this attempt?",
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Warning);
                if (confirm == MessageBoxResult.OK) log.Remove(record.Id);
            }, automation: "Delete attempt");
            deleteBtn.ToolTip = "Delete attempt";
            rowItems.Add(infoBtn);
            rowItems.Add(deleteBtn);
        }

        var parts = new List<UIElement?> { H(12, rowItems.ToArray()) };
        if (history && expanded == record.Id)
        {
            var summary = $"{record.Progress}  ·  {record.Mistakes.Count} mistakes" + (record.Assisted ? "  ·  Used assistance" : "");
            parts.Add(H(8,
                Text(summary, 12, color: Theme.Muted),
                Spacer,
                Outline("Review", null, () => resume(record, false)),
                Outline("Start over", null, () => resume(record, true))));
            foreach (var mistake in record.Mistakes)
                parts.Add(Text(mistake, 12, color: Theme.Red, wrap: true));
        }

        return V(8, parts).Margin(0, 12, 0, 12);
    }

    private static void DrawChipArt(DrawingContext c, Size size)
    {
        c.PushTransform(new TranslateTransform(size.Width - 172, size.Height / 2 + 12));
        var dotBrush = Theme.Brush(Colors.White, 0.16);
        for (var x = -25; x <= 12; x++)
            for (var y = -7; y <= 7; y++)
                c.DrawEllipse(dotBrush, null, new Point(x * 15, y * 15), 0.8, 0.8);

        var tracePen = new Pen(Theme.Brush(Theme.Cyan, 0.58), 1.1);
        var cyanBrush = Theme.Brush(Theme.Cyan);
        double[] reaches = [36, 67, 25, 50, 48, 74, 27];
        foreach (var s in new[] { -1.0, 1.0 })
        {
            foreach (var t in new[] { -1.0, 1.0 })
            {
                for (var i = 0; i <= 6; i++)
                {
                    var x = i * 10.0 + 12;
                    var y = 46 - x / 2;
                    var reach = reaches[i];
                    var end = new Point(s * (x + reach + 44), t * (y + reach / 2));
                    var trace = new StreamGeometry();
                    using (var g = trace.Open())
                    {
                        g.BeginFigure(new Point(s * x, t * y), false, false);
                        g.LineTo(new Point(s * (x + reach), end.Y), true, false);
                        g.LineTo(end, true, false);
                    }
                    c.DrawGeometry(null, tracePen, trace);
                    c.DrawEllipse(cyanBrush, null, end, 2, 2);
                }
            }
        }

        static StreamGeometry Tile(double r, double y, double offset)
        {
            var g = new StreamGeometry();
            using var ctx = g.Open();
            ctx.BeginFigure(new Point(-r, y + offset), true, true);
            ctx.LineTo(new Point(0, y - r / 2 + offset), true, false);
            ctx.LineTo(new Point(r, y + offset), true, false);
            ctx.LineTo(new Point(0, y + r / 2 + offset), true, false);
            return g;
        }

        var depthBrush = Theme.Brush(Theme.ChipDepth);
        var cyanStroke = new Pen(cyanBrush, 1.6);
        var whiteStroke = new Pen(Theme.Brush(Colors.White, 0.5), 1);
        for (var i = 0; i <= 2; i++)
        {
            var y = 17 - i * 23.0;
            for (var depth = 9; depth >= 1; depth--)
                c.DrawGeometry(depthBrush, null, Tile(95, y, depth));
            var grad = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = new Point(-74, y - 42),
                EndPoint = new Point(62, y + 46),
                GradientStops =
                {
                    new GradientStop(Theme.Cyan, 0),
                    new GradientStop(Theme.Blue, 0.5),
                    new GradientStop(Theme.Indigo, 1),
                },
            };
            c.DrawGeometry(grad, cyanStroke, Tile(95, y, 0));
            c.DrawGeometry(null, whiteStroke, Tile(78, y, 0));
        }

        c.PushTransform(new TranslateTransform(0, -29));
        c.PushTransform(new ScaleTransform(1, 0.57));
        c.PushTransform(new RotateTransform(-45));
        var os = DrawingSurface.Label("OS", 43, Colors.White, FontWeights.Heavy);
        c.DrawText(os, new Point(-os.Width / 2, -os.Height / 2));
        c.Pop();
        c.Pop();
        c.Pop();
        c.Pop();
    }

    private static void DrawModuleArt(DrawingContext c, Size size, Lecture lecture)
    {
        var tone = lecture.Accent();
        var dotBrush = Theme.Brush(tone, 0.17);
        for (var x = 0; x <= (int)(size.Width / 14); x++)
            for (var y = 0; y <= (int)(size.Height / 14); y++)
                c.DrawEllipse(dotBrush, null, new Point(x * 14, y * 14), 0.7, 0.7);

        c.PushTransform(new TranslateTransform(size.Width / 2, size.Height / 2));

        void Line(Point[] points, double width = 2, double alpha = 1)
        {
            var pen = new Pen(Theme.Brush(tone, alpha), width)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round,
            };
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(points[0], false, false);
                for (var i = 1; i < points.Length; i++) g.LineTo(points[i], true, false);
            }
            c.DrawGeometry(null, pen, geo);
        }

        switch (lecture)
        {
            case Lecture.Scheduling:
            {
                for (var i = 0; i < 7; i++)
                {
                    var x = i * 25.0 - 75;
                    Line([new(x, -35), new(x, 35)], width: 1, alpha: 0.19);
                }
                (double X, double W, double Y, double A)[] bars =
                [
                    (-75, 52, -28, 1.0),
                    (-23, 46, -8, 0.68),
                    (23, 52, 12, 0.9),
                    (-23, 24, 12, 0.32),
                    (51, 24, -28, 0.32),
                ];
                foreach (var (x, w, y, a) in bars)
                    c.DrawRoundedRectangle(Theme.Brush(tone, a), null, new Rect(x, y, w, 16), 4, 4);
                break;
            }
            case Lecture.Deadlock:
            {
                Point[] points = [new(-59, 0), new(0, -26), new(59, 0), new(0, 26)];
                var arrowPen = new Pen(Theme.Brush(tone), 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                for (var i = 0; i < 4; i++)
                {
                    var p = points[i];
                    var q = points[(i + 1) % 4];
                    Line([p, q], alpha: 0.8);
                    var angle = Math.Atan2(q.Y - p.Y, q.X - p.X) * 180 / Math.PI;
                    c.PushTransform(new TranslateTransform((p.X + q.X) / 2, (p.Y + q.Y) / 2));
                    c.PushTransform(new RotateTransform(angle));
                    var chevron = new StreamGeometry();
                    using (var g = chevron.Open())
                    {
                        g.BeginFigure(new Point(-4, -4), false, false);
                        g.LineTo(new Point(2, 0), true, false);
                        g.LineTo(new Point(-4, 4), true, false);
                    }
                    c.DrawGeometry(null, arrowPen, chevron);
                    c.Pop();
                    c.Pop();
                }
                var toneBrush = Theme.Brush(tone);
                var strokePen = new Pen(toneBrush, 2);
                for (var i = 0; i < 4; i++)
                {
                    var p = points[i];
                    if (i % 2 == 0)
                    {
                        c.DrawEllipse(toneBrush, strokePen, p, 16, 16);
                        c.DrawEllipse(Brushes.White, null, p, 4, 4);
                    }
                    else
                    {
                        c.DrawRoundedRectangle(Brushes.White, strokePen, new Rect(p.X - 13, p.Y - 12, 26, 24), 5, 5);
                        c.DrawEllipse(toneBrush, null, p, 4, 4);
                    }
                }
                break;
            }
            default:
            {
                var ringPen = new Pen(Theme.Brush(tone, 0.8), 2);
                foreach (var r in new[] { 38.0, 32, 26, 20, 14 })
                    c.DrawEllipse(null, ringPen, new Point(-18, 0), r, r);
                var toneBrush = Theme.Brush(tone);
                c.DrawEllipse(toneBrush, null, new Point(-18, 0), 7, 7);
                Line([new(2, -9), new(39, -9), new(63, 16)], width: 10);
                c.DrawEllipse(toneBrush, null, new Point(63, 16), 11, 11);
                c.DrawEllipse(Brushes.White, null, new Point(63, 16), 5, 5);
                c.DrawEllipse(Brushes.White, null, new Point(2, -9), 4, 4);
                break;
            }
        }

        c.Pop();
    }
}
