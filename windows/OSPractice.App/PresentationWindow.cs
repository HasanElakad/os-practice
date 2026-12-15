using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using OSPractice.Core;
using static OSPractice.App.Ui;

namespace OSPractice.App;

/// <summary>Full-screen teaching board isolated from the student's saved work. Port of macos/Presentation.swift.</summary>
public sealed class PresentationWindow : Window
{
    private static PresentationWindow? activeBoard;

    private readonly Attempt attempt;
    private readonly Simulation? schedule;
    private readonly List<int> order = [];
    private readonly List<DiskStep> moves = [];
    private readonly int count;
    private int index;

    private Color Accent => attempt.Lecture.Accent();

    public static void Show(Attempt attempt)
    {
        activeBoard?.Close();
        var window = new PresentationWindow(attempt);
        activeBoard = window;
        window.Show();
        window.Activate();
    }

    private PresentationWindow(Attempt attempt)
    {
        this.attempt = attempt;
        if (attempt.Cpu is { } cpu)
        {
            schedule = cpu.Simulation;
            count = schedule.Segments.Count;
        }
        else if (attempt.Resources is { } res)
        {
            order = res.Problem.FinishOrder();
            count = order.Count + (res.Problem.Mode == DeadlockMode.Banker ? 2 : 1);
        }
        else if (attempt.Disk is { } disk)
        {
            moves = DiskScheduler.Solve(disk.Algorithm, disk.Problem);
            count = moves.Count;
        }

        Title = "OS Practice · Presentation";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowState = WindowState.Maximized;
        Topmost = true;
        Background = Theme.Brush(Theme.Paper);
        Foreground = Theme.Brush(Theme.Ink);
        FontFamily = Theme.Sans;
        FontSize = 18;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Close(); e.Handled = true; }
            else if (e.Key == Key.Left && index > 0) { index--; Render(); e.Handled = true; }
            else if (e.Key == Key.Right && index < count) { index++; Render(); e.Handled = true; }
        };
        Closed += (_, _) => { if (activeBoard == this) activeBoard = null; };

        Render();
    }

    private void Render()
    {
        var accent = Accent;
        var header = new Border
        {
            Background = Brushes.White,
            Padding = new Thickness(40, 20, 40, 20),
            Child = H(16,
                V(6,
                    H(8, Glyph(attempt.Lecture.Glyph(), 16, accent), Text(attempt.Lecture.Name(), 18, FontWeights.SemiBold, accent)),
                    Text(attempt.Method, 32, FontWeights.Bold)),
                Spacer,
                Text(attempt.Title, 18, color: Theme.Muted, wrap: true).With(t => t.TextAlignment = TextAlignment.Right)),
        };

        var progress = new ProgressBar
        {
            Minimum = 0,
            Maximum = Math.Max(1, count),
            Value = index,
            Height = 4,
            BorderThickness = new Thickness(0),
            Background = Theme.Brush(Theme.LineColor),
            Foreground = Theme.Brush(accent),
        };

        UIElement bodyContent = attempt.Cpu is { } cpu && schedule is not null
            ? CpuBody(cpu, schedule)
            : attempt.Resources is { } res
                ? ResourcesBody(res.Problem)
                : attempt.Disk is { } disk
                    ? DiskBody(disk.Problem)
                    : new Grid();

        var bodyScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new Border
            {
                Padding = new Thickness(38, 18, 38, 18),
                Child = bodyContent,
            },
        };

        Button ControlButton(string text, string? glyph, Action onClick, bool enabled = true, bool primary = false)
        {
            var button = primary
                ? Primary(text, glyph, onClick, enabled, accent: accent)
                : Outline(text, glyph, onClick, enabled);
            button.Height = 40;
            button.FontSize = 15;
            button.Padding = new Thickness(16, 0, 16, 0);
            return button;
        }

        var footer = new Border
        {
            Background = Brushes.White,
            Padding = new Thickness(34, 17, 34, 17),
            Child = H(18,
                ControlButton("Restart", Glyphs.Reset, () => { index = 0; Render(); }),
                Spacer,
                ControlButton("Previous", Glyphs.ArrowLeft, () => { index = Math.Max(0, index - 1); Render(); }, index > 0),
                Mono($"{index} / {count}", 18, FontWeights.SemiBold),
                ControlButton("Next step", Glyphs.Arrow, () => { index = Math.Min(count, index + 1); Render(); }, index < count, primary: true),
                Spacer,
                ControlButton("Exit  ·  Esc", null, Close)),
        };

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        Grid.SetRow(progress, 1);
        Grid.SetRow(bodyScroll, 2);
        Grid.SetRow(footer, 3);
        layout.Children.Add(header);
        layout.Children.Add(progress);
        layout.Children.Add(bodyScroll);
        layout.Children.Add(footer);
        Content = layout;
    }

    private UIElement Note(string text) => new Border
    {
        Background = Theme.Brush(Accent, 0.085),
        CornerRadius = new CornerRadius(12),
        Padding = new Thickness(16),
        Child = Text(text, 22, FontWeights.SemiBold, Accent, wrap: true),
    };

    private UIElement Table(string[] titles, List<string[]> rows, HashSet<int> finished)
    {
        var grid = new Grid();
        for (var c = 0; c < titles.Length; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var c = 0; c < titles.Length; c++)
        {
            var head = Text(titles[c], 20, FontWeights.SemiBold, Accent).Margin(0, 0, 30, 10);
            Grid.SetRow(head, 0);
            Grid.SetColumn(head, c);
            grid.Children.Add(head);
        }

        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var sep = Divider().Margin(0, 0, 0, 10);
        Grid.SetRow(sep, 1);
        Grid.SetColumnSpan(sep, titles.Length);
        grid.Children.Add(sep);

        for (var i = 0; i < rows.Count; i++)
        {
            var r = i + 2;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var done = finished.Contains(i);
            for (var j = 0; j < rows[i].Length; j++)
            {
                var cell = Mono(rows[i][j], 20, FontWeights.Normal, done ? Theme.Muted : Theme.Ink).Margin(0, 0, 30, 10);
                if (done) cell.TextDecorations = TextDecorations.Strikethrough;
                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, j);
                grid.Children.Add(cell);
            }
        }

        return Panel(grid);
    }

    private UIElement CpuBody(CpuAttempt a, Simulation result)
    {
        var shown = result.Segments.Take(index).ToList();
        var time = index < count ? result.Segments[index].Start : result.End;
        var jobs = a.Jobs;
        var priority = a.Columns.Contains(InputColumn.Priority);
        var queue = a.Algorithm.IsStaticQueue();
        var progress = PracticeProgress.Replay(
            jobs, a.Algorithm,
            shown.Select(s => (s, s.Process ?? -1)).ToList(),
            time, priority, a.Policies);

        var titles = new List<string> { "Process", "Arrival", "Burst", "Remaining" };
        if (priority) titles.Add("Priority");
        if (queue) titles.Add("Queue");

        var rows = new List<string[]>();
        for (var i = 0; i < jobs.Length; i++)
        {
            var job = jobs[i];
            var rem = progress.Bursts[i].Count > 0 ? progress.Bursts[i][^1] : 0;
            var row = new List<string> { $"P{i + 1}", job.Arrival.ToString(), job.Burst.ToString(), rem.ToString() };
            if (priority) row.Add(job.Priority.ToString());
            if (queue) row.Add($"Q{job.Group}");
            rows.Add([.. row]);
        }

        var noteText = shown.Count > 0
            ? $"CPU {shown[^1].Lane}   ·   {(shown[^1].Process is int p ? $"P{p + 1}" : "Idle")}   ·   {shown[^1].Start}–{shown[^1].End} ms   ·   {shown[^1].End - shown[^1].Start} ms elapsed"
            : (priority ? "Lowest priority number first. " : "") + a.Algorithm.Rule();

        var ganttItems = new List<UIElement?> { Text("Gantt chart", 22, FontWeights.Bold) };
        for (var lane = 0; lane < a.Algorithm.LaneCount(); lane++)
        {
            var laneSteps = shown.Where(s => s.Lane == lane).ToList();
            var strip = new StackPanel { Orientation = Orientation.Horizontal, Height = 76 };
            foreach (var step in laneSteps)
            {
                var blockColor = step.Process is int procIdx ? Theme.ProcessColors[procIdx % Theme.ProcessColors.Length] : Theme.Muted;
                var block = new Border
                {
                    Width = 108,
                    Height = 42,
                    CornerRadius = new CornerRadius(8),
                    Background = Theme.Brush(blockColor),
                    Child = Text(step.Process is int proc ? $"P{proc + 1}" : "Idle", 22, FontWeights.Bold, Colors.White)
                        .With(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; }),
                };
                var range = Mono($"{step.Start}–{step.End}", 16).With(t => t.HorizontalAlignment = HorizontalAlignment.Center);
                strip.Children.Add(V(5, block, range).Margin(0, 0, 4, 0));
            }
            if (index == 0) strip.Children.Add(Text("0 ms", 18, color: Theme.Muted));
            var scroll = HorizontalScroll(strip);
            if (laneSteps.Count > 0)
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => scroll.ScrollToRightEnd());
            ganttItems.Add(H(12, Text($"CPU {lane}", 18, FontWeights.SemiBold), scroll));
        }

        if (a.Algorithm.UsesQueueView())
        {
            for (var i = 0; i < a.Policies.Length; i++)
            {
                var q = index < count ? result.Segments[index].Snapshot.Queues[i] : [];
                var contents = q.Length == 0 ? "Empty" : string.Join("   →   ", q.Select(proc => $"P{proc + 1}"));
                ganttItems.Add(Text($"Q{i}  ·  {a.Policies[i].Label}     {contents}", 18, FontWeights.Medium, Accent, wrap: true));
            }
        }

        var finished = Enumerable.Range(0, jobs.Length).Where(i => progress.Bursts[i].Count > 0 && progress.Bursts[i][^1] == 0).ToHashSet();
        return V(16, Note(noteText), Panel(V(12, ganttItems)), Table([.. titles], rows, finished));
    }

    private UIElement ResourcesBody(DeadlockProblem p)
    {
        var banker = p.Mode == DeadlockMode.Banker;
        var done = order.Take(Math.Max(0, index - (banker ? 1 : 0))).ToList();
        var work = string.Join(", ", p.Work(done));
        var sequence = string.Join(" → ", done.Select(p.Process));

        var titles = new List<string> { "Process", "Allocation", p.Mode.InputTitle() };
        if (banker) titles.Add("Need");

        var rows = p.Processes.Select(i =>
        {
            var row = new List<string> { p.Process(i), SpacedVector(p.Allocation[i]), SpacedVector(p.Demand[i]) };
            if (banker) row.Add(index == 0 ? "?" : SpacedVector(p.Required[i]));
            return row.ToArray();
        }).ToList();

        string noteText;
        if (index == count)
            noteText = $"{(p.Positive ? p.Mode.PositiveTitle() : p.Mode.NegativeTitle())}   ·   Work = ({work})";
        else if (banker && index == 0)
            noteText = $"Need = Max − Allocation   ·   Available = ({work})";
        else
            noteText = $"Work = ({work})   ·   {(done.Count > 0 ? $"{p.Process(done[^1])} returned {SpacedVector(p.Allocation[done[^1]])}" : "Which process can finish?")}";

        return V(16,
            Note(noteText),
            Text($"Finished   ·   {(sequence.Length == 0 ? "None" : sequence)}", 22, FontWeights.Bold, wrap: true),
            !banker ? DeadlockPractice.BuildResourceGraph(p, done) : null,
            Table([.. titles], rows, done.ToHashSet()));
    }

    private static string SpacedVector(int[] row) => string.Join("   ", row);

    private UIElement DiskBody(DiskProblem p)
    {
        var shown = moves.Take(index).ToList();
        var served = shown.Select(s => s.Request).ToHashSet();
        var total = shown.Sum(s => s.Distance);
        var lastTrack = shown.Count > 0 ? shown[^1].Track : p.Start;
        var lastMove = shown.Count > 0 ? shown[^1].Distance : 0;

        var chips = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < p.Requests.Count; i++)
        {
            var isServed = served.Contains(i);
            var label = Text(p.Requests[i].ToString(), 22, FontWeights.Bold, isServed ? Theme.Muted : Accent);
            if (isServed) label.TextDecorations = TextDecorations.Strikethrough;
            chips.Children.Add(new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(11),
                Margin = new Thickness(0, 0, 12, 0),
                Child = label,
            });
        }

        var pathTracks = new List<string> { p.Start.ToString() };
        pathTracks.AddRange(shown.SelectMany(s => s.Legs.Select(l => l.To.ToString())));

        return V(18,
            Note($"Head at track {lastTrack}    ·    Last move {lastMove} tracks    ·    Total {total} tracks"),
            HorizontalScroll(chips),
            Panel(IODevicesPractice.BuildDiskPathChart(p, shown, moves.Sum(m => m.Legs.Count), [], height: 330)),
            Text(string.Join("  →  ", pathTracks), 22, FontWeights.Bold, wrap: true));
    }
}
