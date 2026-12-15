using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using OSPractice.Core;
using static OSPractice.App.Ui;

namespace OSPractice.App;

/// <summary>The CPU Scheduling screen. Port of PracticeView in macos/PracticeApp.swift.</summary>
public sealed class SchedulingPractice : PracticeScreen
{
    private readonly PracticeLog log;
    private Guid attemptID = Guid.NewGuid();
    private Algorithm algorithm = Algorithm.Rr;

    public SchedulingPractice(PracticeLog log) => this.log = log;

    public override Lecture Lecture => Lecture.Scheduling;
    private Exercise exercise = Exercise.Example(Algorithm.Rr);
    private HashSet<InputColumn> columns = [InputColumn.Queue];
    private bool usesExample = true;
    private int randomCount = 4;
    private QueuePolicy[] feedbackPolicies = Algorithm.Feedback.DefaultQueuePolicies();
    private QueuePolicy[] staticPolicies = Algorithm.Fixed.DefaultQueuePolicies();
    private Simulation simulation = Simulation.Run(Algorithm.Rr, Exercise.Example(Algorithm.Rr).Jobs);
    private Dictionary<string, int> answers = [];
    private Dictionary<string, int> checkedAnswers = [];
    private List<(string Step, int? Previous)> history = [];
    private string? selectedStep;
    private bool hintVisible;
    private bool deferFeedback;
    private int? rejected;
    private bool solutionVisible;
    private ScrollViewer? ganttScroll;
    private FrameworkElement? activeSlot;
    private string? lastCenteredStep;
    private bool scrollToStart;

    private Job[] Jobs => ProblemTable.Inputs(exercise.Jobs, columns, algorithm);
    private InputColumn[] OptionalColumns => InputColumnInfo.All.Where(c => c.AppliesTo(algorithm)).ToArray();
    private IReadOnlyList<Segment> Steps => simulation.Segments;
    private QueuePolicy[] ConfiguredPolicies =>
        algorithm.IsFeedback() ? feedbackPolicies : algorithm.IsStaticQueue() ? staticPolicies : algorithm.DefaultQueuePolicies();
    private Segment? NextStep => selectedStep is not null
        ? Steps.FirstOrDefault(s => s.Id == selectedStep)
        : Steps.FirstOrDefault(s => !answers.ContainsKey(s.Id));
    private List<Segment> Errors => Steps.Where(s => checkedAnswers.TryGetValue(s.Id, out var a) && Encode(s.Process) != a).ToList();
    private bool IsSolved => deferFeedback ? checkedAnswers.Count == Steps.Count && Errors.Count == 0 : answers.Count == Steps.Count;
    private bool ShowsPriority => columns.Contains(InputColumn.Priority);
    private bool ShowsQueue => algorithm.IsStaticQueue() && columns.Contains(InputColumn.Queue);

    private PracticeProgress Progress
    {
        get
        {
            var next = NextStep;
            var cutoff = next?.Start ?? simulation.End;
            if (solutionVisible)
                return PracticeProgress.Replay(Jobs, algorithm, [], 0, ShowsPriority, simulation.QueuePolicies);
            var placed = Steps.TakeWhile(s => s.Id != next?.Id)
                .Where(s => answers.ContainsKey(s.Id)).Select(s => (s, answers[s.Id])).ToList();
            return PracticeProgress.Replay(Jobs, algorithm, placed, cutoff, ShowsPriority, simulation.QueuePolicies);
        }
    }

    public override void ShowLectureQuestions() => LectureQuestionBrowser.Show(LoadLectureQuestion);

    public override Attempt Snapshot() => Attempt.ForCpu(new CpuAttempt(
        algorithm,
        exercise,
        [.. columns],
        [.. ConfiguredPolicies],
        usesExample,
        new Dictionary<string, int>(answers),
        new Dictionary<string, int>(checkedAnswers),
        history.Select(h => new CpuPlacement(h.Step, h.Previous)).ToList(),
        deferFeedback));

    private void Record(string? mistake = null) =>
        log.Save(attemptID, Snapshot(), IsSolved, $"{answers.Count} / {Steps.Count} blocks", mistake, solutionVisible);

    public override void Restore(PracticeRecord record, bool retry)
    {
        if (record.Attempt.Cpu is not { } a) return;
        algorithm = a.Algorithm;
        exercise = a.Exercise;
        usesExample = a.Example;
        columns = [.. a.Columns];
        if (algorithm.IsFeedback()) feedbackPolicies = [.. a.Policies];
        if (algorithm.IsStaticQueue()) staticPolicies = [.. a.Policies];
        deferFeedback = a.Deferred;
        RebuildSchedule();
        if (!retry)
        {
            attemptID = record.Id;
            answers = new Dictionary<string, int>(a.Answers);
            checkedAnswers = new Dictionary<string, int>(a.Checked);
            history = a.Edits.Select(e => (e.Step, e.Previous)).ToList();
            selectedStep = Errors.FirstOrDefault()?.Id;
            Render();
        }
    }

    protected override UIElement Build()
    {
        var progress = Progress;
        var tablePanel = Panel(V(13,
            TableControls(),
            algorithm.HasConfigurableQueues() ? new UIElement[] { Divider(), QueueControls() } : null,
            Divider(),
            ProcessTable(progress)));
        var bursts = progress.Bursts.Select(b => b.Count > 0 ? b[^1] : 0).ToList();
        var metrics = MetricsBar.Create(
            Lecture.Scheduling,
            (Glyphs.Clock, "Current time", $"{(solutionVisible ? simulation.End : NextStep?.Start ?? simulation.End)} ms"),
            (Glyphs.CheckCircle, "Finished", $"{(solutionVisible ? Jobs.Length : bursts.Count(b => b <= 0))} / {Jobs.Length}"),
            (Glyphs.Hourglass, "Burst remaining", $"{(solutionVisible ? 0 : bursts.Sum(b => Math.Max(0, b)))} ms"));
        return V(16, Heading(), metrics, tablePanel, Timeline(progress), solutionVisible || IsSolved ? Results() : null);
    }

    private UIElement Heading()
    {
        var menu = MenuButton.Create("Change method", AlgorithmInfo.All.Select(mode => (mode.Title(), mode == algorithm, (Action)(() =>
        {
            algorithm = mode;
            if (usesExample) LoadExample(); else RebuildSchedule();
        }))), tip: "Choose a scheduling algorithm");
        var rule = (ShowsPriority ? "Within each ready queue, lower priority numbers go first. Use the scheduling rule for equal priorities. " : "") + algorithm.Rule();
        return V(10,
            H(14, V(5, Text(algorithm.Title(), 29, FontWeights.Bold), Text(exercise.Title, 14, color: Theme.Muted)), Spacer, menu),
            Text(rule, 13, color: Theme.Muted, wrap: true));
    }

    private UIElement TableControls()
    {
        var checks = OptionalColumns.Select(column => (UIElement)Check(column.Title(), columns.Contains(column), enabled =>
        {
            if (enabled) columns.Add(column); else columns.Remove(column);
            RebuildSchedule();
        }, tip: column.DefaultDescription()));
        var defaults = OptionalColumns.Where(c => !columns.Contains(c)).Select(c => c.DefaultDescription()).ToList();
        return V(10,
            H(10, Text("Problem table", 17, FontWeights.Bold), Spacer,
                Stepper($"{randomCount} processes", randomCount, 1, ProblemTable.ProcessLimit, v => { randomCount = v; Render(); }, "Number of rows to generate"),
                Primary("Random table", Glyphs.Shuffle, () =>
                {
                    usesExample = false;
                    exercise = new Exercise("Random problem", ProblemTable.Random(randomCount));
                    RebuildSchedule();
                }),
                Outline("Edit table", Glyphs.Pencil, () => TableEditor.Show(exercise.Jobs, columns, OptionalColumns, (jobs, saved) =>
                {
                    columns = saved;
                    usesExample = false;
                    exercise = new Exercise("Custom problem", jobs);
                    RebuildSchedule();
                }))),
            H(12, Caption("Optional columns"), checks, Spacer),
            defaults.Count > 0 ? Text(string.Join(" ", defaults), 12, color: Theme.Muted, wrap: true) : null);
    }

    private UIElement QueueControls()
    {
        var policies = ConfiguredPolicies;
        var pills = policies.Select((policy, queue) => (UIElement)Box(Mono($"Q{queue} · {policy.Label}", 11, color: Theme.Blue),
            Theme.Blue, 0.08, 5, new Thickness(8, 5, 8, 5)));
        return H(9, Text("Queue policies", 12, FontWeights.SemiBold), pills, Spacer,
            Outline("Edit queues", Glyphs.Sliders, () => QueueEditor.Show(algorithm, ConfiguredPolicies, saved =>
            {
                if (algorithm.IsFeedback()) feedbackPolicies = saved; else staticPolicies = saved;
                RebuildSchedule();
            })));
    }

    private UIElement ProcessTable(PracticeProgress progress)
    {
        var jobs = Jobs;
        UIElement Row(UIElement first, UIElement? arrival, UIElement? priority, UIElement? queue, UIElement burst)
        {
            var grid = new Grid();
            void Column(UIElement? element, double width)
            {
                if (element is null) return;
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width > 0 ? new GridLength(width + 12) : new GridLength(1, GridUnitType.Star) });
                Grid.SetColumn(element, grid.ColumnDefinitions.Count - 1);
                grid.Children.Add(element);
            }
            Column(first, 86);
            Column(arrival, 103);
            Column(priority, 72);
            Column(queue, 65);
            Column(burst, 0);
            return grid;
        }
        TextBlock HeaderText(string text) => Text(text, 12, FontWeights.SemiBold, Theme.Muted);
        var header = Row(HeaderText("Process"),
            columns.Contains(InputColumn.Arrival) ? HeaderText("Arrival Time") : null,
            ShowsPriority ? HeaderText("Priority") : null,
            ShowsQueue ? HeaderText("Queue") : null,
            HeaderText("Burst Time (ms)")).With(h => ((Grid)h).Margin = new Thickness(9, 0, 9, 0));

        var rows = new StackPanel();
        for (var index = 0; index < jobs.Length; index++)
        {
            var job = jobs[index];
            var row = Row(ProcessPill(index),
                columns.Contains(InputColumn.Arrival) ? Mono($"{job.Arrival}") : null,
                ShowsPriority ? Mono($"{job.Priority}") : null,
                ShowsQueue ? Mono($"Q{job.Group}") : null,
                BurstValues(progress.Bursts[index]));
            rows.Children.Add(new Border
            {
                Child = row, Height = 30, Padding = new Thickness(9, 0, 9, 0), Margin = new Thickness(0, 0, 0, 2),
                CornerRadius = new CornerRadius(6),
                Background = index % 2 == 0 ? Theme.Brush(Theme.Paper) : Brushes.Transparent,
            });
        }
        var scroll = new ScrollViewer { Content = rows, MaxHeight = 158, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        return V(7, header, scroll);
    }

    private static UIElement BurstValues(IReadOnlyList<int> values)
    {
        var items = new List<UIElement>();
        if (values.Count > 7) items.Add(Text("…", color: Theme.Muted));
        var shown = values.Skip(Math.Max(0, values.Count - 7)).ToList();
        for (var i = 0; i < shown.Count; i++)
        {
            var value = shown[i];
            var latest = i == shown.Count - 1;
            var text = Text($"{value}", 13, latest ? FontWeights.Bold : FontWeights.Normal,
                latest ? (value == 0 ? Theme.Green : Theme.Ink) : Theme.Muted, mono: true).Margin(3, 0, 3, 0);
            if (latest)
            {
                text.Named($"{value} milliseconds remaining");
                items.Add(text);
                continue;
            }
            var cell = new Grid();
            cell.Children.Add(text);
            cell.Children.Add(new Line
            {
                X1 = 3, Y1 = 15, X2 = 17, Y2 = 3, Stroke = Theme.Brush(Theme.Red, 0.77), StrokeThickness = 1.5,
                IsHitTestVisible = false,
            });
            cell.Named($"{value} milliseconds previously remaining");
            items.Add(cell);
        }
        return H(10, items);
    }

    private UIElement Timeline(PracticeProgress progress)
    {
        var next = NextStep;
        var header = H(0,
            V(4, Text(solutionVisible ? "Final Gantt chart" : "Gantt chart", 19, FontWeights.Bold),
                Text(solutionVisible ? "The completed schedule. Time labels are in ms." : "Time labels appear as you place each block. Long intervals are compressed.", 12, color: Theme.Muted)),
            Spacer,
            !solutionVisible ? Box(Mono($"{answers.Count} / {Steps.Count} filled", color: Theme.Blue), Theme.Blue, 0.08, 14, new Thickness(10, 6, 10, 6)).Margin(0, 0, 8, 0) : null,
            Outline(solutionVisible ? "Back to practice" : "Show final answer", solutionVisible ? Glyphs.Back : Glyphs.Eye, () =>
            {
                solutionVisible = !solutionVisible;
                if (solutionVisible) Record();
                scrollToStart = solutionVisible;
                Render();
            }));

        activeSlot = null;
        var lanes = new StackPanel { Margin = new Thickness(0, 3, 0, 3) };
        for (var lane = 0; lane < algorithm.LaneCount(); lane++)
        {
            var laneSteps = Steps.Where(s => s.Lane == lane).ToList();
            var slots = new StackPanel { Orientation = Orientation.Horizontal };
            for (var index = 0; index < laneSteps.Count; index++)
            {
                var revealStart = index == 0 || answers.ContainsKey(laneSteps[index - 1].Id);
                slots.Children.Add(Slot(laneSteps[index], revealStart, next));
            }
            var revealEnd = solutionVisible || (laneSteps.Count > 0 && answers.ContainsKey(laneSteps[^1].Id));
            var label = Mono(algorithm.LaneCount() == 1 ? "CPU" : $"CPU {lane}\nQ{lane}", 10, color: Theme.Muted);
            label.Width = 37;
            label.Height = 48;
            label.VerticalAlignment = VerticalAlignment.Top;
            var end = TimeLabel(simulation.End, revealEnd);
            end.Margin = new Thickness(0, 51, 0, 0);
            end.VerticalAlignment = VerticalAlignment.Top;
            var laneRow = H(9, label, H(0, slots, end));
            laneRow.Margin = new Thickness(0, lane == 0 ? 0 : 10, 0, 0);
            foreach (UIElement child in laneRow.Children) ((FrameworkElement)child).VerticalAlignment = VerticalAlignment.Top;
            lanes.Children.Add(laneRow);
        }
        var previousOffset = ganttScroll?.HorizontalOffset ?? 0;
        ganttScroll = HorizontalScroll(lanes);
        var scroll = ganttScroll;
        var slot = activeSlot;
        var stepId = next?.Id;
        var toStart = scrollToStart;
        scrollToStart = false;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (toStart) scroll.ScrollToHorizontalOffset(0);
            else if (slot is not null && stepId != lastCenteredStep && scroll.IsLoaded)
            {
                var x = slot.TransformToAncestor(lanes).Transform(new Point(0, 0)).X;
                scroll.ScrollToHorizontalOffset(Math.Max(0, x + slot.ActualWidth / 2 - scroll.ViewportWidth / 2));
            }
            else scroll.ScrollToHorizontalOffset(previousOffset);
            lastCenteredStep = stepId;
        });

        var items = new List<UIElement?> { header, scroll };
        if (!solutionVisible)
        {
            items.Add(Divider());
            items.Add(ProcessPicker(progress, next));
            if (algorithm.UsesQueueView() && next is not null)
                items.Add(QueuePanel(deferFeedback ? progress.Queues : next.Snapshot.Queues, progress, next));
            if (rejected is not null || checkedAnswers.Count > 0 || IsSolved) items.Add(FeedbackBanner(next));
            if (hintVisible && next is not null)
                items.Add(Text((ShowsPriority ? "Compare priority numbers first within the queue. " : "") + algorithm.Hint(next), 12, color: Theme.Muted, wrap: true));
            items.Add(Wrap(8, TimelineActions(next)));
        }
        return Panel(V(14, items));
    }

    private IEnumerable<UIElement> TimelineActions(Segment? next)
    {
        yield return Outline("Undo", Glyphs.Undo, Undo, history.Count > 0);
        yield return Outline("Reset", Glyphs.Reset, () => { ClearAnswers(); Render(); }, answers.Count > 0 || rejected is not null || solutionVisible);
        if (!deferFeedback && next is not null)
            yield return Outline(hintVisible ? "Hide hint" : "Show hint", Glyphs.Lightbulb, () => { hintVisible = !hintVisible; Render(); });
        if (deferFeedback)
            yield return Primary("Check answer", Glyphs.CheckCircle, CheckAnswer, answers.Count == Steps.Count).Margin(12, 0, 0, 0);
    }

    private static TextBlock TimeLabel(int time, bool visible)
    {
        var label = Mono($"{time}", 10, color: Theme.Muted);
        label.Opacity = visible ? 1 : 0;
        return label;
    }

    private UIElement Slot(Segment step, bool revealStart, Segment? next)
    {
        var active = !solutionVisible && next?.Id == step.Id;
        int? attempt = active ? rejected : null;
        int? placed = answers.TryGetValue(step.Id, out var p) ? p : null;
        int? value = solutionVisible ? Encode(step.Process) : attempt ?? placed;
        var wrong = !solutionVisible && (attempt is not null || (checkedAnswers.TryGetValue(step.Id, out var c) && c != Encode(step.Process)));
        var correct = solutionVisible || (!deferFeedback && placed is not null) || (checkedAnswers.TryGetValue(step.Id, out var c2) && c2 == Encode(step.Process));
        var revealRange = solutionVisible || placed is not null;
        var width = TimelineWidth(step);
        var fill = wrong ? Theme.Brush(Theme.Red, 0.13) : value is int v ? Theme.Brush(Theme.Tint(v), 0.11) : Theme.Brush(Theme.Paper);
        var outline = wrong ? Theme.Red : active ? Theme.Blue : correct ? Theme.Green : Theme.LineColor;
        var outlineOpacity = !wrong && !active && correct ? 0.40 : 1;

        var face = new Grid { Height = 46 };
        face.Children.Add(new Rectangle
        {
            RadiusX = 7, RadiusY = 7, Fill = fill, Stroke = Theme.Brush(outline, outlineOpacity),
            StrokeThickness = wrong || active ? 1.6 : 1,
            StrokeDashArray = value is null && !active ? [4, 3] : null,
        });
        if (value is int shown)
        {
            var text = Text(ShortName(shown, width), width < 32 ? 10 : 12, FontWeights.Bold, wrong ? Theme.Red : Theme.Tint(shown), mono: true);
            text.HorizontalAlignment = HorizontalAlignment.Center;
            var content = wrong && width >= 52 ? (UIElement)H(3, text, Glyph(Glyphs.Error, 10, Theme.Red)) : text;
            if (content is FrameworkElement fe) fe.HorizontalAlignment = HorizontalAlignment.Center;
            face.Children.Add(content);
        }
        else if (active)
        {
            face.Children.Add(Glyph(Glyphs.Plus, 13, Theme.Blue).With(g => g.HorizontalAlignment = HorizontalAlignment.Center));
        }
        var description = revealRange ? $"{step.Start} to {step.End} milliseconds" : "Unfilled slot";
        var button = Plain(face, () => { selectedStep = step.Id; hintVisible = false; Render(); },
            enabled: !solutionVisible && deferFeedback && placed is not null,
            automation: $"{description}, {(value is int n ? ProcessName(n) : "empty")}{(wrong ? ", incorrect" : "")}");
        button.ToolTip = revealRange ? $"CPU {step.Lane} · {step.Start}–{step.End} ms" : $"CPU {step.Lane} · Unfilled slot";
        ToolTipService.SetShowOnDisabled(button, true);
        if (active) activeSlot = button;
        var cell = V(5, button, TimeLabel(step.Start, solutionVisible || revealStart));
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        cell.Width = Math.Max(0, width);
        cell.Margin = new Thickness(0);
        var holder = new Border { Width = Math.Max(0, width), Padding = new Thickness(0, 0, 3, 0), Child = cell };
        cell.Width = Math.Max(0, width - 3);
        if (active && attempt is not null) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Shake(button));
        return holder;
    }

    private UIElement FeedbackBanner(Segment? next)
    {
        var errors = Errors;
        var first = errors.FirstOrDefault();
        var tone = rejected is not null || first is not null ? Theme.Red : IsSolved ? Theme.Green : Theme.Blue;
        string heading, detail;
        if (rejected is int r && next is not null)
        {
            heading = $"{ProcessName(r)} doesn’t run here";
            detail = $"Try a different choice for the slot starting at {next.Start} ms.";
        }
        else if (first is not null)
        {
            heading = $"{errors.Count} {(errors.Count == 1 ? "block needs" : "blocks need")} another look";
            detail = $"{ProcessName(answers.GetValueOrDefault(first.Id, -1))} is out of place at {first.Start} ms{(algorithm.LaneCount() > 1 ? $" on CPU {first.Lane}" : "")}. Select a red block to revise it.";
        }
        else
        {
            heading = IsSolved ? "Schedule correct" : "Checked blocks are correct";
            detail = IsSolved ? "Compare the process timings below." : "Choose another block to revise or check again.";
        }
        return Banner(tone, heading, detail);
    }

    public static UIElement Banner(Color tone, string heading, string detail)
    {
        var glyph = Glyph(tone == Theme.Red ? Glyphs.Error : Glyphs.CheckCircle, 14, tone);
        glyph.VerticalAlignment = VerticalAlignment.Top;
        glyph.Margin = new Thickness(0, 1, 0, 0);
        var body = V(3, Text(heading, 13, FontWeights.Bold, tone), Text(detail, 12, color: Theme.Ink, wrap: true));
        var row = new DockPanel();
        DockPanel.SetDock(glyph, Dock.Left);
        row.Children.Add(glyph);
        body.Margin = new Thickness(9, 0, 0, 0);
        row.Children.Add(body);
        return Box(row, tone, 0.08, 8, new Thickness(11)).Named($"{heading}. {detail}");
    }

    private UIElement ProcessPicker(PracticeProgress progress, Segment? next)
    {
        var title = next is not null
            ? H(10, Text("Pick the next process", 15, FontWeights.Bold),
                Mono($"{next.Start} ms{(algorithm.LaneCount() > 1 ? $" · CPU {next.Lane}" : "")}", 11, color: Theme.Blue))
            : (UIElement)Text(deferFeedback && !IsSolved ? "All slots filled. Check your answer." : "All slots filled.", 14, FontWeights.SemiBold);
        var toggle = Check("Check only at the end", deferFeedback, value => { deferFeedback = value; ClearAnswers(); Render(); },
            enabled: answers.Count == 0, tip: "Choose before the first placement. Reset to change feedback mode.");
        var buttons = new List<UIElement>();
        for (var process = 0; process < Jobs.Length; process++)
            buttons.Add(PickButton(process, next is not null && (deferFeedback || progress.Bursts[process][^1] != 0)));
        if (Steps.Any(s => s.Process is null)) buttons.Add(PickButton(-1, next is not null));
        return V(8, H(10, title, Spacer, toggle), HorizontalScroll(H(7, buttons).Margin(0, 2, 0, 2)));
    }

    private Button PickButton(int process, bool enabled)
    {
        var color = rejected == process ? Theme.Red : Theme.Tint(process);
        var face = new Border
        {
            MinWidth = 54, MinHeight = 32, Padding = new Thickness(5, 0, 5, 0),
            Background = Theme.Brush(color, 0.09), BorderBrush = Theme.Brush(color, 0.45), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Child = Text(ProcessName(process), 13, FontWeights.Bold, color, mono: true).With(t => t.HorizontalAlignment = HorizontalAlignment.Center),
        };
        var button = Plain(face, () => Choose(process), enabled, $"Place {ProcessName(process)} in the current slot", "PickerButton");
        if (rejected == process) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Shake(button));
        return button;
    }

    private UIElement QueuePanel(int[][] queues, PracticeProgress progress, Segment step)
    {
        var items = new List<UIElement?>
        {
            H(10, Text(simulation.QueueNames.Count == 1 ? "Ready queue" : "Ready queues", 14, FontWeights.Bold),
                algorithm == Algorithm.TimeShare ? Text(step.Start % 10 < 8 ? "Q0 time window" : "Q1 time window", 11, color: Theme.Muted) : null),
        };
        for (var queue = 0; queue < simulation.QueueNames.Count; queue++)
        {
            var entries = queues[queue].Select(process => (UIElement)Box(H(5,
                Text(ProcessName(process), 11, FontWeights.Bold, Theme.Tint(process), mono: true),
                Mono($"{(progress.Bursts[process].Count > 0 ? progress.Bursts[process][^1] : Jobs[process].Burst)} ms", 11, color: Theme.Muted)),
                Theme.Tint(process), 0.11, 5, new Thickness(8, 5, 8, 5))).ToList();
            if (entries.Count == 0) entries.Add(Text("Empty", 12, color: Theme.Muted));
            var row = H(9,
                simulation.QueueNames.Count > 1 ? Mono(simulation.QueueNames[queue], 10, color: Theme.Muted).Width(122) : null,
                HorizontalScroll(H(6, entries)).With(s => s.MinHeight = 23));
            items.Add(Box(row, Theme.Paper, 1, 7, new Thickness(8, 4, 8, 4)));
        }
        return V(7, items);
    }

    private UIElement Results()
    {
        var inputs = Jobs;
        var rows = inputs.Select((job, i) => simulation.Metrics(i, job)).ToList();
        var grid = new Grid();
        for (var c = 0; c < 4; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        void Cell(UIElement element, int row, int column)
        {
            if (element is FrameworkElement fe) fe.Margin = new Thickness(0, row == 0 ? 0 : 9, 22, 0);
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }
        grid.RowDefinitions.Add(new RowDefinition());
        string[] headings = ["Process", "Turnaround calculation", "Waiting calculation", "Response"];
        for (var c = 0; c < headings.Length; c++) Cell(Caption(headings[c]), 0, c);
        for (var i = 0; i < rows.Count; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition());
            var input = inputs[i];
            var metric = rows[i];
            var completion = metric.Turnaround + input.Arrival;
            Cell(Mono(ProcessName(i), color: Theme.Tint(i)), i + 1, 0);
            Cell(Mono($"{completion} − {input.Arrival} = {metric.Turnaround} ms"), i + 1, 1);
            Cell(Mono($"{metric.Turnaround} − {input.Burst} = {metric.Waiting} ms"), i + 1, 2);
            Cell(Mono($"{metric.Response} ms"), i + 1, 3);
        }
        return Panel(V(14,
            V(5, Text("Worked timings", 19, FontWeights.Bold),
                Text("Completion time is the end of the process’s last block. All values are in milliseconds.", 12, color: Theme.Muted)),
            Box(V(6, Mono("Turnaround time = Completion time − Arrival time"), Mono("Waiting time = Turnaround time − Total burst time")),
                Theme.Paper, 1, 8, new Thickness(11)),
            grid,
            Divider(),
            AverageCalculation("Average waiting time", "waiting times", rows.Select(r => r.Waiting).ToList()),
            AverageCalculation("Average turnaround time", "turnaround times", rows.Select(r => r.Turnaround).ToList())));
    }

    /// <summary>averageCalculation in macos/PracticeApp.swift, including its = / ≈ rule.</summary>
    public static UIElement AverageCalculation(string title, string metricName, IReadOnlyList<int> values, string countName = "processes", string unit = "ms")
    {
        var total = values.Sum();
        var terms = string.Join(" + ", values);
        var relation = total * 100 % values.Count == 0 ? "=" : "≈";
        return V(4,
            Text(title, 13, FontWeights.Bold),
            Text($"Sum of {metricName} ÷ Number of {countName}", 12, color: Theme.Muted),
            Mono($"({terms}) ÷ {values.Count} = {total} ÷ {values.Count} {relation} {FormatAverage(total, values.Count)} {unit}").With(t => t.TextWrapping = TextWrapping.Wrap));
    }

    /// <summary>Formats like Swift's .number.precision(.fractionLength(0...2)).</summary>
    public static string FormatAverage(int total, int count) =>
        Math.Round((double)total / count, 2, MidpointRounding.ToEven).ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);

    private double TimelineWidth(Segment step) =>
        simulation.TimelinePositions.GetValueOrDefault(step.End) - simulation.TimelinePositions.GetValueOrDefault(step.Start);

    private static Border ProcessPill(int process) => new()
    {
        Child = Text(ProcessName(process), 12, FontWeights.Bold, Theme.Tint(process), mono: true),
        Padding = new Thickness(9, 5, 9, 5),
        CornerRadius = new CornerRadius(5),
        Background = Theme.Brush(Theme.Tint(process), 0.12),
        HorizontalAlignment = HorizontalAlignment.Left,
    };

    private static string ShortName(int process, double width) => process == -1 && width < 49 ? "–" : ProcessName(process);
    private static string ProcessName(int process) => process == -1 ? "Idle" : $"P{process + 1}";
    private static int Encode(int? process) => process ?? -1;

    private void Choose(int process)
    {
        if (NextStep is not { } step) return;
        if (!deferFeedback && process != Encode(step.Process))
        {
            Record($"At {step.Start} ms, {ProcessName(process)} was incorrect.");
            rejected = process;
            Render();
            return;
        }
        rejected = null;
        Place(process, step.Id);
        Render();
    }

    private void Place(int process, string step)
    {
        history.Add((step, answers.TryGetValue(step, out var previous) ? previous : null));
        answers[step] = process;
        checkedAnswers.Remove(step);
        selectedStep = null;
        hintVisible = false;
        Record();
    }

    private void Undo()
    {
        if (history.Count == 0) return;
        var change = history[^1];
        history.RemoveAt(history.Count - 1);
        if (change.Previous is int previous) answers[change.Step] = previous; else answers.Remove(change.Step);
        checkedAnswers.Remove(change.Step);
        selectedStep = deferFeedback ? change.Step : null;
        rejected = null;
        hintVisible = false;
        Record();
        Render();
    }

    private void CheckAnswer()
    {
        checkedAnswers = new Dictionary<string, int>(answers);
        Record(Errors.Count == 0 ? null : "Incorrect blocks at " + string.Join(", ", Errors.Select(e => $"{e.Start} ms")));
        selectedStep = Errors.FirstOrDefault()?.Id ?? Steps.FirstOrDefault(s => !answers.ContainsKey(s.Id))?.Id;
        hintVisible = false;
        Render();
    }

    private void ClearAnswers()
    {
        attemptID = Guid.NewGuid();
        answers = [];
        checkedAnswers = [];
        history = [];
        selectedStep = null;
        rejected = null;
        hintVisible = false;
        solutionVisible = false;
    }

    /// <summary>Drives the exercise flows used in the smoke test and records anything that does not behave as expected.</summary>
    public List<string> Smoke(Action<string> capture)
    {
        var failures = new List<string>();
        void Expect(bool condition, string what) { if (!condition) failures.Add("CPU Scheduling: " + what); }

        LoadLectureQuestion(LectureQuestion.Scheduling.Single(q => q.Slide == 103));
        Expect(Steps.Count == 8, "slide 103 has eight Round Robin blocks");
        Choose(2);
        Expect(rejected == 2 && answers.Count == 0, "a wrong process is rejected in immediate mode");
        foreach (var step in Steps.ToList()) Choose(Encode(step.Process));
        Expect(IsSolved && rejected is null, "placing the answer key solves the chart");
        capture("cpu-scheduling-solved");
        Undo();
        Expect(answers.Count == Steps.Count - 1 && !IsSolved, "Undo removes the last block");

        LoadLectureQuestion(LectureQuestion.Scheduling.Single(q => q.Slide == 159));
        deferFeedback = true;
        ClearAnswers();
        foreach (var step in Steps.ToList()) Choose(0);
        CheckAnswer();
        Expect(Errors.Count > 0 && selectedStep is not null, "end-only check flags wrong blocks");
        capture("cpu-scheduling-end-only-checked");
        deferFeedback = false;
        LoadExample();
        return failures;
    }

    private void LoadLectureQuestion(LectureQuestion question)
    {
        usesExample = false;
        algorithm = question.Algorithm;
        columns = question.Columns.ToHashSet();
        exercise = new Exercise($"{question.Title} · Slide {question.Slide}", question.Jobs);
        if (algorithm.IsFeedback()) feedbackPolicies = algorithm.DefaultQueuePolicies();
        RebuildSchedule();
    }

    private void LoadExample()
    {
        usesExample = true;
        exercise = Exercise.Example(algorithm);
        if (exercise.Jobs.Any(j => j.Arrival != 0)) columns.Add(InputColumn.Arrival); else columns.Remove(InputColumn.Arrival);
        if (algorithm.IsStaticQueue()) columns.Add(InputColumn.Queue);
        RebuildSchedule();
    }

    private void RebuildSchedule()
    {
        ClearAnswers();
        simulation = Simulation.Run(algorithm, Jobs, ShowsPriority, ConfiguredPolicies);
        scrollToStart = true;
        lastCenteredStep = null;
        Render();
    }
}

/// <summary>TableEditor in macos/PracticeApp.swift.</summary>
public static class TableEditor
{
    public static void Show(IReadOnlyList<Job> jobs, ISet<InputColumn> initialColumns, InputColumn[] options, Action<Job[], HashSet<InputColumn>> onSave)
    {
        var rows = jobs.Select(j => new ProblemRow(j)).ToList();
        var columns = initialColumns.ToHashSet();
        Window? window = null;
        var sheet = new SheetContent(self =>
        {
            var active = columns.Intersect(options).ToHashSet();
            var parsed = rows.Select(r => r.ToJob(active)).ToList();
            var valid = parsed.All(j => j is not null);
            var ranges = new List<string> { "Burst 1–999 ms." };
            if (active.Contains(InputColumn.Arrival)) ranges.Add("Arrival 0–999 ms.");
            if (active.Contains(InputColumn.Priority)) ranges.Add("Priority 1–99.");
            var range = string.Join(" ", ranges);

            UIElement Header()
            {
                var grid = EditorGrid(active);
                AddCell(grid, Caption("Process"), 0);
                var c = 1;
                if (active.Contains(InputColumn.Arrival)) AddCell(grid, Caption("Arrival (ms)"), c++);
                AddCell(grid, Caption("Burst (ms)"), c++);
                if (active.Contains(InputColumn.Priority)) AddCell(grid, Caption("Priority"), c++);
                if (active.Contains(InputColumn.Queue)) AddCell(grid, Caption("Queue"), c++);
                return grid;
            }

            var list = new StackPanel();
            for (var index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                var label = $"P{index + 1}";
                var grid = EditorGrid(active);
                AddCell(grid, Mono(label), 0);
                var c = 1;
                if (active.Contains(InputColumn.Arrival))
                    AddCell(grid, SheetContent.TextField($"{row.Id}-a", row.Arrival, v => { row.Arrival = v; self.Render(); }, $"{label} arrival time"), c++);
                AddCell(grid, SheetContent.TextField($"{row.Id}-b", row.Burst, v => { row.Burst = v; self.Render(); }, $"{label} burst time"), c++);
                if (active.Contains(InputColumn.Priority))
                    AddCell(grid, SheetContent.TextField($"{row.Id}-p", row.Priority, v => { row.Priority = v; self.Render(); }, $"{label} priority"), c++);
                if (active.Contains(InputColumn.Queue))
                {
                    var picker = new ComboBox { ItemsSource = new[] { "Q0 · Foreground", "Q1 · Background" }, SelectedIndex = row.Group, MinHeight = 26 };
                    picker.Named($"{label} queue");
                    picker.SelectionChanged += (_, _) => row.Group = picker.SelectedIndex;
                    AddCell(grid, picker, c++);
                }
                var remove = Plain(Glyph(Glyphs.Minus, 13, Theme.Muted).With(g => { g.Width = 28; g.TextAlignment = TextAlignment.Center; }),
                    () => { rows.Remove(row); self.Render(); }, rows.Count > 1, $"Remove {label}");
                AddCell(grid, remove, grid.ColumnDefinitions.Count - 1);
                list.Children.Add(Box(grid, parsed[index] is null ? Theme.Red : Colors.Transparent, parsed[index] is null ? 0.08 : 0, 5,
                    new Thickness(0, 2, 0, 2)).Margin(0, 0, 0, 6));
            }
            var defaults = options.Where(c => !columns.Contains(c)).Select(c => c.DefaultDescription()).ToList();
            var optionChecks = options.Select(column => (UIElement)Check(column.Title(), columns.Contains(column), enabled =>
            {
                if (enabled) columns.Add(column); else columns.Remove(column);
                self.Render();
            }, tip: column.DefaultDescription()));

            return V(15,
                V(5, Text("Edit process table", 23, FontWeights.Bold),
                    Text("Enter your question’s values. Use this table to build a new Gantt chart.", 13, color: Theme.Muted)),
                H(15, Caption("Optional columns"), optionChecks),
                defaults.Count > 0 ? Text(string.Join(" ", defaults), 12, color: Theme.Muted, wrap: true) : null,
                Header(),
                new ScrollViewer { Content = list, MaxHeight = 240, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
                Outline("Add process", Glyphs.Plus, () => { rows.Add(new ProblemRow()); self.Render(); }, rows.Count < ProblemTable.ProcessLimit),
                Text(valid ? range : "Check the highlighted rows. " + range, 12, color: valid ? Theme.Muted : Theme.Red, wrap: true),
                Divider(),
                H(8, Text($"{rows.Count} of {ProblemTable.ProcessLimit} processes", 12, color: Theme.Muted), Spacer,
                    Outline("Cancel", null, () => window!.Close()),
                    Primary("Use this table", null, () =>
                    {
                        onSave(parsed.Select(j => j!).ToArray(), columns);
                        window!.Close();
                    }, valid && rows.Count > 0)));
        });
        sheet.Padding = new Thickness(25);
        sheet.Render();
        window = Sheet("Edit process table", sheet, 600, Colors.White);
        window.ShowDialog();
    }

    private static Grid EditorGrid(ISet<InputColumn> active)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(75) });
        var fields = 1 + (active.Contains(InputColumn.Arrival) ? 1 : 0) + (active.Contains(InputColumn.Priority) ? 1 : 0) + (active.Contains(InputColumn.Queue) ? 1 : 0);
        for (var i = 0; i < fields; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        return grid;
    }

    private static void AddCell(Grid grid, UIElement element, int column)
    {
        if (element is FrameworkElement fe && column > 0 && column < grid.ColumnDefinitions.Count - 1) fe.Margin = new Thickness(0, 0, 12, 0);
        Grid.SetColumn(element, column);
        grid.Children.Add(element);
    }
}

/// <summary>QueueEditor in macos/PracticeApp.swift.</summary>
public static class QueueEditor
{
    private sealed class Row(QueuePolicy policy)
    {
        public bool RoundRobin { get; set; } = policy.Quantum is not null;
        public string Quantum { get; set; } = (policy.Quantum ?? 4).ToString();
        public QueuePolicy? Policy => !RoundRobin ? QueuePolicy.Fcfs
            : int.TryParse(Quantum.Trim(), out var q) && q is >= 1 and <= 999 ? QueuePolicy.RoundRobin(q) : null;
    }

    public static void Show(Algorithm algorithm, IReadOnlyList<QueuePolicy> policies, Action<QueuePolicy[]> onSave)
    {
        var rows = policies.Select(p => new Row(p)).ToList();
        Window? window = null;
        var sheet = new SheetContent(self =>
        {
            var parsed = rows.Select(r => r.Policy).ToList();
            var valid = parsed.All(p => p is not null);
            var items = new List<UIElement?>
            {
                Text("Edit queue policies", 23, FontWeights.Bold),
                Text("Choose a scheduling policy for each queue.", 13, color: Theme.Muted),
            };
            for (var queue = 0; queue < rows.Count; queue++)
            {
                var row = rows[queue];
                var picker = new ComboBox { ItemsSource = new[] { "Round Robin", "FCFS" }, SelectedIndex = row.RoundRobin ? 0 : 1, Width = 145, MinHeight = 26 };
                picker.Named($"Q{queue} policy");
                picker.SelectionChanged += (_, _) => { row.RoundRobin = picker.SelectedIndex == 0; self.Render(); };
                var line = H(12, Mono($"Q{queue}", 13).Width(32), picker,
                    row.RoundRobin ? new UIElement[]
                    {
                        Text("Quantum", 12),
                        SheetContent.TextField($"q{queue}", row.Quantum, v => { row.Quantum = v; self.Render(); }, $"Q{queue} quantum", 64),
                        Text("ms", color: Theme.Muted),
                    } : null,
                    Spacer);
                items.Add(Box(line, parsed[queue] is null ? Theme.Red : Theme.Paper, parsed[queue] is null ? 0.09 : 1, 7, new Thickness(8)));
            }
            items.Add(Text(valid ? "Round Robin quantum is a whole number from 1 to 999 ms." : "Enter a quantum from 1 to 999 ms for the highlighted queues.",
                12, color: valid ? Theme.Muted : Theme.Red));
            if (algorithm.IsFeedback())
                items.Add(Text("When a quantum expires, an unfinished process moves down one queue. At the lowest queue, it goes to the back of that queue.", 12, color: Theme.Muted, wrap: true));
            items.Add(Divider());
            items.Add(H(8, Spacer, Outline("Cancel", null, () => window!.Close()),
                Primary("Apply and restart", null, () => { onSave(parsed.Select(p => p!.Value).ToArray()); window!.Close(); }, valid)));
            return V(14, items);
        });
        sheet.Padding = new Thickness(25);
        sheet.Render();
        window = Sheet("Edit queue policies", sheet, 510, Colors.White);
        window.ShowDialog();
    }
}

/// <summary>LectureQuestionBrowser in macos/PracticeApp.swift: three cards per page in slide order.</summary>
public static class LectureQuestionBrowser
{
    private const int PageSize = 3;

    public static void Show(Action<LectureQuestion> onSelect)
    {
        var questions = LectureQuestion.Scheduling.OrderBy(q => q.Slide).ToList();
        var pageCount = (questions.Count + PageSize - 1) / PageSize;
        var page = 0;
        Window? window = null;
        var sheet = new SheetContent(self =>
        {
            var cards = questions.Skip(page * PageSize).Take(PageSize).Select(q => Card(q, () => { window!.Close(); onSelect(q); })).ToList();
            return V(17,
                V(5, Text("Lecture questions", 24, FontWeights.Bold),
                    Text("CPU Scheduling · Choose a question to open it in practice.", 13, color: Theme.Muted)),
                H(12, cards).With(g => g.Height = 305),
                Divider(),
                H(8, Outline("Done", null, () => window!.Close()), Spacer,
                    Mono($"Page {page + 1} of {pageCount}", 11, color: Theme.Muted).Margin(0, 0, 5, 0),
                    Outline("Previous", Glyphs.ChevronLeft, () => { page--; self.Render(); }, page > 0),
                    Outline("Next", Glyphs.ChevronRight, () => { page++; self.Render(); }, page < pageCount - 1)));
        });
        sheet.Padding = new Thickness(24);
        sheet.Render();
        window = Sheet("Lecture questions", sheet, 800, Theme.Paper);
        window.ShowDialog();
    }

    private static UIElement Card(LectureQuestion question, Action select)
    {
        var grid = new Grid();
        var showArrival = question.Columns.Contains(InputColumn.Arrival);
        var showPriority = question.Columns.Contains(InputColumn.Priority);
        var headers = new List<string> { "Process" };
        if (showArrival) headers.Add("Arrival");
        headers.Add("Burst");
        if (showPriority) headers.Add("Priority");
        for (var c = 0; c < headers.Count; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        void Cell(string text, int row, int column, bool strong)
        {
            var cell = Text(text, 10, strong ? FontWeights.SemiBold : FontWeights.Medium, row == 0 ? Theme.Muted : Theme.Ink, mono: true);
            cell.Margin = new Thickness(0, 0, 12, 3);
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, column);
            grid.Children.Add(cell);
        }
        grid.RowDefinitions.Add(new RowDefinition());
        for (var c = 0; c < headers.Count; c++) Cell(headers[c], 0, c, true);
        for (var i = 0; i < question.Jobs.Count; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition());
            var job = question.Jobs[i];
            var c = 0;
            Cell($"P{i + 1}", i + 1, c++, true);
            if (showArrival) Cell($"{job.Arrival}", i + 1, c++, false);
            Cell($"{job.Burst}", i + 1, c++, false);
            if (showPriority) Cell($"{job.Priority}", i + 1, c, false);
        }
        var practice = Primary("Practice question", null, select, automation: $"Practice {question.Title}, slide {question.Slide}");
        practice.HorizontalAlignment = HorizontalAlignment.Stretch;
        practice.HorizontalContentAlignment = HorizontalAlignment.Center;
        var body = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(practice, Dock.Bottom);
        body.Children.Add(practice);
        var top = V(8,
            Box(Text($"Slide {question.Slide}", 10, FontWeights.SemiBold, Theme.Blue, mono: true), Theme.Blue, 0.08, 9, new Thickness(7, 4, 7, 4))
                .With(b => b.HorizontalAlignment = HorizontalAlignment.Left),
            Text(question.Title, 16, FontWeights.Bold, wrap: true).With(t => t.Height = 39),
            Text(question.Prompt, 12, color: Theme.Muted, wrap: true).With(t => t.Height = 48),
            grid);
        DockPanel.SetDock(top, Dock.Top);
        body.Children.Add(top);
        return new Border
        {
            Child = body, Width = 236, Height = 299, Padding = new Thickness(13), Background = Brushes.White,
            BorderBrush = Theme.Brush(Theme.LineColor), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(13),
            VerticalAlignment = VerticalAlignment.Top,
        };
    }
}
