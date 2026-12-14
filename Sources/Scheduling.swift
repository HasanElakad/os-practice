import Foundation

enum QueuePolicy: Equatable, Codable {
    case fcfs
    case roundRobin(Int)

    var quantum: Int? {
        if case let .roundRobin(value) = self { return value }
        return nil
    }

    var label: String {
        if let quantum { return "RR \(quantum) ms" }
        return "FCFS"
    }
}

enum Algorithm: String, CaseIterable, Identifiable, Codable {
    case fcfs, sjf, srtf, rr
    case fixed, timeShare, feedback, parallel
    var id: Self { self }

    var title: String {
        switch self {
        case .fcfs: "First Come, First Served"
        case .sjf: "Shortest Job First"
        case .srtf: "Shortest Remaining Time First"
        case .rr: "Round Robin"
        case .fixed: "Multilevel Queue · Fixed Priority"
        case .timeShare: "Multilevel Queue · Time Sharing"
        case .feedback: "Multilevel Feedback · One CPU"
        case .parallel: "Multilevel Feedback · CPU per Queue"
        }
    }

    var rule: String {
        switch self {
        case .fcfs: "Choose the process that arrived earliest. Run it to completion."
        case .sjf: "Choose the ready process with the shortest CPU burst. Run it to completion."
        case .srtf: "Choose the smallest remaining burst. A strictly shorter arrival can preempt the running process."
        case .rr: "Take the front of the queue for up to 4 ms. New arrivals join before an expired process requeues."
        case .fixed: "At dispatch, serve foreground first. Each queue uses its configured policy."
        case .timeShare: "Q0 owns the CPU for 8 ms, then Q1 for 2 ms. Repeat. If the assigned queue is empty, the other can borrow time."
        case .feedback: "One CPU serves the highest nonempty queue at dispatch. An unfinished job moves down after using a Round Robin quantum."
        case .parallel: "Each queue has its own CPU and runs independently. An unfinished job moves down after using a Round Robin quantum."
        }
    }

    var isFeedback: Bool { self == .feedback || self == .parallel }
    var isStaticQueue: Bool { self == .fixed || self == .timeShare }
    var laneCount: Int { self == .parallel ? 3 : 1 }
    var hasConfigurableQueues: Bool { isFeedback || isStaticQueue }
    var usesQueueView: Bool { hasConfigurableQueues || self == .rr }

    var defaultQueuePolicies: [QueuePolicy] {
        if isFeedback { return [.roundRobin(8), .roundRobin(16), .fcfs] }
        if isStaticQueue { return [.roundRobin(4), .fcfs] }
        if self == .rr { return [.roundRobin(4)] }
        return [.fcfs]
    }

    func nextQueue(afterQuantumIn queue: Int, queueCount: Int) -> Int {
        isFeedback ? min(queue + 1, queueCount - 1) : queue
    }

    func initialQueue(for job: Job) -> Int {
        if isStaticQueue { return job.group }
        return 0
    }

    func hint(for step: Segment) -> String {
        if step.process == nil { return "No process is ready on this CPU at \(step.start) ms." }
        if let continued = step.snapshot.continuing {
            return "P\(continued + 1) was already running. Check whether any ready process can preempt it."
        }
        switch self {
        case .fcfs: return "Compare arrival times for the ready processes at \(step.start) ms."
        case .sjf: return "Compare the original burst lengths of the ready processes at \(step.start) ms."
        case .srtf: return "Compare remaining time at \(step.start) ms, including the process running just before an arrival."
        case .rr: return "Use the head of the ready queue. An unfinished process goes to the tail after its quantum."
        case .fixed, .feedback: return "Find the highest-priority nonempty queue, then use its head."
        case .timeShare: return "Check which queue owns the time window at \(step.start) ms before choosing from its head."
        case .parallel: return "Look at the head of Q\(step.lane). This CPU only serves its own queue."
        }
    }
}

struct Job: Equatable, Codable {
    let arrival: Int
    let burst: Int
    let priority: Int
    let group: Int

    init(_ arrival: Int, _ burst: Int, priority: Int = 2, group: Int = 0) {
        self.arrival = arrival
        self.burst = burst
        self.priority = priority
        self.group = group
    }
}

struct Exercise: Equatable, Codable {
    let title: String
    let jobs: [Job]

    static func example(for algorithm: Algorithm) -> Exercise {
        if algorithm.isFeedback {
            return Exercise(title: "Jobs moving through three queues",
                            jobs: [Job(0, 7), Job(1, 27), Job(2, 11), Job(3, 5)])
        }
        if algorithm.isStaticQueue {
            return Exercise(title: "Interactive and batch jobs",
                            jobs: [Job(0, 7), Job(0, 5, group: 1), Job(2, 4), Job(3, 3, group: 1)])
        }
        if [.fcfs, .sjf, .rr].contains(algorithm) {
            return Exercise(title: "Three simultaneous arrivals", jobs: [Job(0, 24), Job(0, 3), Job(0, 3)])
        }
        return Exercise(title: "Staggered arrivals",
                        jobs: [Job(0, 8, priority: 3), Job(1, 4, priority: 2),
                               Job(2, 2, priority: 1), Job(4, 5, priority: 1)])
    }
}

struct Snapshot {
    let queues: [[Int]]
    let remaining: [Int]
    let continuing: Int?
}

struct Segment: Identifiable {
    var id: String { "\(lane)-\(start)" }
    let lane: Int
    let start: Int
    var end: Int
    let process: Int?
    let snapshot: Snapshot
}

struct Simulation {
    let segments: [Segment]
    let end: Int
    let queueNames: [String]
    let queuePolicies: [QueuePolicy]
    let timelinePositions: [Int: Double]

    private struct Running {
        let job: Int
        let queue: Int
        var used: Int
        let segmentIndex: Int
    }

    static func run(_ algorithm: Algorithm, jobs: [Job], prioritize: Bool = false, queuePolicies: [QueuePolicy]? = nil) -> Self {
        var time = 0
        var remaining = jobs.map(\.burst)
        let policies = queuePolicies ?? algorithm.defaultQueuePolicies
        let queueNames = algorithm.hasConfigurableQueues
            ? policies.enumerated().map { "Q\($0.offset) · \($0.element.label)" }
            : ["Ready queue"]
        var queues = Array(repeating: [Int](), count: queueNames.count)
        var running = Array<Running?>(repeating: nil, count: algorithm.laneCount)
        var carriedSlice = Array(repeating: 0, count: jobs.count)
        var laneSegments = Array(repeating: [Segment](), count: algorithm.laneCount)

        while remaining.contains(where: { $0 > 0 }) {
            for job in jobs.indices where jobs[job].arrival == time {
                queues[algorithm.initialQueue(for: jobs[job])].append(job)
            }
            for lane in running.indices {
                guard let current = running[lane] else { continue }
                if remaining[current.job] == 0 {
                    running[lane] = nil
                } else if current.used == policies[current.queue].quantum {
                    let nextQueue = algorithm.nextQueue(afterQuantumIn: current.queue, queueCount: policies.count)
                    carriedSlice[current.job] = 0
                    queues[nextQueue].append(current.job)
                    running[lane] = nil
                }
            }

            // The shared time-sliced CPU switches at its queue's window even when a burst is unfinished.
            if algorithm == .timeShare, let current = running[0] {
                let owner = time % 10 < 8 ? 0 : 1
                if current.queue != owner && !queues[owner].isEmpty {
                    carriedSlice[current.job] = current.used
                    queues[current.queue].insert(current.job, at: 0)
                    running[0] = nil
                }
            }

            for lane in running.indices {
                var preempted: Int?
                if let current = running[lane],
                   let candidate = bestJob(in: queues[current.queue], algorithm: algorithm, jobs: jobs, remaining: remaining, prioritize: prioritize),
                   shouldPreempt(current.job, with: candidate, algorithm: algorithm, jobs: jobs, remaining: remaining, prioritize: prioritize) {
                    queues[current.queue].append(current.job)
                    running[lane] = nil
                    preempted = current.job
                }
                if running[lane] == nil {
                    let queue = selectedQueue(queues, algorithm: algorithm, time: time, lane: lane)
                    let snapshot = Snapshot(queues: orderedQueues(queues, jobs: jobs, prioritize: prioritize), remaining: remaining, continuing: preempted)
                    if let queue, let job = bestJob(in: queues[queue], algorithm: algorithm, jobs: jobs, remaining: remaining, prioritize: prioritize) {
                        queues[queue].removeAll { $0 == job }
                        running[lane] = Running(job: job, queue: queue, used: carriedSlice[job], segmentIndex: laneSegments[lane].count)
                        laneSegments[lane].append(Segment(lane: lane, start: time, end: time + 1, process: job, snapshot: snapshot))
                    } else if laneSegments[lane].last?.process == nil && !laneSegments[lane].isEmpty {
                        laneSegments[lane][laneSegments[lane].count - 1].end = time + 1
                    } else {
                        laneSegments[lane].append(Segment(lane: lane, start: time, end: time + 1, process: nil, snapshot: snapshot))
                    }
                }

            }

            for lane in running.indices {
                if var current = running[lane] {
                    remaining[current.job] -= 1
                    laneSegments[lane][current.segmentIndex].end = time + 1
                    current.used += 1
                    running[lane] = current
                }
            }
            time += 1
        }

        let segments = laneSegments.flatMap { $0 }.sorted { ($0.start, $0.lane) < ($1.start, $1.lane) }
        let boundaries = Set(segments.flatMap { [$0.start, $0.end] }).sorted()
        var timelinePositions = [0: 0.0]
        var position = 0.0
        for (start, end) in zip(boundaries, boundaries.dropFirst()) {
            position += min(132, max(29, Double(end - start) * 25))
            timelinePositions[end] = position
        }
        return Simulation(segments: segments, end: time, queueNames: queueNames,
                          queuePolicies: policies, timelinePositions: timelinePositions)
    }

    private static func selectedQueue(_ queues: [[Int]], algorithm: Algorithm, time: Int, lane: Int) -> Int? {
        if algorithm == .parallel { return queues[lane].isEmpty ? nil : lane }
        if algorithm == .timeShare {
            let owner = time % 10 < 8 ? 0 : 1
            if !queues[owner].isEmpty { return owner }
        }
        return queues.firstIndex { !$0.isEmpty }
    }

    static func orderedQueues(_ queues: [[Int]], jobs: [Job], prioritize: Bool) -> [[Int]] {
        guard prioritize else { return queues }
        return queues.map { queue in
            queue.enumerated().sorted {
                (jobs[$0.element].priority, $0.offset) < (jobs[$1.element].priority, $1.offset)
            }.map(\.element)
        }
    }

    private static func bestJob(in queue: [Int], algorithm: Algorithm, jobs: [Job], remaining: [Int], prioritize: Bool) -> Int? {
        let candidates: [Int]
        if prioritize, let highest = queue.map({ jobs[$0].priority }).min() {
            candidates = queue.filter { jobs[$0].priority == highest }
        } else {
            candidates = queue
        }
        switch algorithm {
        case .fcfs: return candidates.first
        case .sjf: return candidates.min { (jobs[$0].burst, jobs[$0].arrival, $0) < (jobs[$1].burst, jobs[$1].arrival, $1) }
        case .srtf: return candidates.min { (remaining[$0], jobs[$0].arrival, $0) < (remaining[$1], jobs[$1].arrival, $1) }
        default: return candidates.first
        }
    }

    private static func shouldPreempt(_ current: Int, with candidate: Int, algorithm: Algorithm, jobs: [Job], remaining: [Int], prioritize: Bool) -> Bool {
        guard algorithm == .srtf else { return false }
        if prioritize && jobs[candidate].priority != jobs[current].priority {
            return jobs[candidate].priority < jobs[current].priority
        }
        return remaining[candidate] < remaining[current]
    }

    func metrics(for job: Int, input: Job) -> (waiting: Int, turnaround: Int, response: Int) {
        let slices = segments.filter { $0.process == job }
        let turnaround = (slices.last?.end ?? input.arrival) - input.arrival
        return (turnaround - input.burst, turnaround, (slices.first?.start ?? input.arrival) - input.arrival)
    }
}
