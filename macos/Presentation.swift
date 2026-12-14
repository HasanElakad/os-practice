import AppKit
import SwiftUI

// A separate board keeps reveals, rewinds and resets out of the student's saved work.
@MainActor final class Presentation: NSWindow {
    override var canBecomeKey: Bool { true }
    private static var board: Presentation?
    static func show(_ attempt: Attempt) {
        guard let screen = NSApp.keyWindow?.screen ?? NSScreen.main else { return }
        let window = Presentation(contentRect: screen.frame, styleMask: .borderless, backing: .buffered, defer: false)
        board = window
        window.title = "OS Practice · Presentation"
        window.isReleasedWhenClosed = false
        window.level = .mainMenu + 1
        window.collectionBehavior = [.fullScreenAuxiliary, .moveToActiveSpace]
        window.contentView = NSHostingView(
            rootView: TeachingBoard(attempt: attempt) { [weak window] in window?.close() })
        window.setFrame(screen.frame, display: true)
        window.makeKeyAndOrderFront(nil)
    }
    override func close() {
        super.close()
        if Self.board === self { Self.board = nil }
    }
    override func cancelOperation(_ sender: Any?) { close() }
}

private struct TeachingBoard: View {
    let attempt: Attempt
    let exit: () -> Void
    private let schedule: Simulation?
    private let order: [Int]
    private let moves: [DiskStep]
    private let count: Int
    @State private var index = 0
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    private var accent: Color { attempt.lecture.accent }

    init(attempt: Attempt, exit: @escaping () -> Void) {
        self.attempt = attempt
        self.exit = exit
        switch attempt {
        case .cpu(let a):
            let result = a.simulation
            schedule = result
            count = result.segments.count
            order = []
            moves = []
        case .resources(let a):
            schedule = nil
            order = a.problem.finishOrder()
            count = order.count + (a.problem.mode == .banker ? 2 : 1)
            moves = []
        case .disk(let a):
            schedule = nil
            order = []
            moves = DiskScheduler.solve(a.algorithm, problem: a.problem)
            count = moves.count
        }
    }

    var body: some View {
        VStack(spacing: 0) {
            HStack {
                VStack(alignment: .leading, spacing: 6) {
                    Label(attempt.lecture.name, systemImage: attempt.lecture.icon).foregroundStyle(accent).fontWeight(
                        .semibold)
                    Text(attempt.method).font(.system(size: 32, weight: .bold))
                }
                Spacer()
                Text(attempt.title).foregroundStyle(muted).multilineTextAlignment(.trailing)
            }.padding(.horizontal, 40).padding(.vertical, 20).background(.white)
            ProgressView(value: Double(index), total: Double(max(1, count))).progressViewStyle(.linear)
            ScrollView {
                VStack(alignment: .leading, spacing: 18) {
                    switch attempt {
                    case .cpu(let a):
                        if let schedule { cpu(a, schedule) }
                    case .resources(let a): resources(a.problem)
                    case .disk(let a): disk(a.problem)
                    }
                }.padding(.horizontal, 38).padding(.vertical, 18).frame(maxWidth: .infinity, alignment: .leading)
            }
            HStack(spacing: 18) {
                Button {
                    index = 0
                } label: {
                    Label("Restart", systemImage: "arrow.counterclockwise")
                }
                Spacer()
                Button {
                    index = max(0, index - 1)
                } label: {
                    Label("Previous", systemImage: "arrow.left")
                }
                .keyboardShortcut(.leftArrow, modifiers: []).disabled(index == 0)
                Text("\(index) / \(count)").monospacedDigit().fontWeight(.semibold)
                Button {
                    index = min(count, index + 1)
                } label: {
                    Label("Next step", systemImage: "arrow.right")
                }
                .keyboardShortcut(.rightArrow, modifiers: []).disabled(index == count).buttonStyle(.borderedProminent)
                Spacer()
                Button("Exit  ·  Esc", action: exit).keyboardShortcut(.cancelAction)
            }.controlSize(.large).padding(.horizontal, 34).padding(.vertical, 17).background(.white)
        }
        .background(paper).foregroundStyle(ink).tint(accent).preferredColorScheme(.light)
        .font(.system(size: 18)).animation(reduceMotion ? nil : .easeInOut(duration: 0.22), value: index)
    }

    private func note(_ text: String) -> some View {
        Text(text).font(.system(size: 22, weight: .semibold)).foregroundStyle(accent)
            .frame(maxWidth: .infinity, alignment: .leading).padding(16)
            .background(accent.opacity(0.085), in: RoundedRectangle(cornerRadius: 12))
    }

    private func table(_ titles: [String], _ rows: [[String]], finished: Set<Int>) -> some View {
        Grid(horizontalSpacing: 30, verticalSpacing: 10) {
            GridRow {
                ForEach(titles.indices, id: \.self) { Text(titles[$0]).fontWeight(.semibold).foregroundStyle(accent) }
            }
            Divider()
            ForEach(rows.indices, id: \.self) { i in
                GridRow {
                    ForEach(rows[i].indices, id: \.self) { j in
                        Text(rows[i][j]).monospacedDigit().strikethrough(finished.contains(i))
                    }
                }.foregroundStyle(finished.contains(i) ? muted : ink)
            }
        }.font(.system(size: 20)).frame(maxWidth: .infinity).panel()
    }

    private func cpu(_ a: CPUAttempt, _ result: Simulation) -> some View {
        let shown = result.segments.prefix(index)
        let time = index < count ? result.segments[index].start : result.end
        let progress = PracticeProgress.replay(
            jobs: a.jobs, algorithm: a.algorithm,
            placements: shown.map { ($0, $0.process ?? -1) }, until: time, prioritize: a.columns.contains(.priority),
            queuePolicies: a.policies)
        let priority = a.columns.contains(.priority)
        let queue = a.algorithm.isStaticQueue
        let titles =
            ["Process", "Arrival", "Burst", "Remaining"] + (priority ? ["Priority"] : []) + (queue ? ["Queue"] : [])
        let rows = a.jobs.enumerated().map { i, job in
            ["P\(i+1)", String(job.arrival), String(job.burst), String(progress.bursts[i].last ?? 0)]
                + (priority ? [String(job.priority)] : []) + (queue ? ["Q\(job.group)"] : [])
        }
        return VStack(alignment: .leading, spacing: 16) {
            if let step = shown.last {
                let process = step.process.map { "P\($0+1)" } ?? "Idle"
                note(
                    "CPU \(step.lane)   ·   \(process)   ·   \(step.start)–\(step.end) ms   ·   \(step.end-step.start) ms elapsed"
                )
            } else {
                note((priority ? "Lowest priority number first. " : "") + a.algorithm.rule)
            }
            VStack(alignment: .leading, spacing: 12) {
                Text("Gantt chart").font(.title2.bold())
                ForEach(0..<a.algorithm.laneCount, id: \.self) { lane in
                    HStack {
                        Text("CPU \(lane)").fontWeight(.semibold)
                        ScrollViewReader { reader in
                            ScrollView(.horizontal) {
                                LazyHStack(spacing: 4) {
                                    ForEach(shown.filter { $0.lane == lane }) { step in
                                        VStack(spacing: 5) {
                                            Text(step.process.map { "P\($0+1)" } ?? "Idle")
                                                .font(.title2.bold()).foregroundStyle(.white).frame(
                                                    width: 108, height: 42
                                                )
                                                .background(
                                                    step.process.map { processColors[$0 % processColors.count] }
                                                        ?? muted, in: RoundedRectangle(cornerRadius: 8))
                                            Text("\(step.start)–\(step.end)").monospacedDigit()
                                        }.id(step.id)
                                    }
                                    if index == 0 { Text("0 ms").foregroundStyle(muted) }
                                }.frame(height: 76)
                            }.onChange(of: index) { _, _ in
                                if let last = shown.last(where: { $0.lane == lane }) {
                                    reader.scrollTo(last.id, anchor: .trailing)
                                }
                            }
                        }
                    }
                }
                if a.algorithm.usesQueueView {
                    ForEach(a.policies.indices, id: \.self) { i in
                        let q = index < count ? result.segments[index].snapshot.queues[i] : []
                        Text(
                            "Q\(i)  ·  \(a.policies[i].label)     "
                                + (q.isEmpty ? "Empty" : q.map { "P\($0+1)" }.joined(separator: "   →   "))
                        )
                        .foregroundStyle(accent).fontWeight(.medium)
                    }
                }
            }.panel()
            table(titles, rows, finished: Set(a.jobs.indices.filter { progress.bursts[$0].last == 0 }))
        }
    }

    private func resources(_ p: DeadlockProblem) -> some View {
        let banker = p.mode == .banker
        let done = Array(order.prefix(max(0, index - (banker ? 1 : 0))))
        let work = p.work(after: done).map(String.init).joined(separator: ", ")
        let sequence = done.map(p.process).joined(separator: " → ")
        let rows = p.processes.map { i in
            [p.process(i), vector(p.allocation[i]), vector(p.demand[i])]
                + (banker ? [index == 0 ? "?" : vector(p.required[i])] : [])
        }
        return VStack(alignment: .leading, spacing: 16) {
            if index == count {
                note((p.positive ? p.mode.positiveTitle : p.mode.negativeTitle) + "   ·   Work = (\(work))")
            } else if banker && index == 0 {
                note("Need = Max − Allocation   ·   Available = (\(work))")
            } else {
                note(
                    "Work = (\(work))   ·   "
                        + (done.last.map { p.process($0) + " returned " + vector(p.allocation[$0]) }
                            ?? "Which process can finish?"))
            }
            Text("Finished   ·   " + (sequence.isEmpty ? "None" : sequence)).font(.title2.bold())
            if !banker { ResourceGraph(problem: p, steps: done) }
            table(["Process", "Allocation", p.mode.inputTitle] + (banker ? ["Need"] : []), rows, finished: Set(done))
        }
    }

    private func vector(_ row: [Int]) -> String { row.map(String.init).joined(separator: "   ") }

    private func disk(_ p: DiskProblem) -> some View {
        let shown = Array(moves.prefix(index))
        let served = Set(shown.map(\.request))
        let total = shown.reduce(0) { $0 + $1.distance }
        return VStack(alignment: .leading, spacing: 18) {
            note(
                "Head at track \(shown.last?.track ?? p.start)    ·    Last move \(shown.last?.distance ?? 0) tracks    ·    Total \(total) tracks"
            )
            ScrollView(.horizontal) {
                HStack(spacing: 12) {
                    ForEach(p.requests.indices, id: \.self) { i in
                        Text(String(p.requests[i])).strikethrough(served.contains(i)).font(.title2.bold())
                            .foregroundStyle(served.contains(i) ? muted : accent).padding(11)
                            .background(.white, in: RoundedRectangle(cornerRadius: 9))
                    }
                }
            }
            DiskPathChart(problem: p, steps: shown, slots: moves.reduce(0) { $0 + $1.legs.count }, invalid: [])
                .frame(height: 330).panel()
            Text(([String(p.start)] + shown.flatMap { $0.legs.map { String($0.to) } }).joined(separator: "  →  "))
                .font(.title2.bold())
        }
    }
}
