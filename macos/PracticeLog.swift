import Combine
import Foundation

enum Lecture: String, CaseIterable, Codable, Identifiable {
    case scheduling = "CPU Scheduling"
    case deadlock = "Deadlock"
    case ioDevices = "I/O Devices"
    var id: Self { self }
    var name: String { rawValue }
}

struct CPUAttempt: Codable, Equatable {
    var algorithm: Algorithm
    var exercise: Exercise
    var columns: Set<InputColumn>
    var policies: [QueuePolicy]
    var example: Bool
    var answers: [String: Int]
    var checked: [String: Int]
    var edits: [Placement]
    var deferred: Bool
    struct Placement: Codable, Equatable {
        let step: String
        let previous: Int?
    }
    var jobs: [Job] { ProblemTable.inputs(exercise.jobs, columns: columns, algorithm: algorithm) }
    var simulation: Simulation {
        Simulation.run(algorithm, jobs: jobs, prioritize: columns.contains(.priority), queuePolicies: policies)
    }
}

struct ResourceAttempt: Codable, Equatable {
    var problem: DeadlockProblem
    var steps: [Int]
    var need: [[String]]
    var checkedRows: Set<Int>
    var verdict: Bool?
    var deferred: Bool
    var checked: Bool
    var message: String
}

struct DiskAttempt: Codable, Equatable {
    var algorithm: DiskAlgorithm
    var problem: DiskProblem
    var lecture: Bool
    var choices: [Int]
    var edits: [[Int]]
    var checked: Set<Int>
    var deferred: Bool
}

enum Attempt: Codable, Equatable {
    case cpu(CPUAttempt)
    case resources(ResourceAttempt)
    case disk(DiskAttempt)
    var lecture: Lecture {
        switch self {
        case .cpu: .scheduling
        case .resources: .deadlock
        case .disk: .ioDevices
        }
    }
    var method: String {
        switch self {
        case .cpu(let a): a.algorithm.title + (a.columns.contains(.priority) ? " + Priority" : "")
        case .resources(let a): a.problem.mode.rawValue
        case .disk(let a): a.algorithm.title
        }
    }
    var title: String {
        switch self {
        case .cpu(let a): a.exercise.title
        case .resources(let a): a.problem.title + (a.problem.slide.map { " · Slide \($0)" } ?? "")
        case .disk(let a): a.problem.title
        }
    }
}

struct PracticeRecord: Identifiable, Codable, Equatable {
    let id: UUID
    var date: Date
    var attempt: Attempt
    var solved: Bool
    var progress: String
    var mistakes: [String]
    var assisted: Bool
}

@MainActor final class PracticeLog: ObservableObject {
    @Published private(set) var records: [PracticeRecord]
    @Published private(set) var saveFailed = false
    private let url: URL
    init(url: URL = URL.applicationSupportDirectory.appending(path: "OS Practice/history-v1.json")) {
        self.url = url
        do {
            records = try JSONDecoder().decode([PracticeRecord].self, from: Data(contentsOf: url))
        } catch {
            records = []
            saveFailed = FileManager.default.fileExists(atPath: url.path)
        }
    }

    func save(
        _ id: UUID, _ attempt: Attempt, solved: Bool, progress: String,
        mistake: String? = nil, assisted: Bool = false
    ) {
        let previous = records.first { $0.id == id }
        var mistakes = previous?.mistakes ?? []
        if let mistake { mistakes.append(mistake) }
        let item = PracticeRecord(
            id: id, date: Date(), attempt: attempt, solved: solved,
            progress: progress, mistakes: mistakes, assisted: assisted || previous?.assisted == true)
        records = [item] + records.filter { $0.id != id }.prefix(99)
        persist()
    }

    func remove(_ id: UUID) {
        records.removeAll { $0.id == id }
        persist()
    }

    private func persist() {
        do {
            try FileManager.default.createDirectory(
                at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
            try JSONEncoder().encode(records).write(to: url, options: .atomic)
            saveFailed = false
        } catch { saveFailed = true }
    }
}
