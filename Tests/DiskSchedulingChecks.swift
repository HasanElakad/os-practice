import Foundation

/// Verifies the Swift disk-scheduling engine against the cases shared with the Windows edition.
@main
struct DiskSchedulingChecks {
    static func main() throws {
        let url = URL(fileURLWithPath: "shared/io-devices/disk-scheduling-cases.json")
        let root = try JSONSerialization.jsonObject(with: Data(contentsOf: url)) as! [String: Any]
        let cases = root["cases"] as! [[String: Any]]
        precondition(!cases.isEmpty)

        for item in cases {
            let id = item["id"] as! String
            let algorithm = DiskAlgorithm(rawValue: item["algorithm"] as! String)!
            let problem = DiskProblem(title: id,
                                      start: item["start"] as! Int,
                                      maxTrack: item["maxTrack"] as! Int,
                                      requests: item["requests"] as! [Int],
                                      direction: HeadDirection(rawValue: item["direction"] as! String)!,
                                      sweepToEdge: item["sweepToEdge"] as! Bool)
            let expected = item["expected"] as! [String: Any]
            precondition(problem.isValid, "\(id): invalid input")

            let steps = DiskScheduler.solve(algorithm, problem: problem)
            check(steps.map(\.request) == expected["order"] as! [Int], id, "order")
            check(steps.map(\.track) == expected["tracks"] as! [Int], id, "tracks")
            check(steps.map(\.distance) == expected["distances"] as! [Int], id, "distances")
            let legs = steps.map { $0.legs.map { [$0.from, $0.to] } }
            check(legs == expected["legs"] as! [[[Int]]], id, "legs")
            let total = steps.reduce(0) { $0 + $1.distance }
            check(total == expected["total"] as! Int, id, "total")
            let average = Double(total) / Double(problem.requests.count)
            check(abs(average - (expected["average"] as! NSNumber).doubleValue) < 0.006, id, "average")
            let first = DiskScheduler.allowed(algorithm, problem: problem, state: DiskState(problem))
            check(first == expected["allowedFirst"] as! [Int], id, "allowedFirst")

            // The worked solution must replay as a fully valid student attempt.
            let replay = DiskScheduler.replay(steps.map(\.request), algorithm: algorithm, problem: problem)
            check(replay.valid.allSatisfy { $0 } && replay.steps == steps && replay.state.pending.isEmpty, id, "replay")

            // Every tied first choice is accepted and still leads to a complete valid attempt.
            for choice in first {
                var choices = [choice]
                var state = DiskScheduler.serve(choice, algorithm: algorithm, problem: problem, state: DiskState(problem))!.state
                while let next = DiskScheduler.allowed(algorithm, problem: problem, state: state).min() {
                    choices.append(next)
                    state = DiskScheduler.serve(next, algorithm: algorithm, problem: problem, state: state)!.state
                }
                check(DiskScheduler.replay(choices, algorithm: algorithm, problem: problem).valid.allSatisfy { $0 }, id, "tie \(choice)")
            }
        }

        // The app's lecture presets must match the shared cases exactly.
        let lectureCases = cases.filter { $0["slide"] != nil }
        precondition(DiskLectureQuestion.all.count == lectureCases.count)
        let slides = DiskLectureQuestion.all.map(\.slide)
        precondition(slides == slides.sorted())
        for (question, item) in zip(DiskLectureQuestion.all, lectureCases) {
            let p = question.problem
            precondition(question.slide == item["slide"] as! Int && question.resultSlide == item["resultSlide"] as! Int)
            precondition(question.algorithm.rawValue == item["algorithm"] as! String)
            precondition(p.start == item["start"] as! Int && p.maxTrack == item["maxTrack"] as! Int)
            precondition(p.requests == item["requests"] as! [Int])
            precondition(p.direction.rawValue == item["direction"] as! String && p.sweepToEdge == item["sweepToEdge"] as! Bool)
        }

        // A wrong first choice is rejected with an explanation, and random problems stay valid.
        let fifo = DiskLectureQuestion.all[0].problem
        let start = DiskState(fifo)
        precondition(!DiskScheduler.allowed(.fifo, problem: fifo, state: start).contains(2))
        precondition(DiskScheduler.explanation(for: 2, algorithm: .fifo, problem: fifo, state: start).contains("Request 1"))
        let wrong = DiskScheduler.replay([2, 0], algorithm: .fifo, problem: fifo)
        // Later steps are judged from the student's own path, so one mistake does not cascade.
        precondition(wrong.valid == [false, true])
        for algorithm in DiskAlgorithm.allCases {
            for count in 1...DiskProblem.requestLimit {
                let problem = DiskProblem.random(count: count, algorithm: algorithm)
                precondition(problem.isValid)
                precondition(DiskScheduler.solve(algorithm, problem: problem).count == count)
            }
        }

        print("Disk scheduling: \(cases.count) shared cases, lecture presets, ties, and replay passed.")
    }

    private static func check(_ condition: Bool, _ id: String, _ field: String) {
        precondition(condition, "\(id): \(field) does not match shared/io-devices/disk-scheduling-cases.json")
    }
}
