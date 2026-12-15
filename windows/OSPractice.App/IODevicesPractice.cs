using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using OSPractice.Core;
using static OSPractice.App.Ui;

namespace OSPractice.App;

/// <summary>The I/O Devices disk scheduling screen. Port of macos/IODevicesPractice.swift.</summary>
public sealed class IODevicesPractice : PracticeScreen
{
    private readonly PracticeLog log;
    private Guid attemptID = Guid.NewGuid();
    private DiskAlgorithm algorithm = DiskLectureQuestion.All[0].Algorithm;

    public IODevicesPractice(PracticeLog log) => this.log = log;

    public override Lecture Lecture => Lecture.IoDevices;
    private DiskProblem problem = DiskLectureQuestion.All[0].Problem;
    private bool usesLecture = true;
    private int randomCount = 9;
    private List<int> choices = [];
    private List<List<int>> history = [];
    private int? selectedStep;
    private HashSet<int> checkedSteps = [];
    private bool deferFeedback;
    private int? rejected;
    private string message = "";
    private bool hintVisible;
    private bool solutionVisible;
    private bool shakeRejected;

    private List<DiskStep> Solution => DiskScheduler.Solve(algorithm, problem);
    private DiskReplay Attempt => DiskScheduler.Replay(choices, algorithm, problem);
    private int RequestCount => problem.Requests.Count;
    private List<int> Errors
    {
        get
        {
            var valid = Attempt.Valid;
            return checkedSteps.Where(s => s < valid.Count && !valid[s]).Order().ToList();
        }
    }
    private bool IsSolved => choices.Count == RequestCount && (!deferFeedback || (checkedSteps.Count == RequestCount && Errors.Count == 0));

    /// <summary>The state the next choice is made from: before the selected step when revising, otherwise after the last choice.</summary>
    private DiskState DecisionState => selectedStep is int step
        ? DiskScheduler.Replay(choices.Take(step), algorithm, problem).State
        : Attempt.State;

    private IReadOnlyList<DiskStep> DisplayedSteps => solutionVisible ? Solution : Attempt.Steps;

    public override void ShowLectureQuestions() => DiskQuestionBrowser.Show(Load);

    public override Attempt Snapshot() => OSPractice.Core.Attempt.ForDisk(new DiskAttempt(
        algorithm,
        problem,
        usesLecture,
        [.. choices],
        history.Select(h => new List<int>(h)).ToList(),
        [.. checkedSteps],
        deferFeedback));

    private void Record(string? mistake = null, bool assisted = false) =>
        log.Save(attemptID, Snapshot(), IsSolved, $"{choices.Count} / {RequestCount} requests", mistake, assisted);

    public override void Restore(PracticeRecord record, bool retry)
    {
        if (record.Attempt.Disk is not { } a) return;
        algorithm = a.Algorithm;
        problem = a.Problem;
        usesLecture = a.Lecture;
        deferFeedback = a.Deferred;
        Reset();
        if (!retry)
        {
            attemptID = record.Id;
            choices = [.. a.Choices];
            history = a.Edits.Select(h => new List<int>(h)).ToList();
            checkedSteps = [.. a.Checked];
            selectedStep = Errors.Count > 0 ? Errors[0] : null;
        }
        Render();
    }

    protected override UIElement Build()
    {
        var displayed = DisplayedSteps;
        var displayedRequests = displayed.Select(s => s.Request).ToHashSet();
        var metrics = MetricsBar.Create(
            Lecture.IoDevices,
            (Glyphs.Scope, "Head position", $"Track {(displayed.Count > 0 ? displayed[^1].Track : problem.Start)}"),
            (Glyphs.LeftRight, "Head movement", $"{displayed.Sum(s => s.Distance)} tracks"),
            (Glyphs.Tray, "Requests left", $"{RequestCount - displayedRequests.Count}"));
        return V(16, Heading(), metrics, ProblemPanel(), DiagramPanel(), solutionVisible ? null : PracticePanel(), solutionVisible || IsSolved ? SolutionPanel() : null);
    }

    private UIElement Heading()
    {
        var menu = MenuButton.Create("Change method", DiskInfo.All.Select(mode => (mode.Title(), mode == algorithm, (Action)(() => Select(mode)))),
            tip: "Choose a disk scheduling algorithm");
        return V(10,
            H(14, V(5, Text(algorithm.Title(), 29, FontWeights.Bold), Text($"Disk scheduling · {problem.Title}", 14, color: Theme.Muted)), Spacer, menu),
            Text(algorithm.Rule(), 13, color: Theme.Muted, wrap: true));
    }

    private UIElement ProblemPanel()
    {
        var served = DisplayedSteps.Select(s => s.Request).ToHashSet();
        UIElement Setting(string title, string value) => V(4, Caption(title), Mono(value, 13, FontWeights.SemiBold));
        UIElement? controls = null;
        if (algorithm.UsesDirection())
        {
            var direction = new ComboBox { ItemsSource = DiskInfo.Directions.Select(d => d.Title()).ToArray(), SelectedIndex = (int)problem.Direction, MinHeight = 28, Width = 190 }
                .Named("Direction");
            direction.SelectionChanged += (_, _) =>
            {
                problem = problem with { Direction = (HeadDirection)direction.SelectedIndex };
                Reset();
                Render();
            };
            var edge = Check(algorithm == DiskAlgorithm.Scan ? "Travel to the last track before reversing" : "Travel to the last track and return to the first",
                problem.SweepToEdge, value => { problem = problem with { SweepToEdge = value }; Reset(); Render(); },
                tip: "Off matches the lecture’s Table 11.2, where the arm turns at the last request.");
            controls = H(14, direction, edge, Spacer);
        }
        var chips = problem.Requests.Select((track, request) => RequestChip(request, served.Contains(request))).ToList();
        return Panel(V(13,
            H(10, Text("Problem table", 17, FontWeights.Bold), Spacer,
                Stepper($"{randomCount} requests", randomCount, 1, DiskProblem.RequestLimit, v => { randomCount = v; Render(); }, "Number of requests to generate"),
                Primary("Random table", Glyphs.Shuffle, () =>
                {
                    usesLecture = false;
                    problem = DiskProblem.Random(randomCount);
                    Reset();
                    Render();
                }, accent: Theme.Teal),
                Outline("Edit table", Glyphs.Pencil, () => DiskTableEditor.Show(problem, algorithm, edited =>
                {
                    usesLecture = false;
                    problem = edited;
                    Reset();
                    Render();
                }))),
            H(18, Setting("Head starts at", $"Track {problem.Start}"), Setting("Disk", $"Tracks 0–{problem.MaxTrack}"),
                algorithm.UsesDirection() ? Setting("Direction", problem.Direction.Title()) : null, Spacer),
            controls,
            Divider(),
            V(7, Caption("Request queue (in arrival order)"), HorizontalScroll(H(6, chips).Margin(0, 2, 0, 2)))));
    }

    private UIElement RequestChip(int request, bool served)
    {
        var track = Text($"{problem.Requests[request]}", 13, FontWeights.Bold, served ? Theme.Muted : Theme.Ink, mono: true);
        if (served) track.TextDecorations = TextDecorations.Strikethrough;
        track.HorizontalAlignment = HorizontalAlignment.Center;
        var label = Text($"R{request + 1}", 9, FontWeights.SemiBold, Theme.Muted, mono: true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        return Box(V(2, label, track).With(v => v.HorizontalAlignment = HorizontalAlignment.Center), served ? Theme.Paper : Theme.Teal, served ? 1 : 0.08, 6,
                new Thickness(5)).With(b => b.MinWidth = 52)
            .Named($"Request {request + 1}, track {problem.Requests[request]}{(served ? ", served" : "")}");
    }

    private UIElement DiagramPanel()
    {
        var steps = DisplayedSteps;
        var total = steps.Sum(s => s.Distance);
        var slots = Math.Max(Solution.Sum(s => s.Legs.Count), Attempt.Steps.Sum(s => s.Legs.Count));
        var invalid = solutionVisible ? [] : Errors.ToHashSet();
        var snapshot = steps.ToList();
        var holder = BuildDiskPathChart(problem, snapshot, slots, invalid, height: 270);
        return Panel(V(12,
            H(0, V(4, Text(solutionVisible ? "Final head path" : "Head path", 19, FontWeights.Bold),
                    Text("Track numbers run down the side, as in the lecture’s Figure 11.7. Each circle is a served request.", 12, color: Theme.Muted)),
                Spacer,
                Box(Mono($"Head movement  {total} tracks", color: Theme.Teal), Theme.Teal, 0.08, 14, new Thickness(10, 6, 10, 6)).Margin(0, 0, 8, 0),
                Outline(solutionVisible ? "Back to practice" : "Show final answer", solutionVisible ? Glyphs.Back : Glyphs.Eye, () =>
                {
                    solutionVisible = !solutionVisible;
                    if (solutionVisible) Record(assisted: true);
                    hintVisible = false;
                    Render();
                })),
            holder,
            StepTable(steps)));
    }

    public static UIElement BuildDiskPathChart(DiskProblem problem, IReadOnlyList<DiskStep> steps, int slots, HashSet<int> invalid, double height = 270)
    {
        var snapshot = steps.ToList();
        DrawingSurface? chart = null;
        chart = new DrawingSurface((context, size) => DrawPath(problem, context, size, snapshot, slots, invalid, chart!.Dip)) { Height = height };
        return new Border { Child = chart, Background = Theme.Brush(Theme.Paper), CornerRadius = new CornerRadius(10) }
            .Named("Head path chart. The steps table lists each move and its distance.");
    }

    private static void DrawPath(DiskProblem problem, DrawingContext context, Size size, List<DiskStep> steps, int slots, HashSet<int> invalid, double dip)
    {
        const double left = 54, right = 26, top = 22, bottom = 22;
        var plotWidth = Math.Max(1, size.Width - left - right);
        var plotHeight = Math.Max(1, size.Height - top - bottom);
        double Y(int track) => top + plotHeight * track / Math.Max(problem.MaxTrack, 1);
        double X(int slot) => left + plotWidth * slot / Math.Max(slots, 1);
        void Label(string text, double size, Color color, Point at, FontWeight weight, bool alignRight = false, bool center = false)
        {
            var formatted = DrawingSurface.Label(text, size, color, weight, mono: true, pixelsPerDip: dip);
            var x = alignRight ? at.X - formatted.Width : center ? at.X - formatted.Width / 2 : at.X;
            context.DrawText(formatted, new Point(x, at.Y - formatted.Height / 2));
        }

        var axis = new Pen(Theme.Brush(Theme.Muted, 0.6), 1);
        context.DrawLine(axis, new Point(left, top), new Point(left, top + plotHeight));
        context.DrawLine(axis, new Point(left, top + plotHeight), new Point(left + plotWidth, top + plotHeight));
        var grid = new Pen(Theme.Brush(Theme.LineColor), 1) { DashStyle = new DashStyle([3, 4], 0) };
        foreach (var track in AxisTracks(problem.MaxTrack))
        {
            context.DrawLine(grid, new Point(left, Y(track)), new Point(left + plotWidth, Y(track)));
            Label($"{track}", 10, Theme.Muted, new Point(left - 8, Y(track)), FontWeights.Normal, alignRight: true);
        }
        Label("Time →", 10, Theme.Muted, new Point(left + plotWidth, top + plotHeight + 12), FontWeights.SemiBold, alignRight: true);

        // Pending requests appear as short ticks on the track axis.
        var served = steps.Select(s => s.Request).ToHashSet();
        var tick = new Pen(Theme.Brush(Theme.Teal), 2);
        for (var request = 0; request < problem.Requests.Count; request++)
            if (!served.Contains(request))
                context.DrawLine(tick, new Point(left - 5, Y(problem.Requests[request])), new Point(left + 5, Y(problem.Requests[request])));

        var slot = 0;
        var point = new Point(X(0), Y(problem.Start));
        var path = new StreamGeometry();
        var markers = new List<(Point Center, int Track, bool Wrong)>();
        using (var geometry = path.Open())
        {
            geometry.BeginFigure(point, false, false);
            for (var index = 0; index < steps.Count; index++)
            {
                foreach (var leg in steps[index].Legs)
                {
                    slot++;
                    point = new Point(X(slot), Y(leg.To));
                    geometry.LineTo(point, true, false);
                }
                markers.Add((point, steps[index].Track, invalid.Contains(index)));
            }
        }
        context.DrawGeometry(null, new Pen(Theme.Brush(Theme.Ink, 0.85), 1.6), path);

        context.DrawEllipse(Theme.Brush(Theme.Teal), null, new Point(X(0), Y(problem.Start)), 5, 5);
        Label($"{problem.Start}", 10, Theme.Teal, new Point(X(0) + 8, Y(problem.Start) - 10), FontWeights.Bold);
        foreach (var (center, track, wrong) in markers)
        {
            context.DrawEllipse(Brushes.White, new Pen(Theme.Brush(wrong ? Theme.Red : Theme.Ink), 1.4), center, 5, 5);
            Label($"{track}", 10, wrong ? Theme.Red : Theme.Ink, new Point(center.X, center.Y - 13), FontWeights.SemiBold, center: true);
        }
        if (steps.Count > 0) context.DrawEllipse(null, new Pen(Theme.Brush(Theme.Teal), 2), point, 6, 6);
    }

    /// <summary>Round axis labels (0, 50, 100, 150, 199 for the lecture disk) plus the last track.</summary>
    public static List<int> AxisTracks(int maxTrack)
    {
        var raw = Math.Max(1, maxTrack / 4.0);
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var step = new[] { 1, 2, 2.5, 5, 10 }.Select(f => f * magnitude).First(s => s >= raw * 0.9);
        var ticks = new List<int>();
        for (var value = 0.0; value < maxTrack - step * 0.4; value += step) ticks.Add((int)Math.Round(value));
        ticks.Add(maxTrack);
        return ticks.Distinct().ToList();
    }

    private UIElement StepTable(IReadOnlyList<DiskStep> steps)
    {
        Grid Row(UIElement a, UIElement b, UIElement c, UIElement d)
        {
            var grid = new Grid();
            foreach (var width in new[] { 58.0, 162, 212 }) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var column = 0;
            foreach (var element in new[] { a, b, c, d })
            {
                Grid.SetColumn(element, column++);
                grid.Children.Add(element);
            }
            return grid;
        }
        TextBlock Head(string text) => Text(text, 12, FontWeights.SemiBold, Theme.Muted);
        var items = new List<UIElement>
        {
            Row(Head("Step"), Head("Next track accessed"), Head("Number of tracks traversed"), Head("Running total")).Margin(9, 0, 9, 0),
        };
        if (steps.Count == 0)
            items.Add(Text($"No requests served yet. The head is at track {problem.Start}.", 12, color: Theme.Muted).Margin(9, 6, 9, 6));
        var errors = Errors;
        var running = 0;
        for (var index = 0; index < steps.Count; index++)
        {
            var step = steps[index];
            running += step.Distance;
            var wrong = !solutionVisible && errors.Contains(index);
            var selected = !solutionVisible && selectedStep == index;
            var color = wrong ? Theme.Red : Theme.Ink;
            var track = H(5, Mono($"{step.Track}", weight: FontWeights.Bold, color: color), Mono($"R{step.Request + 1}", 10, FontWeights.Normal, Theme.Muted),
                wrong ? Glyph(Glyphs.Error, 10, Theme.Red) : null);
            var row = Row(Mono($"{index + 1}", color: color), track, Mono($"{step.Distance}", color: color), Mono($"{running}", color: color));
            var face = new Border
            {
                Child = row, Height = 28, Padding = new Thickness(9, 0, 9, 0), CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 4, 0, 0),
                Background = selected ? Theme.Brush(Theme.Teal, 0.10) : wrong ? Theme.Brush(Theme.Red, 0.08) : index % 2 == 0 ? Theme.Brush(Theme.Paper) : Brushes.Transparent,
                BorderBrush = selected ? Theme.Brush(Theme.Teal) : null,
                BorderThickness = new Thickness(selected ? 1.4 : 0),
            };
            var capture = index;
            var button = Plain(face, () =>
            {
                selectedStep = selectedStep == capture ? null : capture;
                rejected = null;
                message = "";
                Render();
            }, !solutionVisible && deferFeedback, $"Step {index + 1}, track {step.Track}, {step.Distance} tracks{(wrong ? ", incorrect" : "")}");
            if (deferFeedback && !solutionVisible) button.ToolTip = "Select this step, then pick a request to replace it.";
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            items.Add(button);
        }
        return V(0, items);
    }

    private UIElement PracticePanel()
    {
        var state = DecisionState;
        var complete = choices.Count == RequestCount && selectedStep is null;
        UIElement title;
        if (selectedStep is int sel)
            title = H(10, Text($"Replace step {sel + 1}", 15, FontWeights.Bold), Mono($"Head at {state.Head}", 11, color: Theme.Teal));
        else if (!complete)
            title = H(10, Text("Pick the next request", 15, FontWeights.Bold),
                Mono($"Head at {state.Head}{(algorithm.UsesDirection() ? " · " + (state.Direction == HeadDirection.Increasing ? "moving up" : "moving down") : "")}", 11, color: Theme.Teal));
        else
            title = Text(deferFeedback && !IsSolved ? "All requests placed. Check your answer." : "All requests served.", 14, FontWeights.SemiBold);
        var toggle = Check("Check only at the end", deferFeedback, value => { deferFeedback = value; Reset(); Render(); },
            enabled: choices.Count == 0, tip: "Choose before the first placement. Reset to change feedback mode.");
        var buttons = Enumerable.Range(0, RequestCount).Select(request => (UIElement)PickButton(request, complete)).ToList();
        shakeRejected = false;
        var items = new List<UIElement?>
        {
            H(10, title, Spacer, toggle),
            HorizontalScroll(H(7, buttons).Margin(0, 2, 0, 2)),
        };
        if (rejected is not null || checkedSteps.Count > 0 || IsSolved) items.Add(FeedbackBanner());
        if (hintVisible && !complete) items.Add(Text(DiskScheduler.Hint(algorithm, state), 12, color: Theme.Muted, wrap: true));
        items.Add(Wrap(8, Actions(complete)));
        return Panel(V(12, items));
    }

    private IEnumerable<UIElement> Actions(bool complete)
    {
        yield return Outline("Undo", Glyphs.Undo, Undo, history.Count > 0);
        yield return Outline("Reset", Glyphs.Reset, () => { Reset(); Render(); }, choices.Count > 0 || rejected is not null);
        if (!deferFeedback && !complete)
        {
            yield return Outline(hintVisible ? "Hide hint" : "Show hint", Glyphs.Lightbulb, () => { hintVisible = !hintVisible; Render(); });
            yield return Outline("Reveal next step", Glyphs.Forward, Reveal, tip: "Serve the next request in the worked solution.");
        }
        if (deferFeedback)
            yield return Primary("Check answer", Glyphs.CheckCircle, CheckAnswer, choices.Count == RequestCount, accent: Theme.Teal).Margin(12, 0, 0, 0);
    }

    private Button PickButton(int request, bool complete)
    {
        var used = choices.Contains(request);
        var revising = selectedStep is int s && s < choices.Count && choices[s] == request;
        var color = rejected == request ? Theme.Red : Theme.Teal;
        var number = Text($"{problem.Requests[request]}", 13, FontWeights.Bold, color, mono: true);
        number.HorizontalAlignment = HorizontalAlignment.Center;
        var label = Text($"R{request + 1}", 9, FontWeights.Normal, Theme.Muted, mono: true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        var face = new Border
        {
            MinWidth = 54, MinHeight = 38, Padding = new Thickness(5, 2, 5, 2),
            Background = Theme.Brush(color, 0.09), BorderBrush = Theme.Brush(color, 0.45), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Child = V(1, number, label).With(v => v.HorizontalAlignment = HorizontalAlignment.Center),
        };
        var enabled = !complete && !revising && !(used && selectedStep is null);
        var button = Plain(face, () => Choose(request), enabled, $"Track {problem.Requests[request]}, request {request + 1}", "PickerButton");
        System.Windows.Automation.AutomationProperties.SetHelpText(button, "Serve this request next");
        if (rejected == request && shakeRejected) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Shake(button));
        return button;
    }

    private UIElement FeedbackBanner()
    {
        var errors = Errors;
        var tone = rejected is not null || errors.Count > 0 ? Theme.Red : IsSolved ? Theme.Green : Theme.Teal;
        string heading, detail;
        if (rejected is int r)
        {
            heading = $"Track {problem.Requests[r]} isn’t next";
            detail = message;
        }
        else if (errors.Count > 0)
        {
            var first = errors[0];
            var state = DiskScheduler.Replay(choices.Take(first), algorithm, problem).State;
            heading = $"{errors.Count} {(errors.Count == 1 ? "step needs" : "steps need")} another look";
            detail = $"Step {first + 1}: {DiskScheduler.Explanation(choices[first], algorithm, problem, state)} Select a red step to replace it.";
        }
        else
        {
            heading = IsSolved ? "Schedule correct" : "Checked steps are correct";
            detail = IsSolved
                ? $"Total head movement is {Attempt.Steps.Sum(s => s.Distance)} tracks. Compare the worked solution below."
                : "Choose another step to revise or check again.";
        }
        return SchedulingPractice.Banner(tone, heading, detail);
    }

    private UIElement SolutionPanel()
    {
        var steps = Solution;
        var total = steps.Sum(s => s.Distance);
        var count = RequestCount;
        var relation = total * 100 % count == 0 ? "=" : "≈";
        var grid = new Grid();
        for (var c = 0; c < 3; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        void Cell(UIElement element, int row, int column)
        {
            if (element is FrameworkElement fe) fe.Margin = new Thickness(0, row == 0 ? 0 : 8, 22, 0);
            while (grid.RowDefinitions.Count <= row) grid.RowDefinitions.Add(new RowDefinition());
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }
        Cell(Caption("Step"), 0, 0);
        Cell(Caption("Next track"), 0, 1);
        Cell(Caption("Distance calculation"), 0, 2);
        for (var i = 0; i < steps.Count; i++)
        {
            Cell(Mono($"{i + 1}"), i + 1, 0);
            Cell(Mono($"{steps[i].Track}", weight: FontWeights.Bold), i + 1, 1);
            Cell(Mono(DistanceCalculation(steps[i])), i + 1, 2);
        }
        return Panel(V(12,
            V(5, Text("Worked solution", 19, FontWeights.Bold),
                Text($"{algorithm.Title()} from track {problem.Start}{(algorithm.UsesDirection() ? ", " + problem.Direction.Title().ToLowerInvariant() : "")}.", 12, color: Theme.Muted)),
            Box(Mono("Tracks traversed = |next track − current track|"), Theme.Paper, 1, 8, new Thickness(11)),
            grid,
            Divider(),
            V(4, Text("Total head movement", 13, FontWeights.Bold),
                Mono(string.Join(" + ", steps.Select(s => s.Distance)) + $" = {total} tracks").With(t => t.TextWrapping = TextWrapping.Wrap)),
            V(4, Text("Average seek length", 13, FontWeights.Bold),
                Text("Total head movement ÷ Number of requests", 12, color: Theme.Muted),
                Mono($"{total} ÷ {count} {relation} {SchedulingPractice.FormatAverage(total, count)} tracks"))));
    }

    private static string DistanceCalculation(DiskStep step)
    {
        var terms = string.Join(" + ", step.Legs.Select(l => $"|{l.To} − {l.From}|"));
        if (step.Legs.Count == 1) return $"{terms} = {step.Distance}";
        return $"{terms} = {string.Join(" + ", step.Legs.Select(l => l.Distance))} = {step.Distance}";
    }

    private void Choose(int request)
    {
        if (selectedStep is int step && step < choices.Count)
        {
            history.Add([.. choices]);
            var previous = choices[step];
            var other = choices.IndexOf(request);
            if (other >= 0)
            {
                choices[other] = previous;
                checkedSteps.Remove(other);
            }
            choices[step] = request;
            checkedSteps.Remove(step);
            selectedStep = null;
            rejected = null;
            message = "";
            Record();
            Render();
            return;
        }
        if (choices.Count >= RequestCount || choices.Contains(request)) return;
        var state = Attempt.State;
        if (!deferFeedback && !DiskScheduler.Allowed(algorithm, problem, state).Contains(request))
        {
            rejected = request;
            shakeRejected = true;
            message = DiskScheduler.Explanation(request, algorithm, problem, state);
            Record(message);
            Render();
            return;
        }
        history.Add([.. choices]);
        choices.Add(request);
        rejected = null;
        message = "";
        hintVisible = false;
        Record();
        Render();
    }

    private void Reveal()
    {
        if (selectedStep is not null) return;
        var options = DiskScheduler.Allowed(algorithm, problem, Attempt.State);
        if (options.Count == 0) return;
        history.Add([.. choices]);
        choices.Add(options.Min());
        rejected = null;
        message = "";
        hintVisible = false;
        Record(assisted: true);
        Render();
    }

    private void Undo()
    {
        if (history.Count == 0) return;
        var previous = history[^1];
        history.RemoveAt(history.Count - 1);
        choices = previous;
        checkedSteps = checkedSteps.Where(s => s < previous.Count).ToHashSet();
        selectedStep = null;
        rejected = null;
        message = "";
        hintVisible = false;
        Record();
        Render();
    }

    private void CheckAnswer()
    {
        checkedSteps = Enumerable.Range(0, choices.Count).ToHashSet();
        selectedStep = Errors.Count > 0 ? Errors[0] : null;
        Record(Errors.Count == 0 ? null : "Incorrect requests at steps " + string.Join(", ", Errors.Select(e => (e + 1).ToString())));
        hintVisible = false;
        Render();
    }

    private void Reset()
    {
        attemptID = Guid.NewGuid();
        choices = [];
        history = [];
        selectedStep = null;
        checkedSteps = [];
        rejected = null;
        message = "";
        hintVisible = false;
        solutionVisible = false;
    }

    /// <summary>Drives the exercise flows used in the smoke test and records anything that does not behave as expected.</summary>
    public List<string> Smoke(Action<string> capture)
    {
        var failures = new List<string>();
        void Expect(bool condition, string what) { if (!condition) failures.Add("I/O Devices: " + what); }

        // Lecture preset, immediate feedback: a wrong pick is rejected with an explanation, Undo, then Reveal to the end.
        Load(DiskLectureQuestion.All[1]);
        Expect(algorithm == DiskAlgorithm.Sstf && problem.Start == 100 && problem.Requests.SequenceEqual(DiskLectureQuestion.LectureRequests), "slide 28 loads SSTF inputs");
        Choose(0);
        Expect(rejected == 0 && choices.Count == 0 && message.Contains("closer"), "a wrong SSTF pick is rejected and explained");
        capture("io-devices-rejected");
        Choose(4);
        Expect(choices.SequenceEqual([4]) && rejected is null, "the closest track is accepted");
        Undo();
        Expect(choices.Count == 0, "Undo removes the step");
        for (var i = 0; i < RequestCount; i++) Reveal();
        Expect(IsSolved && Attempt.Steps.Sum(s => s.Distance) == 248, "Reveal next step reaches the lecture total of 248");
        capture("io-devices-solved");

        // Custom problem, check only at the end: a tie is accepted, a mistake is flagged, and revising a step fixes it.
        problem = new DiskProblem("Custom problem", 50, 99, [40, 60, 70], HeadDirection.Increasing, false);
        algorithm = DiskAlgorithm.Sstf;
        usesLecture = false;
        Reset();
        deferFeedback = true;
        Choose(1); Choose(0); Choose(2);
        Expect(choices.SequenceEqual([1, 0, 2]), "end-only mode keeps every choice");
        CheckAnswer();
        Expect(Errors.SequenceEqual([1]) && selectedStep == 1, "the check flags step 2 only (60 first is a valid tie)");
        capture("io-devices-end-only-checked");
        Choose(2);
        Expect(choices.SequenceEqual([1, 2, 0]), "revising a step swaps the requests");
        CheckAnswer();
        Expect(IsSolved && Errors.Count == 0, "the revised attempt is correct");

        // C-SCAN lecture preset with the worked solution.
        deferFeedback = false;
        Load(DiskLectureQuestion.All[3]);
        solutionVisible = true;
        Render();
        Expect(Solution.Sum(s => s.Distance) == 322, "C-SCAN worked solution totals 322");
        capture("io-devices-worked-solution");
        Load(DiskLectureQuestion.All[0]);
        return failures;
    }

    private void Select(DiskAlgorithm mode)
    {
        algorithm = mode;
        if (usesLecture && DiskLectureQuestion.All.FirstOrDefault(q => q.Algorithm == mode) is { } question) problem = question.Problem;
        Reset();
        Render();
    }

    private void Load(DiskLectureQuestion question)
    {
        usesLecture = true;
        algorithm = question.Algorithm;
        problem = question.Problem;
        Reset();
        Render();
    }
}

/// <summary>DiskQuestionBrowser in macos/IODevicesPractice.swift.</summary>
public static class DiskQuestionBrowser
{
    public static void Show(Action<DiskLectureQuestion> onSelect)
    {
        Window? window = null;
        var grid = new UniformGrid2(2, 10);
        foreach (var question in DiskLectureQuestion.All)
        {
            var practice = Primary("Practice question", null, () => { window!.Close(); onSelect(question); },
                automation: $"Practice {question.Title}, slide {question.Slide}", accent: Theme.Teal);
            practice.HorizontalAlignment = HorizontalAlignment.Stretch;
            practice.HorizontalContentAlignment = HorizontalAlignment.Center;
            var p = question.Problem;
            grid.Add(Panel(V(7,
                H(6, Box(Text($"Slide {question.Slide}", 10, FontWeights.SemiBold, Theme.Teal, mono: true), Theme.Teal, 0.08, 9, new Thickness(7, 4, 7, 4)),
                    Mono($"Results on slide {question.ResultSlide}", 10, color: Theme.Muted)),
                Text(question.Title, 15, FontWeights.Bold),
                Text(question.Prompt, 12, color: Theme.Muted, wrap: true),
                V(3, Mono($"Head {p.Start} · Tracks 0–{p.MaxTrack}{(question.Algorithm.UsesDirection() ? " · Increasing" : "")}", 10),
                    Mono("Requests " + string.Join(", ", p.Requests), 10).With(t => t.TextWrapping = TextWrapping.Wrap)),
                practice.Margin(0, 3, 0, 0))).With(b => b.MinHeight = 190));
        }
        var content = V(14,
            Text("Lecture questions", 24, FontWeights.Bold),
            Text("I/O Devices · Choose a question to open it in practice.", 13, color: Theme.Muted),
            grid,
            H(0, Spacer, Outline("Done", null, () => window!.Close())));
        content.Margin = new Thickness(23);
        window = Sheet("Lecture questions", content, 720, Theme.Paper);
        window.ShowDialog();
    }
}

/// <summary>DiskTableEditor in macos/IODevicesPractice.swift.</summary>
public static class DiskTableEditor
{
    private sealed class Row(string track)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public string Track { get; set; } = track;
    }

    public static void Show(DiskProblem problem, DiskAlgorithm algorithm, Action<DiskProblem> onSave)
    {
        var start = problem.Start.ToString();
        var maxTrack = problem.MaxTrack.ToString();
        var direction = problem.Direction;
        var sweepToEdge = problem.SweepToEdge;
        var rows = problem.Requests.Select(t => new Row(t.ToString())).ToList();
        Window? window = null;

        static int? Number(string text) => int.TryParse(text.Trim(), out var v) ? v : null;
        DiskProblem? Parsed()
        {
            if (Number(start) is not int s || Number(maxTrack) is not int m) return null;
            var requests = rows.Select(r => Number(r.Track)).ToList();
            if (requests.Any(r => r is null)) return null;
            var candidate = new DiskProblem("Custom problem", s, m, requests.Select(r => r!.Value).ToArray(), direction, sweepToEdge);
            return candidate.IsValid ? candidate : null;
        }
        bool Invalid(Row row) => Number(row.Track) is not int t || t < 0 || t > (Number(maxTrack) ?? DiskProblem.MaximumTrackLimit);

        var sheet = new SheetContent(self =>
        {
            UIElement Setting(string title, string key, string value, Action<string> changed) =>
                V(5, Caption(title), SheetContent.TextField(key, value, v => { changed(v); self.Render(); }, title, 110));
            var directionPicker = new ComboBox { ItemsSource = DiskInfo.Directions.Select(d => d.Title()).ToArray(), SelectedIndex = (int)direction, Width = 190, MinHeight = 26 }
                .Named("Direction");
            directionPicker.SelectionChanged += (_, _) => direction = (HeadDirection)directionPicker.SelectedIndex;

            var list = new StackPanel();
            for (var index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(75) });
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
                var label = Mono($"R{index + 1}");
                var field = SheetContent.TextField(row.Id.ToString(), row.Track, v => { row.Track = v; self.Render(); }, $"R{index + 1} track");
                var remove = Plain(Glyph(Glyphs.Minus, 13, Theme.Muted).With(g => { g.Width = 28; g.TextAlignment = TextAlignment.Center; }),
                    () => { rows.Remove(row); self.Render(); }, rows.Count > 1, $"Remove request {index + 1}");
                Grid.SetColumn(field, 1);
                Grid.SetColumn(remove, 2);
                grid.Children.Add(label);
                grid.Children.Add(field);
                grid.Children.Add(remove);
                var invalid = Invalid(row);
                list.Children.Add(Box(grid, invalid ? Theme.Red : Colors.Transparent, invalid ? 0.08 : 0, 5, new Thickness(0, 2, 0, 2)).Margin(0, 0, 0, 6));
            }
            var parsed = Parsed();
            var hint = $"The last track is 1–{DiskProblem.MaximumTrackLimit}. The start and every request are 0 to the last track.";
            return V(14,
                V(5, Text("Edit request table", 23, FontWeights.Bold),
                    Text("Enter your question’s values. Use this table to build a new head path.", 13, color: Theme.Muted)),
                H(14, Setting("Head starts at", "start", start, v => start = v), Setting("Last track", "max", maxTrack, v => maxTrack = v),
                    V(5, Caption("Direction"), directionPicker)),
                Check("Travel to the last track before reversing or returning (SCAN and C-SCAN)", sweepToEdge, v => sweepToEdge = v),
                Text(algorithm.UsesDirection() ? $"Direction and edge travel apply to {algorithm.ShortTitle()}."
                    : "Direction and edge travel apply when you switch to SCAN or C-SCAN.", 12, color: Theme.Muted),
                H(0, Caption("Request").Width(75), Caption("Track")),
                new ScrollViewer { Content = list, MaxHeight = 240, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
                Outline("Add request", Glyphs.Plus, () => { rows.Add(new Row("0")); self.Render(); }, rows.Count < DiskProblem.RequestLimit),
                Text(parsed is null ? "Check the highlighted values. " + hint : hint, 12, color: parsed is null ? Theme.Red : Theme.Muted, wrap: true),
                Divider(),
                H(8, Text($"{rows.Count} of {DiskProblem.RequestLimit} requests", 12, color: Theme.Muted), Spacer,
                    Outline("Cancel", null, () => window!.Close()),
                    Primary("Use this table", null, () => { if (Parsed() is { } p) { window!.Close(); onSave(p); } }, parsed is not null, accent: Theme.Teal)));
        });
        sheet.Padding = new Thickness(25);
        sheet.Render();
        window = Sheet("Edit request table", sheet, 580, Colors.White);
        window.ShowDialog();
    }
}
