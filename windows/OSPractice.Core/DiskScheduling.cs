using System.Text.Json.Serialization;

namespace OSPractice.Core;

/// <summary>Disk scheduling for the I/O Devices module. Mirrors Sources/DiskScheduling.swift and shared/io-devices.</summary>
public enum DiskAlgorithm { Fifo, Sstf, Scan, Cscan }

public enum HeadDirection { Increasing, Decreasing }

public static class DiskInfo
{
    public static readonly DiskAlgorithm[] All = Enum.GetValues<DiskAlgorithm>();
    public static readonly HeadDirection[] Directions = Enum.GetValues<HeadDirection>();

    public static string Title(this DiskAlgorithm a) => a switch
    {
        DiskAlgorithm.Fifo => "First In, First Out",
        DiskAlgorithm.Sstf => "Shortest Service Time First",
        DiskAlgorithm.Scan => "SCAN",
        _ => "C-SCAN",
    };

    public static string ShortTitle(this DiskAlgorithm a) => a switch
    {
        DiskAlgorithm.Fifo => "FIFO",
        DiskAlgorithm.Sstf => "SSTF",
        DiskAlgorithm.Scan => "SCAN",
        _ => "C-SCAN",
    };

    public static string Rule(this DiskAlgorithm a) => a switch
    {
        DiskAlgorithm.Fifo => "Serve the requests in the order they arrived in the queue.",
        DiskAlgorithm.Sstf => "Choose the pending request closest to the current head position.",
        DiskAlgorithm.Scan => "Move in one direction and serve each request the arm reaches. Reverse after the last request in that direction.",
        _ => "Serve requests in one direction only. After the last one, return to the farthest pending request on the other side and sweep the same way again.",
    };

    public static bool UsesDirection(this DiskAlgorithm a) => a is DiskAlgorithm.Scan or DiskAlgorithm.Cscan;

    /// <summary>The identifier used in shared/io-devices/disk-scheduling-cases.json.</summary>
    public static string Key(this DiskAlgorithm a) => a.ToString().ToLowerInvariant();
    public static string Key(this HeadDirection d) => d.ToString().ToLowerInvariant();

    public static string Title(this HeadDirection d) => d == HeadDirection.Increasing ? "Toward higher tracks" : "Toward lower tracks";
    public static HeadDirection Reversed(this HeadDirection d) => d == HeadDirection.Increasing ? HeadDirection.Decreasing : HeadDirection.Increasing;
}

public sealed record DiskProblem(string Title, int Start, int MaxTrack, IReadOnlyList<int> Requests, HeadDirection Direction, bool SweepToEdge)
{
    public const int RequestLimit = 16;
    public const int MaximumTrackLimit = 999;

    [JsonIgnore] public bool IsValid =>
        MaxTrack is >= 1 and <= MaximumTrackLimit
        && Start >= 0 && Start <= MaxTrack
        && Requests.Count is >= 1 and <= RequestLimit
        && Requests.All(t => t >= 0 && t <= MaxTrack);

    public static DiskProblem Random(int count, Random? random = null)
    {
        var r = random ?? System.Random.Shared;
        const int maxTrack = 199;
        return new DiskProblem("Random problem", r.Next(0, maxTrack + 1), maxTrack,
            Enumerable.Range(0, count).Select(_ => r.Next(0, maxTrack + 1)).ToArray(),
            r.Next(2) == 0 ? HeadDirection.Increasing : HeadDirection.Decreasing, false);
    }
}

public readonly record struct DiskLeg(int From, int To)
{
    public int Distance => Math.Abs(To - From);
}

public sealed record DiskStep(int Request, int Track, IReadOnlyList<DiskLeg> Legs)
{
    public int Distance => Legs.Sum(l => l.Distance);
}

/// <summary>The head position, travel direction, and requests still waiting after some decisions.</summary>
public sealed record DiskState(int Head, HeadDirection Direction, IReadOnlyList<int> Pending)
{
    public static DiskState Initial(DiskProblem problem) =>
        new(problem.Start, problem.Direction, Enumerable.Range(0, problem.Requests.Count).ToArray());
}

public sealed record DiskReplay(IReadOnlyList<DiskStep> Steps, IReadOnlyList<bool> Valid, DiskState State);

public static class DiskScheduler
{
    /// <summary>Every request index the algorithm may serve next. Equally good choices are all returned.</summary>
    public static List<int> Allowed(DiskAlgorithm algorithm, DiskProblem problem, DiskState state)
    {
        var tracks = problem.Requests;
        var pending = state.Pending;
        if (pending.Count == 0) return [];
        switch (algorithm)
        {
            case DiskAlgorithm.Fifo:
                return [pending.Min()];
            case DiskAlgorithm.Sstf:
                return Closest(pending, state.Head, tracks);
            default:
                var ahead = pending.Where(p => IsAhead(tracks[p], state.Head, state.Direction)).ToList();
                if (ahead.Count > 0) return Closest(ahead, state.Head, tracks);
                if (algorithm == DiskAlgorithm.Scan) return Closest(pending, state.Head, tracks);
                // C-SCAN restarts the sweep from the far side of the remaining requests.
                var target = state.Direction == HeadDirection.Increasing
                    ? pending.Min(p => tracks[p])
                    : pending.Max(p => tracks[p]);
                return pending.Where(p => tracks[p] == target).ToList();
        }
    }

    /// <summary>Serves one request, returning the head's legs and the new state. Returns null for an invalid index.</summary>
    public static (DiskStep Step, DiskState State)? Serve(int request, DiskAlgorithm algorithm, DiskProblem problem, DiskState state)
    {
        if (!state.Pending.Contains(request)) return null;
        var track = problem.Requests[request];
        var direction = state.Direction;
        var legs = new List<DiskLeg>();
        var head = state.Head;
        void Move(int target, bool keepZero = false)
        {
            if (target != head || keepZero) legs.Add(new DiskLeg(head, target));
            head = target;
        }

        if (algorithm.UsesDirection() && !IsAhead(track, state.Head, state.Direction))
        {
            var edge = state.Direction == HeadDirection.Increasing ? problem.MaxTrack : 0;
            if (algorithm == DiskAlgorithm.Scan)
            {
                if (problem.SweepToEdge) Move(edge);
                direction = state.Direction.Reversed();
            }
            else if (problem.SweepToEdge)
            {
                Move(edge);
                Move(state.Direction == HeadDirection.Increasing ? 0 : problem.MaxTrack);
            }
        }
        Move(track, keepZero: true);
        var next = new DiskState(track, direction, state.Pending.Where(p => p != request).ToArray());
        return (new DiskStep(request, track, legs), next);
    }

    /// <summary>The worked solution. Ties are broken by the earlier request in the queue.</summary>
    public static List<DiskStep> Solve(DiskAlgorithm algorithm, DiskProblem problem)
    {
        var state = DiskState.Initial(problem);
        var steps = new List<DiskStep>();
        while (Allowed(algorithm, problem, state) is { Count: > 0 } options && Serve(options.Min(), algorithm, problem, state) is { } result)
        {
            steps.Add(result.Step);
            state = result.State;
        }
        return steps;
    }

    /// <summary>Replays a student's choices. Each step is judged against the state their own earlier choices produced.</summary>
    public static DiskReplay Replay(IEnumerable<int> choices, DiskAlgorithm algorithm, DiskProblem problem)
    {
        var state = DiskState.Initial(problem);
        var steps = new List<DiskStep>();
        var valid = new List<bool>();
        foreach (var choice in choices)
        {
            var options = Allowed(algorithm, problem, state);
            if (Serve(choice, algorithm, problem, state) is not { } result) break;
            valid.Add(options.Contains(choice));
            steps.Add(result.Step);
            state = result.State;
        }
        return new DiskReplay(steps, valid, state);
    }

    /// <summary>A short explanation of why a choice is not the next request.</summary>
    public static string Explanation(int choice, DiskAlgorithm algorithm, DiskProblem problem, DiskState state)
    {
        var tracks = problem.Requests;
        var options = Allowed(algorithm, problem, state);
        if (options.Count == 0) return "All requests are already served.";
        var best = options.Min();
        var chosen = tracks[choice];
        var target = tracks[best];
        switch (algorithm)
        {
            case DiskAlgorithm.Fifo:
                return $"FIFO serves requests in queue order. Request {best + 1} (track {target}) arrived before request {choice + 1} (track {chosen}).";
            case DiskAlgorithm.Sstf:
                return $"Track {chosen} is {Math.Abs(chosen - state.Head)} tracks from the head at {state.Head}. Track {target} is closer, at {Math.Abs(target - state.Head)} tracks.";
            default:
                var towards = state.Direction == HeadDirection.Increasing ? "higher" : "lower";
                var ahead = state.Pending.Any(p => IsAhead(tracks[p], state.Head, state.Direction));
                if (ahead && !IsAhead(chosen, state.Head, state.Direction))
                    return $"The arm is moving toward {towards} tracks. Serve track {target} before the arm changes direction.";
                if (ahead)
                    return $"The arm reaches track {target} before track {chosen} while moving toward {towards} tracks.";
                if (algorithm == DiskAlgorithm.Scan)
                    return $"No requests remain toward {towards} tracks, so the arm reverses. Track {target} is the first one it reaches.";
                return $"No requests remain toward {towards} tracks. C-SCAN returns to the farthest pending track, {target}, and sweeps toward {towards} tracks again.";
        }
    }

    public static string Hint(DiskAlgorithm algorithm, DiskState state) => algorithm switch
    {
        DiskAlgorithm.Fifo => "Find the waiting request with the lowest request number.",
        DiskAlgorithm.Sstf => $"Compare |track − {state.Head}| for every pending request.",
        _ => $"The arm is at {state.Head} moving toward {(state.Direction == HeadDirection.Increasing ? "higher" : "lower")} tracks. Which pending track does it reach first?",
    };

    private static bool IsAhead(int track, int head, HeadDirection direction) =>
        direction == HeadDirection.Increasing ? track >= head : track <= head;

    private static List<int> Closest(IReadOnlyList<int> candidates, int head, IReadOnlyList<int> tracks)
    {
        if (candidates.Count == 0) return [];
        var best = candidates.Min(c => Math.Abs(tracks[c] - head));
        return candidates.Where(c => Math.Abs(tracks[c] - head) == best).ToList();
    }
}

public sealed record DiskLectureQuestion(int Slide, int ResultSlide, string Title, string Prompt, DiskAlgorithm Algorithm, DiskProblem Problem)
{
    public static readonly IReadOnlyList<int> LectureRequests = [55, 58, 39, 18, 90, 160, 150, 38, 184];

    // I/O Devices lecture, IO devices.pptx. Slide numbers are one-based.
    // Table 11.2 (slides 26, 29, 31, 33) gives the worked results for these inputs.
    public static readonly IReadOnlyList<DiskLectureQuestion> All =
    [
        Lecture(25, 26, DiskAlgorithm.Fifo, "First In, First Out",
            "Serve the nine requests in the order they arrived. The head starts at track 100."),
        Lecture(28, 29, DiskAlgorithm.Sstf, "Shortest Service Time First",
            "Always choose the pending request with the least arm movement from the head."),
        Lecture(30, 31, DiskAlgorithm.Scan, "SCAN",
            "Start at track 100 moving toward higher tracks. Reverse after the last request."),
        Lecture(32, 33, DiskAlgorithm.Cscan, "C-SCAN",
            "Start at track 100 moving toward higher tracks. Return to the lowest request and sweep up again."),
    ];

    private static DiskLectureQuestion Lecture(int slide, int resultSlide, DiskAlgorithm algorithm, string title, string prompt) =>
        new(slide, resultSlide, title, prompt, algorithm,
            new DiskProblem($"{title} · Slide {slide}", 100, 199, LectureRequests, HeadDirection.Increasing, false));
}
