import SwiftUI

struct DeadlockPractice: View {
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Namespace private var processMovement
    @Binding var questionsPresented: Bool
    @EnvironmentObject private var log: PracticeLog
    let restore: RestoreRequest?
    @Binding var present: Lecture?
    @State private var attemptID = UUID()
    @State private var problem = DeadlockProblem.lectureQuestions[1]
    @State private var steps: [Int] = []
    @State private var need: [[String]] = []
    @State private var checkedNeedRows: Set<Int> = []
    @State private var verdict: Bool?
    @State private var deferFeedback = false
    @State private var checked = false
    @State private var message = ""
    @State private var solution = false
    @State private var editing = false
    @State private var blockedProcess: Int?
    @State private var shakePhase = 0.0

    private var stepAnimation: Animation? {
        reduceMotion ? nil : .smooth(duration: 0.38)
    }

    private var work: [Int] { problem.work(after: steps) }
    private var invalidStep: Int? { problem.firstInvalidStep(in: steps) }
    private var remaining: [Int] { problem.processes.filter { !steps.contains($0) } }
    private var canContinue: Bool { remaining.contains { problem.canFinish($0, after: steps) } }
    private var complete: Bool {
        checked && verdict == problem.positive && invalidStep == nil && !canContinue && needCorrect
    }
    private var needCorrect: Bool {
        problem.mode == .graph || problem.processes.allSatisfy(needRowCorrect)
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            HStack {
                VStack(alignment: .leading, spacing: 5) {
                    Text(problem.mode.rawValue).font(.system(size: 29, weight: .bold)).tracking(-1.1)
                    Text(problem.title + (problem.slide.map { " · Slide \($0)" } ?? ""))
                        .font(.system(size: 14)).foregroundStyle(muted)
                }
                Spacer()
                Menu("Change method") {
                    ForEach(DeadlockMode.allCases) { mode in
                        Button(mode.rawValue) {
                            if mode != problem.mode, let example = DeadlockProblem.lectureQuestions.first(where: { $0.mode == mode }) {
                                load(example)
                            }
                        }
                    }
                }
                .fixedSize()
                .accessibilityLabel("Deadlock exercise type")
            }
            Metrics(lecture:.deadlock,items:[
                ("square.stack.3d.up","Work",vector(work)),
                ("checkmark.circle","Finished","\(steps.count) / \(problem.processes.count)"),
                ("hourglass","Remaining","\(remaining.count)")])
            problemPanel
            if problem.mode == .graph { ResourceGraph(problem:problem,steps:steps) }
            practicePanel
            if solution { solutionPanel }
        }
        .onChange(of: present) { _, target in
            if target == .deadlock {
                present = nil
                Presentation.show(snapshot)
            }
        }
        .onChange(of: restore?.id) { _, _ in
            if let restore { resume(restore) }
        }
        .sheet(isPresented: $questionsPresented) {
            DeadlockQuestionBrowser { load($0) }
        }
        .sheet(isPresented: $editing) {
            DeadlockTableEditor(problem: problem) { load($0) }
        }
        .onAppear {
            if need.isEmpty { reset() }
        }
    }

    private var problemPanel: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(spacing: 8) {
                Text("Problem table").font(.system(size: 18, weight: .bold))
                Spacer()
                Button { load(.random(problem.mode)) } label: {
                    Label("Random table", systemImage: "shuffle")
                }.buttonStyle(PrimaryButton())
                Button { editing = true } label: {
                    Label("Edit table", systemImage: "pencil")
                }.buttonStyle(OutlineButton())
            }
            Text(problem.mode == .banker
                 ? "Calculate Need as Max − Allocation. Then choose which processes can finish with the available resources."
                 : "Choose a process whose outstanding request fits Work. Finishing it releases its allocation.")
                .font(.system(size: 13)).foregroundStyle(muted)
            if problem.mode == .banker {
                HStack(spacing: 8) {
                    Button("Check all Need values") { checkNeedRows(problem.processes) }
                        .buttonStyle(OutlineButton())
                    Button("Fill all Need values") { fillNeedRows(problem.processes) }
                        .buttonStyle(OutlineButton())
                        .help("Replace all Need entries with Max minus Allocation.")
                }
            }
            Grid(alignment: .leading, horizontalSpacing: 14, verticalSpacing: 8) {
                GridRow {
                    Text("Process"); Text("Allocation"); Text(problem.mode.inputTitle)
                    if problem.mode == .banker {
                        Text("Need")
                        Text("Row actions")
                    }
                }.captionLabel()
                GridRow {
                    Text("Resources").foregroundStyle(muted)
                    Text(problem.resources.map(problem.resource).joined(separator: "  "))
                    Text(problem.resources.map(problem.resource).joined(separator: "  "))
                    if problem.mode == .banker {
                        HStack(spacing: 5) {
                            ForEach(problem.resources, id: \.self) { resource in
                                Text(problem.resource(resource)).frame(width: 38)
                            }
                        }
                    }
                }.mono()
                ForEach(problem.processes, id: \.self) { process in
                    let finished = steps.contains(process)
                    GridRow {
                        Label(problem.process(process), systemImage: "checkmark.circle.fill")
                            .labelStyle(ProcessLabelStyle(finished: finished))
                            .accessibilityLabel(finished ? "\(problem.process(process)), finished" : problem.process(process))
                        resourceValues(problem.allocation[process], finished: finished)
                        resourceValues(problem.demand[process], finished: finished)
                        if problem.mode == .banker {
                            HStack(spacing: 5) {
                                ForEach(problem.resources, id: \.self) { resource in
                                    needField(process, resource)
                                }
                            }
                            needRowActions(process)
                        }
                    }
                    .mono()
                    .foregroundStyle(steps.contains(process) ? muted : ink)
                }
            }
            Text("Available  \(vector(problem.available))").mono().foregroundStyle(Lecture.deadlock.accent)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .panel()
    }

    private func resourceValues(_ values: [Int], finished: Bool) -> some View {
        Text(vector(values))
            .overlay(alignment: .leading) {
                Rectangle()
                    .fill(muted)
                    .frame(height: 1)
                    .scaleEffect(x: finished ? 1 : 0, anchor: .leading)
                    .accessibilityHidden(true)
            }
    }

    private func needRowActions(_ process: Int) -> some View {
        let name = problem.process(process)
        let reviewed = checkedNeedRows.contains(process)
        let correct = needRowCorrect(process)
        let status = correct ? "All Need values are correct." : "Review the highlighted incorrect or blank cells."
        return HStack(spacing: 6) {
            Button("Check") { checkNeedRows(process...process) }
                .buttonStyle(OutlineButton())
                .accessibilityLabel("Check \(name) Need row")
                .help("Check this row and highlight any blank or incorrect cells.")
            Button("Fill") { fillNeedRows(process...process) }
                .buttonStyle(OutlineButton())
                .accessibilityLabel("Fill \(name) Need row")
                .help("Replace this row’s Need entries with Max minus Allocation.")
            if reviewed {
                Image(systemName: correct ? "checkmark.circle.fill" : "exclamationmark.circle.fill")
                    .foregroundStyle(correct ? green : red)
                    .frame(width: 14)
                    .help(status)
                    .accessibilityLabel("\(name). \(status)")
            } else {
                Color.clear.frame(width: 14, height: 1)
            }
        }
    }

    private func needRowCorrect(_ process: Int) -> Bool {
        problem.resources.allSatisfy { needValue(process, $0) == problem.required[process][$0] }
    }

    private func checkNeedRows(_ processes: some Sequence<Int>) {
        checkedNeedRows.formUnion(processes)
        record(processes.allSatisfy(needRowCorrect) ? nil : "Incorrect Need values.")
    }

    private func fillNeedRows(_ processes: some Sequence<Int>) {
        defer { record(assisted:true) }
        let required = problem.required
        for process in processes {
            need[process] = required[process].map(String.init)
            checkedNeedRows.insert(process)
        }
        checked = false
        message = ""
    }

    private func needField(_ process: Int, _ resource: Int) -> some View {
        let invalid = (checked || checkedNeedRows.contains(process))
            && needValue(process, resource) != problem.required[process][resource]
        return TextField("Need", text: Binding {
            need.indices.contains(process) && need[process].indices.contains(resource) ? need[process][resource] : ""
        } set: { value in
            guard need.indices.contains(process), need[process].indices.contains(resource) else { return }
            defer { record() }
            need[process][resource] = value
            checkedNeedRows.remove(process)
            checked = false
            message = ""
        })
        .labelsHidden()
        .textFieldStyle(.roundedBorder)
        .multilineTextAlignment(.center)
        .frame(width: 38)
        .overlay { RoundedRectangle(cornerRadius: 4).strokeBorder(invalid ? red : .clear) }
        .accessibilityLabel("\(problem.process(process)) need for \(problem.resource(resource))\(invalid ? ", incorrect or blank" : "")")
    }

    private var practicePanel: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack {
                VStack(alignment: .leading, spacing: 5) {
                    Text("Work through the exercise").font(.system(size: 18, weight: .bold))
                    HStack(spacing: 6) {
                        Text("Work").mono().foregroundStyle(Lecture.deadlock.accent)
                        ForEach(problem.resources, id: \.self) { resource in
                            Text("\(problem.resource(resource))  \(work[resource])")
                                .mono()
                                .contentTransition(.numericText())
                                .padding(.horizontal, 7).padding(.vertical, 4)
                                .background(Lecture.deadlock.accent.opacity(0.08), in: RoundedRectangle(cornerRadius: 5))
                                .foregroundStyle(Lecture.deadlock.accent)
                        }
                    }
                }
                Spacer()
                Button(solution ? "Hide final answer" : "Show final answer") { solution.toggle(); if solution { record(assisted:true) } }
                    .buttonStyle(OutlineButton())
            }
            HStack(spacing: 7) {
                if steps.isEmpty { Text("No processes finished yet").foregroundStyle(muted).font(.system(size: 12)) }
                ForEach(Array(steps.enumerated()), id: \.element) { index, process in
                    let invalid = checked && invalidStep == index
                    if index != 0 { Image(systemName: "arrow.right").foregroundStyle(muted).font(.system(size: 10)) }
                    Text(problem.process(process))
                        .mono().foregroundStyle(invalid ? red : Lecture.deadlock.accent)
                        .padding(.horizontal, 10).padding(.vertical, 7)
                        .background((invalid ? red : Lecture.deadlock.accent).opacity(0.10), in: RoundedRectangle(cornerRadius: 6))
                        .matchedGeometryEffect(id: process, in: processMovement, properties: .position)
                        .accessibilityLabel(invalid ? "\(problem.process(process)), incorrect step" : problem.process(process))
                }
            }
            .frame(minHeight: 28)
            if let process = steps.last {
                Text("\(problem.process(process)) returned \(vector(problem.allocation[process])) to Work.")
                    .font(.system(size: 12))
                    .foregroundStyle(muted)
                    .contentTransition(.opacity)
                    .transition(.opacity)
            }
            Divider()
            HStack(spacing: 7) {
                ForEach(problem.processes, id: \.self) { process in
                    Button { finish(process) } label: {
                        if steps.contains(process) {
                            Text(problem.process(process)).strikethrough()
                        } else {
                            Text(problem.process(process))
                                .matchedGeometryEffect(id: process, in: processMovement, properties: .position)
                        }
                    }
                    .buttonStyle(OutlineButton())
                    .overlay {
                        RoundedRectangle(cornerRadius: 7)
                            .strokeBorder(blockedProcess == process ? red : .clear, lineWidth: 1.5)
                            .allowsHitTesting(false)
                    }
                    .modifier(Shake(animatableData: blockedProcess == process && !reduceMotion ? shakePhase : 0))
                    .disabled(steps.contains(process) || verdict != nil)
                    .accessibilityHint("Finish this process and return its allocation")
                }
                Spacer()
                Toggle("Check only at the end", isOn: $deferFeedback)
                    .toggleStyle(.checkbox)
                    .disabled(!steps.isEmpty || verdict != nil)
            }
            HStack(spacing: 7) {
                Button(problem.mode.positiveTitle) { classify(true) }.buttonStyle(OutlineButton())
                Button(problem.mode.negativeTitle) { classify(false) }.buttonStyle(OutlineButton())
                Spacer()
                Button("Undo") { undo() }.buttonStyle(OutlineButton()).disabled(steps.isEmpty && verdict == nil)
                Button("Reset", action: reset).buttonStyle(OutlineButton())
                if !deferFeedback {
                    Button("Reveal next step", action: reveal).buttonStyle(OutlineButton()).disabled(verdict != nil)
                } else {
                    Button("Check answer", action: check).buttonStyle(PrimaryButton()).disabled(verdict == nil)
                }
            }
            if verdict != nil && !checked {
                Text("Selected: \(verdict == true ? problem.mode.positiveTitle : problem.mode.negativeTitle). Check your answer when ready.")
                    .font(.system(size: 13)).foregroundStyle(muted)
            }
            if !message.isEmpty {
                Text(message).font(.system(size: 13)).foregroundStyle(complete ? green : red)
            }
        }
        .panel()
    }

    private var solutionPanel: some View {
        let order = problem.finishOrder()
        let unresolved = problem.unresolved(after: order)
        return VStack(alignment: .leading, spacing: 9) {
            Text("Worked solution").font(.system(size: 18, weight: .bold))
            if problem.mode == .banker {
                Text("Need = Max − Allocation").font(.system(size: 13, weight: .semibold))
                ForEach(problem.processes, id: \.self) { p in
                    Text("\(problem.process(p))   \(vector(problem.demand[p])) − \(vector(problem.allocation[p])) = \(vector(problem.required[p]))").mono()
                }
            }
            Divider()
            Text("Initial Work  \(vector(problem.available))").mono()
            ForEach(Array(order.enumerated()), id: \.offset) { index, process in
                let previous = Array(order.prefix(index))
                Text("\(problem.process(process)) can finish. Work becomes \(vector(problem.work(after: previous))) + \(vector(problem.allocation[process])) = \(vector(problem.work(after: previous + [process])))").mono()
            }
            Text(problem.positive ? problem.mode.positiveTitle : problem.mode.negativeTitle)
                .font(.system(size: 15, weight: .bold))
                .foregroundStyle(problem.positive ? green : red)
            if !unresolved.isEmpty {
                Text("Processes that cannot finish: \(unresolved.map(problem.process).joined(separator: ", ")).")
                    .font(.system(size: 13)).foregroundStyle(muted)
            } else if !order.isEmpty {
                Text("One valid order is \(order.map(problem.process).joined(separator: " → ")).")
                    .font(.system(size: 13)).foregroundStyle(muted)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .panel()
    }

    private func vector(_ values: [Int]) -> String { "(" + values.map(String.init).joined(separator: ", ") + ")" }

    private func needValue(_ p: Int, _ r: Int) -> Int? {
        guard need.indices.contains(p), need[p].indices.contains(r) else { return nil }
        return Int(need[p][r].trimmingCharacters(in: .whitespacesAndNewlines))
    }

    private var snapshot: Attempt {
        .resources(ResourceAttempt(problem:problem,steps:steps,need:need,checkedRows:checkedNeedRows,
                                   verdict:verdict,deferred:deferFeedback,checked:checked,message:message))
    }

    private func record(_ mistake: String? = nil, assisted: Bool = false) {
        log.save(attemptID,snapshot,solved:complete,progress:"\(steps.count) / \(problem.processes.count) processes",
                 mistake:mistake,assisted:assisted)
    }

    private func resume(_ request: RestoreRequest) {
        guard case .resources(let a) = request.record.attempt else { return }
        load(a.problem)
        deferFeedback = a.deferred
        if !request.retry {
            attemptID = request.record.id
            steps = a.steps
            need = a.need
            checkedNeedRows = a.checkedRows
            verdict = a.verdict
            checked = a.checked
            message = a.message
        }
    }

    private func finish(_ process: Int) {
        defer { record(message.isEmpty ? nil : message) }
        if !deferFeedback && !needCorrect {
            blockedProcess = nil
            checked = true
            message = "Check the Need cells highlighted in red."
        } else if !deferFeedback && !problem.canFinish(process, after: steps) {
            blockedProcess = process
            withAnimation(reduceMotion ? nil : .linear(duration: 0.32)) { shakePhase += 1 }
            message = "\(problem.process(process)) requires \(vector(problem.required[process])), which exceeds Work \(vector(work)) in at least one resource."
        } else {
            blockedProcess = nil
            withAnimation(stepAnimation) { steps.append(process) }
            checked = false
            message = ""
        }
    }

    private func classify(_ answer: Bool) {
        guard verdict == nil else { return }
        defer { if verdict == nil || deferFeedback { record(message.isEmpty ? nil : message) } }
        if !deferFeedback {
            if !needCorrect {
                checked = true
                message = "Check the Need cells highlighted in red."
                return
            }
            if canContinue {
                message = "At least one more process can finish. Continue the exercise before deciding."
                return
            }
            if answer != problem.positive {
                message = "Try the other conclusion. Use the processes that can and cannot finish as evidence."
                return
            }
        }
        verdict = answer
        message = ""
        if !deferFeedback { check() }
    }

    private func check() {
        defer { record(complete ? nil : message) }
        checked = true
        if let invalidStep {
            message = "Step \(invalidStep + 1) is incorrect. \(problem.process(steps[invalidStep])) could not finish with Work \(vector(problem.work(after: Array(steps.prefix(invalidStep)))))."
        } else if !needCorrect {
            message = "Check the Need cells highlighted in red."
        } else if canContinue {
            message = "The conclusion came too early. At least one more process can still finish."
        } else if verdict != problem.positive {
            message = "The conclusion is incorrect. Undo it and review which processes remain."
        } else {
            message = "Correct. Your process choices and conclusion are valid."
        }
    }

    private func reveal() {
        defer { record(assisted:true) }
        if !needCorrect {
            fillNeedRows(problem.processes)
        } else if let next = remaining.first(where: { problem.canFinish($0, after: steps) }) {
            finish(next)
        } else {
            classify(problem.positive)
        }
    }

    private func undo() {
        defer { record() }
        if verdict != nil { verdict = nil }
        else { withAnimation(stepAnimation) { _ = steps.popLast() } }
        blockedProcess = nil
        checked = false
        message = ""
    }

    private func load(_ newProblem: DeadlockProblem) {
        problem = newProblem
        reset()
    }

    private func reset() {
        attemptID = UUID()
        steps = []
        need = problem.processes.map { _ in problem.resources.map { _ in "" } }
        checkedNeedRows = []
        verdict = nil
        blockedProcess = nil
        checked = false
        message = ""
        solution = false
    }
}

private struct ProcessLabelStyle: LabelStyle {
    let finished: Bool

    func makeBody(configuration: Configuration) -> some View {
        HStack(spacing: 6) {
            configuration.icon
                .font(.system(size: 11))
                .foregroundStyle(green)
                .scaleEffect(finished ? 1 : 0.65)
                .opacity(finished ? 1 : 0)
                .accessibilityHidden(true)
            configuration.title
        }
    }
}

private struct DeadlockQuestionBrowser: View {
    @Environment(\.dismiss) private var dismiss
    let onSelect: (DeadlockProblem) -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Lecture questions").font(.system(size: 24, weight: .bold))
            Text("Deadlock · Choose a question to open it in practice.")
                .font(.system(size: 13)).foregroundStyle(muted)
            LazyVGrid(columns: [GridItem(.flexible()), GridItem(.flexible())], spacing: 10) {
                ForEach(DeadlockProblem.lectureQuestions) { question in
                    VStack(alignment: .leading, spacing: 7) {
                        Text("Slide \(question.slide ?? 0)").mono(11).foregroundStyle(Lecture.deadlock.accent)
                        Text(question.title).font(.system(size: 15, weight: .bold))
                        Text(question.mode.rawValue).font(.system(size: 12)).foregroundStyle(muted)
                        Spacer(minLength: 3)
                        Button("Practice question") {
                            onSelect(question)
                            dismiss()
                        }
                        .buttonStyle(PrimaryButton())
                        .accessibilityLabel("Practice \(question.title)")
                    }
                    .frame(maxWidth: .infinity, minHeight: 103, alignment: .topLeading)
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
    }
}

private struct DeadlockTableEditor: View {
    @Environment(\.dismiss) private var dismiss
    @State private var available: [[String]]
    @State private var allocation: [[String]]
    @State private var demand: [[String]]
    let problem: DeadlockProblem
    let onSave: (DeadlockProblem) -> Void

    init(problem: DeadlockProblem, onSave: @escaping (DeadlockProblem) -> Void) {
        self.problem = problem
        self.onSave = onSave
        _available = State(initialValue: [problem.available.map(String.init)])
        _allocation = State(initialValue: problem.allocation.map { $0.map(String.init) })
        _demand = State(initialValue: problem.demand.map { $0.map(String.init) })
    }

    private var parsed: DeadlockProblem? {
        let candidate = DeadlockProblem(mode: problem.mode, title: "Custom problem", slide: nil,
                                       available: available[0].map { Int($0) ?? -1 },
                                       allocation: allocation.map { $0.map { Int($0) ?? -1 } },
                                       demand: demand.map { $0.map { Int($0) ?? -1 } })
        return candidate.isValid ? candidate : nil
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 13) {
            Text("Edit problem table").font(.system(size: 23, weight: .bold))
            Text(problem.mode.rawValue).foregroundStyle(muted)
            HStack(spacing: 24) {
                Stepper("Processes  \(allocation.count)", value: Binding {
                    allocation.count
                } set: { count in
                    resizeRows(count, matrix: &allocation)
                    resizeRows(count, matrix: &demand)
                }, in: 2...6)
                Stepper("Resources  \(available[0].count)", value: Binding {
                    available[0].count
                } set: { count in
                    resizeColumns(count, matrix: &available)
                    resizeColumns(count, matrix: &allocation)
                    resizeColumns(count, matrix: &demand)
                }, in: 1...4)
            }
            Grid(alignment: .leading, horizontalSpacing: 16, verticalSpacing: 9) {
                GridRow { Text("Process"); Text("Allocation"); Text(problem.mode.inputTitle) }.captionLabel()
                ForEach(allocation.indices, id: \.self) { p in
                    GridRow {
                        Text(problem.process(p)).mono()
                        fields($allocation, row: p, label: "\(problem.process(p)) allocation")
                        fields($demand, row: p, label: "\(problem.process(p)) \(problem.mode.inputTitle)")
                    }
                }
                GridRow {
                    Text("Available").mono()
                    fields($available, row: 0, label: "Available")
                }
            }
            if parsed == nil {
                Text(problem.mode == .banker
                     ? "Enter whole numbers from 0 to 99. Max must be at least Allocation and cannot exceed the total resources."
                     : "Enter whole numbers from 0 to 99. Each process’s Allocation plus Request must fit the total resources.")
                    .font(.system(size: 12)).foregroundStyle(red)
            }
            Divider()
            HStack {
                Spacer()
                Button("Cancel") { dismiss() }.buttonStyle(OutlineButton()).keyboardShortcut(.cancelAction)
                Button("Use this table") {
                    if let parsed { onSave(parsed); dismiss() }
                }.buttonStyle(PrimaryButton()).keyboardShortcut(.defaultAction).disabled(parsed == nil)
            }
        }
        .padding(24)
        .frame(width: 630)
        .background(.white)
    }

    private func fields(_ matrix: Binding<[[String]]>, row: Int, label: String) -> some View {
        HStack(spacing: 4) {
            ForEach(available[0].indices, id: \.self) { r in
                TextField("\(label), \(problem.resource(r))", text: Binding {
                    let value = matrix.wrappedValue
                    return value.indices.contains(row) && value[row].indices.contains(r) ? value[row][r] : ""
                } set: { entry in
                    guard matrix.wrappedValue.indices.contains(row), matrix.wrappedValue[row].indices.contains(r) else { return }
                    matrix.wrappedValue[row][r] = entry
                })
                .labelsHidden()
                .textFieldStyle(.roundedBorder)
                .multilineTextAlignment(.center)
                .frame(width: 38)
            }
        }
    }

    private func resizeRows(_ count: Int, matrix: inout [[String]]) {
        if count < matrix.count { matrix = Array(matrix.prefix(count)) }
        else { matrix.append(Array(repeating: "0", count: available[0].count)) }
    }

    private func resizeColumns(_ count: Int, matrix: inout [[String]]) {
        matrix = matrix.map { row in
            count < row.count ? Array(row.prefix(count)) : row + ["0"]
        }
    }
}

struct ResourceGraph: View {
    let problem: DeadlockProblem
    let steps: [Int]
    private var work: [Int] { problem.work(after:steps) }

    var body: some View {
        VStack(alignment: .leading, spacing: 9) {
            Text("Resource-allocation graph").font(.system(size: 18, weight: .bold))
            HStack(spacing: 18) {
                Label("Allocated to process", systemImage: "arrow.up").foregroundStyle(Lecture.deadlock.accent)
                Label("Requested by process", systemImage: "arrow.down").foregroundStyle(red)
            }
            .font(.system(size: 11))
            ZStack {
                ForEach(problem.processes, id: \.self) { process in
                    Canvas { context, size in
                        let top = position(process, count: problem.processes.count, y: 21, width: size.width)
                        for resource in problem.resources {
                            let bottom = position(resource, count: problem.resources.count, y: size.height - 21, width: size.width)
                            let start = CGPoint(x: top.x, y: top.y + 17)
                            let end = CGPoint(x: bottom.x, y: bottom.y - 17)
                            let held = problem.allocation[process][resource]
                            let requested = problem.demand[process][resource]
                            if held > 0 { drawEdge(context, from: end, to: start, offset: -5, color: Lecture.deadlock.accent, units: held) }
                            if requested > 0 { drawEdge(context, from: start, to: end, offset: 5, color: red, units: requested) }
                        }
                    }
                    .opacity(steps.contains(process) ? 0 : 1)
                }
                Canvas { context, size in
                    for process in problem.processes {
                        let point = position(process, count: problem.processes.count, y: 21, width: size.width)
                        drawNode(context, at: point, title: problem.process(process), rounded: true,
                                 finished: steps.contains(process))
                    }
                    for resource in problem.resources {
                        let point = position(resource, count: problem.resources.count, y: size.height - 21, width: size.width)
                        drawNode(context, at: point, title: "\(problem.resource(resource)) · \(work[resource]) free", rounded: false)
                    }
                }
            }
            .frame(height: 165)
            .background(paper, in: RoundedRectangle(cornerRadius: 10))
            .accessibilityLabel("Resource graph. Allocation and request amounts are also listed in the problem table.")
        }
        .panel()
    }

    private func position(_ index: Int, count: Int, y: CGFloat, width: CGFloat) -> CGPoint {
        CGPoint(x: width * (CGFloat(index) + 0.5) / CGFloat(count), y: y)
    }

    private func drawNode(_ context: GraphicsContext, at point: CGPoint, title: String, rounded: Bool, finished: Bool = false) {
        let width: CGFloat = rounded ? 49 : 91
        let rect = CGRect(x: point.x - width / 2, y: point.y - 15, width: width, height: 30)
        let shape = Path(roundedRect: rect, cornerRadius: rounded ? 15 : 6)
        context.fill(shape, with: .color(finished ? green.opacity(0.12) : .white))
        context.stroke(shape, with: .color(finished ? green : lineColor), lineWidth: 1)
        context.draw(Text(title).font(.system(size: 11, weight: .semibold)).foregroundStyle(finished ? green : ink), at: point)
    }

    private func drawEdge(_ context: GraphicsContext, from: CGPoint, to: CGPoint, offset: CGFloat, color: Color, units: Int) {
        let start = CGPoint(x: from.x + offset, y: from.y)
        let end = CGPoint(x: to.x + offset, y: to.y)
        let angle = atan2(end.y - start.y, end.x - start.x)
        let path = Path { path in
            path.move(to: start)
            path.addLine(to: end)
            for wing in [-0.5, 0.5] {
                path.move(to: end)
                path.addLine(to: CGPoint(x: end.x - 8 * cos(angle + wing), y: end.y - 8 * sin(angle + wing)))
            }
        }
        context.stroke(path, with: .color(color.opacity(0.82)), style: StrokeStyle(lineWidth: 1.5, dash: color == red ? [5, 3] : []))
        if units > 1 {
            let center = CGPoint(x: (start.x + end.x) / 2 + offset, y: (start.y + end.y) / 2)
            context.draw(Text("\(units)").font(.system(size: 11, weight: .bold)).foregroundStyle(color), at: center)
        }
    }
}
