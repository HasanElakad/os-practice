import Foundation

@main
struct PracticeLogChecks {
    @MainActor static func main() throws {
        let folder = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
        defer { try? FileManager.default.removeItem(at: folder) }
        let url = folder.appending(path: "practice.json")
        let log = PracticeLog(url: url)
        let cpu = CPUAttempt(
            algorithm: .feedback, exercise: .example(for: .feedback),
            columns: [.arrival, .priority], policies: [.roundRobin(2), .roundRobin(4), .fcfs],
            example: false, answers: ["0-0": 0], checked: [:],
            edits: [.init(step: "0-0", previous: nil)], deferred: true)
        let banker = DeadlockProblem.lectureQuestions[3]
        let resource = ResourceAttempt(
            problem: banker, steps: [], need: banker.required.map { $0.map(String.init) },
            checkedRows: [0], verdict: nil, deferred: false, checked: false, message: "")
        let disk = DiskAttempt(
            algorithm: .fifo, problem: DiskLectureQuestion.all[0].problem, lecture: true,
            choices: [0], edits: [[]], checked: [], deferred: false)
        let id = UUID()
        log.save(id, .cpu(cpu), solved: false, progress: "0", mistake: "Wrong process")
        log.save(id, .cpu(cpu), solved: false, progress: "1")
        log.save(UUID(), .resources(resource), solved: false, progress: "Need", assisted: true)
        log.save(UUID(), .disk(disk), solved: false, progress: "1")
        let reopened = PracticeLog(url: url)
        precondition(!log.saveFailed && reopened.records == log.records)
        precondition(reopened.records.count == 3 && reopened.records.last?.mistakes == ["Wrong process"])
        precondition(reopened.records[1].assisted)
        guard case .cpu(let saved) = reopened.records[2].attempt else { fatalError() }
        precondition(saved.simulation.segments.map(\.id) == cpu.simulation.segments.map(\.id))
        reopened.remove(id)
        precondition(PracticeLog(url: url).records.count == 2)
        print("Mac practice history saved, resumed and deleted across all three modules.")
    }
}
