using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using OSPractice.Core;
using static OSPractice.App.Ui;

namespace OSPractice.App;

/// <summary>The Deadlock screen. Port of macos/DeadlockPractice.swift.</summary>
public sealed class DeadlockPractice : PracticeScreen
{
    private readonly PracticeLog log;
    private Guid attemptID = Guid.NewGuid();
    private DeadlockProblem problem = DeadlockProblem.LectureQuestions[1];
    private List<int> steps = [];
    private string[][] need = [];
    private HashSet<int> checkedNeedRows = [];
    private bool? verdict;
    private bool deferFeedback;
    private bool isChecked;
    private string message = "";
    private bool solution;
    private int? blockedProcess;
    private bool shakeBlocked;

    public DeadlockPractice(PracticeLog log)
    {
        this.log = log;
        Reset();
    }

    public override Lecture Lecture => Lecture.Deadlock;

    private int[] Work => problem.Work(steps);
    private int? InvalidStep => problem.FirstInvalidStep(steps);
    private List<int> Remaining => problem.Processes.Where(p => !steps.Contains(p)).ToList();
    private bool CanContinue => Remaining.Any(p => problem.CanFinish(p, steps));
    private bool NeedCorrect => problem.Mode == DeadlockMode.Graph || problem.Processes.All(NeedRowCorrect);
    private bool Complete => isChecked && verdict == problem.Positive && InvalidStep is null && !CanContinue && NeedCorrect;

    public override void ShowLectureQuestions() => DeadlockQuestionBrowser.Show(Load);

    public override Attempt Snapshot() => Attempt.ForResources(new ResourceAttempt(
        problem,
        [.. steps],
        need.Select(row => row.ToArray()).ToArray(),
        [.. checkedNeedRows],
        verdict,
        deferFeedback,
        isChecked,
        message));

    private void Record(string? mistake = null, bool assisted = false) =>
        log.Save(attemptID, Snapshot(), Complete, $"{steps.Count} / {problem.Allocation.Length} processes", mistake, assisted);

    public override void Restore(PracticeRecord record, bool retry)
    {
        if (record.Attempt.Resources is not { } a) return;
        problem = a.Problem;
        deferFeedback = a.Deferred;
        Reset();
        if (!retry)
        {
            attemptID = record.Id;
            steps = [.. a.Steps];
            need = a.Need.Select(row => row.ToArray()).ToArray();
            checkedNeedRows = [.. a.CheckedRows];
            verdict = a.Verdict;
            isChecked = a.Checked;
            message = a.Message;
        }
        Render();
    }

    protected override UIElement Build()
    {
        var menu = MenuButton.Create("Change method", DeadlockModeInfo.All.Select(mode => (mode.Title(), mode == problem.Mode, (Action)(() =>
        {
            if (mode != problem.Mode && DeadlockProblem.LectureQuestions.FirstOrDefault(q => q.Mode == mode) is { } example) Load(example);
        })))).Named("Deadlock exercise type");
        var heading = H(0,
            V(5, Text(problem.Mode.Title(), 29, FontWeights.Bold),
                Text(problem.Title + (problem.Slide is int s ? $" · Slide {s}" : ""), 14, color: Theme.Muted)),
            Spacer, menu);
        var metrics = MetricsBar.Create(
            Lecture.Deadlock,
            (Glyphs.Layers, "Work", Vector(Work)),
            (Glyphs.CheckCircle, "Finished", $"{steps.Count} / {problem.Allocation.Length}"),
            (Glyphs.Hourglass, "Remaining", $"{Remaining.Count}"));
        return V(16, heading, metrics, ProblemPanel(), problem.Mode == DeadlockMode.Graph ? BuildResourceGraph(problem, steps) : null, PracticePanel(), solution ? SolutionPanel() : null);
    }

    private UIElement ProblemPanel()
    {
        var banker = problem.Mode == DeadlockMode.Banker;
        var grid = new Grid();
        var columnCount = banker ? 5 : 3;
        for (var c = 0; c < columnCount; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var row = 0;
        void Cell(UIElement element, int column)
        {
            if (element is FrameworkElement fe)
            {
                fe.Margin = new Thickness(0, row == 0 ? 0 : 8, 14, 0);
                fe.VerticalAlignment = VerticalAlignment.Center;
            }
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }
        void NextRow() { grid.RowDefinitions.Add(new RowDefinition()); row = grid.RowDefinitions.Count - 1; }

        NextRow();
        Cell(Caption("Process"), 0);
        Cell(Caption("Allocation"), 1);
        Cell(Caption(problem.Mode.InputTitle()), 2);
        if (banker) { Cell(Caption("Need"), 3); Cell(Caption("Row actions"), 4); }

        NextRow();
        var names = string.Join("  ", problem.Resources.Select(problem.Resource));
        Cell(Text("Resources", 12, FontWeights.Medium, Theme.Muted, mono: true), 0);
        Cell(Mono(names), 1);
        Cell(Mono(names), 2);
        if (banker) Cell(H(5, problem.Resources.Select(r => (UIElement)Mono(problem.Resource(r)).With(t => { t.Width = 38; t.TextAlignment = TextAlignment.Center; }))), 3);

        foreach (var process in problem.Processes)
        {
            NextRow();
            var finished = steps.Contains(process);
            var color = finished ? Theme.Muted : Theme.Ink;
            var check = Glyph(Glyphs.CheckCircle, 11, Theme.Green);
            check.Opacity = finished ? 1 : 0;
            Cell(H(6, check, Mono(problem.Process(process), color: color))
                .Named(finished ? $"{problem.Process(process)}, finished" : problem.Process(process)), 0);
            Cell(ResourceValues(problem.Allocation[process], finished), 1);
            Cell(ResourceValues(problem.Demand[process], finished), 2);
            if (banker)
            {
                Cell(H(5, problem.Resources.Select(r => (UIElement)NeedField(process, r))), 3);
                Cell(NeedRowActions(process), 4);
            }
        }

        return Panel(V(12,
            H(8, Text("Problem table", 18, FontWeights.Bold), Spacer,
                Primary("Random table", Glyphs.Shuffle, () => Load(DeadlockProblem.Random(problem.Mode)), accent: Theme.Purple),
                Outline("Edit table", Glyphs.Pencil, () => DeadlockTableEditor.Show(problem, Load))),
            Text(banker
                ? "Calculate Need as Max − Allocation. Then choose which processes can finish with the available resources."
                : "Choose a process whose outstanding request fits Work. Finishing it releases its allocation.", 13, color: Theme.Muted, wrap: true),
            banker ? H(8,
                Outline("Check all Need values", null, () => { CheckNeedRows(problem.Processes); Render(); }),
                Outline("Fill all Need values", null, () => { FillNeedRows(problem.Processes); Render(); }, tip: "Replace all Need entries with Max minus Allocation.")) : null,
            grid,
            Mono($"Available  {Vector(problem.Available)}", color: Theme.Purple)));
    }

    private static UIElement ResourceValues(int[] values, bool finished)
    {
        var text = Mono(Vector(values), color: finished ? Theme.Muted : Theme.Ink);
        if (finished) text.TextDecorations = TextDecorations.Strikethrough;
        return text;
    }

    private UIElement NeedRowActions(int process)
    {
        var name = problem.Process(process);
        var reviewed = checkedNeedRows.Contains(process);
        var correct = NeedRowCorrect(process);
        var status = correct ? "All Need values are correct." : "Review the highlighted incorrect or blank cells.";
        UIElement indicator = reviewed
            ? Glyph(correct ? Glyphs.CheckCircle : Glyphs.Error, 13, correct ? Theme.Green : Theme.Red).With(g => { g.Width = 14; g.ToolTip = status; }).Named($"{name}. {status}")
            : new FrameworkElement { Width = 14 };
        return H(6,
            Outline("Check", null, () => { CheckNeedRows([process]); Render(); }, tip: "Check this row and highlight any blank or incorrect cells.", automation: $"Check {name} Need row"),
            Outline("Fill", null, () => { FillNeedRows([process]); Render(); }, tip: "Replace this row’s Need entries with Max minus Allocation.", automation: $"Fill {name} Need row"),
            indicator);
    }

    private bool NeedRowCorrect(int process) => problem.Resources.All(r => NeedValue(process, r) == problem.Required[process][r]);

    private void CheckNeedRows(IEnumerable<int> processes)
    {
        var list = processes.ToList();
        checkedNeedRows.UnionWith(list);
        Record(list.All(NeedRowCorrect) ? null : "Incorrect Need values.");
    }

    private void FillNeedRows(IEnumerable<int> processes)
    {
        var required = problem.Required;
        foreach (var process in processes)
        {
            need[process] = required[process].Select(v => v.ToString()).ToArray();
            checkedNeedRows.Add(process);
        }
        isChecked = false;
        message = "";
        Record(assisted: true);
    }

    private UIElement NeedField(int process, int resource)
    {
        var invalid = (isChecked || checkedNeedRows.Contains(process)) && NeedValue(process, resource) != problem.Required[process][resource];
        var box = Field($"need-{process}-{resource}", need[process][resource], value =>
        {
            need[process][resource] = value;
            checkedNeedRows.Remove(process);
            isChecked = false;
            message = "";
            Record();
            Render();
        }, $"{problem.Process(process)} need for {problem.Resource(resource)}{(invalid ? ", incorrect or blank" : "")}", 38, center: true);
        if (invalid)
        {
            box.BorderBrush = Theme.Brush(Theme.Red);
            box.BorderThickness = new Thickness(1.5);
        }
        return box;
    }

    public static UIElement BuildResourceGraph(DeadlockProblem problem, IReadOnlyList<int> steps)
    {
        var finished = steps.ToHashSet();
        var work = problem.Work(steps);
        DrawingSurface? surface = null;
        surface = new DrawingSurface((context, size) => DrawGraph(problem, context, size, finished, work, surface!.Dip)) { Height = 165 };
        var holder = new Border { Child = surface, Background = Theme.Brush(Theme.Paper), CornerRadius = new CornerRadius(10) }
            .Named("Resource graph. Allocation and request amounts are also listed in the problem table.");
        return Panel(V(9,
            Text("Resource-allocation graph", 18, FontWeights.Bold),
            H(18, H(4, Glyph(Glyphs.ArrowUp, 11, Theme.Purple), Text("Allocated to process", 11, color: Theme.Purple)),
                H(4, Glyph(Glyphs.ArrowDown, 11, Theme.Red), Text("Requested by process", 11, color: Theme.Red))),
            holder));
    }

    private static void DrawGraph(DeadlockProblem problem, DrawingContext context, Size size, HashSet<int> finished, int[] work, double dip)
    {
        var processCount = problem.Allocation.Length;
        var resourceCount = problem.Available.Length;
        Point Position(int index, int count, double y) => new(size.Width * (index + 0.5) / count, y);
        foreach (var process in problem.Processes)
        {
            if (finished.Contains(process)) continue;
            var top = Position(process, processCount, 21);
            foreach (var resource in problem.Resources)
            {
                var bottom = Position(resource, resourceCount, size.Height - 21);
                var start = new Point(top.X, top.Y + 17);
                var end = new Point(bottom.X, bottom.Y - 17);
                var held = problem.Allocation[process][resource];
                var requested = problem.Demand[process][resource];
                if (held > 0) DrawEdge(context, end, start, -5, Theme.Purple, held, dip);
                if (requested > 0) DrawEdge(context, start, end, 5, Theme.Red, requested, dip);
            }
        }
        foreach (var process in problem.Processes)
            DrawNode(context, Position(process, processCount, 21), problem.Process(process), true, finished.Contains(process), dip);
        foreach (var resource in problem.Resources)
            DrawNode(context, Position(resource, resourceCount, size.Height - 21), $"{problem.Resource(resource)} · {work[resource]} free", false, false, dip);
    }

    private static void DrawNode(DrawingContext context, Point point, string title, bool rounded, bool finished, double dip)
    {
        var width = rounded ? 49.0 : 91.0;
        var rect = new Rect(point.X - width / 2, point.Y - 15, width, 30);
        var radius = rounded ? 15 : 6;
        context.DrawRoundedRectangle(finished ? Theme.Brush(Theme.Green, 0.12) : Brushes.White,
            new Pen(Theme.Brush(finished ? Theme.Green : Theme.LineColor), 1), rect, radius, radius);
        var text = DrawingSurface.Label(title, 11, finished ? Theme.Green : Theme.Ink, FontWeights.SemiBold, pixelsPerDip: dip);
        context.DrawText(text, new Point(point.X - text.Width / 2, point.Y - text.Height / 2));
    }

    private static void DrawEdge(DrawingContext context, Point from, Point to, double offset, Color color, int units, double dip)
    {
        var start = new Point(from.X + offset, from.Y);
        var end = new Point(to.X + offset, to.Y);
        var angle = Math.Atan2(end.Y - start.Y, end.X - start.X);
        var pen = new Pen(Theme.Brush(color, 0.82), 1.5);
        if (color == Theme.Red) pen.DashStyle = new DashStyle([5 / 1.5, 3 / 1.5], 0);
        context.DrawLine(pen, start, end);
        var solid = new Pen(Theme.Brush(color, 0.82), 1.5);
        foreach (var wing in new[] { -0.5, 0.5 })
            context.DrawLine(solid, end, new Point(end.X - 8 * Math.Cos(angle + wing), end.Y - 8 * Math.Sin(angle + wing)));
        if (units > 1)
        {
            var center = new Point((start.X + end.X) / 2 + offset, (start.Y + end.Y) / 2);
            var text = DrawingSurface.Label($"{units}", 11, color, FontWeights.Bold, pixelsPerDip: dip);
            context.DrawText(text, new Point(center.X - text.Width / 2, center.Y - text.Height / 2));
        }
    }

    private UIElement PracticePanel()
    {
        var work = Work;
        var workChips = problem.Resources.Select(r => (UIElement)Box(Mono($"{problem.Resource(r)}  {work[r]}", color: Theme.Purple),
            Theme.Purple, 0.08, 5, new Thickness(7, 4, 7, 4)));
        var chain = new List<UIElement>();
        if (steps.Count == 0) chain.Add(Text("No processes finished yet", 12, color: Theme.Muted));
        for (var index = 0; index < steps.Count; index++)
        {
            var invalid = isChecked && InvalidStep == index;
            if (index != 0) chain.Add(Glyph(Glyphs.Arrow, 10, Theme.Muted));
            var tone = invalid ? Theme.Red : Theme.Purple;
            chain.Add(Box(Mono(problem.Process(steps[index]), color: tone), tone, 0.10, 6, new Thickness(10, 7, 10, 7))
                .Named(invalid ? $"{problem.Process(steps[index])}, incorrect step" : problem.Process(steps[index])));
        }

        var processButtons = problem.Processes.Select(process =>
        {
            var done = steps.Contains(process);
            var button = Outline(problem.Process(process), null, () => Finish(process), !done && verdict is null);
            if (done && button.Content is string label)
                button.Content = new TextBlock { Text = label, TextDecorations = TextDecorations.Strikethrough };
            System.Windows.Automation.AutomationProperties.SetHelpText(button, "Finish this process and return its allocation");
            if (blockedProcess == process)
            {
                var face = new Border { BorderBrush = Theme.Brush(Theme.Red), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(7), Child = button };
                if (shakeBlocked) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Shake(face));
                return (UIElement)face;
            }
            return button;
        }).ToList();
        shakeBlocked = false;

        var items = new List<UIElement?>
        {
            H(0, V(5, Text("Work through the exercise", 18, FontWeights.Bold), H(6, Mono("Work", color: Theme.Purple), workChips)), Spacer,
                Outline(solution ? "Hide final answer" : "Show final answer", null, () => { solution = !solution; if (solution) Record(assisted: true); Render(); })),
            H(7, chain).With(g => g.MinHeight = 28),
            steps.Count > 0 ? Text($"{problem.Process(steps[^1])} returned {Vector(problem.Allocation[steps[^1]])} to Work.", 12, color: Theme.Muted) : null,
            Divider(),
            H(7, processButtons, Spacer,
                Check("Check only at the end", deferFeedback, v => { deferFeedback = v; Render(); }, steps.Count == 0 && verdict is null)),
            H(7,
                Outline(problem.Mode.PositiveTitle(), null, () => Classify(true)),
                Outline(problem.Mode.NegativeTitle(), null, () => Classify(false)),
                Spacer,
                Outline("Undo", null, Undo, steps.Count > 0 || verdict is not null),
                Outline("Reset", null, () => { Reset(); Render(); }),
                !deferFeedback
                    ? Outline("Reveal next step", null, Reveal, verdict is null)
                    : Primary("Check answer", null, () => { CheckAnswer(); Render(); }, verdict is not null, accent: Theme.Purple)),
        };
        if (verdict is not null && !isChecked)
            items.Add(Text($"Selected: {(verdict == true ? problem.Mode.PositiveTitle() : problem.Mode.NegativeTitle())}. Check your answer when ready.", 13, color: Theme.Muted));
        if (message.Length > 0) items.Add(Text(message, 13, color: Complete ? Theme.Green : Theme.Red, wrap: true));
        return Panel(V(12, items));
    }

    private UIElement SolutionPanel()
    {
        var order = problem.FinishOrder();
        var unresolved = problem.Unresolved(order);
        var items = new List<UIElement?> { Text("Worked solution", 18, FontWeights.Bold) };
        if (problem.Mode == DeadlockMode.Banker)
        {
            items.Add(Text("Need = Max − Allocation", 13, FontWeights.SemiBold));
            foreach (var p in problem.Processes)
                items.Add(Mono($"{problem.Process(p)}   {Vector(problem.Demand[p])} − {Vector(problem.Allocation[p])} = {Vector(problem.Required[p])}"));
        }
        items.Add(Divider());
        items.Add(Mono($"Initial Work  {Vector(problem.Available)}"));
        for (var index = 0; index < order.Count; index++)
        {
            var previous = order.Take(index).ToList();
            var process = order[index];
            items.Add(Mono($"{problem.Process(process)} can finish. Work becomes {Vector(problem.Work(previous))} + {Vector(problem.Allocation[process])} = {Vector(problem.Work(previous.Append(process)))}"));
        }
        items.Add(Text(problem.Positive ? problem.Mode.PositiveTitle() : problem.Mode.NegativeTitle(), 15, FontWeights.Bold, problem.Positive ? Theme.Green : Theme.Red));
        if (unresolved.Count > 0)
            items.Add(Text($"Processes that cannot finish: {string.Join(", ", unresolved.Select(problem.Process))}.", 13, color: Theme.Muted));
        else if (order.Count > 0)
            items.Add(Text($"One valid order is {string.Join(" → ", order.Select(problem.Process))}.", 13, color: Theme.Muted));
        return Panel(V(9, items));
    }

    private static string Vector(IEnumerable<int> values) => "(" + string.Join(", ", values) + ")";

    private int? NeedValue(int p, int r) =>
        p < need.Length && r < need[p].Length && int.TryParse(need[p][r].Trim(), out var v) ? v : null;

    private void Finish(int process)
    {
        if (!deferFeedback && !NeedCorrect)
        {
            blockedProcess = null;
            isChecked = true;
            message = "Check the Need cells highlighted in red.";
        }
        else if (!deferFeedback && !problem.CanFinish(process, steps))
        {
            blockedProcess = process;
            shakeBlocked = true;
            message = $"{problem.Process(process)} requires {Vector(problem.Required[process])}, which exceeds Work {Vector(Work)} in at least one resource.";
        }
        else
        {
            blockedProcess = null;
            steps.Add(process);
            isChecked = false;
            message = "";
        }
        Record(message.Length == 0 ? null : message);
        Render();
    }

    private void Classify(bool answer)
    {
        if (verdict is not null) return;
        if (!deferFeedback)
        {
            if (!NeedCorrect) { isChecked = true; message = "Check the Need cells highlighted in red."; Record(message); Render(); return; }
            if (CanContinue) { message = "At least one more process can finish. Continue the exercise before deciding."; Record(message); Render(); return; }
            if (answer != problem.Positive) { message = "Try the other conclusion. Use the processes that can and cannot finish as evidence."; Record(message); Render(); return; }
        }
        verdict = answer;
        message = "";
        if (!deferFeedback) CheckAnswer();
        else Record();
        Render();
    }

    private void CheckAnswer()
    {
        isChecked = true;
        if (InvalidStep is int invalid)
            message = $"Step {invalid + 1} is incorrect. {problem.Process(steps[invalid])} could not finish with Work {Vector(problem.Work(steps.Take(invalid)))}.";
        else if (!NeedCorrect) message = "Check the Need cells highlighted in red.";
        else if (CanContinue) message = "The conclusion came too early. At least one more process can still finish.";
        else if (verdict != problem.Positive) message = "The conclusion is incorrect. Undo it and review which processes remain.";
        else message = "Correct. Your process choices and conclusion are valid.";
        Record(Complete ? null : message);
    }

    private void Reveal()
    {
        if (!NeedCorrect) { FillNeedRows(problem.Processes); Render(); }
        else if (Remaining.FirstOrDefault(p => problem.CanFinish(p, steps), -1) is var next and >= 0) { Finish(next); Record(assisted: true); }
        else { Classify(problem.Positive); Record(assisted: true); }
    }

    private void Undo()
    {
        if (verdict is not null) verdict = null;
        else if (steps.Count > 0) steps.RemoveAt(steps.Count - 1);
        blockedProcess = null;
        isChecked = false;
        message = "";
        Record();
        Render();
    }

    /// <summary>Drives the exercise flows used in the smoke test and records anything that does not behave as expected.</summary>
    public List<string> Smoke(Action<string> capture)
    {
        var failures = new List<string>();
        void Expect(bool condition, string what) { if (!condition) failures.Add("Deadlock: " + what); }

        Load(DeadlockProblem.LectureQuestions[3]);
        Finish(1);
        Expect(steps.Count == 0 && message.Contains("Need"), "Banker blocks finishing before Need is correct");
        FillNeedRows([0]);
        Expect(NeedRowCorrect(0) && !NeedCorrect, "filling one Need row");
        Reveal();
        Expect(NeedCorrect, "Reveal fills the Need table first");
        Finish(0);
        Expect(blockedProcess == 0 && steps.Count == 0, "P0 cannot finish first");
        foreach (var p in new[] { 3, 1, 0, 2, 4 }) Finish(p);
        Expect(steps.SequenceEqual([3, 1, 0, 2, 4]), "an alternate safe sequence is accepted");
        Classify(true);
        Expect(Complete, "Safe is accepted after a full sequence");
        solution = true;
        Render();
        capture("deadlock-banker-solved");
        Undo();
        Expect(verdict is null, "Undo removes the verdict");

        Load(DeadlockProblem.LectureQuestions[2]);
        Reveal();
        Expect(verdict == false && Complete, "Reveal concludes Deadlock for slide 30");
        capture("deadlock-graph-deadlocked");
        Load(DeadlockProblem.LectureQuestions[1]);
        for (var i = 0; i < 5; i++) Reveal();
        Expect(steps.Count == 4 && verdict == true && Complete, "the slide 27 cycle clears");
        Load(DeadlockProblem.LectureQuestions[1]);
        return failures;
    }

    private void Load(DeadlockProblem newProblem)
    {
        problem = newProblem;
        Reset();
        Render();
    }

    private void Reset()
    {
        attemptID = Guid.NewGuid();
        steps = [];
        need = problem.Processes.Select(_ => problem.Resources.Select(_ => "").ToArray()).ToArray();
        checkedNeedRows = [];
        verdict = null;
        blockedProcess = null;
        isChecked = false;
        message = "";
        solution = false;
    }
}

/// <summary>DeadlockQuestionBrowser in macos/DeadlockPractice.swift.</summary>
public static class DeadlockQuestionBrowser
{
    public static void Show(Action<DeadlockProblem> onSelect)
    {
        Window? window = null;
        var grid = new UniformGrid2(2, 10);
        foreach (var question in DeadlockProblem.LectureQuestions)
        {
            var practice = Primary("Practice question", null, () => { window!.Close(); onSelect(question); }, automation: $"Practice {question.Title}", accent: Theme.Purple);
            grid.Add(Panel(V(7,
                Mono($"Slide {question.Slide ?? 0}", 11, color: Theme.Purple),
                Text(question.Title, 15, FontWeights.Bold),
                Text(question.Mode.Title(), 12, color: Theme.Muted),
                practice.Margin(0, 3, 0, 0))).With(p => p.MinHeight = 103));
        }
        var content = V(14,
            Text("Lecture questions", 24, FontWeights.Bold),
            Text("Deadlock · Choose a question to open it in practice.", 13, color: Theme.Muted),
            grid,
            H(0, Spacer, Outline("Done", null, () => window!.Close())));
        content.Margin = new Thickness(23);
        window = Sheet("Lecture questions", content, 720, Theme.Paper);
        window.ShowDialog();
    }
}

/// <summary>A grid with a fixed number of equal columns and a gap, like LazyVGrid with flexible columns.</summary>
public sealed class UniformGrid2 : Grid
{
    private readonly int columns;
    private readonly double spacing;

    public UniformGrid2(int columns, double spacing)
    {
        this.columns = columns;
        this.spacing = spacing;
        for (var c = 0; c < columns; c++) ColumnDefinitions.Add(new ColumnDefinition());
    }

    public void Add(FrameworkElement element)
    {
        var index = Children.Count;
        var row = index / columns;
        var column = index % columns;
        if (column == 0) RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        element.Margin = new Thickness(column == 0 ? 0 : spacing / 2, row == 0 ? 0 : spacing, column == columns - 1 ? 0 : spacing / 2, 0);
        SetRow(element, row);
        SetColumn(element, column);
        Children.Add(element);
    }
}

/// <summary>DeadlockTableEditor in macos/DeadlockPractice.swift.</summary>
public static class DeadlockTableEditor
{
    public static void Show(DeadlockProblem problem, Action<DeadlockProblem> onSave)
    {
        var available = new List<List<string>> { problem.Available.Select(v => v.ToString()).ToList() };
        var allocation = problem.Allocation.Select(r => r.Select(v => v.ToString()).ToList()).ToList();
        var demand = problem.Demand.Select(r => r.Select(v => v.ToString()).ToList()).ToList();
        Window? window = null;

        DeadlockProblem? Parsed()
        {
            static int Parse(string s) => int.TryParse(s.Trim(), out var v) ? v : -1;
            var candidate = new DeadlockProblem(problem.Mode, "Custom problem", null,
                available[0].Select(Parse).ToArray(),
                allocation.Select(r => r.Select(Parse).ToArray()).ToArray(),
                demand.Select(r => r.Select(Parse).ToArray()).ToArray());
            return candidate.IsValid ? candidate : null;
        }

        var sheet = new SheetContent(self =>
        {
            var width = available[0].Count;
            UIElement Fields(List<List<string>> matrix, int row, string label, string key) =>
                H(4, Enumerable.Range(0, width).Select(r => (UIElement)SheetContent.TextField($"{key}-{row}-{r}",
                    row < matrix.Count && r < matrix[row].Count ? matrix[row][r] : "",
                    v => { matrix[row][r] = v; self.Render(); }, $"{label}, {problem.Resource(r)}", 38, center: true)));

            var grid = new Grid();
            for (var c = 0; c < 3; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            void Cell(UIElement e, int row, int column)
            {
                if (e is FrameworkElement fe) fe.Margin = new Thickness(0, row == 0 ? 0 : 9, 16, 0);
                while (grid.RowDefinitions.Count <= row) grid.RowDefinitions.Add(new RowDefinition());
                Grid.SetRow(e, row); Grid.SetColumn(e, column); grid.Children.Add(e);
            }
            Cell(Caption("Process"), 0, 0);
            Cell(Caption("Allocation"), 0, 1);
            Cell(Caption(problem.Mode.InputTitle()), 0, 2);
            for (var p = 0; p < allocation.Count; p++)
            {
                Cell(Mono(problem.Process(p)), p + 1, 0);
                Cell(Fields(allocation, p, $"{problem.Process(p)} allocation", "alloc"), p + 1, 1);
                Cell(Fields(demand, p, $"{problem.Process(p)} {problem.Mode.InputTitle()}", "demand"), p + 1, 2);
            }
            Cell(Mono("Available"), allocation.Count + 1, 0);
            Cell(Fields(available, 0, "Available", "avail"), allocation.Count + 1, 1);

            var parsed = Parsed();
            return V(13,
                Text("Edit problem table", 23, FontWeights.Bold),
                Text(problem.Mode.Title(), color: Theme.Muted),
                H(24,
                    Stepper($"Processes  {allocation.Count}", allocation.Count, 2, 6, count =>
                    {
                        ResizeRows(count, allocation, width);
                        ResizeRows(count, demand, width);
                        self.Render();
                    }),
                    Stepper($"Resources  {width}", width, 1, 4, count =>
                    {
                        ResizeColumns(count, available);
                        ResizeColumns(count, allocation);
                        ResizeColumns(count, demand);
                        self.Render();
                    })),
                grid,
                parsed is null ? Text(problem.Mode == DeadlockMode.Banker
                    ? "Enter whole numbers from 0 to 99. Max must be at least Allocation and cannot exceed the total resources."
                    : "Enter whole numbers from 0 to 99. Each process’s Allocation plus Request must fit the total resources.", 12, color: Theme.Red, wrap: true) : null,
                Divider(),
                H(8, Spacer, Outline("Cancel", null, () => window!.Close()),
                    Primary("Use this table", null, () => { if (Parsed() is { } p) { window!.Close(); onSave(p); } }, parsed is not null, accent: Theme.Purple)));
        });
        sheet.Padding = new Thickness(24);
        sheet.Render();
        window = Sheet("Edit problem table", sheet, 650, Colors.White);
        window.ShowDialog();
    }

    private static void ResizeRows(int count, List<List<string>> matrix, int width)
    {
        if (count < matrix.Count) matrix.RemoveRange(count, matrix.Count - count);
        else matrix.Add(Enumerable.Repeat("0", width).ToList());
    }

    private static void ResizeColumns(int count, List<List<string>> matrix)
    {
        foreach (var row in matrix)
        {
            if (count < row.Count) row.RemoveRange(count, row.Count - count);
            else row.Add("0");
        }
    }
}
