struct LectureQuestion: Identifiable {
    var id: Int { slide }

    let slide: Int
    let title: String
    let prompt: String
    let algorithm: Algorithm
    let columns: Set<InputColumn>
    let jobs: [Job]

    init(_ slide: Int, _ title: String, _ prompt: String, _ algorithm: Algorithm,
         _ columns: Set<InputColumn>, _ jobs: [Job]) {
        self.slide = slide
        self.title = title
        self.prompt = prompt
        self.algorithm = algorithm
        self.columns = columns
        self.jobs = jobs
    }

    // CPU Scheduling lecture, 04 scheduling.pptx. Slide numbers are one-based.
    static let scheduling: [Self] = [
        .init(21, "First Come, First Served",
              "Build the FCFS chart when P1, P2, and P3 enter the ready queue in that order.",
              .fcfs, [], [Job(0, 24), Job(0, 3), Job(0, 3)]),
        .init(43, "Shortest Job First",
              "Build the chart and choose the shortest available burst at each dispatch.",
              .sjf, [.arrival], [Job(0, 6), Job(2, 8), Job(4, 7), Job(5, 3)]),
        .init(54, "Non-preemptive SJF",
              "Use SJF with staggered arrivals. Once a process starts, let it finish.",
              .sjf, [.arrival], [Job(0, 1), Job(1, 4), Job(2, 7), Job(3, 5)]),
        .init(67, "Shortest Remaining Time First",
              "Decide whether an arrival should interrupt the process already running.",
              .srtf, [.arrival], [Job(0, 8), Job(1, 4), Job(2, 9), Job(3, 5)]),
        .init(88, "Priority Scheduling",
              "Schedule five ready processes in priority order. A smaller number means higher priority.",
              .fcfs, [.priority], [Job(0, 10, priority: 3), Job(0, 1, priority: 1),
                                    Job(0, 2, priority: 4), Job(0, 1, priority: 5),
                                    Job(0, 5, priority: 2)]),
        .init(103, "Round Robin",
              "All three processes arrive at 0 ms. Build the chart with a 4 ms quantum.",
              .rr, [], [Job(0, 24), Job(0, 3), Job(0, 3)]),
        .init(158, "One CPU per Queue",
              "Build three CPU timelines using Q0 with 8 ms, Q1 with 16 ms, and Q2 with FCFS.",
              .parallel, [.arrival], multilevelJobs),
        .init(159, "One CPU for All Queues",
              "Build one shared timeline using Q0 with 8 ms, Q1 with 16 ms, and Q2 with FCFS.",
              .feedback, [.arrival], multilevelJobs),
        .init(160, "Multilevel Student Exercise",
              "Trace the four processes through the 8 ms, 16 ms, and FCFS queues on one CPU.",
              .feedback, [.arrival], [Job(0, 20), Job(1, 60), Job(2, 5), Job(2, 40)])
    ]

    private static let multilevelJobs = [Job(0, 7), Job(1, 60), Job(2, 20), Job(3, 40)]
}
