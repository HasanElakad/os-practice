import Foundation

/// Replays what the student placed on the supplied timeline, independently of the answer key.
struct PracticeProgress {
    let bursts: [[Int]]
    let queues: [[Int]]

    private struct Run {
        let end: Int
        let queue: Int
    }

    static func replay(jobs: [Job], algorithm: Algorithm, placements: [(Segment, Int)], until cutoff: Int, prioritize: Bool, queuePolicies: [QueuePolicy]) -> Self {
        var levels = jobs.map { algorithm.initialQueue(for: $0) }
        var queues = Array(repeating: [Int](), count: queuePolicies.count)
        var remaining = jobs.map(\.burst)
        var bursts = remaining.map { [$0] }
        var running: [Int: Run] = [:]
        var usage = Array(repeating: 0, count: jobs.count)
        let arrivals = Dictionary(grouping: jobs.indices, by: { jobs[$0].arrival })
        let dispatches = Dictionary(grouping: placements.filter { $0.1 >= 0 }, by: { $0.0.start })
        let dispatchTimes = Set(placements.map { $0.0.start })
        var boundaries = Set([0, cutoff])
        boundaries.formUnion(arrivals.keys.filter { $0 <= cutoff })
        for (step, _) in placements {
            boundaries.insert(step.start)
            boundaries.insert(min(step.end, cutoff))
        }

        var previous = 0
        for time in boundaries.sorted() {
            for (job, run) in running {
                let elapsed = max(0, min(run.end, time) - previous)
                remaining[job] -= elapsed
                usage[job] += elapsed
                if (run.end <= time || dispatchTimes.contains(time) || time == cutoff),
                   bursts[job].last != remaining[job] {
                    bursts[job].append(remaining[job])
                }
            }
            for job in arrivals[time] ?? [] { queues[levels[job]].append(job) }
            let finished = running.compactMap { $0.value.end <= time ? $0.key : nil }.sorted()
            for job in finished {
                guard let run = running.removeValue(forKey: job), remaining[job] > 0 else { continue }
                if let quantum = queuePolicies[run.queue].quantum, usage[job] >= quantum {
                    levels[job] = algorithm.nextQueue(afterQuantumIn: run.queue, queueCount: queues.count)
                    usage[job] = 0
                    queues[levels[job]].append(job)
                } else {
                    queues[levels[job]].insert(job, at: 0)
                }
            }
            for (slot, job) in dispatches[time] ?? [] {
                let queue = levels[job]
                // A trial answer can select a job before it arrives or while it is on another CPU.
                guard queues[queue].contains(job), remaining[job] > 0 else { continue }
                queues[queue].removeAll { $0 == job }
                running[job] = Run(end: min(slot.end, time + remaining[job]), queue: queue)
            }
            previous = time
        }
        return PracticeProgress(bursts: bursts, queues: Simulation.orderedQueues(queues, jobs: jobs, prioritize: prioritize))
    }
}
