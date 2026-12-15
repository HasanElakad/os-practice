using System.Text.Json.Serialization;

namespace OSPractice.Core;

/// <summary>Port of Sources/Scheduling.swift. Keep the behavior identical to the Swift engine.</summary>
public readonly record struct QueuePolicy(int? Quantum)
{
    public static QueuePolicy Fcfs => new(null);
    public static QueuePolicy RoundRobin(int quantum) => new(quantum);
    [JsonIgnore] public string Label => Quantum is int q ? $"RR {q} ms" : "FCFS";
}

public enum Algorithm { Fcfs, Sjf, Srtf, Rr, Fixed, TimeShare, Feedback, Parallel }

public static class AlgorithmInfo
{
    public static readonly Algorithm[] All = Enum.GetValues<Algorithm>();

    public static string Title(this Algorithm a) => a switch
    {
        Algorithm.Fcfs => "First Come, First Served",
        Algorithm.Sjf => "Shortest Job First",
        Algorithm.Srtf => "Shortest Remaining Time First",
        Algorithm.Rr => "Round Robin",
        Algorithm.Fixed => "Multilevel Queue · Fixed Priority",
        Algorithm.TimeShare => "Multilevel Queue · Time Sharing",
        Algorithm.Feedback => "Multilevel Feedback · One CPU",
        _ => "Multilevel Feedback · CPU per Queue",
    };

    public static string Rule(this Algorithm a) => a switch
    {
        Algorithm.Fcfs => "Choose the process that arrived earliest. Run it to completion.",
        Algorithm.Sjf => "Choose the ready process with the shortest CPU burst. Run it to completion.",
        Algorithm.Srtf => "Choose the smallest remaining burst. A strictly shorter arrival can preempt the running process.",
        Algorithm.Rr => "Take the front of the queue for up to 4 ms. New arrivals join before an expired process requeues.",
        Algorithm.Fixed => "At dispatch, serve foreground first. Each queue uses its configured policy.",
        Algorithm.TimeShare => "Q0 owns the CPU for 8 ms, then Q1 for 2 ms. Repeat. If the assigned queue is empty, the other can borrow time.",
        Algorithm.Feedback => "One CPU serves the highest nonempty queue at dispatch. An unfinished job moves down after using a Round Robin quantum.",
        _ => "Each queue has its own CPU and runs independently. An unfinished job moves down after using a Round Robin quantum.",
    };

    public static bool IsFeedback(this Algorithm a) => a is Algorithm.Feedback or Algorithm.Parallel;
    public static bool IsStaticQueue(this Algorithm a) => a is Algorithm.Fixed or Algorithm.TimeShare;
    public static int LaneCount(this Algorithm a) => a == Algorithm.Parallel ? 3 : 1;
    public static bool HasConfigurableQueues(this Algorithm a) => a.IsFeedback() || a.IsStaticQueue();
    public static bool UsesQueueView(this Algorithm a) => a.HasConfigurableQueues() || a == Algorithm.Rr;

    public static QueuePolicy[] DefaultQueuePolicies(this Algorithm a)
    {
        if (a.IsFeedback()) return [QueuePolicy.RoundRobin(8), QueuePolicy.RoundRobin(16), QueuePolicy.Fcfs];
        if (a.IsStaticQueue()) return [QueuePolicy.RoundRobin(4), QueuePolicy.Fcfs];
        if (a == Algorithm.Rr) return [QueuePolicy.RoundRobin(4)];
        return [QueuePolicy.Fcfs];
    }

    public static int NextQueue(this Algorithm a, int queue, int queueCount) =>
        a.IsFeedback() ? Math.Min(queue + 1, queueCount - 1) : queue;

    public static int InitialQueue(this Algorithm a, Job job) => a.IsStaticQueue() ? job.Group : 0;

    public static string Hint(this Algorithm a, Segment step)
    {
        if (step.Process is null) return $"No process is ready on this CPU at {step.Start} ms.";
        if (step.Snapshot.Continuing is int continued)
            return $"P{continued + 1} was already running. Check whether any ready process can preempt it.";
        return a switch
        {
            Algorithm.Fcfs => $"Compare arrival times for the ready processes at {step.Start} ms.",
            Algorithm.Sjf => $"Compare the original burst lengths of the ready processes at {step.Start} ms.",
            Algorithm.Srtf => $"Compare remaining time at {step.Start} ms, including the process running just before an arrival.",
            Algorithm.Rr => "Use the head of the ready queue. An unfinished process goes to the tail after its quantum.",
            Algorithm.Fixed or Algorithm.Feedback => "Find the highest-priority nonempty queue, then use its head.",
            Algorithm.TimeShare => $"Check which queue owns the time window at {step.Start} ms before choosing from its head.",
            _ => $"Look at the head of Q{step.Lane}. This CPU only serves its own queue.",
        };
    }
}

public sealed record Job(int Arrival, int Burst, int Priority = 2, int Group = 0);

public sealed record Exercise(string Title, IReadOnlyList<Job> Jobs)
{
    public static Exercise Example(Algorithm algorithm)
    {
        if (algorithm.IsFeedback())
            return new("Jobs moving through three queues", [new(0, 7), new(1, 27), new(2, 11), new(3, 5)]);
        if (algorithm.IsStaticQueue())
            return new("Interactive and batch jobs", [new(0, 7), new(0, 5, Group: 1), new(2, 4), new(3, 3, Group: 1)]);
        if (algorithm is Algorithm.Fcfs or Algorithm.Sjf or Algorithm.Rr)
            return new("Three simultaneous arrivals", [new(0, 24), new(0, 3), new(0, 3)]);
        return new("Staggered arrivals", [new(0, 8, Priority: 3), new(1, 4, Priority: 2), new(2, 2, Priority: 1), new(4, 5, Priority: 1)]);
    }
}

public sealed record Snapshot(int[][] Queues, int[] Remaining, int? Continuing);

public sealed class Segment
{
    public Segment(int lane, int start, int end, int? process, Snapshot snapshot)
    {
        Lane = lane; Start = start; End = end; Process = process; Snapshot = snapshot;
    }
    public string Id => $"{Lane}-{Start}";
    public int Lane { get; }
    public int Start { get; }
    public int End { get; set; }
    public int? Process { get; }
    public Snapshot Snapshot { get; }
}

public sealed class Simulation
{
    public required IReadOnlyList<Segment> Segments { get; init; }
    public required int End { get; init; }
    public required IReadOnlyList<string> QueueNames { get; init; }
    public required IReadOnlyList<QueuePolicy> QueuePolicies { get; init; }
    public required IReadOnlyDictionary<int, double> TimelinePositions { get; init; }

    private sealed class Running(int job, int queue, int used, int segmentIndex)
    {
        public int Job { get; } = job;
        public int Queue { get; } = queue;
        public int Used { get; set; } = used;
        public int SegmentIndex { get; } = segmentIndex;
    }

    public static Simulation Run(Algorithm algorithm, IReadOnlyList<Job> jobs, bool prioritize = false, IReadOnlyList<QueuePolicy>? queuePolicies = null)
    {
        var time = 0;
        var remaining = jobs.Select(j => j.Burst).ToArray();
        var policies = (queuePolicies ?? algorithm.DefaultQueuePolicies()).ToArray();
        var queueNames = algorithm.HasConfigurableQueues()
            ? policies.Select((p, i) => $"Q{i} · {p.Label}").ToArray()
            : ["Ready queue"];
        var queues = Enumerable.Range(0, queueNames.Length).Select(_ => new List<int>()).ToArray();
        var running = new Running?[algorithm.LaneCount()];
        var carriedSlice = new int[jobs.Count];
        var laneSegments = Enumerable.Range(0, algorithm.LaneCount()).Select(_ => new List<Segment>()).ToArray();

        while (remaining.Any(r => r > 0))
        {
            for (var job = 0; job < jobs.Count; job++)
                if (jobs[job].Arrival == time) queues[algorithm.InitialQueue(jobs[job])].Add(job);

            for (var lane = 0; lane < running.Length; lane++)
            {
                if (running[lane] is not { } current) continue;
                if (remaining[current.Job] == 0)
                {
                    running[lane] = null;
                }
                else if (current.Used == policies[current.Queue].Quantum)
                {
                    var nextQueue = algorithm.NextQueue(current.Queue, policies.Length);
                    carriedSlice[current.Job] = 0;
                    queues[nextQueue].Add(current.Job);
                    running[lane] = null;
                }
            }

            // The shared time-sliced CPU switches at its queue's window even when a burst is unfinished.
            if (algorithm == Algorithm.TimeShare && running[0] is { } shared)
            {
                var owner = time % 10 < 8 ? 0 : 1;
                if (shared.Queue != owner && queues[owner].Count > 0)
                {
                    carriedSlice[shared.Job] = shared.Used;
                    queues[shared.Queue].Insert(0, shared.Job);
                    running[0] = null;
                }
            }

            for (var lane = 0; lane < running.Length; lane++)
            {
                int? preempted = null;
                if (running[lane] is { } current
                    && BestJob(queues[current.Queue], algorithm, jobs, remaining, prioritize) is int candidate
                    && ShouldPreempt(current.Job, candidate, algorithm, jobs, remaining, prioritize))
                {
                    queues[current.Queue].Add(current.Job);
                    running[lane] = null;
                    preempted = current.Job;
                }
                if (running[lane] is null)
                {
                    var queue = SelectedQueue(queues, algorithm, time, lane);
                    var snapshot = new Snapshot(OrderedQueues(queues, jobs, prioritize), (int[])remaining.Clone(), preempted);
                    var segments = laneSegments[lane];
                    if (queue is int q && BestJob(queues[q], algorithm, jobs, remaining, prioritize) is int job)
                    {
                        queues[q].RemoveAll(x => x == job);
                        running[lane] = new Running(job, q, carriedSlice[job], segments.Count);
                        segments.Add(new Segment(lane, time, time + 1, job, snapshot));
                    }
                    else if (segments.Count > 0 && segments[^1].Process is null)
                    {
                        segments[^1].End = time + 1;
                    }
                    else
                    {
                        segments.Add(new Segment(lane, time, time + 1, null, snapshot));
                    }
                }
            }

            for (var lane = 0; lane < running.Length; lane++)
            {
                if (running[lane] is { } current)
                {
                    remaining[current.Job] -= 1;
                    laneSegments[lane][current.SegmentIndex].End = time + 1;
                    current.Used += 1;
                }
            }
            time += 1;
        }

        var all = laneSegments.SelectMany(s => s).OrderBy(s => s.Start).ThenBy(s => s.Lane).ToList();
        var boundaries = all.SelectMany(s => new[] { s.Start, s.End }).Distinct().Order().ToList();
        var positions = new Dictionary<int, double> { [0] = 0.0 };
        var position = 0.0;
        for (var i = 0; i + 1 < boundaries.Count; i++)
        {
            position += Math.Min(132, Math.Max(29, (boundaries[i + 1] - boundaries[i]) * 25.0));
            positions[boundaries[i + 1]] = position;
        }
        return new Simulation
        {
            Segments = all, End = time, QueueNames = queueNames, QueuePolicies = policies, TimelinePositions = positions,
        };
    }

    private static int? SelectedQueue(List<int>[] queues, Algorithm algorithm, int time, int lane)
    {
        if (algorithm == Algorithm.Parallel) return queues[lane].Count == 0 ? null : lane;
        if (algorithm == Algorithm.TimeShare)
        {
            var owner = time % 10 < 8 ? 0 : 1;
            if (queues[owner].Count > 0) return owner;
        }
        for (var i = 0; i < queues.Length; i++) if (queues[i].Count > 0) return i;
        return null;
    }

    public static int[][] OrderedQueues(IReadOnlyList<IReadOnlyList<int>> queues, IReadOnlyList<Job> jobs, bool prioritize)
    {
        if (!prioritize) return queues.Select(q => q.ToArray()).ToArray();
        return queues.Select(q => q.Select((job, offset) => (job, offset))
            .OrderBy(t => jobs[t.job].Priority).ThenBy(t => t.offset)
            .Select(t => t.job).ToArray()).ToArray();
    }

    private static int[][] OrderedQueues(List<int>[] queues, IReadOnlyList<Job> jobs, bool prioritize) =>
        OrderedQueues(queues.Select(q => (IReadOnlyList<int>)q).ToArray(), jobs, prioritize);

    private static int? BestJob(List<int> queue, Algorithm algorithm, IReadOnlyList<Job> jobs, int[] remaining, bool prioritize)
    {
        IEnumerable<int> candidates = queue;
        if (prioritize && queue.Count > 0)
        {
            var highest = queue.Min(j => jobs[j].Priority);
            candidates = queue.Where(j => jobs[j].Priority == highest);
        }
        var list = candidates.ToList();
        if (list.Count == 0) return null;
        return algorithm switch
        {
            Algorithm.Sjf => list.OrderBy(j => jobs[j].Burst).ThenBy(j => jobs[j].Arrival).ThenBy(j => j).First(),
            Algorithm.Srtf => list.OrderBy(j => remaining[j]).ThenBy(j => jobs[j].Arrival).ThenBy(j => j).First(),
            _ => list[0],
        };
    }

    private static bool ShouldPreempt(int current, int candidate, Algorithm algorithm, IReadOnlyList<Job> jobs, int[] remaining, bool prioritize)
    {
        if (algorithm != Algorithm.Srtf) return false;
        if (prioritize && jobs[candidate].Priority != jobs[current].Priority)
            return jobs[candidate].Priority < jobs[current].Priority;
        return remaining[candidate] < remaining[current];
    }

    public (int Waiting, int Turnaround, int Response) Metrics(int job, Job input)
    {
        var slices = Segments.Where(s => s.Process == job).ToList();
        var turnaround = (slices.Count > 0 ? slices[^1].End : input.Arrival) - input.Arrival;
        return (turnaround - input.Burst, turnaround, (slices.Count > 0 ? slices[0].Start : input.Arrival) - input.Arrival);
    }
}
