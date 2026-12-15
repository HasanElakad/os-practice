using System.Text.Json;
using OSPractice.Core;

// Windows checks: the C# port of Tests/SchedulingChecks.swift plus every case in shared/.
var failures = new List<string>();
void Check(bool condition, string message)
{
    if (!condition) failures.Add(message);
}

var shared = FindShared();

// Port of Tests/SchedulingChecks.swift.
{
    var roundRobin = Simulation.Run(Algorithm.Rr, [new(0, 24), new(0, 3), new(0, 3)]);
    Check(roundRobin.Segments.Select(s => s.End).SequenceEqual([4, 7, 10, 14, 18, 22, 26, 30]), "Swift check: round robin ends");
    var preemptive = Simulation.Run(Algorithm.Srtf, [new(0, 8), new(1, 4), new(2, 2)]);
    Check(preemptive.Segments.Select(s => s.Process).SequenceEqual(new int?[] { 0, 1, 2, 1, 0 }), "Swift check: SRTF processes");
    Check(preemptive.Segments.Select(s => s.End).SequenceEqual([1, 2, 4, 7, 14]), "Swift check: SRTF ends");

    QueuePolicy[] policies = [QueuePolicy.RoundRobin(2), QueuePolicy.RoundRobin(4), QueuePolicy.Fcfs];
    Job[] jobs = [new(0, 9), new(0, 3)];
    var sharedCpu = Simulation.Run(Algorithm.Feedback, jobs, queuePolicies: policies);
    Check(sharedCpu.Segments.Select(s => s.End).SequenceEqual([2, 4, 8, 9, 12]), "Swift check: feedback ends");
    var parallel = Simulation.Run(Algorithm.Parallel, jobs, queuePolicies: policies);
    Check(parallel.Segments.Where(s => s.Process == 0).Select(s => s.End).SequenceEqual([2, 6, 9]), "Swift check: parallel ends");
    var progress = PracticeProgress.Replay(jobs, Algorithm.Feedback, [(sharedCpu.Segments[0], 0)], 2, false, policies);
    Check(progress.Bursts[0].SequenceEqual([9, 7]) && progress.Bursts[1].SequenceEqual([3]), "Swift check: replay bursts");
    Check(progress.Queues[0].SequenceEqual([1]) && progress.Queues[1].SequenceEqual([0]) && progress.Queues[2].Length == 0, "Swift check: replay queues");

    var slides = LectureQuestion.Scheduling.Select(q => q.Slide).ToList();
    Check(slides.SequenceEqual(slides.Order()) && slides.Distinct().Count() == slides.Count, "Scheduling lecture slides are ordered and unique");
    foreach (var question in LectureQuestion.Scheduling)
    {
        var inputs = ProblemTable.Inputs(question.Jobs, question.Columns.ToHashSet(), question.Algorithm);
        var result = Simulation.Run(question.Algorithm, inputs, question.Columns.Contains(InputColumn.Priority));
        for (var i = 0; i < inputs.Length; i++)
        {
            var slices = result.Segments.Where(s => s.Process == i).ToList();
            Check(slices.Sum(s => s.End - s.Start) == inputs[i].Burst, $"Slide {question.Slide}: P{i + 1} total burst");
            Check(slices.All(s => s.Start >= inputs[i].Arrival), $"Slide {question.Slide}: P{i + 1} starts after arrival");
        }
        if (question.Slide == 158) Check(result.End == 83, "Slide 158 ends at 83");
        if (question.Slide == 159) Check(result.End == 127, "Slide 159 ends at 127");
    }

    var deadlock = DeadlockProblem.LectureQuestions;
    Check(deadlock.All(q => q.IsValid), "Deadlock lecture questions are valid");
    Check(deadlock.Select(q => q.Positive).SequenceEqual([true, true, false, true, true, false]), "Deadlock lecture verdicts");
    Check(deadlock[1].FirstInvalidStep([0]) == 0 && deadlock[1].FirstInvalidStep([3, 2, 1, 0]) is null, "Deadlock alternate order");
    Check(deadlock[3].Required[1].SequenceEqual([1, 2, 2]), "Banker need row");
    Check(deadlock[3].FirstInvalidStep([3, 1, 0, 2, 4]) is null, "Banker alternate safe sequence");
    Check(deadlock[3].Work([3]).SequenceEqual([5, 4, 3]), "Banker work after P3");
    foreach (var mode in DeadlockModeInfo.All)
        for (var i = 0; i < 40; i++) Check(DeadlockProblem.Random(mode).IsValid, $"Random {mode.Title()} problem is valid");
}

// shared/scheduling/scheduling-cases.json
var schedulingCases = Cases(Path.Combine(shared, "scheduling", "scheduling-cases.json"));
foreach (var item in schedulingCases)
{
    var id = item.GetProperty("id").GetString()!;
    var algorithm = Enum.Parse<Algorithm>(item.GetProperty("algorithm").GetString()!, ignoreCase: true);
    var jobs = item.GetProperty("jobs").EnumerateArray()
        .Select(j => j.EnumerateArray().Select(v => v.GetInt32()).ToArray())
        .Select(v => new Job(v[0], v[1], v[2], v[3])).ToArray();
    var prioritize = item.GetProperty("prioritize").GetBoolean();
    QueuePolicy[]? policies = item.TryGetProperty("policies", out var p)
        ? p.EnumerateArray().Select(v => v.GetInt32() == 0 ? QueuePolicy.Fcfs : QueuePolicy.RoundRobin(v.GetInt32())).ToArray()
        : null;
    var result = Simulation.Run(algorithm, jobs, prioritize, policies);
    var expected = item.GetProperty("expected");
    if (expected.TryGetProperty("segments", out var segments))
    {
        var actual = result.Segments.Select(s => new[] { s.Lane, s.Start, s.End, s.Process ?? -1 }).ToList();
        var wanted = segments.EnumerateArray().Select(s => s.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToList();
        Check(actual.Count == wanted.Count && actual.Zip(wanted).All(t => t.First.SequenceEqual(t.Second)), $"{id}: segments");
    }
    if (expected.TryGetProperty("segmentEnds", out var ends))
        Check(result.Segments.Select(s => s.End).SequenceEqual(Ints(ends)), $"{id}: segment ends");
    if (expected.TryGetProperty("processEnds", out var processEnds))
        foreach (var entry in processEnds.EnumerateObject())
            Check(result.Segments.Where(s => s.Process == int.Parse(entry.Name)).Select(s => s.End).SequenceEqual(Ints(entry.Value)), $"{id}: P{entry.Name} ends");
    if (expected.TryGetProperty("end", out var end)) Check(result.End == end.GetInt32(), $"{id}: end");
    if (expected.TryGetProperty("waiting", out var waiting))
    {
        var metrics = jobs.Select((job, i) => result.Metrics(i, job)).ToList();
        Check(metrics.Select(m => m.Waiting).SequenceEqual(Ints(waiting)), $"{id}: waiting");
        Check(metrics.Select(m => m.Turnaround).SequenceEqual(Ints(expected.GetProperty("turnaround"))), $"{id}: turnaround");
    }
    if (item.TryGetProperty("replay", out var replay))
    {
        var placements = Ints(replay.GetProperty("placements")).Select(i => (result.Segments[i], result.Segments[i].Process ?? -1)).ToList();
        var progress = PracticeProgress.Replay(jobs, algorithm, placements, replay.GetProperty("cutoff").GetInt32(), prioritize,
            policies ?? algorithm.DefaultQueuePolicies());
        var bursts = replay.GetProperty("bursts").EnumerateArray().Select(Ints).ToList();
        var queues = replay.GetProperty("queues").EnumerateArray().Select(Ints).ToList();
        Check(progress.Bursts.Zip(bursts).All(t => t.First.SequenceEqual(t.Second)), $"{id}: replay bursts");
        Check(progress.Queues.Zip(queues).All(t => t.First.SequenceEqual(t.Second)), $"{id}: replay queues");
    }
    if (item.TryGetProperty("slide", out var slide))
    {
        var question = LectureQuestion.Scheduling.FirstOrDefault(q => q.Slide == slide.GetInt32());
        Check(question is not null && question.Algorithm == algorithm
              && ProblemTable.Inputs(question.Jobs, question.Columns.ToHashSet(), algorithm).SequenceEqual(jobs),
              $"{id}: matches the lecture preset for slide {slide.GetInt32()}");
    }
}

// shared/deadlock/deadlock-cases.json
var deadlockCases = Cases(Path.Combine(shared, "deadlock", "deadlock-cases.json"));
foreach (var item in deadlockCases)
{
    var id = item.GetProperty("id").GetString()!;
    var mode = item.GetProperty("mode").GetString() == "banker" ? DeadlockMode.Banker : DeadlockMode.Graph;
    var problem = new DeadlockProblem(mode, id, item.GetProperty("slide").GetInt32(), Ints(item.GetProperty("available")),
        Matrix(item.GetProperty("allocation")), Matrix(item.GetProperty("demand")));
    var expected = item.GetProperty("expected");
    Check(problem.IsValid, $"{id}: valid");
    Check(problem.Positive == expected.GetProperty("positive").GetBoolean(), $"{id}: verdict");
    var order = problem.FinishOrder();
    Check(order.SequenceEqual(Ints(expected.GetProperty("finishOrder"))), $"{id}: finish order");
    Check(problem.Unresolved(order).SequenceEqual(Ints(expected.GetProperty("unresolved"))), $"{id}: unresolved");
    if (expected.TryGetProperty("need", out var need))
        Check(problem.Required.Zip(Matrix(need)).All(t => t.First.SequenceEqual(t.Second)), $"{id}: need");
    if (expected.TryGetProperty("workAfter", out var workAfter))
        Check(problem.Work(Ints(workAfter.GetProperty("steps"))).SequenceEqual(Ints(workAfter.GetProperty("work"))), $"{id}: work");
    if (expected.TryGetProperty("stepChecks", out var stepChecks))
        foreach (var stepCheck in stepChecks.EnumerateArray())
        {
            var first = stepCheck.GetProperty("firstInvalid");
            int? wanted = first.ValueKind == JsonValueKind.Null ? null : first.GetInt32();
            Check(problem.FirstInvalidStep(Ints(stepCheck.GetProperty("steps"))) == wanted, $"{id}: step check");
        }
    var lecture = DeadlockProblem.LectureQuestions.FirstOrDefault(q => q.Slide == problem.Slide);
    Check(lecture is not null && lecture.Mode == mode && lecture.Available.SequenceEqual(problem.Available)
          && lecture.Allocation.Zip(problem.Allocation).All(t => t.First.SequenceEqual(t.Second))
          && lecture.Demand.Zip(problem.Demand).All(t => t.First.SequenceEqual(t.Second)),
          $"{id}: matches the lecture preset for slide {problem.Slide}");
}

// shared/io-devices/disk-scheduling-cases.json
var diskCases = Cases(Path.Combine(shared, "io-devices", "disk-scheduling-cases.json"));
foreach (var item in diskCases)
{
    var id = item.GetProperty("id").GetString()!;
    var algorithm = DiskInfo.All.Single(a => a.Key() == item.GetProperty("algorithm").GetString());
    var problem = new DiskProblem(id, item.GetProperty("start").GetInt32(), item.GetProperty("maxTrack").GetInt32(),
        Ints(item.GetProperty("requests")),
        DiskInfo.Directions.Single(d => d.Key() == item.GetProperty("direction").GetString()),
        item.GetProperty("sweepToEdge").GetBoolean());
    var expected = item.GetProperty("expected");
    Check(problem.IsValid, $"{id}: valid input");

    var steps = DiskScheduler.Solve(algorithm, problem);
    Check(steps.Select(s => s.Request).SequenceEqual(Ints(expected.GetProperty("order"))), $"{id}: order");
    Check(steps.Select(s => s.Track).SequenceEqual(Ints(expected.GetProperty("tracks"))), $"{id}: tracks");
    Check(steps.Select(s => s.Distance).SequenceEqual(Ints(expected.GetProperty("distances"))), $"{id}: distances");
    var legs = expected.GetProperty("legs").EnumerateArray().Select(step => step.EnumerateArray().Select(Ints).ToList()).ToList();
    Check(steps.Count == legs.Count && steps.Zip(legs).All(t => t.First.Legs.Count == t.Second.Count
          && t.First.Legs.Zip(t.Second).All(l => l.First.From == l.Second[0] && l.First.To == l.Second[1])), $"{id}: legs");
    var total = steps.Sum(s => s.Distance);
    Check(total == expected.GetProperty("total").GetInt32(), $"{id}: total");
    Check(Math.Abs((double)total / problem.Requests.Count - expected.GetProperty("average").GetDouble()) < 0.006, $"{id}: average");
    var first = DiskScheduler.Allowed(algorithm, problem, DiskState.Initial(problem));
    Check(first.SequenceEqual(Ints(expected.GetProperty("allowedFirst"))), $"{id}: allowed first choices");

    var replay = DiskScheduler.Replay(steps.Select(s => s.Request), algorithm, problem);
    Check(replay.Valid.All(v => v) && replay.State.Pending.Count == 0 && replay.Steps.Count == steps.Count, $"{id}: replay");
    foreach (var choice in first)
    {
        var choices = new List<int> { choice };
        var state = DiskScheduler.Serve(choice, algorithm, problem, DiskState.Initial(problem))!.Value.State;
        while (DiskScheduler.Allowed(algorithm, problem, state) is { Count: > 0 } options)
        {
            choices.Add(options.Min());
            state = DiskScheduler.Serve(options.Min(), algorithm, problem, state)!.Value.State;
        }
        Check(DiskScheduler.Replay(choices, algorithm, problem).Valid.All(v => v), $"{id}: tie choice {choice}");
    }
}
{
    var lectureCases = diskCases.Where(c => c.TryGetProperty("slide", out _)).ToList();
    Check(DiskLectureQuestion.All.Count == lectureCases.Count, "Disk lecture preset count");
    foreach (var (question, item) in DiskLectureQuestion.All.Zip(lectureCases))
    {
        var p = question.Problem;
        Check(question.Slide == item.GetProperty("slide").GetInt32() && question.ResultSlide == item.GetProperty("resultSlide").GetInt32()
              && question.Algorithm.Key() == item.GetProperty("algorithm").GetString()
              && p.Start == item.GetProperty("start").GetInt32() && p.MaxTrack == item.GetProperty("maxTrack").GetInt32()
              && p.Requests.SequenceEqual(Ints(item.GetProperty("requests")))
              && p.Direction.Key() == item.GetProperty("direction").GetString()
              && p.SweepToEdge == item.GetProperty("sweepToEdge").GetBoolean(),
              $"Disk lecture preset for slide {question.Slide} matches the shared case");
    }
    var fifo = DiskLectureQuestion.All[0].Problem;
    var start = DiskState.Initial(fifo);
    Check(!DiskScheduler.Allowed(DiskAlgorithm.Fifo, fifo, start).Contains(2), "FIFO rejects request 3 first");
    Check(DiskScheduler.Explanation(2, DiskAlgorithm.Fifo, fifo, start).Contains("Request 1"), "FIFO explanation names request 1");
    Check(DiskScheduler.Replay([2, 0], DiskAlgorithm.Fifo, fifo).Valid.SequenceEqual([false, true]), "A wrong step does not cascade");
    foreach (var algorithm in DiskInfo.All)
        for (var count = 1; count <= DiskProblem.RequestLimit; count++)
        {
            var problem = DiskProblem.Random(count);
            Check(problem.IsValid && DiskScheduler.Solve(algorithm, problem).Count == count, $"Random {algorithm.ShortTitle()} problem");
        }
}

// Port of Tests/PracticeLogChecks.swift.
{
    var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    try
    {
        var path = Path.Combine(folder, "practice.json");
        var log = new PracticeLog(path);
        var cpu = new CpuAttempt(
            Algorithm.Feedback, Exercise.Example(Algorithm.Feedback),
            [InputColumn.Arrival, InputColumn.Priority],
            [QueuePolicy.RoundRobin(2), QueuePolicy.RoundRobin(4), QueuePolicy.Fcfs],
            false, new Dictionary<string, int> { ["0-0"] = 0 }, new Dictionary<string, int>(),
            [new CpuPlacement("0-0", null)], true);
        var banker = DeadlockProblem.LectureQuestions[3];
        var resource = new ResourceAttempt(
            banker, [], banker.Required.Select(r => r.Select(v => v.ToString()).ToArray()).ToArray(),
            [0], null, false, false, "");
        var disk = new DiskAttempt(
            DiskAlgorithm.Fifo, DiskLectureQuestion.All[0].Problem, true,
            [0], [[]], [], false);
        var id = Guid.NewGuid();
        log.Save(id, Attempt.ForCpu(cpu), solved: false, progress: "0", mistake: "Wrong process");
        log.Save(id, Attempt.ForCpu(cpu), solved: false, progress: "1");
        log.Save(Guid.NewGuid(), Attempt.ForResources(resource), solved: false, progress: "Need", assisted: true);
        log.Save(Guid.NewGuid(), Attempt.ForDisk(disk), solved: false, progress: "1");

        var reopened = new PracticeLog(path);
        Check(!log.SaveFailed && reopened.Records.Count == log.Records.Count, "PracticeLog: save and reopen count");
        Check(reopened.Records.Count == 3 && reopened.Records[^1].Mistakes.SequenceEqual(["Wrong process"]), "PracticeLog: mistakes preserved");
        Check(reopened.Records[1].Assisted, "PracticeLog: assisted flag preserved");
        var savedCpu = reopened.Records[2].Attempt.Cpu;
        Check(savedCpu is not null && savedCpu.Simulation.Segments.Select(seg => seg.Id).SequenceEqual(cpu.Simulation.Segments.Select(seg => seg.Id)),
            "PracticeLog: resumed CPU simulation matches");
        reopened.Remove(id);
        Check(new PracticeLog(path).Records.Count == 2, "PracticeLog: remove persists");
    }
    finally
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }
}

if (failures.Count > 0)
{
    foreach (var failure in failures) Console.Error.WriteLine($"FAILED: {failure}");
    return 1;
}
Console.WriteLine($"Scheduling ({schedulingCases.Count} shared cases), deadlock ({deadlockCases.Count}), disk scheduling ({diskCases.Count}), and practice history checks passed, plus the Swift regression checks.");
return 0;

static string FindShared()
{
    foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
    {
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "shared");
            if (File.Exists(Path.Combine(candidate, "io-devices", "disk-scheduling-cases.json"))) return candidate;
        }
    }
    throw new DirectoryNotFoundException("Could not find the repository's shared/ folder.");
}

static List<JsonElement> Cases(string path) =>
    JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("cases").EnumerateArray().ToList();

static int[] Ints(JsonElement element) => element.EnumerateArray().Select(v => v.GetInt32()).ToArray();

static int[][] Matrix(JsonElement element) => element.EnumerateArray().Select(Ints).ToArray();
