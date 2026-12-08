namespace OSPractice.Core;

/// <summary>Port of Sources/ProblemTable.swift.</summary>
public enum InputColumn { Arrival, Priority, Queue }

public static class InputColumnInfo
{
    public static readonly InputColumn[] All = Enum.GetValues<InputColumn>();

    public static string Title(this InputColumn c) => c switch
    {
        InputColumn.Arrival => "Arrival",
        InputColumn.Priority => "Priority",
        _ => "Queue",
    };

    public static bool AppliesTo(this InputColumn c, Algorithm algorithm) =>
        c != InputColumn.Queue || algorithm.IsStaticQueue();

    public static string DefaultDescription(this InputColumn c) => c switch
    {
        InputColumn.Arrival => "All processes arrive at 0 ms.",
        InputColumn.Priority => "All processes use priority 2.",
        _ => "All processes start in Q0.",
    };
}

public static class ProblemTable
{
    public const int ProcessLimit = 24;
    public const int MaximumTime = 999;
    public const int MaximumPriority = 99;

    public static Job[] Inputs(IEnumerable<Job> jobs, ISet<InputColumn> columns, Algorithm algorithm) =>
        jobs.Select(job => new Job(
            columns.Contains(InputColumn.Arrival) ? job.Arrival : 0, job.Burst,
            Priority: columns.Contains(InputColumn.Priority) ? job.Priority : 2,
            Group: columns.Contains(InputColumn.Queue) && algorithm.IsStaticQueue() ? job.Group : 0)).ToArray();

    public static Job[] Random(int count, Random? random = null)
    {
        var r = random ?? System.Random.Shared;
        var jobs = Enumerable.Range(0, count)
            .Select(_ => new Job(r.Next(0, 13), r.Next(1, 17), Priority: r.Next(1, 6), Group: r.Next(0, 2))).ToArray();
        if (jobs.Length > 0) jobs[0] = jobs[0] with { Arrival = 0 };
        return jobs;
    }
}

public sealed class ProblemRow
{
    public ProblemRow(Job? job = null)
    {
        job ??= new Job(0, 4);
        Arrival = job.Arrival.ToString();
        Burst = job.Burst.ToString();
        Priority = job.Priority.ToString();
        Group = job.Group;
    }

    public Guid Id { get; } = Guid.NewGuid();
    public string Arrival { get; set; }
    public string Burst { get; set; }
    public string Priority { get; set; }
    public int Group { get; set; }

    public Job? ToJob(ISet<InputColumn> columns)
    {
        if (Integer(Burst, 1, ProblemTable.MaximumTime) is not int burst) return null;
        var arrival = Integer(Arrival, 0, ProblemTable.MaximumTime);
        var priority = Integer(Priority, 1, ProblemTable.MaximumPriority);
        if (columns.Contains(InputColumn.Arrival) && arrival is null) return null;
        if (columns.Contains(InputColumn.Priority) && priority is null) return null;
        return new Job(arrival ?? 0, burst, priority ?? 2, Group);
    }

    private static int? Integer(string value, int min, int max) =>
        int.TryParse(value.Trim(), out var parsed) && parsed >= min && parsed <= max ? parsed : null;
}
