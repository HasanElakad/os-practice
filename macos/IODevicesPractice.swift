import SwiftUI

struct IODevicesPractice: View {
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Binding var questionsPresented: Bool
    @EnvironmentObject private var log: PracticeLog
    let restore: RestoreRequest?
    @Binding var present: Lecture?
    @State private var attemptID = UUID()
    @State private var algorithm = DiskLectureQuestion.all[0].algorithm
    @State private var problem = DiskLectureQuestion.all[0].problem
    @State private var usesLecture = true
    @State private var randomCount = 9
    @State private var choices: [Int] = []
    @State private var history: [[Int]] = []
    @State private var selectedStep: Int?
    @State private var checkedSteps: Set<Int> = []
    @State private var deferFeedback = false
    @State private var rejected: Int?
    @State private var message = ""
    @State private var hintVisible = false
    @State private var solutionVisible = false
    @State private var editing = false
    @State private var shakePhase = 0.0

    private var solution: [DiskStep] { DiskScheduler.solve(algorithm, problem: problem) }
    private var attempt: (steps: [DiskStep], valid: [Bool], state: DiskState) {
        DiskScheduler.replay(choices, algorithm: algorithm, problem: problem)
    }
    private var requestCount: Int { problem.requests.count }
    private var errors: [Int] {
        let valid = attempt.valid
        return checkedSteps.filter { $0 < valid.count && !valid[$0] }.sorted()
    }
    private var isSolved: Bool {
        guard choices.count == requestCount else { return false }
        return deferFeedback ? checkedSteps.count == requestCount && errors.isEmpty : true
    }
    /// The state the next choice is made from: before the selected step when revising, otherwise after the last choice.
    private var decisionState: DiskState {
        if let selectedStep {
            return DiskScheduler.replay(Array(choices.prefix(selectedStep)), algorithm: algorithm, problem: problem).state
        }
        return attempt.state
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            heading
            Metrics(lecture:.ioDevices,items:[
                ("scope","Head position","Track \(displayedSteps.last?.track ?? problem.start)"),
                ("arrow.left.and.right","Head movement","\(displayedTotal) tracks"),
                ("tray","Requests left","\(requestCount - displayedRequests.count)")])
            problemPanel
            diagramPanel
            if !solutionVisible { practicePanel }
            if solutionVisible || isSolved { solutionPanel }
        }
        .onChange(of: present) { _, target in
            if target == .ioDevices {
                present = nil
                Presentation.show(snapshot)
            }
        }
        .onChange(of: restore?.id) { _, _ in
            if let restore { resume(restore) }
        }
        .sheet(isPresented: $questionsPresented) {
            DiskQuestionBrowser { load($0) }
        }
        .sheet(isPresented: $editing) {
            DiskTableEditor(problem: problem, algorithm: algorithm) { edited in
                usesLecture = false
                problem = edited
                reset()
            }
        }
    }

    private var heading: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(alignment: .center, spacing: 14) {
                VStack(alignment: .leading, spacing: 5) {
                    Text(algorithm.title).font(.system(size: 29, weight: .bold)).tracking(-1.1)
                    Text("Disk scheduling · \(problem.title)").font(.system(size: 14)).foregroundStyle(muted)
                }
                Spacer(minLength: 8)
                Menu {
                    ForEach(DiskAlgorithm.allCases) { mode in
                        Button {
                            select(mode)
                        } label: {
                            if algorithm == mode { Label(mode.title, systemImage: "checkmark") }
                            else { Text(mode.title) }
                        }
                    }
                } label: {
                    Label("Change method", systemImage: "slider.horizontal.3")
                        .font(.system(size: 13, weight: .semibold))
                        .padding(.horizontal, 9)
                        .padding(.vertical, 4)
                }
                .help("Choose a disk scheduling algorithm")
                .fixedSize()
            }
            Text(algorithm.rule)
                .font(.system(size: 13))
                .foregroundStyle(muted)
                .fixedSize(horizontal: false, vertical: true)
        }
    }

    private var problemPanel: some View {
        VStack(alignment: .leading, spacing: 13) {
            HStack(spacing: 10) {
                Text("Problem table").font(.system(size: 17, weight: .bold))
                Spacer(minLength: 8)
                Stepper(value: $randomCount, in: 1...DiskProblem.requestLimit) {
                    Text("\(randomCount) requests").mono(11)
                }
                .fixedSize()
                .help("Number of requests to generate")
                Button {
                    usesLecture = false
                    problem = .random(count: randomCount, algorithm: algorithm)
                    reset()
                } label: {
                    Label("Random table", systemImage: "shuffle")
                }
                .buttonStyle(PrimaryButton())
                Button {
                    editing = true
                } label: {
                    Label("Edit table", systemImage: "pencil")
                }
                .buttonStyle(OutlineButton())
            }
            HStack(spacing: 18) {
                setting("HEAD STARTS AT", "Track \(problem.start)")
                setting("DISK", "Tracks 0–\(problem.maxTrack)")
                if algorithm.usesDirection {
                    setting("DIRECTION", problem.direction.title)
                }
                Spacer(minLength: 0)
            }
            if algorithm.usesDirection {
                HStack(spacing: 14) {
                    Picker("Direction", selection: Binding {
                        problem.direction
                    } set: { direction in
                        problem.direction = direction
                        reset()
                    }) {
                        ForEach(HeadDirection.allCases) { Text($0.title).tag($0) }
                    }
                    .pickerStyle(.segmented)
                    .labelsHidden()
                    .fixedSize()
                    Toggle(algorithm == .scan ? "Travel to the last track before reversing" : "Travel to the last track and return to the first",
                           isOn: Binding {
                        problem.sweepToEdge
                    } set: { enabled in
                        problem.sweepToEdge = enabled
                        reset()
                    })
                    .toggleStyle(.checkbox)
                    .font(.system(size: 12))
                    .help("Off matches the lecture’s Table 11.2, where the arm turns at the last request.")
                    Spacer(minLength: 0)
                }
            }
            Divider()
            VStack(alignment: .leading, spacing: 7) {
                Text("REQUEST QUEUE (IN ARRIVAL ORDER)").captionLabel()
                ScrollView(.horizontal) {
                    HStack(spacing: 6) {
                        ForEach(problem.requests.indices, id: \.self) { request in
                            requestChip(request, served: displayedRequests.contains(request))
                        }
                    }
                    .padding(.vertical, 2)
                }
                .scrollIndicators(.hidden)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .panel()
    }

    private func setting(_ title: String, _ value: String) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(title).captionLabel()
            Text(value).mono(13).fontWeight(.semibold)
        }
    }

    private func requestChip(_ request: Int, served: Bool) -> some View {
        VStack(spacing: 2) {
            Text("R\(request + 1)").font(.system(size: 9, weight: .semibold, design: .monospaced)).foregroundStyle(muted)
            Text("\(problem.requests[request])")
                .font(.system(size: 13, weight: .bold, design: .monospaced))
                .strikethrough(served)
                .foregroundStyle(served ? muted : ink)
        }
        .frame(minWidth: 42)
        .padding(.horizontal, 5).padding(.vertical, 5)
        .background(served ? paper : Lecture.ioDevices.accent.opacity(0.08), in: RoundedRectangle(cornerRadius: 6))
        .accessibilityElement(children: .combine)
        .accessibilityLabel("Request \(request + 1), track \(problem.requests[request])\(served ? ", served" : "")")
    }

    private var displayedSteps: [DiskStep] { solutionVisible ? solution : attempt.steps }
    private var displayedRequests: Set<Int> { Set(displayedSteps.map(\.request)) }
    private var displayedTotal: Int { displayedSteps.reduce(0) { $0 + $1.distance } }

    private var diagramPanel: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .center) {
                VStack(alignment: .leading, spacing: 4) {
                    Text(solutionVisible ? "Final head path" : "Head path").font(.system(size: 19, weight: .bold))
                    Text("Track numbers run down the side, as in the lecture’s Figure 11.7. Each circle is a served request.")
                        .font(.system(size: 12)).foregroundStyle(muted)
                }
                Spacer()
                Text("Head movement  \(displayedTotal) tracks")
                    .mono()
                    .contentTransition(.numericText())
                    .foregroundStyle(Lecture.ioDevices.accent)
                    .padding(.horizontal, 10).padding(.vertical, 6)
                    .background(Lecture.ioDevices.accent.opacity(0.08), in: Capsule())
                Button {
                    solutionVisible.toggle()
                    if solutionVisible { record(assisted:true) }
                    hintVisible = false
                } label: {
                    Label(solutionVisible ? "Back to practice" : "Show final answer",
                          systemImage: solutionVisible ? "arrow.uturn.backward" : "eye")
                }
                .buttonStyle(OutlineButton())
            }
            DiskPathChart(problem: problem, steps: displayedSteps,
                          slots: max(legCount(solution), legCount(attempt.steps)),
                          invalid: solutionVisible ? [] : Set(errors))
                .frame(height: 270)
                .background(paper, in: RoundedRectangle(cornerRadius: 10))
                .animation(reduceMotion ? nil : .easeInOut(duration: 0.25), value: displayedSteps.count)
                .accessibilityLabel("Head path chart. The steps table lists each move and its distance.")
            stepTable(displayedSteps)
        }
        .panel()
    }

    private func legCount(_ steps: [DiskStep]) -> Int { steps.reduce(0) { $0 + $1.legs.count } }

    private func stepTable(_ steps: [DiskStep]) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack(spacing: 12) {
                Text("Step").frame(width: 46, alignment: .leading)
                Text("Next track accessed").frame(width: 150, alignment: .leading)
                Text("Number of tracks traversed").frame(width: 200, alignment: .leading)
                Text("Running total").frame(maxWidth: .infinity, alignment: .leading)
            }
            .font(.system(size: 12, weight: .semibold))
            .foregroundStyle(muted)
            .padding(.horizontal, 9)
            if steps.isEmpty {
                Text("No requests served yet. The head is at track \(problem.start).")
                    .font(.system(size: 12)).foregroundStyle(muted)
                    .padding(.horizontal, 9).padding(.vertical, 6)
            }
            ForEach(Array(steps.enumerated()), id: \.offset) { index, step in
                let wrong = !solutionVisible && errors.contains(index)
                let selected = !solutionVisible && selectedStep == index
                let running = steps.prefix(index + 1).reduce(0) { $0 + $1.distance }
                Button {
                    selectedStep = selectedStep == index ? nil : index
                    rejected = nil
                    message = ""
                } label: {
                    HStack(spacing: 12) {
                        Text("\(index + 1)").frame(width: 46, alignment: .leading)
                        HStack(spacing: 5) {
                            Text("\(step.track)").fontWeight(.bold)
                            Text("R\(step.request + 1)").font(.system(size: 10, design: .monospaced)).foregroundStyle(muted)
                            if wrong { Image(systemName: "xmark.circle.fill").font(.system(size: 10)) }
                        }
                        .frame(width: 150, alignment: .leading)
                        Text("\(step.distance)").frame(width: 200, alignment: .leading)
                        Text("\(running)").frame(maxWidth: .infinity, alignment: .leading)
                    }
                    .mono()
                    .foregroundStyle(wrong ? red : ink)
                    .padding(.horizontal, 9)
                    .frame(height: 28)
                    .background(selected ? Lecture.ioDevices.accent.opacity(0.10) : (wrong ? red.opacity(0.08) : (index.isMultiple(of: 2) ? paper : .clear)),
                                in: RoundedRectangle(cornerRadius: 6))
                    .overlay {
                        if selected { RoundedRectangle(cornerRadius: 6).strokeBorder(Lecture.ioDevices.accent, lineWidth: 1.4) }
                    }
                    .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .disabled(solutionVisible || !deferFeedback)
                .help(deferFeedback && !solutionVisible ? "Select this step, then pick a request to replace it." : "")
                .accessibilityLabel("Step \(index + 1), track \(step.track), \(step.distance) tracks\(wrong ? ", incorrect" : "")")
            }
        }
    }

    private var practicePanel: some View {
        let state = decisionState
        let complete = choices.count == requestCount && selectedStep == nil
        return VStack(alignment: .leading, spacing: 12) {
            HStack(spacing: 10) {
                if let selectedStep {
                    Text("Replace step \(selectedStep + 1)").font(.system(size: 15, weight: .bold))
                    Text("Head at \(state.head)").mono(11).foregroundStyle(Lecture.ioDevices.accent)
                } else if !complete {
                    Text("Pick the next request").font(.system(size: 15, weight: .bold))
                    Text("Head at \(state.head)\(algorithm.usesDirection ? " · " + (state.direction == .increasing ? "moving up" : "moving down") : "")")
                        .mono(11).foregroundStyle(Lecture.ioDevices.accent)
                } else {
                    Text(deferFeedback && !isSolved ? "All requests placed. Check your answer." : "All requests served.")
                        .font(.system(size: 14, weight: .semibold))
                }
                Spacer()
                Toggle("Check only at the end", isOn: Binding(get: { deferFeedback }, set: { deferFeedback = $0; reset() }))
                    .toggleStyle(.checkbox)
                    .font(.system(size: 12))
                    .disabled(!choices.isEmpty)
                    .help("Choose before the first placement. Reset to change feedback mode.")
            }
            ScrollView(.horizontal) {
                HStack(spacing: 7) {
                    ForEach(problem.requests.indices, id: \.self) { request in
                        pickButton(request)
                    }
                }
                .padding(.vertical, 2)
            }
            .disabled(complete)
            if rejected != nil || !checkedSteps.isEmpty || isSolved { feedbackBanner }
            if hintVisible && !complete {
                Text(DiskScheduler.hint(algorithm, state: state))
                    .font(.system(size: 12))
                    .foregroundStyle(muted)
            }
            ViewThatFits(in: .horizontal) {
                HStack(spacing: 8) { actions(complete: complete) }
                VStack(alignment: .leading, spacing: 8) { actions(complete: complete) }
            }
        }
        .panel()
    }

    @ViewBuilder private func actions(complete: Bool) -> some View {
        Button { undo() } label: { Label("Undo", systemImage: "arrow.uturn.backward") }
            .buttonStyle(OutlineButton())
            .disabled(history.isEmpty)
        Button { reset() } label: { Label("Reset", systemImage: "arrow.counterclockwise") }
            .buttonStyle(OutlineButton())
            .disabled(choices.isEmpty && rejected == nil)
        if !deferFeedback && !complete {
            Button {
                hintVisible.toggle()
            } label: {
                Label(hintVisible ? "Hide hint" : "Show hint", systemImage: "lightbulb")
            }
            .buttonStyle(OutlineButton())
            Button { reveal() } label: { Label("Reveal next step", systemImage: "forward") }
                .buttonStyle(OutlineButton())
                .help("Serve the next request in the worked solution.")
        }
        Spacer(minLength: 4)
        if deferFeedback {
            Button { check() } label: { Label("Check answer", systemImage: "checkmark.circle") }
                .buttonStyle(PrimaryButton())
                .keyboardShortcut(.return, modifiers: [.command])
                .disabled(choices.count < requestCount)
        }
    }

    private func pickButton(_ request: Int) -> some View {
        let used = choices.contains(request)
        let revising = selectedStep.map { choices.indices.contains($0) && choices[$0] == request } ?? false
        let color = rejected == request ? red : Lecture.ioDevices.accent
        return Button { choose(request) } label: {
            VStack(spacing: 1) {
                Text("\(problem.requests[request])").mono(13).fontWeight(.bold)
                Text("R\(request + 1)").font(.system(size: 9, design: .monospaced)).foregroundStyle(muted)
            }
            .frame(minWidth: 54, minHeight: 38)
            .padding(.horizontal, 5)
            .foregroundStyle(color)
            .background(color.opacity(0.09), in: RoundedRectangle(cornerRadius: 7))
            .overlay { RoundedRectangle(cornerRadius: 7).strokeBorder(color.opacity(0.45)) }
            .contentShape(Rectangle())
        }
        .buttonStyle(DiskPickerButton())
        .disabled(revising || (used && selectedStep == nil))
        .modifier(Shake(animatableData: rejected == request && !reduceMotion ? shakePhase : 0))
        .accessibilityLabel("Track \(problem.requests[request]), request \(request + 1)")
        .accessibilityHint("Serve this request next")
    }

    private var feedbackBanner: some View {
        let tone = rejected != nil || !errors.isEmpty ? red : (isSolved ? green : Lecture.ioDevices.accent)
        let heading: String
        let detail: String
        if let rejected {
            heading = "Track \(problem.requests[rejected]) isn’t next"
            detail = message
        } else if let first = errors.first {
            let state = DiskScheduler.replay(Array(choices.prefix(first)), algorithm: algorithm, problem: problem).state
            heading = "\(errors.count) \(errors.count == 1 ? "step needs" : "steps need") another look"
            detail = "Step \(first + 1): " + DiskScheduler.explanation(for: choices[first], algorithm: algorithm, problem: problem, state: state)
                + " Select a red step to replace it."
        } else {
            heading = isSolved ? "Schedule correct" : "Checked steps are correct"
            detail = isSolved
                ? "Total head movement is \(attempt.steps.reduce(0) { $0 + $1.distance }) tracks. Compare the worked solution below."
                : "Choose another step to revise or check again."
        }
        return HStack(alignment: .top, spacing: 9) {
            Image(systemName: tone == red ? "exclamationmark.circle.fill" : "checkmark.circle.fill")
                .foregroundStyle(tone)
            VStack(alignment: .leading, spacing: 3) {
                Text(heading).font(.system(size: 13, weight: .bold)).foregroundStyle(tone)
                Text(detail).font(.system(size: 12)).foregroundStyle(ink)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Spacer(minLength: 0)
        }
        .padding(11)
        .background(tone.opacity(0.08), in: RoundedRectangle(cornerRadius: 8))
        .accessibilityElement(children: .combine)
    }

    private var solutionPanel: some View {
        let steps = solution
        let total = steps.reduce(0) { $0 + $1.distance }
        let count = problem.requests.count
        let average = Double(total) / Double(count)
        let formatted = average.formatted(.number.precision(.fractionLength(0...2)))
        let relation = total * 100 % count == 0 ? "=" : "≈"
        return VStack(alignment: .leading, spacing: 12) {
            VStack(alignment: .leading, spacing: 5) {
                Text("Worked solution").font(.system(size: 19, weight: .bold))
                Text("\(algorithm.title) from track \(problem.start)\(algorithm.usesDirection ? ", " + problem.direction.title.lowercased() : "").")
                    .font(.system(size: 12)).foregroundStyle(muted)
            }
            Text("Tracks traversed = |next track − current track|")
                .mono()
                .padding(11)
                .frame(maxWidth: .infinity, alignment: .leading)
                .background(paper, in: RoundedRectangle(cornerRadius: 8))
            Grid(alignment: .leading, horizontalSpacing: 22, verticalSpacing: 8) {
                GridRow {
                    Text("Step"); Text("Next track"); Text("Distance calculation")
                }
                .captionLabel()
                ForEach(Array(steps.enumerated()), id: \.offset) { index, step in
                    GridRow {
                        Text("\(index + 1)")
                        Text("\(step.track)").fontWeight(.bold)
                        Text(distanceCalculation(step))
                    }
                    .mono()
                }
            }
            Divider()
            VStack(alignment: .leading, spacing: 4) {
                Text("Total head movement").font(.system(size: 13, weight: .bold))
                Text(steps.map { String($0.distance) }.joined(separator: " + ") + " = \(total) tracks")
                    .mono()
                    .fixedSize(horizontal: false, vertical: true)
            }
            VStack(alignment: .leading, spacing: 4) {
                Text("Average seek length").font(.system(size: 13, weight: .bold))
                Text("Total head movement ÷ Number of requests")
                    .font(.system(size: 12)).foregroundStyle(muted)
                Text("\(total) ÷ \(count) \(relation) \(formatted) tracks").mono()
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .panel()
    }

    private func distanceCalculation(_ step: DiskStep) -> String {
        let terms = step.legs.map { "|\($0.to) − \($0.from)|" }.joined(separator: " + ")
        if step.legs.count == 1 { return "\(terms) = \(step.distance)" }
        return "\(terms) = " + step.legs.map { String($0.distance) }.joined(separator: " + ") + " = \(step.distance)"
    }

    private var snapshot: Attempt {
        .disk(DiskAttempt(algorithm:algorithm,problem:problem,lecture:usesLecture,choices:choices,
                          edits:history,checked:checkedSteps,deferred:deferFeedback))
    }

    private func record(_ mistake: String? = nil, assisted: Bool = false) {
        log.save(attemptID,snapshot,solved:isSolved,progress:"\(choices.count) / \(requestCount) requests",
                 mistake:mistake,assisted:assisted)
    }

    private func resume(_ request: RestoreRequest) {
        guard case .disk(let a) = request.record.attempt else { return }
        algorithm = a.algorithm
        problem = a.problem
        usesLecture = a.lecture
        deferFeedback = a.deferred
        reset()
        if !request.retry {
            attemptID = request.record.id
            choices = a.choices
            history = a.edits
            checkedSteps = a.checked
            selectedStep = errors.first
        }
    }

    private func choose(_ request: Int) {
        defer { record(rejected == nil ? nil : message) }
        if let selectedStep, choices.indices.contains(selectedStep) {
            history.append(choices)
            let previous = choices[selectedStep]
            if let other = choices.firstIndex(of: request) {
                choices[other] = previous
                checkedSteps.remove(other)
            }
            choices[selectedStep] = request
            checkedSteps.remove(selectedStep)
            self.selectedStep = nil
            rejected = nil
            message = ""
            return
        }
        guard choices.count < requestCount, !choices.contains(request) else { return }
        let state = attempt.state
        if !deferFeedback && !DiskScheduler.allowed(algorithm, problem: problem, state: state).contains(request) {
            rejected = request
            message = DiskScheduler.explanation(for: request, algorithm: algorithm, problem: problem, state: state)
            withAnimation(reduceMotion ? nil : .linear(duration: 0.36)) { shakePhase += 1 }
            return
        }
        history.append(choices)
        choices.append(request)
        rejected = nil
        message = ""
        hintVisible = false
    }

    private func reveal() {
        guard selectedStep == nil,
              let next = DiskScheduler.allowed(algorithm, problem: problem, state: attempt.state).min() else { return }
        defer { record(assisted:true) }
        history.append(choices)
        choices.append(next)
        rejected = nil
        message = ""
        hintVisible = false
    }

    private func undo() {
        guard let previous = history.popLast() else { return }
        defer { record() }
        choices = previous
        checkedSteps = checkedSteps.filter { $0 < previous.count }
        selectedStep = nil
        rejected = nil
        message = ""
        hintVisible = false
    }

    private func check() {
        checkedSteps = Set(choices.indices)
        selectedStep = errors.first
        record(errors.isEmpty ? nil : "Incorrect requests at steps " + errors.map { String($0+1) }.joined(separator:", "))
        hintVisible = false
    }

    private func reset() {
        attemptID = UUID()
        choices = []
        history = []
        selectedStep = nil
        checkedSteps = []
        rejected = nil
        message = ""
        hintVisible = false
        solutionVisible = false
    }

    private func select(_ mode: DiskAlgorithm) {
        algorithm = mode
        if usesLecture, let question = DiskLectureQuestion.all.first(where: { $0.algorithm == mode }) {
            problem = question.problem
        }
        reset()
    }

    private func load(_ question: DiskLectureQuestion) {
        usesLecture = true
        algorithm = question.algorithm
        problem = question.problem
        reset()
    }
}

private struct DiskPickerButton: ButtonStyle {
    @Environment(\.isEnabled) private var enabled
    func makeBody(configuration: Configuration) -> some View {
        configuration.label.opacity(enabled ? (configuration.isPressed ? 0.66 : 1) : 0.34)
    }
}

/// Draws the head path with track 0 at the top, as in the lecture's Figure 11.7.
struct DiskPathChart: View {
    let problem: DiskProblem
    let steps: [DiskStep]
    let slots: Int
    let invalid: Set<Int>

    /// Round axis labels (0, 50, 100, 150, 199 for the lecture disk) plus the last track.
    private func axisTracks(_ maxTrack: Int) -> [Int] {
        let raw = max(1, Double(maxTrack) / 4)
        let magnitude = pow(10, floor(log10(raw)))
        let step = [1, 2, 2.5, 5, 10].map { $0 * magnitude }.first { $0 >= raw * 0.9 } ?? raw
        var ticks: [Int] = []
        var value = 0.0
        while value < Double(maxTrack) - step * 0.4 {
            ticks.append(Int(value.rounded()))
            value += step
        }
        ticks.append(maxTrack)
        var seen = Set<Int>()
        return ticks.filter { seen.insert($0).inserted }
    }

    var body: some View {
        Canvas { context, size in
            let left: CGFloat = 54
            let right: CGFloat = 26
            let top: CGFloat = 22
            let bottom: CGFloat = 22
            let plotWidth = max(1, size.width - left - right)
            let plotHeight = max(1, size.height - top - bottom)
            func y(_ track: Int) -> CGFloat {
                top + plotHeight * CGFloat(track) / CGFloat(max(problem.maxTrack, 1))
            }
            func x(_ slot: Int) -> CGFloat {
                left + plotWidth * CGFloat(slot) / CGFloat(max(slots, 1))
            }

            let axis = Path { path in
                path.move(to: CGPoint(x: left, y: top))
                path.addLine(to: CGPoint(x: left, y: top + plotHeight))
                path.addLine(to: CGPoint(x: left + plotWidth, y: top + plotHeight))
            }
            context.stroke(axis, with: .color(muted.opacity(0.6)), lineWidth: 1)
            for track in axisTracks(problem.maxTrack) {
                let line = Path { path in
                    path.move(to: CGPoint(x: left, y: y(track)))
                    path.addLine(to: CGPoint(x: left + plotWidth, y: y(track)))
                }
                context.stroke(line, with: .color(lineColor), style: StrokeStyle(lineWidth: 1, dash: [3, 4]))
                context.draw(Text("\(track)").font(.system(size: 10, design: .monospaced)).foregroundStyle(muted),
                             at: CGPoint(x: left - 8, y: y(track)), anchor: .trailing)
            }
            context.draw(Text("Time →").font(.system(size: 10, weight: .semibold)).foregroundStyle(muted),
                         at: CGPoint(x: left + plotWidth, y: top + plotHeight + 12), anchor: .trailing)

            // Pending requests appear as short ticks on the track axis.
            let served = Set(steps.map(\.request))
            for request in problem.requests.indices where !served.contains(request) {
                let tick = Path { path in
                    path.move(to: CGPoint(x: left - 5, y: y(problem.requests[request])))
                    path.addLine(to: CGPoint(x: left + 5, y: y(problem.requests[request])))
                }
                context.stroke(tick, with: .color(Lecture.ioDevices.accent), lineWidth: 2)
            }

            var slot = 0
            var point = CGPoint(x: x(0), y: y(problem.start))
            var path = Path()
            path.move(to: point)
            var markers: [(CGPoint, Int, Bool)] = []
            for (index, step) in steps.enumerated() {
                for leg in step.legs {
                    slot += 1
                    point = CGPoint(x: x(slot), y: y(leg.to))
                    path.addLine(to: point)
                }
                markers.append((point, step.track, invalid.contains(index)))
            }
            context.stroke(path, with: .color(ink.opacity(0.85)), lineWidth: 1.6)

            let head = Path(ellipseIn: CGRect(x: x(0) - 5, y: y(problem.start) - 5, width: 10, height: 10))
            context.fill(head, with: .color(Lecture.ioDevices.accent))
            context.draw(Text("\(problem.start)").font(.system(size: 10, weight: .bold, design: .monospaced)).foregroundStyle(Lecture.ioDevices.accent),
                         at: CGPoint(x: x(0) + 8, y: y(problem.start) - 10), anchor: .leading)
            for (center, track, wrong) in markers {
                let circle = Path(ellipseIn: CGRect(x: center.x - 5, y: center.y - 5, width: 10, height: 10))
                context.fill(circle, with: .color(.white))
                context.stroke(circle, with: .color(wrong ? red : ink), lineWidth: 1.4)
                context.draw(Text("\(track)").font(.system(size: 10, weight: .semibold, design: .monospaced))
                                .foregroundStyle(wrong ? red : ink),
                             at: CGPoint(x: center.x, y: center.y - 13))
            }
            if !steps.isEmpty {
                let current = Path(ellipseIn: CGRect(x: point.x - 6, y: point.y - 6, width: 12, height: 12))
                context.stroke(current, with: .color(Lecture.ioDevices.accent), lineWidth: 2)
            }
        }
    }
}

private struct DiskQuestionBrowser: View {
    @Environment(\.dismiss) private var dismiss
    let onSelect: (DiskLectureQuestion) -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Lecture questions").font(.system(size: 24, weight: .bold))
            Text("I/O Devices · Choose a question to open it in practice.")
                .font(.system(size: 13)).foregroundStyle(muted)
            LazyVGrid(columns: [GridItem(.flexible()), GridItem(.flexible())], spacing: 10) {
                ForEach(DiskLectureQuestion.all) { question in
                    VStack(alignment: .leading, spacing: 7) {
                        HStack(spacing: 6) {
                            Text("Slide \(question.slide)")
                                .mono(10).fontWeight(.semibold).foregroundStyle(Lecture.ioDevices.accent)
                                .padding(.horizontal, 7).padding(.vertical, 4)
                                .background(Lecture.ioDevices.accent.opacity(0.08), in: Capsule())
                            Text("Results on slide \(question.resultSlide)").mono(10).foregroundStyle(muted)
                        }
                        Text(question.title).font(.system(size: 15, weight: .bold))
                        Text(question.prompt).font(.system(size: 12)).foregroundStyle(muted)
                            .fixedSize(horizontal: false, vertical: true)
                        VStack(alignment: .leading, spacing: 3) {
                            Text("Head \(question.problem.start) · Tracks 0–\(question.problem.maxTrack)"
                                 + (question.algorithm.usesDirection ? " · Increasing" : ""))
                            Text("Requests " + question.problem.requests.map(String.init).joined(separator: ", "))
                        }
                        .mono(10)
                        Spacer(minLength: 3)
                        Button {
                            onSelect(question)
                            dismiss()
                        } label: {
                            Text("Practice question").frame(maxWidth: .infinity)
                        }
                        .buttonStyle(PrimaryButton())
                        .accessibilityLabel("Practice \(question.title), slide \(question.slide)")
                    }
                    .frame(maxWidth: .infinity, minHeight: 190, alignment: .topLeading)
                    .panel()
                }
            }
            HStack {
                Spacer()
                Button("Done") { dismiss() }.buttonStyle(OutlineButton()).keyboardShortcut(.cancelAction)
            }
        }
        .padding(23)
        .frame(width: 700)
        .background(paper)
        .foregroundStyle(ink)
    }
}

private struct DiskTableEditor: View {
    private struct Row: Identifiable {
        let id = UUID()
        var track: String
    }

    @Environment(\.dismiss) private var dismiss
    @State private var start: String
    @State private var maxTrack: String
    @State private var direction: HeadDirection
    @State private var sweepToEdge: Bool
    @State private var rows: [Row]
    let algorithm: DiskAlgorithm
    let onSave: (DiskProblem) -> Void

    init(problem: DiskProblem, algorithm: DiskAlgorithm, onSave: @escaping (DiskProblem) -> Void) {
        _start = State(initialValue: String(problem.start))
        _maxTrack = State(initialValue: String(problem.maxTrack))
        _direction = State(initialValue: problem.direction)
        _sweepToEdge = State(initialValue: problem.sweepToEdge)
        _rows = State(initialValue: problem.requests.map { Row(track: String($0)) })
        self.algorithm = algorithm
        self.onSave = onSave
    }

    private var parsed: DiskProblem? {
        guard let start = number(start), let maxTrack = number(maxTrack) else { return nil }
        let requests = rows.compactMap { number($0.track) }
        guard requests.count == rows.count else { return nil }
        let problem = DiskProblem(title: "Custom problem", start: start, maxTrack: maxTrack, requests: requests,
                                  direction: direction, sweepToEdge: sweepToEdge)
        return problem.isValid ? problem : nil
    }

    private func number(_ text: String) -> Int? { Int(text.trimmingCharacters(in: .whitespacesAndNewlines)) }

    private func invalid(_ row: Row) -> Bool {
        guard let track = number(row.track) else { return true }
        return track < 0 || track > (number(maxTrack) ?? DiskProblem.maximumTrackLimit)
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            VStack(alignment: .leading, spacing: 5) {
                Text("Edit request table").font(.system(size: 23, weight: .bold))
                Text("Enter your question’s values. Use this table to build a new head path.")
                    .font(.system(size: 13)).foregroundStyle(muted)
            }
            HStack(spacing: 14) {
                field("HEAD STARTS AT", $start)
                field("LAST TRACK", $maxTrack)
                VStack(alignment: .leading, spacing: 5) {
                    Text("DIRECTION").captionLabel()
                    Picker("Direction", selection: $direction) {
                        ForEach(HeadDirection.allCases) { Text($0.title).tag($0) }
                    }
                    .labelsHidden()
                    .frame(width: 190)
                }
            }
            Toggle("Travel to the last track before reversing or returning (SCAN and C-SCAN)", isOn: $sweepToEdge)
                .toggleStyle(.checkbox)
                .font(.system(size: 12))
            Text(algorithm.usesDirection ? "Direction and edge travel apply to \(algorithm.shortTitle)."
                 : "Direction and edge travel apply when you switch to SCAN or C-SCAN.")
                .font(.system(size: 12)).foregroundStyle(muted)
            HStack(spacing: 12) {
                Text("REQUEST").frame(width: 63, alignment: .leading)
                Text("TRACK").frame(maxWidth: .infinity, alignment: .leading)
                Color.clear.frame(width: 28, height: 1)
            }
            .captionLabel()
            ScrollViewReader { scroll in
                ScrollView {
                    VStack(spacing: 8) {
                        ForEach(Array(rows.enumerated()), id: \.element.id) { index, row in
                            HStack(spacing: 12) {
                                Text("R\(index + 1)").mono().frame(width: 63, alignment: .leading)
                                TextField("R\(index + 1) track", text: $rows[index].track, prompt: Text("0"))
                                    .labelsHidden()
                                    .textFieldStyle(.roundedBorder)
                                    .mono()
                                    .frame(maxWidth: .infinity)
                                Button {
                                    rows.removeAll { $0.id == row.id }
                                } label: {
                                    Image(systemName: "minus.circle").frame(width: 28)
                                }
                                .buttonStyle(.plain)
                                .foregroundStyle(muted)
                                .disabled(rows.count == 1)
                                .accessibilityLabel("Remove request \(index + 1)")
                            }
                            .padding(.vertical, 2)
                            .background(invalid(row) ? red.opacity(0.08) : .clear, in: RoundedRectangle(cornerRadius: 5))
                            .id(row.id)
                        }
                    }
                    .padding(2)
                }
                .frame(height: min(240, CGFloat(rows.count * 36 + 5)))
                .onChange(of: rows.last?.id) { _, id in
                    if let id { scroll.scrollTo(id, anchor: .bottom) }
                }
            }
            Button {
                rows.append(Row(track: "0"))
            } label: {
                Label("Add request", systemImage: "plus")
            }
            .buttonStyle(OutlineButton())
            .disabled(rows.count == DiskProblem.requestLimit)
            Text(parsed == nil
                 ? "Check the highlighted values. The last track is 1–\(DiskProblem.maximumTrackLimit). The start and every request are 0 to the last track."
                 : "The last track is 1–\(DiskProblem.maximumTrackLimit). The start and every request are 0 to the last track.")
                .font(.system(size: 12))
                .foregroundStyle(parsed == nil ? red : muted)
            Divider()
            HStack {
                Text("\(rows.count) of \(DiskProblem.requestLimit) requests")
                    .font(.system(size: 12)).foregroundStyle(muted)
                Spacer()
                Button("Cancel") { dismiss() }
                    .buttonStyle(OutlineButton())
                    .keyboardShortcut(.cancelAction)
                Button("Use this table") {
                    if let parsed {
                        onSave(parsed)
                        dismiss()
                    }
                }
                .buttonStyle(PrimaryButton())
                .keyboardShortcut(.defaultAction)
                .disabled(parsed == nil)
            }
        }
        .padding(25)
        .frame(width: 560)
        .background(.white)
    }

    private func field(_ title: String, _ value: Binding<String>) -> some View {
        VStack(alignment: .leading, spacing: 5) {
            Text(title).captionLabel()
            TextField(title, text: value)
                .labelsHidden()
                .textFieldStyle(.roundedBorder)
                .mono()
                .frame(width: 110)
        }
    }
}
