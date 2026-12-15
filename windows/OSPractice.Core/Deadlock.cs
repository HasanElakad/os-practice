using System.Text.Json.Serialization;

namespace OSPractice.Core;

/// <summary>Port of Sources/Deadlock.swift.</summary>
public enum DeadlockMode { Graph, Banker }

public static class DeadlockModeInfo
{
    public static readonly DeadlockMode[] All = [DeadlockMode.Graph, DeadlockMode.Banker];
    public static string Title(this DeadlockMode m) => m == DeadlockMode.Banker ? "Banker’s algorithm" : "Resource-allocation graphs";
    public static string InputTitle(this DeadlockMode m) => m == DeadlockMode.Banker ? "Max" : "Request";
    public static string PositiveTitle(this DeadlockMode m) => m == DeadlockMode.Banker ? "Safe" : "No deadlock";
    public static string NegativeTitle(this DeadlockMode m) => m == DeadlockMode.Banker ? "Unsafe" : "Deadlock";
}

public sealed class DeadlockProblem
{
    public DeadlockProblem(DeadlockMode mode, string title, int? slide, int[] available, int[][] allocation, int[][] demand)
    {
        Mode = mode; Title = title; Slide = slide; Available = available; Allocation = allocation; Demand = demand;
    }

    public DeadlockMode Mode { get; }
    public string Title { get; }
    public int? Slide { get; }
    public int[] Available { get; }
    public int[][] Allocation { get; }
    public int[][] Demand { get; }
    [JsonIgnore] public string Id => $"{Mode.Title()}-{Title}";
    [JsonIgnore] public IEnumerable<int> Processes => Enumerable.Range(0, Allocation.Length);
    [JsonIgnore] public IEnumerable<int> Resources => Enumerable.Range(0, Available.Length);

    [JsonIgnore] public int[][] Required => Mode == DeadlockMode.Banker
        ? Demand.Zip(Allocation, (d, a) => d.Zip(a, (x, y) => x - y).ToArray()).ToArray()
        : Demand;

    public string Process(int index) => $"P{(Mode == DeadlockMode.Banker ? index : index + 1)}";
    public string Resource(int index) => Mode == DeadlockMode.Banker ? new[] { "A", "B", "C", "D" }[index] : $"R{index + 1}";

    [JsonIgnore] public bool IsValid
    {
        get
        {
            if (Available.Length is < 1 or > 4 || Allocation.Length is < 2 or > 6 || Demand.Length != Allocation.Length) return false;
            if (!Available.All(v => v is >= 0 and <= 99)) return false;
            if (!Allocation.Concat(Demand).All(row => row.Length == Available.Length && row.All(v => v is >= 0 and <= 99))) return false;
            return Processes.All(p => Resources.All(r =>
            {
                var total = Available[r] + Allocation.Sum(row => row[r]);
                return Mode == DeadlockMode.Banker
                    ? Allocation[p][r] <= Demand[p][r] && Demand[p][r] <= total
                    : Allocation[p][r] + Demand[p][r] <= total;
            }));
        }
    }

    public int[] Work(IEnumerable<int> steps) =>
        steps.Aggregate((int[])Available.Clone(), (work, p) => work.Zip(Allocation[p], (a, b) => a + b).ToArray());

    public bool CanFinish(int process, IReadOnlyList<int> steps)
    {
        if (steps.Contains(process)) return false;
        var work = Work(steps);
        return Required[process].Zip(work).All(t => t.First <= t.Second);
    }

    public List<int> FinishOrder(IReadOnlyList<int>? steps = null)
    {
        var order = new List<int>(steps ?? []);
        while (Processes.Cast<int?>().FirstOrDefault(p => CanFinish(p!.Value, order)) is int next) order.Add(next);
        return order;
    }

    public List<int> Unresolved(IReadOnlyList<int> steps) =>
        Processes.Where(p => !steps.Contains(p) && (Mode == DeadlockMode.Banker || Allocation[p].Any(v => v > 0))).ToList();

    [JsonIgnore] public bool Positive => Unresolved(FinishOrder()).Count == 0;

    public int? FirstInvalidStep(IReadOnlyList<int> steps)
    {
        var prefix = new List<int>();
        for (var i = 0; i < steps.Count; i++)
        {
            if (!CanFinish(steps[i], prefix)) return i;
            prefix.Add(steps[i]);
        }
        return null;
    }

    public static readonly IReadOnlyList<DeadlockProblem> LectureQuestions =
    [
        new(DeadlockMode.Graph, "Four resource types", 24, [0, 0, 0, 3],
            [[0, 1, 0, 0], [1, 1, 0, 0], [0, 0, 1, 0]], [[1, 0, 0, 0], [0, 0, 1, 0], [0, 0, 0, 0]]),
        new(DeadlockMode.Graph, "Multiple resource instances", 27, [0, 0],
            [[0, 1], [1, 0], [1, 0], [0, 1]], [[1, 0], [0, 0], [0, 1], [0, 0]]),
        new(DeadlockMode.Graph, "Three competing processes", 30, [0, 0, 0, 3],
            [[0, 1, 0, 0], [1, 1, 0, 0], [0, 0, 1, 0]], [[1, 0, 0, 0], [0, 0, 1, 0], [0, 1, 0, 0]]),
        new(DeadlockMode.Banker, "Five processes and three resources", 59, [3, 3, 2],
            [[0, 1, 0], [2, 0, 0], [3, 0, 2], [2, 1, 1], [0, 0, 2]],
            [[7, 5, 3], [3, 2, 2], [9, 0, 2], [2, 2, 2], [4, 3, 3]]),
        new(DeadlockMode.Banker, "After granting P2 three units of A", 75, [0, 3, 2],
            [[0, 1, 0], [2, 0, 0], [6, 0, 2], [2, 1, 1], [0, 0, 2]],
            [[7, 5, 3], [3, 2, 2], [9, 0, 2], [2, 2, 2], [4, 3, 3]]),
        new(DeadlockMode.Banker, "After granting P0 the request (3, 2, 2)", 99, [0, 1, 0],
            [[3, 3, 2], [2, 0, 0], [3, 0, 2], [2, 1, 1], [0, 0, 2]],
            [[7, 5, 3], [3, 2, 2], [9, 0, 2], [2, 2, 2], [4, 3, 3]]),
    ];

    public static DeadlockProblem Random(DeadlockMode mode, Random? random = null)
    {
        var r = random ?? System.Random.Shared;
        var count = r.Next(3, 6);
        var width = r.Next(2, 4);
        var allocation = Enumerable.Range(0, count).Select(_ => Enumerable.Range(0, width).Select(_ => r.Next(1, 4)).ToArray()).ToArray();
        var available = Enumerable.Range(0, width).Select(_ => r.Next(0, 3)).ToArray();
        var work = (int[])available.Clone();
        var demand = allocation.Select(row => (int[])row.Clone()).ToArray();
        var allowFinish = r.Next(2) == 0;
        foreach (var p in Enumerable.Range(0, count).OrderBy(_ => r.Next()))
        {
            for (var res = 0; res < width; res++)
            {
                var other = Enumerable.Range(0, count).Where(q => q != p).Aggregate(available[res], (sum, q) => sum + allocation[q][res]);
                var request = allowFinish ? r.Next(0, work[res] + 1) : r.Next(available[res] + 1, other + 1);
                demand[p][res] = mode == DeadlockMode.Banker ? allocation[p][res] + request : request;
            }
            work = work.Zip(allocation[p], (a, b) => a + b).ToArray();
        }
        return new DeadlockProblem(mode, "Random problem", null, available, allocation, demand);
    }
}
