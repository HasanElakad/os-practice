import Foundation

enum DeadlockMode: String, CaseIterable, Identifiable, Codable {
    case graph = "Resource-allocation graphs"
    case banker = "Banker’s algorithm"
    var id: Self { self }
    var inputTitle: String { self == .banker ? "Max" : "Request" }
    var positiveTitle: String { self == .banker ? "Safe" : "No deadlock" }
    var negativeTitle: String { self == .banker ? "Unsafe" : "Deadlock" }
}

struct DeadlockProblem: Identifiable, Equatable, Codable {
    let mode: DeadlockMode
    let title: String
    let slide: Int?
    let available: [Int]
    let allocation: [[Int]]
    let demand: [[Int]]
    var id: String { "\(mode.rawValue)-\(title)" }
    var processes: Range<Int> { allocation.indices }
    var resources: Range<Int> { available.indices }

    var required: [[Int]] {
        mode == .banker ? zip(demand, allocation).map { zip($0, $1).map(-) } : demand
    }

    func process(_ index: Int) -> String { "P\(mode == .banker ? index : index + 1)" }
    func resource(_ index: Int) -> String {
        mode == .banker ? ["A", "B", "C", "D"][index] : "R\(index + 1)"
    }

    var isValid: Bool {
        guard (1...4).contains(available.count), (2...6).contains(allocation.count),
              demand.count == allocation.count,
              available.allSatisfy({ (0...99).contains($0) }),
              (allocation + demand).allSatisfy({ row in
                  row.count == available.count && row.allSatisfy { (0...99).contains($0) }
              }) else { return false }
        return processes.allSatisfy { p in
            resources.allSatisfy { r in
                let total = available[r] + allocation.reduce(0) { $0 + $1[r] }
                return mode == .banker
                    ? allocation[p][r] <= demand[p][r] && demand[p][r] <= total
                    : allocation[p][r] + demand[p][r] <= total
            }
        }
    }

    func work(after steps: [Int]) -> [Int] {
        steps.reduce(available) { zip($0, allocation[$1]).map(+) }
    }

    func canFinish(_ process: Int, after steps: [Int]) -> Bool {
        !steps.contains(process) && zip(required[process], work(after: steps)).allSatisfy { $0 <= $1 }
    }

    func finishOrder(after steps: [Int] = []) -> [Int] {
        var order = steps
        while let next = processes.first(where: { canFinish($0, after: order) }) {
            order.append(next)
        }
        return order
    }

    func unresolved(after steps: [Int]) -> [Int] {
        processes.filter { p in
            !steps.contains(p) && (mode == .banker || allocation[p].contains(where: { $0 > 0 }))
        }
    }

    var positive: Bool { unresolved(after: finishOrder()).isEmpty }

    func firstInvalidStep(in steps: [Int]) -> Int? {
        var prefix: [Int] = []
        for (index, process) in steps.enumerated() {
            guard canFinish(process, after: prefix) else { return index }
            prefix.append(process)
        }
        return nil
    }

    static let lectureQuestions = [
        Self(mode: .graph, title: "Four resource types", slide: 24, available: [0, 0, 0, 3],
             allocation: [[0,1,0,0], [1,1,0,0], [0,0,1,0]], demand: [[1,0,0,0], [0,0,1,0], [0,0,0,0]]),
        Self(mode: .graph, title: "Multiple resource instances", slide: 27, available: [0, 0],
             allocation: [[0,1], [1,0], [1,0], [0,1]], demand: [[1,0], [0,0], [0,1], [0,0]]),
        Self(mode: .graph, title: "Three competing processes", slide: 30, available: [0, 0, 0, 3],
             allocation: [[0,1,0,0], [1,1,0,0], [0,0,1,0]], demand: [[1,0,0,0], [0,0,1,0], [0,1,0,0]]),
        Self(mode: .banker, title: "Five processes and three resources", slide: 59, available: [3,3,2],
             allocation: [[0,1,0], [2,0,0], [3,0,2], [2,1,1], [0,0,2]],
             demand: [[7,5,3], [3,2,2], [9,0,2], [2,2,2], [4,3,3]]),
        Self(mode: .banker, title: "After granting P2 three units of A", slide: 75, available: [0,3,2],
             allocation: [[0,1,0], [2,0,0], [6,0,2], [2,1,1], [0,0,2]],
             demand: [[7,5,3], [3,2,2], [9,0,2], [2,2,2], [4,3,3]]),
        Self(mode: .banker, title: "After granting P0 the request (3, 2, 2)", slide: 99, available: [0,1,0],
             allocation: [[3,3,2], [2,0,0], [3,0,2], [2,1,1], [0,0,2]],
             demand: [[7,5,3], [3,2,2], [9,0,2], [2,2,2], [4,3,3]])
    ]

    static func random(_ mode: DeadlockMode) -> Self {
        let count = Int.random(in: 3...5)
        let width = Int.random(in: 2...3)
        let allocation = (0..<count).map { _ in (0..<width).map { _ in Int.random(in: 1...3) } }
        let available = (0..<width).map { _ in Int.random(in: 0...2) }
        var work = available
        var demand = allocation
        let allowFinish = Bool.random()
        for p in (0..<count).shuffled() {
            for r in 0..<width {
                let other = allocation.indices.filter { $0 != p }.reduce(available[r]) { $0 + allocation[$1][r] }
                let request = Int.random(in: allowFinish ? 0...work[r] : (available[r] + 1)...other)
                demand[p][r] = mode == .banker ? allocation[p][r] + request : request
            }
            work = zip(work, allocation[p]).map(+)
        }
        return Self(mode: mode, title: "Random problem", slide: nil, available: available,
                    allocation: allocation, demand: demand)
    }
}
