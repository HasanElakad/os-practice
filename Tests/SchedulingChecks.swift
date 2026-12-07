import Foundation

@main
struct SchedulingChecks {
    static func main() {
        let roundRobinJobs = [Job(0, 24), Job(0, 3), Job(0, 3)]
        let roundRobin = Simulation.run(.rr, jobs: roundRobinJobs)
        precondition(roundRobin.segments.map(\.end) == [4, 7, 10, 14, 18, 22, 26, 30])

        let preemptive = Simulation.run(.srtf, jobs: [Job(0, 8), Job(1, 4), Job(2, 2)])
        precondition(preemptive.segments.map(\.process) == [0, 1, 2, 1, 0])
        precondition(preemptive.segments.map(\.end) == [1, 2, 4, 7, 14])

        let policies: [QueuePolicy] = [.roundRobin(2), .roundRobin(4), .fcfs]
        let jobs = [Job(0, 9), Job(0, 3)]
        let shared = Simulation.run(.feedback, jobs: jobs, queuePolicies: policies)
        precondition(shared.segments.map(\.end) == [2, 4, 8, 9, 12])
        let parallel = Simulation.run(.parallel, jobs: jobs, queuePolicies: policies)
        precondition(parallel.segments.filter { $0.process == 0 }.map(\.end) == [2, 6, 9])
        let progress = PracticeProgress.replay(
            jobs: jobs, algorithm: .feedback, placements: [(shared.segments[0], 0)],
            until: 2, prioritize: false, queuePolicies: policies
        )
        precondition(progress.bursts == [[9, 7], [3]])
        precondition(progress.queues == [[1], [0], []])

        let slides = LectureQuestion.scheduling.map(\.slide)
        precondition(slides == slides.sorted() && Set(slides).count == slides.count)
        for question in LectureQuestion.scheduling {
            let inputs = ProblemTable.inputs(question.jobs, columns: question.columns, algorithm: question.algorithm)
            let result = Simulation.run(question.algorithm, jobs: inputs, prioritize: question.columns.contains(.priority))
            for (index, job) in inputs.enumerated() {
                let slices = result.segments.filter { $0.process == index }
                precondition(slices.reduce(0) { $0 + $1.end - $1.start } == job.burst)
                precondition(slices.allSatisfy { $0.start >= job.arrival })
            }
            if question.slide == 158 { precondition(result.end == 83) }
            if question.slide == 159 { precondition(result.end == 127) }
        }
        let deadlockQuestions = DeadlockProblem.lectureQuestions
        precondition(deadlockQuestions.allSatisfy(\.isValid))
        precondition(deadlockQuestions.map(\.positive) == [true, true, false, true, true, false])
        let multipleInstances = deadlockQuestions[1]
        precondition(multipleInstances.firstInvalidStep(in: [0]) == 0)
        precondition(multipleInstances.firstInvalidStep(in: [3, 2, 1, 0]) == nil)
        let banker = deadlockQuestions[3]
        precondition(banker.required[1] == [1, 2, 2])
        precondition(banker.firstInvalidStep(in: [3, 1, 0, 2, 4]) == nil)
        precondition(banker.work(after: [3]) == [5, 4, 3])
        for mode in DeadlockMode.allCases {
            for _ in 0..<40 { precondition(DeadlockProblem.random(mode).isValid) }
        }

        print("Scheduling, custom queues, student replay, and scheduling and deadlock lecture examples passed.")
    }
}
