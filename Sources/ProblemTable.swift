import Foundation

enum InputColumn: String, CaseIterable, Identifiable, Codable {
    case arrival = "Arrival"
    case priority = "Priority"
    case queue = "Queue"

    var id: Self { self }

    func applies(to algorithm: Algorithm) -> Bool {
        switch self {
        case .arrival: true
        case .priority: true
        case .queue: algorithm.isStaticQueue
        }
    }

    var defaultDescription: String {
        switch self {
        case .arrival: "All processes arrive at 0 ms."
        case .priority: "All processes use priority 2."
        case .queue: "All processes start in Q0."
        }
    }
}

enum ProblemTable {
    static let processLimit = 24
    static let maximumTime = 999
    static let maximumPriority = 99

    static func inputs(_ jobs: [Job], columns: Set<InputColumn>, algorithm: Algorithm) -> [Job] {
        jobs.map { job in
            Job(columns.contains(.arrival) ? job.arrival : 0, job.burst,
                priority: columns.contains(.priority) ? job.priority : 2,
                group: columns.contains(.queue) && algorithm.isStaticQueue ? job.group : 0)
        }
    }

    static func random(count: Int) -> [Job] {
        var jobs = (0..<count).map { _ in
            Job(Int.random(in: 0...12), Int.random(in: 1...16),
                priority: Int.random(in: 1...5), group: Int.random(in: 0...1))
        }
        if let first = jobs.first {
            jobs[0] = Job(0, first.burst, priority: first.priority, group: first.group)
        }
        return jobs
    }
}

struct ProblemRow: Identifiable {
    let id = UUID()
    var arrival: String
    var burst: String
    var priority: String
    var group: Int

    init(_ job: Job = Job(0, 4)) {
        arrival = String(job.arrival)
        burst = String(job.burst)
        priority = String(job.priority)
        group = job.group
    }

    func job(columns: Set<InputColumn>) -> Job? {
        guard let burstValue = integer(burst, in: 1...ProblemTable.maximumTime) else { return nil }
        let arrivalValue = integer(arrival, in: 0...ProblemTable.maximumTime)
        let priorityValue = integer(priority, in: 1...ProblemTable.maximumPriority)
        if columns.contains(.arrival) && arrivalValue == nil { return nil }
        if columns.contains(.priority) && priorityValue == nil { return nil }
        return Job(arrivalValue ?? 0, burstValue, priority: priorityValue ?? 2, group: group)
    }

    private func integer(_ value: String, in range: ClosedRange<Int>) -> Int? {
        guard let parsed = Int(value.trimmingCharacters(in: .whitespacesAndNewlines)), range.contains(parsed) else { return nil }
        return parsed
    }
}
