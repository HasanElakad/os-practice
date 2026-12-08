namespace OSPractice.Core;

/// <summary>Port of Sources/PracticeProgress.swift. Replays what the student placed, independently of the answer key.</summary>
public sealed class PracticeProgress
{
    public required IReadOnlyList<IReadOnlyList<int>> Bursts { get; init; }
    public required int[][] Queues { get; init; }

    private readonly record struct Run(int End, int Queue);

    public static PracticeProgress Replay(IReadOnlyList<Job> jobs, Algorithm algorithm, IReadOnlyList<(Segment Step, int Process)> placements,
        int cutoff, bool prioritize, IReadOnlyList<QueuePolicy> queuePolicies)
    {
        var levels = jobs.Select(job => algorithm.InitialQueue(job)).ToArray();
        var queues = Enumerable.Range(0, queuePolicies.Count).Select(_ => new List<int>()).ToArray();
        var remaining = jobs.Select(j => j.Burst).ToArray();
        var bursts = remaining.Select(r => new List<int> { r }).ToArray();
        var running = new Dictionary<int, Run>();
        var usage = new int[jobs.Count];
        var arrivals = Enumerable.Range(0, jobs.Count).GroupBy(j => jobs[j].Arrival).ToDictionary(g => g.Key, g => g.ToList());
        var dispatches = placements.Where(p => p.Process >= 0).GroupBy(p => p.Step.Start).ToDictionary(g => g.Key, g => g.ToList());
        var dispatchTimes = placements.Select(p => p.Step.Start).ToHashSet();
        var boundaries = new SortedSet<int> { 0, cutoff };
        foreach (var t in arrivals.Keys.Where(t => t <= cutoff)) boundaries.Add(t);
        foreach (var (step, _) in placements)
        {
            boundaries.Add(step.Start);
            boundaries.Add(Math.Min(step.End, cutoff));
        }

        var previous = 0;
        foreach (var time in boundaries)
        {
            foreach (var (job, run) in running)
            {
                var elapsed = Math.Max(0, Math.Min(run.End, time) - previous);
                remaining[job] -= elapsed;
                usage[job] += elapsed;
                if ((run.End <= time || dispatchTimes.Contains(time) || time == cutoff) && bursts[job][^1] != remaining[job])
                    bursts[job].Add(remaining[job]);
            }
            if (arrivals.TryGetValue(time, out var arrived))
                foreach (var job in arrived) queues[levels[job]].Add(job);
            var finished = running.Where(r => r.Value.End <= time).Select(r => r.Key).Order().ToList();
            foreach (var job in finished)
            {
                var run = running[job];
                running.Remove(job);
                if (remaining[job] <= 0) continue;
                if (queuePolicies[run.Queue].Quantum is int quantum && usage[job] >= quantum)
                {
                    levels[job] = algorithm.NextQueue(run.Queue, queues.Length);
                    usage[job] = 0;
                    queues[levels[job]].Add(job);
                }
                else
                {
                    queues[levels[job]].Insert(0, job);
                }
            }
            if (dispatches.TryGetValue(time, out var slots))
            {
                foreach (var (slot, job) in slots)
                {
                    var queue = levels[job];
                    // A trial answer can select a job before it arrives or while it is on another CPU.
                    if (!queues[queue].Contains(job) || remaining[job] <= 0) continue;
                    queues[queue].RemoveAll(x => x == job);
                    running[job] = new Run(Math.Min(slot.End, time + remaining[job]), queue);
                }
            }
            previous = time;
        }
        return new PracticeProgress
        {
            Bursts = bursts.Select(b => (IReadOnlyList<int>)b).ToArray(),
            Queues = Simulation.OrderedQueues(queues.Select(q => (IReadOnlyList<int>)q).ToArray(), jobs, prioritize),
        };
    }
}
