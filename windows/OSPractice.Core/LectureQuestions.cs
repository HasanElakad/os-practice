namespace OSPractice.Core;

/// <summary>Port of Sources/LectureQuestions.swift.</summary>
public sealed record LectureQuestion(int Slide, string Title, string Prompt, Algorithm Algorithm, IReadOnlySet<InputColumn> Columns, IReadOnlyList<Job> Jobs)
{
    private static readonly Job[] MultilevelJobs = [new(0, 7), new(1, 60), new(2, 20), new(3, 40)];
    private static readonly IReadOnlySet<InputColumn> None = new HashSet<InputColumn>();
    private static readonly IReadOnlySet<InputColumn> ArrivalOnly = new HashSet<InputColumn> { InputColumn.Arrival };
    private static readonly IReadOnlySet<InputColumn> PriorityOnly = new HashSet<InputColumn> { InputColumn.Priority };

    // CPU Scheduling lecture, 04 scheduling.pptx. Slide numbers are one-based.
    public static readonly IReadOnlyList<LectureQuestion> Scheduling =
    [
        new(21, "First Come, First Served",
            "Build the FCFS chart when P1, P2, and P3 enter the ready queue in that order.",
            Algorithm.Fcfs, None, [new(0, 24), new(0, 3), new(0, 3)]),
        new(43, "Shortest Job First",
            "Build the chart and choose the shortest available burst at each dispatch.",
            Algorithm.Sjf, ArrivalOnly, [new(0, 6), new(2, 8), new(4, 7), new(5, 3)]),
        new(54, "Non-preemptive SJF",
            "Use SJF with staggered arrivals. Once a process starts, let it finish.",
            Algorithm.Sjf, ArrivalOnly, [new(0, 1), new(1, 4), new(2, 7), new(3, 5)]),
        new(67, "Shortest Remaining Time First",
            "Decide whether an arrival should interrupt the process already running.",
            Algorithm.Srtf, ArrivalOnly, [new(0, 8), new(1, 4), new(2, 9), new(3, 5)]),
        new(88, "Priority Scheduling",
            "Schedule five ready processes in priority order. A smaller number means higher priority.",
            Algorithm.Fcfs, PriorityOnly, [new(0, 10, Priority: 3), new(0, 1, Priority: 1), new(0, 2, Priority: 4),
                                           new(0, 1, Priority: 5), new(0, 5, Priority: 2)]),
        new(103, "Round Robin",
            "All three processes arrive at 0 ms. Build the chart with a 4 ms quantum.",
            Algorithm.Rr, None, [new(0, 24), new(0, 3), new(0, 3)]),
        new(158, "One CPU per Queue",
            "Build three CPU timelines using Q0 with 8 ms, Q1 with 16 ms, and Q2 with FCFS.",
            Algorithm.Parallel, ArrivalOnly, MultilevelJobs),
        new(159, "One CPU for All Queues",
            "Build one shared timeline using Q0 with 8 ms, Q1 with 16 ms, and Q2 with FCFS.",
            Algorithm.Feedback, ArrivalOnly, MultilevelJobs),
        new(160, "Multilevel Student Exercise",
            "Trace the four processes through the 8 ms, 16 ms, and FCFS queues on one CPU.",
            Algorithm.Feedback, ArrivalOnly, [new(0, 20), new(1, 60), new(2, 5), new(2, 40)]),
    ];
}
