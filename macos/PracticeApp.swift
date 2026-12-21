import AppKit
import SwiftUI

let ink = Color(red: 0.08, green: 0.13, blue: 0.23)
let muted = Color(red: 0.33, green: 0.39, blue: 0.49)
let lineColor = Color(red: 0.87, green: 0.90, blue: 0.94)
let paper = Color(red: 0.95, green: 0.96, blue: 0.98)
let blue = Color(red: 0.15, green: 0.31, blue: 0.83)
let red = Color(red: 0.70, green: 0.12, blue: 0.20)
let green = Color(red: 0.08, green: 0.42, blue: 0.30)
let processColors: [Color] = [
    Color(red: 0.14, green: 0.29, blue: 0.73),
    Color(red: 0.05, green: 0.44, blue: 0.39),
    Color(red: 0.48, green: 0.23, blue: 0.71),
    Color(red: 0.59, green: 0.33, blue: 0.06)
]

private let howToUseURL = URL(string: "https://youtu.be/uCohih3geqc")!

@MainActor
private func openHowToUse() {
    NSWorkspace.shared.open(howToUseURL)
}

@MainActor
private func showAbout() {
    let credits = NSMutableAttributedString(string: "Created by\n")
    for (title, address) in [
        ("Hasan Mohamed Othman · @HasanElakad", "https://github.com/HasanElakad"),
        ("Kamal Fathalla · @kamalfathalla2005-art", "https://github.com/kamalfathalla2005-art"),
        ("View KernelLab on GitHub", "https://github.com/HasanElakad/os-practice")
    ] {
        credits.append(NSAttributedString(string: title, attributes: [.link: URL(string: address)!]))
        credits.append(NSAttributedString(string: "\n"))
    }
    let style = NSMutableParagraphStyle()
    style.alignment = .center
    style.paragraphSpacing = 5
    credits.addAttributes([.font: NSFont.systemFont(ofSize: 12), .paragraphStyle: style],
                          range: NSRange(location: 0, length: credits.length))
    NSApplication.shared.orderFrontStandardAboutPanel(options: [.credits: credits])
}

@main
struct KernelLabApp: App {
    @StateObject private var log = PracticeLog()
    var body: some Scene {
        WindowGroup {
            PracticeView()
                .environmentObject(log)
                .frame(minWidth: 980, minHeight: 670)
                .preferredColorScheme(.light)
        }
        .defaultSize(width: 1240, height: 880)
        .windowResizability(.contentMinSize)
        .commands {
            CommandGroup(replacing: .appInfo) {
                Button("About KernelLab", action: showAbout)
            }
            CommandGroup(replacing: .help) {
                Button("How to use KernelLab", action: openHowToUse)
            }
        }
    }
}

enum Page: Equatable { case home, history, practice }

struct RestoreRequest {
    let record: PracticeRecord
    let retry: Bool
    let id = UUID()
}

private struct Flight: Identifiable {
    let id = UUID()
    let step: String
    let process: Int
    var frame: CGRect
}

struct Shake: GeometryEffect {
    var animatableData: Double

    func effectValue(size: CGSize) -> ProjectionTransform {
        ProjectionTransform(CGAffineTransform(translationX: 7 * sin(animatableData * .pi * 6), y: 0))
    }
}

private struct FrameKey: PreferenceKey {
    static let defaultValue: [String: CGRect] = [:]
    static func reduce(value: inout [String: CGRect], nextValue: () -> [String: CGRect]) {
        value.merge(nextValue(), uniquingKeysWith: { _, last in last })
    }
}

extension View {
    func reportFrame(_ key: String) -> some View {
        background {
            GeometryReader { geometry in
                Color.clear.preference(key: FrameKey.self, value: [key: geometry.frame(in: .named("practice"))])
            }
        }
    }

    func screenVisible(_ active: Bool) -> some View {
        opacity(active ? 1 : 0).allowsHitTesting(active).accessibilityHidden(!active).disabled(!active)
    }

    func panel() -> some View {
        padding(17)
            .background(.white, in: RoundedRectangle(cornerRadius: 16))
            .overlay { RoundedRectangle(cornerRadius: 16).strokeBorder(lineColor) }
            .shadow(color: ink.opacity(0.035), radius: 6, y: 3)
    }

    func captionLabel() -> some View {
        font(.system(size: 10, weight: .bold, design: .monospaced))
            .tracking(1.25)
            .foregroundStyle(muted)
    }

    func mono(_ size: CGFloat = 12) -> some View {
        font(.system(size: size, weight: .medium, design: .monospaced))
    }
}

private struct PracticeView: View {
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @State private var deadlockQuestionsPresented = false
    @State private var ioQuestionsPresented = false
    @EnvironmentObject private var log: PracticeLog
    @State private var page = Page.home
    @State private var attemptID = UUID()
    @State private var restore: RestoreRequest?
    @State private var present: Lecture?
    @State private var lecture = Lecture.scheduling
    @State private var algorithm = Algorithm.rr
    @State private var exercise = Exercise.example(for: .rr)
    @State private var columns: Set<InputColumn> = [.queue]
    @State private var usesExample = true
    @State private var tableRevision = 0
    @State private var randomCount = 4
    @State private var editorPresented = false
    @State private var queueEditorPresented = false
    @State private var lectureQuestionsPresented = false
    @State private var feedbackPolicies = Algorithm.feedback.defaultQueuePolicies
    @State private var staticPolicies = Algorithm.fixed.defaultQueuePolicies
    @State private var simulation = Simulation.run(.rr, jobs: Exercise.example(for: .rr).jobs)
    @State private var answers: [String: Int] = [:]
    @State private var checked: [String: Int] = [:]
    @State private var history: [CPUAttempt.Placement] = []
    @State private var selectedStep: String?
    @State private var hintVisible = false
    @State private var deferFeedback = false
    @State private var rejected: Int?
    @State private var shakePhase = 0.0
    @State private var showAttemptInSlot = false
    @State private var solutionVisible = false
    @State private var frames: [String: CGRect] = [:]
    @State private var flight: Flight?

    private var jobs: [Job] { ProblemTable.inputs(exercise.jobs, columns: columns, algorithm: algorithm) }
    private var optionalColumns: [InputColumn] { InputColumn.allCases.filter { $0.applies(to: algorithm) } }
    private var steps: [Segment] { simulation.segments }
    private var configuredPolicies: [QueuePolicy] {
        if algorithm.isFeedback { return feedbackPolicies }
        if algorithm.isStaticQueue { return staticPolicies }
        return algorithm.defaultQueuePolicies
    }
    private var nextStep: Segment? {
        if let selectedStep { return steps.first { $0.id == selectedStep } }
        return steps.first { answers[$0.id] == nil }
    }
    private var errors: [Segment] {
        steps.filter { step in
            guard let answer = checked[step.id] else { return false }
            return encode(step.process) != answer
        }
    }
    private var isSolved: Bool {
        deferFeedback ? checked.count == steps.count && errors.isEmpty : answers.count == steps.count
    }

    private var progress: PracticeProgress {
        let cutoff = nextStep?.start ?? simulation.end
        let stepID = nextStep?.id
        let placed = steps.prefix { $0.id != stepID }.compactMap { step in
            answers[step.id].map { (step, $0) }
        }
        if solutionVisible {
            return PracticeProgress.replay(jobs: jobs, algorithm: algorithm, placements: [], until: 0, prioritize: showsPriority, queuePolicies: simulation.queuePolicies)
        }
        return PracticeProgress.replay(jobs: jobs, algorithm: algorithm, placements: placed, until: cutoff, prioritize: showsPriority, queuePolicies: simulation.queuePolicies)
    }
    private var logo: NSImage? {
        guard let url = Bundle.main.url(forResource: "AppIcon", withExtension: "icns") else { return nil }
        return NSImage(contentsOf: url)
    }

    var body: some View {
        HStack(spacing: 0) {
            sidebar
            VStack(spacing: 0) {
                topBar
                ZStack {
                    lectureScroll { practice }
                        .screenVisible(page == .practice && lecture == .scheduling)
                    lectureScroll {
                        DeadlockPractice(questionsPresented: $deadlockQuestionsPresented, restore: restore, present: $present)
                    }.screenVisible(page == .practice && lecture == .deadlock)
                    lectureScroll {
                        IODevicesPractice(questionsPresented: $ioQuestionsPresented, restore: restore, present: $present)
                    }.screenVisible(page == .practice && lecture == .ioDevices)
                    if page != .practice {
                        lectureScroll {
                            Dashboard(log:log, history:page == .history, open:open, questions:{ item in
                                open(item)
                                showQuestions(item)
                            }, resume:resume, showAll:{ page = .history })
                        }.id(page == .history)
                    }
                }
                .background(paper)
                if page == .practice { bottomBar }
            }
        }
        .tint(page == .practice ? lecture.accent : blue)
        .foregroundStyle(ink)
        .overlay(alignment: .topLeading) {
            if let flight {
                processPill(flight.process)
                    .frame(width: flight.frame.width, height: flight.frame.height)
                    .background(tint(flight.process).opacity(0.12), in: RoundedRectangle(cornerRadius: 8))
                    .offset(x: flight.frame.minX, y: flight.frame.minY)
                    .allowsHitTesting(false)
                    .accessibilityHidden(true)
            }
        }
        .coordinateSpace(name: "practice")
        .onPreferenceChange(FrameKey.self) { frames = $0 }
        .sheet(isPresented: $editorPresented) {
            TableEditor(jobs: exercise.jobs, columns: columns, options: optionalColumns) { savedJobs, savedColumns in
                columns = savedColumns
                usesExample = false
                exercise = Exercise(title: "Custom problem", jobs: savedJobs)
                rebuildSchedule()
            }
        }
        .sheet(isPresented: $lectureQuestionsPresented) {
            LectureQuestionBrowser(onSelect: loadLectureQuestion)
        }
        .sheet(isPresented: $queueEditorPresented) {
            QueueEditor(algorithm: algorithm, policies: configuredPolicies) { policies in
                if algorithm.isFeedback { feedbackPolicies = policies }
                else { staticPolicies = policies }
                rebuildSchedule()
            }
        }
    }

    private func lectureScroll<Content: View>(@ViewBuilder content: () -> Content) -> some View {
        ScrollView {
            content()
                .frame(maxWidth: 1220)
                .padding(.horizontal, 30)
                .padding(.vertical, 20)
                .frame(maxWidth: .infinity)
        }
    }

    private func open(_ item: Lecture) {
        lecture = item
        page = .practice
    }

    private func showQuestions(_ item: Lecture) {
        switch item {
        case .scheduling: lectureQuestionsPresented = true
        case .deadlock: deadlockQuestionsPresented = true
        case .ioDevices: ioQuestionsPresented = true
        }
    }

    private func nav(_ name: String, _ icon: String, _ selected: Bool, _ action: @escaping () -> Void) -> some View {
        Button(action:action) {
            HStack(spacing:11) {
                Image(systemName:icon).frame(width:18)
                Text(name).font(.system(size:13,weight:selected ? .semibold : .medium))
                Spacer(minLength:0)
            }
            .padding(.horizontal,12).frame(height:41)
            .background(selected ? Color.white.opacity(0.15) : .clear,in:RoundedRectangle(cornerRadius:9))
            .foregroundStyle(.white.opacity(selected ? 1 : 0.76)).contentShape(Rectangle())
        }.buttonStyle(.plain).accessibilityAddTraits(selected ? .isSelected : [])
    }

    private var sidebar: some View {
        VStack(alignment:.leading,spacing:5) {
            HStack(spacing:10) {
                if let logo { Image(nsImage:logo).resizable().scaledToFit().frame(width:43,height:43) }
                Text("KernelLab").font(.system(size:19,weight:.bold)).foregroundStyle(.white)
            }.padding(.leading,6).padding(.bottom,28)
            nav("Home","house",page == .home) { page = .home }
            nav("Practice history","clock.arrow.circlepath",page == .history) { page = .history }
            Text("MODULES").font(.system(size:10,weight:.bold)).tracking(1.6)
                .foregroundStyle(.white.opacity(0.52)).padding(.leading,12).padding(.top,26).padding(.bottom,6)
            ForEach(Lecture.allCases) { item in
                nav(item.name,item.icon,page == .practice && item == lecture) { open(item) }
            }
            Spacer()
            Divider().overlay(.white.opacity(0.12))
            nav("How to use","video",false,openHowToUse)
                .help("Watch the step-by-step video guide on YouTube")
            nav("About","info.circle",false,showAbout)
        }
        .disabled(flight != nil)
        .padding(.horizontal,15).padding(.top,24).padding(.bottom,13)
        .frame(width:208).frame(maxHeight:.infinity)
        .background(LinearGradient(colors:[Color(red:0.085,green:0.15,blue:0.29),ink],startPoint:.top,endPoint:.bottom))
    }

    private var topBar: some View {
        HStack(spacing:10) {
            Button { page = .home } label: { Label("Home",systemImage:"house") }
                .buttonStyle(.plain).foregroundStyle(muted).disabled(flight != nil)
            if page != .home {
                Image(systemName:"chevron.right").font(.system(size:9,weight:.bold)).foregroundStyle(muted)
                Text(page == .practice ? lecture.name : "Practice history").fontWeight(.semibold)
            }
            Spacer()
            if page == .practice {
                Button { showQuestions(lecture) } label: {
                    Label("Lecture questions",systemImage:"rectangle.on.rectangle.angled")
                }.buttonStyle(PrimaryButton()).disabled(flight != nil)
            } else if page == .home {
                Text(Date.now.formatted(.dateTime.weekday(.wide).month(.wide).day())).foregroundStyle(muted)
            }
        }.font(.system(size:13)).padding(.horizontal,28).frame(height:54).background(.white)
            .overlay(alignment:.bottom) { Divider() }
    }

    private var bottomBar: some View {
        HStack {
            if log.saveFailed {
                Label("History unavailable on this Mac",systemImage:"exclamationmark.triangle").foregroundStyle(red)
            } else {
                Label(lecture.name, systemImage: lecture.icon)
                    .foregroundStyle(muted)
            }
            Spacer()
            Button {
                if lecture == .scheduling { Presentation.show(.cpu(snapshot)) }
                else { present = lecture }
            } label: {
                Label("Presentation mode",systemImage:"play.rectangle.on.rectangle")
                    .font(.system(size:12,weight:.semibold)).padding(.horizontal,8).frame(height:30).contentShape(Rectangle())
            }
            .buttonStyle(.plain).foregroundStyle(lecture.accent).disabled(flight != nil)
            .help("Present the current \(lecture.name) problem in full screen")
        }.font(.system(size:12)).padding(.horizontal,20).frame(height:36).background(.white)
            .overlay(alignment:.top) { Divider() }
    }

    private var snapshot: CPUAttempt {
        CPUAttempt(algorithm:algorithm,exercise:exercise,columns:columns,policies:configuredPolicies,
                   example:usesExample,answers:answers,checked:checked,edits:history,deferred:deferFeedback)
    }

    private func record(_ mistake: String? = nil) {
        log.save(attemptID,.cpu(snapshot),solved:isSolved,progress:"\(answers.count) / \(steps.count) blocks",mistake:mistake,assisted:solutionVisible)
    }

    private func resume(_ item: PracticeRecord, _ retry: Bool) {
        open(item.attempt.lecture)
        guard case .cpu(let a) = item.attempt else {
            restore = RestoreRequest(record:item,retry:retry)
            return
        }
        algorithm = a.algorithm
        exercise = a.exercise
        usesExample = a.example
        columns = a.columns
        if algorithm.isFeedback { feedbackPolicies = a.policies }
        if algorithm.isStaticQueue { staticPolicies = a.policies }
        deferFeedback = a.deferred
        rebuildSchedule()
        if !retry {
            attemptID = item.id
            answers = a.answers
            checked = a.checked
            history = a.edits
            selectedStep = errors.first?.id
        }
    }

    private var practice: some View {
        let progress = progress
        return VStack(alignment: .leading, spacing: 16) {
            heading
            let bursts = progress.bursts.compactMap(\.last)
            Metrics(lecture:.scheduling,items:[
                ("clock","Current time","\(solutionVisible ? simulation.end : nextStep?.start ?? simulation.end) ms"),
                ("checkmark.circle","Finished","\(solutionVisible ? jobs.count : bursts.filter { $0 <= 0 }.count) / \(jobs.count)"),
                ("hourglass","Burst remaining","\(solutionVisible ? 0 : bursts.map { max(0,$0) }.reduce(0,+)) ms")])
            VStack(alignment: .leading, spacing: 13) {
                tableControls
                if algorithm.hasConfigurableQueues {
                    Divider()
                    queueControls
                }
                Divider()
                processTable(progress)
            }
            .panel()
            timeline(progress)
            if solutionVisible || isSolved { results }
        }
    }

    private var heading: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(alignment: .center, spacing: 14) {
                VStack(alignment: .leading, spacing: 5) {
                    Text(algorithm.title).font(.system(size: 29, weight: .bold)).tracking(-1.1)
                    Text(exercise.title).font(.system(size: 14)).foregroundStyle(muted)
                }
                Spacer(minLength: 8)
                Menu {
                    ForEach(Algorithm.allCases) { mode in
                        Button {
                            algorithm = mode
                            if usesExample {
                                loadExample()
                            } else {
                                rebuildSchedule()
                            }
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
                .help("Choose a scheduling algorithm")
                .fixedSize()
                .disabled(flight != nil)
            }
            Text((showsPriority ? "Within each ready queue, lower priority numbers go first. Use the scheduling rule for equal priorities. " : "") + algorithm.rule)
                .font(.system(size: 13))
                .foregroundStyle(muted)
                .fixedSize(horizontal: false, vertical: true)
        }
    }

    private var tableControls: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 10) {
                Text("Problem table").font(.system(size: 17, weight: .bold))
                Spacer(minLength: 8)
                Stepper(value: $randomCount, in: 1...ProblemTable.processLimit) {
                    Text("\(randomCount) processes").mono(11)
                }
                .fixedSize()
                .help("Number of rows to generate")
                Button {
                    usesExample = false
                    exercise = Exercise(title: "Random problem", jobs: ProblemTable.random(count: randomCount))
                    rebuildSchedule()
                } label: {
                    Label("Random table", systemImage: "shuffle")
                }
                .buttonStyle(PrimaryButton())
                Button {
                    editorPresented = true
                } label: {
                    Label("Edit table", systemImage: "pencil")
                }
                .buttonStyle(OutlineButton())
            }
            HStack(spacing: 12) {
                Text("OPTIONAL COLUMNS").captionLabel()
                ForEach(optionalColumns) { column in
                    Toggle(column.rawValue, isOn: Binding {
                        columns.contains(column)
                    } set: { enabled in
                        if enabled { columns.insert(column) } else { columns.remove(column) }
                        rebuildSchedule()
                    })
                    .toggleStyle(.checkbox)
                    .font(.system(size: 12))
                    .help(column.defaultDescription)
                }
                Spacer(minLength: 0)
            }
            let defaults = optionalColumns.filter { !columns.contains($0) }.map(\.defaultDescription)
            if !defaults.isEmpty {
                Text(defaults.joined(separator: " "))
                    .font(.system(size: 12))
                    .foregroundStyle(muted)
            }
        }
        .disabled(flight != nil)
    }

    private var queueControls: some View {
        HStack(spacing: 9) {
            Text("Queue policies").font(.system(size: 12, weight: .semibold))
            ForEach(configuredPolicies.indices, id: \.self) { queue in
                Text("Q\(queue) · \(configuredPolicies[queue].label)")
                    .mono(11)
                    .foregroundStyle(blue)
                    .padding(.horizontal, 8).padding(.vertical, 5)
                    .background(blue.opacity(0.08), in: RoundedRectangle(cornerRadius: 5))
            }
            Spacer(minLength: 0)
            Button {
                queueEditorPresented = true
            } label: {
                Label("Edit queues", systemImage: "slider.horizontal.3")
            }
            .buttonStyle(OutlineButton())
            .disabled(flight != nil)
        }
    }

    private func timeline(_ progress: PracticeProgress) -> some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack(alignment: .center) {
                VStack(alignment: .leading, spacing: 4) {
                    Text(solutionVisible ? "Final Gantt chart" : "Gantt chart").font(.system(size: 19, weight: .bold))
                    Text(solutionVisible ? "The completed schedule. Time labels are in ms." : "Time labels appear as you place each block. Long intervals are compressed.")
                        .font(.system(size: 12)).foregroundStyle(muted)
                }
                Spacer()
                if !solutionVisible {
                    Text("\(answers.count) / \(steps.count) filled")
                        .mono()
                        .foregroundStyle(blue)
                        .padding(.horizontal, 10).padding(.vertical, 6)
                        .background(blue.opacity(0.08), in: Capsule())
                }
                Button {
                    solutionVisible.toggle()
                    if solutionVisible { record() }
                } label: {
                    Label(solutionVisible ? "Back to practice" : "Show final answer",
                          systemImage: solutionVisible ? "arrow.uturn.backward" : "eye")
                }
                .buttonStyle(OutlineButton())
                .disabled(flight != nil)
            }

            ScrollViewReader { scroll in
                ScrollView(.horizontal) {
                    VStack(alignment: .leading, spacing: 10) {
                        ForEach(0..<algorithm.laneCount, id: \.self) { lane in
                            let laneSteps = steps.filter { $0.lane == lane }
                            HStack(alignment: .top, spacing: 9) {
                                Text(algorithm.laneCount == 1 ? "CPU" : "CPU \(lane)\nQ\(lane)")
                                    .mono(10)
                                    .foregroundStyle(muted)
                                    .frame(width: 37, height: 48, alignment: .leading)
                                HStack(alignment: .top, spacing: 0) {
                                    LazyHStack(spacing: 0) {
                                        ForEach(Array(laneSteps.enumerated()), id: \.element.id) { index, step in
                                            let revealStart = index == 0 || answers[laneSteps[index - 1].id] != nil
                                            slot(step, revealStart: revealStart)
                                                .id(step.id)
                                        }
                                    }
                                    let revealEnd = solutionVisible || laneSteps.last.map { answers[$0.id] != nil } == true
                                    timeLabel(simulation.end, visible: revealEnd)
                                        .padding(.top, 51)
                                }
                            }
                        }
                    }
                    .padding(.vertical, 3)
                }
                .onChange(of: nextStep?.id) { _, id in
                    guard let id else { return }
                    if reduceMotion { scroll.scrollTo(id, anchor: .center) }
                    else { withAnimation(.easeInOut(duration: 0.22)) { scroll.scrollTo(id, anchor: .center) } }
                }
                .onChange(of: tableRevision) { _, _ in
                    if let first = steps.first { scroll.scrollTo(first.id, anchor: .leading) }
                }
                .onChange(of: solutionVisible) { _, showing in
                    if showing, let first = steps.first {
                        scroll.scrollTo(first.id, anchor: .leading)
                    } else if let nextStep {
                        scroll.scrollTo(nextStep.id, anchor: .center)
                    }
                }
            }

            if !solutionVisible {
                Divider()
                processPicker(progress)
                if algorithm.usesQueueView, let step = nextStep {
                    queuePanel(deferFeedback ? progress.queues : step.snapshot.queues, progress: progress, step: step)
                }
                if rejected != nil || !checked.isEmpty || isSolved { feedbackBanner }
                if hintVisible, let step = nextStep {
                    Text((showsPriority ? "Compare priority numbers first within the queue. " : "") + algorithm.hint(for: step))
                        .font(.system(size: 12))
                        .foregroundStyle(muted)
                }

                ViewThatFits(in: .horizontal) {
                    HStack(spacing: 8) { timelineActions }
                    VStack(alignment: .leading, spacing: 8) { timelineActions }
                }
            }
        }
        .panel()
    }

    @ViewBuilder private var timelineActions: some View {
        Button { undo() } label: { Label("Undo", systemImage: "arrow.uturn.backward") }
            .buttonStyle(OutlineButton())
            .disabled(history.isEmpty || flight != nil)
        Button { clearAnswers() } label: { Label("Reset", systemImage: "arrow.counterclockwise") }
            .buttonStyle(OutlineButton())
            .disabled((answers.isEmpty && rejected == nil && !solutionVisible) || flight != nil)
        if !deferFeedback && nextStep != nil {
            Button {
                hintVisible.toggle()
            } label: {
                Label(hintVisible ? "Hide hint" : "Show hint", systemImage: "lightbulb")
            }
            .buttonStyle(OutlineButton())
        }
        Spacer(minLength: 4)
        if deferFeedback {
            Button { check() } label: { Label("Check answer", systemImage: "checkmark.circle") }
                .buttonStyle(PrimaryButton())
                .keyboardShortcut(.return, modifiers: [.command])
                .disabled(answers.count < steps.count || flight != nil)
        }
    }

    private func timeLabel(_ time: Int, visible: Bool) -> some View {
        Text("\(time)").mono(10).foregroundStyle(muted)
            .opacity(visible ? 1 : 0)
            .accessibilityHidden(!visible)
    }

    private func slot(_ step: Segment, revealStart: Bool) -> some View {
        let active = !solutionVisible && nextStep?.id == step.id
        let attempt = active && showAttemptInSlot ? rejected : nil
        let placed = answers[step.id]
        let value = solutionVisible ? encode(step.process) : (attempt ?? placed)
        let wrong = !solutionVisible && (attempt != nil || (checked[step.id].map { $0 != encode(step.process) } ?? false))
        let correct = solutionVisible || (!deferFeedback && placed != nil) || (checked[step.id].map { $0 == encode(step.process) } ?? false)
        let revealRange = solutionVisible || placed != nil
        let timeDescription = revealRange ? "\(step.start) to \(step.end) milliseconds" : "Unfilled slot"
        let width = timelineWidth(step)
        let fill = wrong ? red.opacity(0.13) : (value.map { tint($0).opacity(0.11) } ?? paper)
        let outline = wrong ? red : (active ? blue : (correct ? green.opacity(0.40) : lineColor))

        return VStack(alignment: .leading, spacing: 5) {
            Button {
                selectedStep = step.id
                hintVisible = false
            } label: {
                ZStack {
                    RoundedRectangle(cornerRadius: 7)
                        .fill(fill)
                    RoundedRectangle(cornerRadius: 7)
                        .strokeBorder(outline, style: StrokeStyle(lineWidth: wrong || active ? 1.6 : 1, dash: value == nil && !active ? [4, 3] : []))
                    if let value {
                        HStack(spacing: 3) {
                            Text(shortName(value, width: width)).font(.system(size: width < 32 ? 10 : 12, weight: .bold, design: .monospaced))
                            if wrong && width >= 52 { Image(systemName: "xmark.circle.fill").font(.system(size: 10)) }
                        }
                        .foregroundStyle(wrong ? red : tint(value))
                    } else if active {
                        Image(systemName: "plus").font(.system(size: 13, weight: .semibold)).foregroundStyle(blue)
                    }
                }
                .frame(height: 46)
                .contentShape(Rectangle())
                .reportFrame("slot-\(step.id)")
            }
            .buttonStyle(.plain)
            .disabled(solutionVisible || flight != nil || !deferFeedback || placed == nil)
            .modifier(Shake(animatableData: active && !reduceMotion ? shakePhase : 0))
            .help(revealRange ? "CPU \(step.lane) · \(step.start)–\(step.end) ms" : "CPU \(step.lane) · Unfilled slot")
            .accessibilityLabel("\(timeDescription), \(value.map(name) ?? "empty")\(wrong ? ", incorrect" : "")")
            timeLabel(step.start, visible: solutionVisible || revealStart)
        }
        .padding(.trailing, 3)
        .frame(width: width, alignment: .leading)
    }

    private var feedbackBanner: some View {
        let first = errors.first
        let tone = rejected != nil || first != nil ? red : (isSolved ? green : blue)
        let heading: String
        let detail: String
        if let rejected, let step = nextStep {
            heading = "\(name(rejected)) doesn’t run here"
            detail = "Try a different choice for the slot starting at \(step.start) ms."
        } else if let first {
            heading = "\(errors.count) \(errors.count == 1 ? "block needs" : "blocks need") another look"
            detail = "\(name(answers[first.id] ?? -1)) is out of place at \(first.start) ms\(algorithm.laneCount > 1 ? " on CPU \(first.lane)" : ""). Select a red block to revise it."
        } else {
            heading = isSolved ? "Schedule correct" : "Checked blocks are correct"
            detail = isSolved ? "Compare the process timings below." : "Choose another block to revise or check again."
        }
        return HStack(alignment: .top, spacing: 9) {
            Image(systemName: tone == red ? "exclamationmark.circle.fill" : "checkmark.circle.fill")
                .foregroundStyle(tone)
            VStack(alignment: .leading, spacing: 3) {
                Text(heading).font(.system(size: 13, weight: .bold)).foregroundStyle(tone)
                Text(detail).font(.system(size: 12)).foregroundStyle(ink)
            }
            Spacer(minLength: 0)
        }
        .padding(11)
        .background(tone.opacity(0.08), in: RoundedRectangle(cornerRadius: 8))
        .accessibilityElement(children: .combine)
    }

    private func processTable(_ progress: PracticeProgress) -> some View {
        VStack(alignment: .leading, spacing: 7) {
            HStack(spacing: 12) {
                Text("Process").frame(width: 86, alignment: .leading)
                if columns.contains(.arrival) { Text("Arrival Time").frame(width: 103, alignment: .leading) }
                if showsPriority { Text("Priority").frame(width: 72, alignment: .leading) }
                if showsQueue { Text("Queue").frame(width: 65, alignment: .leading) }
                Text("Burst Time (ms)").frame(maxWidth: .infinity, alignment: .leading)
            }
            .font(.system(size: 12, weight: .semibold))
            .padding(.horizontal, 9)
            .foregroundStyle(muted)
            ScrollView {
                VStack(spacing: 2) {
                    ForEach(Array(jobs.enumerated()), id: \.offset) { index, job in
                        HStack(spacing: 12) {
                            processPill(index).frame(width: 86, alignment: .leading)
                            if columns.contains(.arrival) { Text("\(job.arrival)").frame(width: 103, alignment: .leading) }
                            if showsPriority { Text("\(job.priority)").frame(width: 72, alignment: .leading) }
                            if showsQueue { Text("Q\(job.group)").frame(width: 65, alignment: .leading) }
                            burstValues(progress.bursts[index])
                        }
                        .mono()
                        .padding(.horizontal, 9)
                        .frame(height: 30)
                        .background(index.isMultiple(of: 2) ? paper : .clear, in: RoundedRectangle(cornerRadius: 6))
                    }
                }
            }
            .frame(height: min(158, CGFloat(jobs.count * 32)))
        }
    }

    private func burstValues(_ values: [Int]) -> some View {
        HStack(spacing: 10) {
            if values.count > 7 {
                Text("…").foregroundStyle(muted)
            }
            ForEach(Array(values.suffix(7)), id: \.self) { value in
                let latest = value == values.last
                Text("\(value)")
                    .font(.system(size: 13, weight: latest ? .bold : .regular, design: .monospaced))
                    .foregroundStyle(latest ? (value == 0 ? green : ink) : muted)
                    .padding(.horizontal, 3)
                    .overlay {
                        if !latest {
                            Path { path in
                                path.move(to: CGPoint(x: 0, y: 14))
                                path.addLine(to: CGPoint(x: 14, y: 2))
                            }
                            .stroke(red.opacity(0.77), lineWidth: 1.5)
                            .frame(width: 14, height: 16)
                            .accessibilityHidden(true)
                        }
                    }
                    .accessibilityLabel(latest ? "\(value) milliseconds remaining" : "\(value) milliseconds previously remaining")
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    private func processPicker(_ progress: PracticeProgress) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 10) {
                if let step = nextStep {
                    Text("Pick the next process").font(.system(size: 15, weight: .bold))
                    Text("\(step.start) ms\(algorithm.laneCount > 1 ? " · CPU \(step.lane)" : "")")
                        .mono(11).foregroundStyle(blue)
                } else {
                    Text(deferFeedback && !isSolved ? "All slots filled. Check your answer." : "All slots filled.")
                        .font(.system(size: 14, weight: .semibold))
                }
                Spacer()
                Toggle("Check only at the end", isOn: Binding(get: { deferFeedback }, set: { deferFeedback = $0; clearAnswers() }))
                    .toggleStyle(.checkbox)
                    .font(.system(size: 12))
                    .disabled(!answers.isEmpty || flight != nil)
                    .help("Choose before the first placement. Reset to change feedback mode.")
            }
            ScrollView(.horizontal) {
                HStack(spacing: 7) {
                    ForEach(jobs.indices, id: \.self) { process in
                        pickButton(process)
                            .disabled(!deferFeedback && progress.bursts[process].last == 0)
                    }
                    if steps.contains(where: { $0.process == nil }) { pickButton(-1) }
                }
                .padding(.vertical, 2)
            }
            .disabled(nextStep == nil || flight != nil)
        }
    }

    private func pickButton(_ process: Int) -> some View {
        let color = rejected == process ? red : tint(process)
        return Button { choose(process) } label: {
            Text(name(process)).mono(13).fontWeight(.bold)
                .frame(minWidth: 54, minHeight: 32)
                .padding(.horizontal, 5)
                .foregroundStyle(color)
                .background(color.opacity(0.09), in: RoundedRectangle(cornerRadius: 7))
                .overlay { RoundedRectangle(cornerRadius: 7).strokeBorder(color.opacity(0.45)) }
                .contentShape(Rectangle())
                .reportFrame("process-\(process)")
        }
        .buttonStyle(PickerButton())
        .modifier(Shake(animatableData: rejected == process && !reduceMotion ? shakePhase : 0))
        .accessibilityHint("Place \(name(process)) in the current slot")
    }

    private func queuePanel(_ queues: [[Int]], progress: PracticeProgress, step: Segment) -> some View {
        VStack(alignment: .leading, spacing: 7) {
            HStack(spacing: 10) {
                Text(simulation.queueNames.count == 1 ? "Ready queue" : "Ready queues")
                    .font(.system(size: 14, weight: .bold))
                if algorithm == .timeShare {
                    Text(step.start % 10 < 8 ? "Q0 time window" : "Q1 time window")
                        .font(.system(size: 11)).foregroundStyle(muted)
                }
            }
            ForEach(simulation.queueNames.indices, id: \.self) { queue in
                let items = queues[queue].filter { flight?.process != $0 }
                HStack(spacing: 9) {
                    if simulation.queueNames.count > 1 {
                        Text(simulation.queueNames[queue]).mono(10).foregroundStyle(muted)
                            .frame(width: 122, alignment: .leading)
                    }
                    ScrollView(.horizontal) {
                        HStack(spacing: 6) {
                            if items.isEmpty {
                                Text("Empty").font(.system(size: 12)).foregroundStyle(muted)
                                    .transition(.opacity)
                            }
                            ForEach(items, id: \.self) { process in
                                HStack(spacing: 5) {
                                    Text(name(process)).fontWeight(.bold).foregroundStyle(tint(process))
                                    Text("\(progress.bursts[process].last ?? jobs[process].burst) ms")
                                        .foregroundStyle(muted)
                                }
                                .mono(11)
                                .padding(.horizontal, 8)
                                .padding(.vertical, 5)
                                .background(tint(process).opacity(0.11), in: RoundedRectangle(cornerRadius: 5))
                                .transition(.asymmetric(insertion: .offset(x: 14).combined(with: .opacity),
                                                        removal: .offset(x: -14).combined(with: .opacity)))
                            }
                        }
                        .frame(minHeight: 23)
                        .animation(reduceMotion ? nil : .easeInOut(duration: 0.25), value: items)
                    }
                    .scrollIndicators(.hidden)
                }
                .padding(.horizontal, 8).padding(.vertical, 4)
                .background(paper, in: RoundedRectangle(cornerRadius: 7))
            }
        }
    }

    private var results: some View {
        let inputs = jobs
        let rows = inputs.enumerated().map { simulation.metrics(for: $0.offset, input: $0.element) }
        return VStack(alignment: .leading, spacing: 14) {
            VStack(alignment: .leading, spacing: 5) {
                Text("Worked timings").font(.system(size: 19, weight: .bold))
                Text("Completion time is the end of the process’s last block. All values are in milliseconds.")
                    .font(.system(size: 12)).foregroundStyle(muted)
            }
            VStack(alignment: .leading, spacing: 6) {
                Text("Turnaround time = Completion time − Arrival time")
                Text("Waiting time = Turnaround time − Total burst time")
            }
            .mono()
            .padding(11)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(paper, in: RoundedRectangle(cornerRadius: 8))
            Grid(alignment: .leading, horizontalSpacing: 22, verticalSpacing: 9) {
                GridRow {
                    Text("Process"); Text("Turnaround calculation"); Text("Waiting calculation"); Text("Response")
                }
                .captionLabel()
                ForEach(rows.indices, id: \.self) { index in
                    let input = inputs[index]
                    let metric = rows[index]
                    let completion = metric.turnaround + input.arrival
                    GridRow {
                        Text(name(index)).foregroundStyle(tint(index))
                        Text("\(completion) − \(input.arrival) = \(metric.turnaround) ms")
                        Text("\(metric.turnaround) − \(input.burst) = \(metric.waiting) ms")
                        Text("\(metric.response) ms")
                    }
                    .mono()
                }
            }
            Divider()
            averageCalculation("Average waiting time", metricName: "waiting times", values: rows.map(\.waiting))
            averageCalculation("Average turnaround time", metricName: "turnaround times", values: rows.map(\.turnaround))
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .panel()
    }

    private func averageCalculation(_ title: String, metricName: String, values: [Int]) -> some View {
        let total = values.reduce(0, +)
        let terms = values.map(String.init).joined(separator: " + ")
        let average = Double(total) / Double(values.count)
        let formatted = average.formatted(.number.precision(.fractionLength(0...2)))
        let relation = total * 100 % values.count == 0 ? "=" : "≈"
        return VStack(alignment: .leading, spacing: 4) {
            Text(title).font(.system(size: 13, weight: .bold))
            Text("Sum of \(metricName) ÷ Number of processes")
                .font(.system(size: 12)).foregroundStyle(muted)
            Text("(\(terms)) ÷ \(values.count) = \(total) ÷ \(values.count) \(relation) \(formatted) ms")
                .mono()
                .fixedSize(horizontal: false, vertical: true)
        }
    }

    private var showsPriority: Bool { columns.contains(.priority) }
    private var showsQueue: Bool { algorithm.isStaticQueue && columns.contains(.queue) }

    private func timelineWidth(_ step: Segment) -> CGFloat {
        (simulation.timelinePositions[step.end] ?? 0) - (simulation.timelinePositions[step.start] ?? 0)
    }

    private func processPill(_ process: Int) -> some View {
        Text(name(process))
            .font(.system(size: 12, weight: .bold, design: .monospaced))
            .foregroundStyle(tint(process))
            .padding(.horizontal, 9)
            .padding(.vertical, 5)
            .background(tint(process).opacity(0.12), in: RoundedRectangle(cornerRadius: 5))
    }

    private func shortName(_ process: Int, width: CGFloat) -> String {
        process == -1 && width < 49 ? "–" : name(process)
    }

    private func name(_ process: Int) -> String { process == -1 ? "Idle" : "P\(process + 1)" }
    private func encode(_ process: Int?) -> Int { process ?? -1 }
    private func tint(_ process: Int) -> Color { process < 0 ? muted : processColors[process % processColors.count] }

    private func choose(_ process: Int) {
        guard let step = nextStep, flight == nil else { return }
        if !deferFeedback && process != encode(step.process) {
            reject(process)
            return
        }
        rejected = nil
        showAttemptInSlot = false
        guard !reduceMotion,
              let source = frames["process-\(process)"],
              let target = frames["slot-\(step.id)"], target.width > 0 else {
            place(process, in: step.id)
            return
        }
        let animation = Flight(step: step.id, process: process, frame: source)
        flight = animation
        Task { @MainActor in
            // Let the source render once before moving the chip into the slot.
            try? await Task.sleep(for: .milliseconds(20))
            guard flight?.id == animation.id else { return }
            withAnimation(.smooth(duration: 0.38)) {
                flight?.frame = target
            } completion: {
                guard flight?.id == animation.id else { return }
                flight = nil
                place(process, in: animation.step)
            }
        }
    }

    private func reject(_ process: Int) {
        record("At \(nextStep?.start ?? 0) ms, \(name(process)) was incorrect.")
        rejected = process
        showAttemptInSlot = true
        guard !reduceMotion else {
            showAttemptInSlot = false
            return
        }
        let phase = shakePhase + 1
        withAnimation(.linear(duration: 0.36)) {
            shakePhase = phase
        } completion: {
            if shakePhase == phase && rejected == process { showAttemptInSlot = false }
        }
    }

    private func place(_ process: Int, in step: String) {
        defer { record() }
        history.append(.init(step: step, previous: answers[step]))
        answers[step] = process
        checked.removeValue(forKey: step)
        selectedStep = nil
        hintVisible = false
    }

    private func undo() {
        guard let change = history.popLast() else { return }
        defer { record() }
        answers[change.step] = change.previous
        checked.removeValue(forKey: change.step)
        selectedStep = deferFeedback ? change.step : nil
        rejected = nil
        showAttemptInSlot = false
        hintVisible = false
    }

    private func check() {
        checked = answers
        record(errors.isEmpty ? nil : "Incorrect blocks at " + errors.map { "\($0.start) ms" }.joined(separator:", "))
        selectedStep = errors.first?.id ?? steps.first { answers[$0.id] == nil }?.id
        hintVisible = false
    }

    private func clearAnswers() {
        attemptID = UUID()
        answers = [:]
        checked = [:]
        history = []
        selectedStep = nil
        flight = nil
        rejected = nil
        showAttemptInSlot = false
        hintVisible = false
        solutionVisible = false
    }

    private func loadLectureQuestion(_ question: LectureQuestion) {
        usesExample = false
        algorithm = question.algorithm
        columns = question.columns
        exercise = Exercise(title: "\(question.title) · Slide \(question.slide)", jobs: question.jobs)
        if algorithm.isFeedback { feedbackPolicies = algorithm.defaultQueuePolicies }
        rebuildSchedule()
    }

    private func loadExample() {
        usesExample = true
        exercise = Exercise.example(for: algorithm)
        if exercise.jobs.contains(where: { $0.arrival != 0 }) { columns.insert(.arrival) }
        else { columns.remove(.arrival) }
        if algorithm.isStaticQueue { columns.insert(.queue) }
        rebuildSchedule()
    }

    private func rebuildSchedule() {
        clearAnswers()
        simulation = Simulation.run(algorithm, jobs: jobs, prioritize: showsPriority, queuePolicies: configuredPolicies)
        tableRevision += 1
    }
}

private struct PickerButton: ButtonStyle {
    @Environment(\.isEnabled) private var enabled
    func makeBody(configuration: Configuration) -> some View {
        configuration.label.opacity(enabled ? (configuration.isPressed ? 0.66 : 1) : 0.34)
    }
}

struct OutlineButton: ButtonStyle {
    @Environment(\.isEnabled) private var enabled
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.system(size: 12, weight: .semibold))
            .padding(.horizontal, 11)
            .frame(height: 32)
            .foregroundStyle(enabled ? ink : muted.opacity(0.65))
            .background(configuration.isPressed ? paper : .white, in: RoundedRectangle(cornerRadius: 7))
            .overlay { RoundedRectangle(cornerRadius: 7).strokeBorder(lineColor) }
            .contentShape(Rectangle())
    }
}

struct PrimaryButton: ButtonStyle {
    @Environment(\.isEnabled) private var enabled
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.system(size: 12, weight: .semibold))
            .padding(.horizontal, 14)
            .frame(height: 34)
            .foregroundStyle(.white)
            .background(Color.accentColor.opacity(enabled ? (configuration.isPressed ? 0.8 : 1) : 0.45), in: RoundedRectangle(cornerRadius: 7))
            .contentShape(Rectangle())
    }
}

private struct TableEditor: View {
    @Environment(\.dismiss) private var dismiss
    @State private var rows: [ProblemRow]
    @State private var columns: Set<InputColumn>
    @FocusState private var focus: UUID?
    let options: [InputColumn]
    let onSave: ([Job], Set<InputColumn>) -> Void

    init(jobs: [Job], columns: Set<InputColumn>, options: [InputColumn],
         onSave: @escaping ([Job], Set<InputColumn>) -> Void) {
        _rows = State(initialValue: jobs.map(ProblemRow.init))
        _columns = State(initialValue: columns)
        self.options = options
        self.onSave = onSave
    }

    private var activeColumns: Set<InputColumn> { columns.intersection(options) }
    private var jobs: [Job] { rows.compactMap { $0.job(columns: activeColumns) } }
    private var timeRange: String {
        var ranges = ["Burst 1–999 ms."]
        if activeColumns.contains(.arrival) { ranges.append("Arrival 0–999 ms.") }
        if activeColumns.contains(.priority) { ranges.append("Priority 1–99.") }
        return ranges.joined(separator: " ")
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 15) {
            VStack(alignment: .leading, spacing: 5) {
                Text("Edit process table").font(.system(size: 23, weight: .bold))
                Text("Enter your question’s values. Use this table to build a new Gantt chart.")
                    .font(.system(size: 13)).foregroundStyle(muted)
            }
            HStack(spacing: 15) {
                Text("OPTIONAL COLUMNS").captionLabel()
                ForEach(options) { column in
                    Toggle(column.rawValue, isOn: Binding {
                        columns.contains(column)
                    } set: { enabled in
                        if enabled { columns.insert(column) } else { columns.remove(column) }
                    })
                    .toggleStyle(.checkbox)
                    .help(column.defaultDescription)
                }
            }
            let defaults = options.filter { !columns.contains($0) }.map(\.defaultDescription)
            if !defaults.isEmpty {
                Text(defaults.joined(separator: " ")).font(.system(size: 12)).foregroundStyle(muted)
            }
            HStack(spacing: 12) {
                Text("PROCESS").frame(width: 63, alignment: .leading)
                if activeColumns.contains(.arrival) { Text("ARRIVAL (MS)").frame(maxWidth: .infinity, alignment: .leading) }
                Text("BURST (MS)").frame(maxWidth: .infinity, alignment: .leading)
                if activeColumns.contains(.priority) { Text("PRIORITY").frame(maxWidth: .infinity, alignment: .leading) }
                if activeColumns.contains(.queue) { Text("QUEUE").frame(maxWidth: .infinity, alignment: .leading) }
                Color.clear.frame(width: 28, height: 1)
            }
            .captionLabel()
            ScrollViewReader { scroll in
                ScrollView {
                    VStack(spacing: 8) {
                        ForEach(Array(rows.enumerated()), id: \.element.id) { index, row in
                            editorRow(index, row: $rows[index])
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
                let row = ProblemRow()
                rows.append(row)
                focus = row.id
            } label: {
                Label("Add process", systemImage: "plus")
            }
            .buttonStyle(OutlineButton())
            .disabled(rows.count == ProblemTable.processLimit)

            Text(jobs.count == rows.count ? timeRange : "Check the highlighted rows. " + timeRange)
                .font(.system(size: 12))
                .foregroundStyle(jobs.count == rows.count ? muted : red)
            Divider()
            HStack {
                Text("\(rows.count) of \(ProblemTable.processLimit) processes")
                    .font(.system(size: 12)).foregroundStyle(muted)
                Spacer()
                Button("Cancel") { dismiss() }
                    .buttonStyle(OutlineButton())
                    .keyboardShortcut(.cancelAction)
                Button("Use this table") {
                    onSave(jobs, columns)
                    dismiss()
                }
                .buttonStyle(PrimaryButton())
                .keyboardShortcut(.defaultAction)
                .disabled(jobs.count != rows.count || rows.isEmpty)
            }
        }
        .padding(25)
        .frame(width: 600)
        .background(.white)
    }

    private func editorRow(_ index: Int, row: Binding<ProblemRow>) -> some View {
        let label = "P\(index + 1)"
        let invalid = row.wrappedValue.job(columns: activeColumns) == nil
        return HStack(spacing: 12) {
            Text(label).mono().frame(width: 63, alignment: .leading)
            if activeColumns.contains(.arrival) {
                numberField(row.arrival, label: "\(label) arrival time")
            }
            numberField(row.burst, label: "\(label) burst time")
                .focused($focus, equals: row.wrappedValue.id)
            if activeColumns.contains(.priority) {
                numberField(row.priority, label: "\(label) priority")
            }
            if activeColumns.contains(.queue) {
                Picker("\(label) queue", selection: row.group) {
                    Text("Q0 · Foreground").tag(0)
                    Text("Q1 · Background").tag(1)
                }
                .labelsHidden()
                .frame(maxWidth: .infinity)
            }
            Button {
                let id = row.wrappedValue.id
                rows.removeAll { $0.id == id }
            } label: {
                Image(systemName: "minus.circle").frame(width: 28)
            }
            .buttonStyle(.plain)
            .foregroundStyle(muted)
            .disabled(rows.count == 1)
            .accessibilityLabel("Remove \(label)")
        }
        .padding(.vertical, 2)
        .background(invalid ? red.opacity(0.08) : .clear, in: RoundedRectangle(cornerRadius: 5))
    }

    private func numberField(_ value: Binding<String>, label: String) -> some View {
        TextField(label, text: value, prompt: Text("0"))
            .labelsHidden()
            .textFieldStyle(.roundedBorder)
            .mono()
            .frame(maxWidth: .infinity)
            .accessibilityLabel(label)
    }
}

private struct QueueEditor: View {
    private struct Row {
        var roundRobin: Bool
        var quantum: String

        init(_ policy: QueuePolicy) {
            roundRobin = policy.quantum != nil
            quantum = String(policy.quantum ?? 4)
        }

        var policy: QueuePolicy? {
            if !roundRobin { return .fcfs }
            guard let value = Int(quantum.trimmingCharacters(in: .whitespacesAndNewlines)), (1...999).contains(value) else {
                return nil
            }
            return .roundRobin(value)
        }
    }

    @Environment(\.dismiss) private var dismiss
    @State private var rows: [Row]
    let algorithm: Algorithm
    let onSave: ([QueuePolicy]) -> Void

    init(algorithm: Algorithm, policies: [QueuePolicy], onSave: @escaping ([QueuePolicy]) -> Void) {
        _rows = State(initialValue: policies.map(Row.init))
        self.algorithm = algorithm
        self.onSave = onSave
    }

    var body: some View {
        let policies = rows.compactMap(\.policy)
        VStack(alignment: .leading, spacing: 14) {
            Text("Edit queue policies").font(.system(size: 23, weight: .bold))
            Text("Choose a scheduling policy for each queue.")
                .font(.system(size: 13)).foregroundStyle(muted)
            ForEach(rows.indices, id: \.self) { queue in
                HStack(spacing: 12) {
                    Text("Q\(queue)").mono(13).frame(width: 32, alignment: .leading)
                    Picker("Q\(queue) policy", selection: $rows[queue].roundRobin) {
                        Text("Round Robin").tag(true)
                        Text("FCFS").tag(false)
                    }
                    .labelsHidden()
                    .frame(width: 145)
                    if rows[queue].roundRobin {
                        Text("Quantum").font(.system(size: 12))
                        TextField("Q\(queue) quantum", text: $rows[queue].quantum)
                            .labelsHidden()
                            .textFieldStyle(.roundedBorder)
                            .mono()
                            .frame(width: 64)
                        Text("ms").foregroundStyle(muted)
                    }
                    Spacer(minLength: 0)
                }
                .padding(8)
                .background(rows[queue].policy == nil ? red.opacity(0.09) : paper, in: RoundedRectangle(cornerRadius: 7))
            }
            Text(policies.count == rows.count
                 ? "Round Robin quantum is a whole number from 1 to 999 ms."
                 : "Enter a quantum from 1 to 999 ms for the highlighted queues.")
                .font(.system(size: 12))
                .foregroundStyle(policies.count == rows.count ? muted : red)
            if algorithm.isFeedback {
                Text("When a quantum expires, an unfinished process moves down one queue. At the lowest queue, it goes to the back of that queue.")
                    .font(.system(size: 12)).foregroundStyle(muted)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Divider()
            HStack {
                Spacer()
                Button("Cancel") { dismiss() }
                    .buttonStyle(OutlineButton())
                    .keyboardShortcut(.cancelAction)
                Button("Apply and restart") {
                    onSave(policies)
                    dismiss()
                }
                .buttonStyle(PrimaryButton())
                .keyboardShortcut(.defaultAction)
                .disabled(policies.count != rows.count)
            }
        }
        .padding(25)
        .frame(width: 510)
        .background(.white)
    }
}

private struct LectureQuestionBrowser: View {
    @Environment(\.dismiss) private var dismiss
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @State private var page = 0
    @State private var movingForward = true
    let onSelect: (LectureQuestion) -> Void

    private let questions = LectureQuestion.scheduling.sorted { $0.slide < $1.slide }
    private let pageSize = 3
    private var pageCount: Int { (questions.count + pageSize - 1) / pageSize }

    var body: some View {
        VStack(alignment: .leading, spacing: 17) {
            VStack(alignment: .leading, spacing: 5) {
                Text("Lecture questions").font(.system(size: 24, weight: .bold))
                Text("CPU Scheduling · Choose a question to open it in practice.")
                    .font(.system(size: 13)).foregroundStyle(muted)
            }

            ZStack {
                HStack(alignment: .top, spacing: 12) {
                    ForEach(questions.dropFirst(page * pageSize).prefix(pageSize)) { question in
                        questionCard(question)
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .id(page)
                .transition(.asymmetric(
                    insertion: .offset(x: movingForward ? 32 : -32).combined(with: .opacity),
                    removal: .offset(x: movingForward ? -32 : 32).combined(with: .opacity)
                ))
            }
            .frame(height: 305)
            .clipped()

            Divider()
            HStack(spacing: 8) {
                Button("Done") { dismiss() }
                    .buttonStyle(OutlineButton())
                    .keyboardShortcut(.cancelAction)
                Spacer()
                Text("Page \(page + 1) of \(pageCount)").mono(11).foregroundStyle(muted)
                    .padding(.trailing, 5)
                Button {
                    navigate(to: page - 1)
                } label: {
                    Label("Previous", systemImage: "chevron.left")
                }
                .buttonStyle(OutlineButton())
                .disabled(page == 0)
                Button {
                    navigate(to: page + 1)
                } label: {
                    Label("Next", systemImage: "chevron.right")
                }
                .buttonStyle(OutlineButton())
                .disabled(page == pageCount - 1)
            }
        }
        .padding(24)
        .frame(width: 780)
        .background(paper)
        .foregroundStyle(ink)
    }

    private func questionCard(_ question: LectureQuestion) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("Slide \(question.slide)")
                .mono(10).fontWeight(.semibold).foregroundStyle(blue)
                .padding(.horizontal, 7).padding(.vertical, 4)
                .background(blue.opacity(0.08), in: Capsule())
            Text(question.title)
                .font(.system(size: 16, weight: .bold))
                .frame(height: 39, alignment: .topLeading)
            Text(question.prompt)
                .font(.system(size: 12))
                .foregroundStyle(muted)
                .frame(height: 48, alignment: .topLeading)
            Grid(alignment: .leading, horizontalSpacing: 12, verticalSpacing: 3) {
                GridRow {
                    Text("Process")
                    if question.columns.contains(.arrival) { Text("Arrival") }
                    Text("Burst")
                    if question.columns.contains(.priority) { Text("Priority") }
                }
                .fontWeight(.semibold).foregroundStyle(muted)
                ForEach(Array(question.jobs.enumerated()), id: \.offset) { index, job in
                    GridRow {
                        Text("P\(index + 1)").fontWeight(.semibold)
                        if question.columns.contains(.arrival) { Text("\(job.arrival)") }
                        Text("\(job.burst)")
                        if question.columns.contains(.priority) { Text("\(job.priority)") }
                    }
                }
            }
            .mono(10)
            Spacer(minLength: 0)
            Button {
                onSelect(question)
                dismiss()
            } label: {
                Text("Practice question")
                    .frame(maxWidth: .infinity)
            }
            .buttonStyle(PrimaryButton())
            .accessibilityLabel("Practice \(question.title), slide \(question.slide)")
        }
        .padding(13)
        .frame(width: 236, height: 299, alignment: .topLeading)
        .background(.white, in: RoundedRectangle(cornerRadius: 13))
        .overlay { RoundedRectangle(cornerRadius: 13).strokeBorder(lineColor) }
    }

    private func navigate(to page: Int) {
        movingForward = page > self.page
        withAnimation(reduceMotion ? nil : .easeInOut(duration: 0.24)) {
            self.page = page
        }
    }
}
