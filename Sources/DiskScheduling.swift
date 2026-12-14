import Foundation

enum DiskAlgorithm: String, CaseIterable, Identifiable, Codable {
    case fifo, sstf, scan, cscan
    var id: Self { self }

    var title: String {
        switch self {
        case .fifo: "First In, First Out"
        case .sstf: "Shortest Service Time First"
        case .scan: "SCAN"
        case .cscan: "C-SCAN"
        }
    }

    var shortTitle: String {
        switch self {
        case .fifo: "FIFO"
        case .sstf: "SSTF"
        case .scan: "SCAN"
        case .cscan: "C-SCAN"
        }
    }

    var rule: String {
        switch self {
        case .fifo: "Serve the requests in the order they arrived in the queue."
        case .sstf: "Choose the pending request closest to the current head position."
        case .scan: "Move in one direction and serve each request the arm reaches. Reverse after the last request in that direction."
        case .cscan: "Serve requests in one direction only. After the last one, return to the farthest pending request on the other side and sweep the same way again."
        }
    }

    var usesDirection: Bool { self == .scan || self == .cscan }
}

enum HeadDirection: String, CaseIterable, Identifiable, Codable {
    case increasing, decreasing
    var id: Self { self }
    var title: String { self == .increasing ? "Toward higher tracks" : "Toward lower tracks" }
    var reversed: Self { self == .increasing ? .decreasing : .increasing }
}

struct DiskProblem: Equatable, Codable {
    static let requestLimit = 16
    static let maximumTrackLimit = 999

    var title: String
    var start: Int
    var maxTrack: Int
    var requests: [Int]
    var direction: HeadDirection
    var sweepToEdge: Bool

    var isValid: Bool {
        (1...Self.maximumTrackLimit).contains(maxTrack)
            && (0...maxTrack).contains(start)
            && (1...Self.requestLimit).contains(requests.count)
            && requests.allSatisfy { (0...maxTrack).contains($0) }
    }

    static func random(count: Int, algorithm: DiskAlgorithm) -> Self {
        let maxTrack = 199
        return DiskProblem(title: "Random problem",
                           start: Int.random(in: 0...maxTrack),
                           maxTrack: maxTrack,
                           requests: (0..<count).map { _ in Int.random(in: 0...maxTrack) },
                           direction: Bool.random() ? .increasing : .decreasing,
                           sweepToEdge: false)
    }
}

struct DiskLeg: Equatable {
    let from: Int
    let to: Int
    var distance: Int { abs(to - from) }
}

struct DiskStep: Equatable {
    let request: Int
    let track: Int
    let legs: [DiskLeg]
    var distance: Int { legs.reduce(0) { $0 + $1.distance } }
}

/// The head position, travel direction, and requests still waiting after some decisions.
struct DiskState: Equatable {
    var head: Int
    var direction: HeadDirection
    var pending: [Int]

    init(_ problem: DiskProblem) {
        head = problem.start
        direction = problem.direction
        pending = Array(problem.requests.indices)
    }
}

enum DiskScheduler {
    /// Every request index the algorithm may serve next. Equally good choices are all returned.
    static func allowed(_ algorithm: DiskAlgorithm, problem: DiskProblem, state: DiskState) -> [Int] {
        let tracks = problem.requests
        let pending = state.pending
        guard !pending.isEmpty else { return [] }
        switch algorithm {
        case .fifo:
            return [pending.min()!]
        case .sstf:
            return closest(pending, to: state.head, tracks: tracks)
        case .scan, .cscan:
            let ahead = pending.filter { isAhead(tracks[$0], of: state.head, direction: state.direction) }
            if !ahead.isEmpty { return closest(ahead, to: state.head, tracks: tracks) }
            if algorithm == .scan { return closest(pending, to: state.head, tracks: tracks) }
            // C-SCAN restarts the sweep from the far side of the remaining requests.
            let target = state.direction == .increasing
                ? pending.map { tracks[$0] }.min()!
                : pending.map { tracks[$0] }.max()!
            return pending.filter { tracks[$0] == target }
        }
    }

    /// Serves one request, returning the head's legs and the new state. Returns nil for an invalid index.
    static func serve(_ request: Int, algorithm: DiskAlgorithm, problem: DiskProblem, state: DiskState) -> (step: DiskStep, state: DiskState)? {
        guard state.pending.contains(request) else { return nil }
        let track = problem.requests[request]
        var next = state
        var legs: [DiskLeg] = []
        var head = state.head
        func move(to target: Int, keepZero: Bool = false) {
            if target != head || keepZero { legs.append(DiskLeg(from: head, to: target)) }
            head = target
        }

        let ahead = isAhead(track, of: state.head, direction: state.direction)
        if algorithm.usesDirection && !ahead {
            let edge = state.direction == .increasing ? problem.maxTrack : 0
            if algorithm == .scan {
                if problem.sweepToEdge { move(to: edge) }
                next.direction = state.direction.reversed
            } else if problem.sweepToEdge {
                move(to: edge)
                move(to: state.direction == .increasing ? 0 : problem.maxTrack)
            }
        }
        move(to: track, keepZero: true)
        next.head = track
        next.pending.removeAll { $0 == request }
        return (DiskStep(request: request, track: track, legs: legs), next)
    }

    /// The worked solution. Ties are broken by the earlier request in the queue.
    static func solve(_ algorithm: DiskAlgorithm, problem: DiskProblem) -> [DiskStep] {
        var state = DiskState(problem)
        var steps: [DiskStep] = []
        while let choice = allowed(algorithm, problem: problem, state: state).min(),
              let result = serve(choice, algorithm: algorithm, problem: problem, state: state) {
            steps.append(result.step)
            state = result.state
        }
        return steps
    }

    /// Replays a student's choices. Each step is judged against the state their own earlier choices produced.
    static func replay(_ choices: [Int], algorithm: DiskAlgorithm, problem: DiskProblem) -> (steps: [DiskStep], valid: [Bool], state: DiskState) {
        var state = DiskState(problem)
        var steps: [DiskStep] = []
        var valid: [Bool] = []
        for choice in choices {
            let options = allowed(algorithm, problem: problem, state: state)
            guard let result = serve(choice, algorithm: algorithm, problem: problem, state: state) else { break }
            valid.append(options.contains(choice))
            steps.append(result.step)
            state = result.state
        }
        return (steps, valid, state)
    }

    /// A short explanation of why a choice is not the next request.
    static func explanation(for choice: Int, algorithm: DiskAlgorithm, problem: DiskProblem, state: DiskState) -> String {
        let tracks = problem.requests
        let options = allowed(algorithm, problem: problem, state: state)
        guard let best = options.min() else { return "All requests are already served." }
        let chosen = tracks[choice]
        let target = tracks[best]
        switch algorithm {
        case .fifo:
            return "FIFO serves requests in queue order. Request \(best + 1) (track \(target)) arrived before request \(choice + 1) (track \(chosen))."
        case .sstf:
            return "Track \(chosen) is \(abs(chosen - state.head)) tracks from the head at \(state.head). Track \(target) is closer, at \(abs(target - state.head)) tracks."
        case .scan, .cscan:
            let towards = state.direction == .increasing ? "higher" : "lower"
            let ahead = state.pending.contains { isAhead(tracks[$0], of: state.head, direction: state.direction) }
            if ahead && !isAhead(chosen, of: state.head, direction: state.direction) {
                return "The arm is moving toward \(towards) tracks. Serve track \(target) before the arm changes direction."
            }
            if ahead {
                return "The arm reaches track \(target) before track \(chosen) while moving toward \(towards) tracks."
            }
            if algorithm == .scan {
                return "No requests remain toward \(towards) tracks, so the arm reverses. Track \(target) is the first one it reaches."
            }
            return "No requests remain toward \(towards) tracks. C-SCAN returns to the farthest pending track, \(target), and sweeps toward \(towards) tracks again."
        }
    }

    static func hint(_ algorithm: DiskAlgorithm, state: DiskState) -> String {
        switch algorithm {
        case .fifo: return "Find the waiting request with the lowest request number."
        case .sstf: return "Compare |track − \(state.head)| for every pending request."
        case .scan, .cscan:
            let towards = state.direction == .increasing ? "higher" : "lower"
            return "The arm is at \(state.head) moving toward \(towards) tracks. Which pending track does it reach first?"
        }
    }

    private static func isAhead(_ track: Int, of head: Int, direction: HeadDirection) -> Bool {
        direction == .increasing ? track >= head : track <= head
    }

    private static func closest(_ candidates: [Int], to head: Int, tracks: [Int]) -> [Int] {
        guard let best = candidates.map({ abs(tracks[$0] - head) }).min() else { return [] }
        return candidates.filter { abs(tracks[$0] - head) == best }
    }
}

struct DiskLectureQuestion: Identifiable {
    var id: Int { slide }
    let slide: Int
    let resultSlide: Int
    let title: String
    let prompt: String
    let algorithm: DiskAlgorithm
    let problem: DiskProblem

    // I/O Devices lecture, IO devices.pptx. Slide numbers are one-based.
    // Table 11.2 (slides 26, 29, 31, 33) gives the worked results for these inputs.
    static let all: [Self] = [
        lecture(25, 26, .fifo, "First In, First Out",
                "Serve the nine requests in the order they arrived. The head starts at track 100."),
        lecture(28, 29, .sstf, "Shortest Service Time First",
                "Always choose the pending request with the least arm movement from the head."),
        lecture(30, 31, .scan, "SCAN",
                "Start at track 100 moving toward higher tracks. Reverse after the last request."),
        lecture(32, 33, .cscan, "C-SCAN",
                "Start at track 100 moving toward higher tracks. Return to the lowest request and sweep up again.")
    ]

    static let lectureRequests = [55, 58, 39, 18, 90, 160, 150, 38, 184]

    private static func lecture(_ slide: Int, _ resultSlide: Int, _ algorithm: DiskAlgorithm,
                                _ title: String, _ prompt: String) -> Self {
        Self(slide: slide, resultSlide: resultSlide, title: title, prompt: prompt, algorithm: algorithm,
             problem: DiskProblem(title: "\(title) · Slide \(slide)", start: 100, maxTrack: 199,
                                  requests: lectureRequests, direction: .increasing, sweepToEdge: false))
    }
}
