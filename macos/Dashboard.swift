import SwiftUI

extension Lecture {
    var accent: Color {
        switch self {
        case .scheduling: blue
        case .deadlock: Color(red: 0.45, green: 0.22, blue: 0.78)
        case .ioDevices: Color(red: 0.0, green: 0.47, blue: 0.43)
        }
    }
    var icon: String {
        switch self {
        case .scheduling: "chart.bar.xaxis"
        case .deadlock: "lock.shield"
        case .ioDevices: "externaldrive"
        }
    }
    var methods: Int {
        switch self {
        case .scheduling: Algorithm.allCases.count
        case .deadlock: DeadlockMode.allCases.count
        case .ioDevices: DiskAlgorithm.allCases.count
        }
    }
    var questions: Int {
        switch self {
        case .scheduling: LectureQuestion.scheduling.count
        case .deadlock: DeadlockProblem.lectureQuestions.count
        case .ioDevices: DiskLectureQuestion.all.count
        }
    }
    var detail: String {
        switch self {
        case .scheduling: "Build Gantt charts and manage ready queues."
        case .deadlock: "Trace resource graphs and find safe sequences."
        case .ioDevices: "Plot disk head paths and calculate movement."
        }
    }
}

struct Metrics: View {
    let lecture: Lecture
    let items: [(String, String, String)]
    var body: some View {
        HStack(spacing: 0) {
            ForEach(items.indices, id: \.self) { i in
                if i > 0 { Divider().frame(height: 30) }
                HStack(spacing: 10) {
                    Image(systemName: items[i].0).font(.system(size: 16, weight: .medium))
                        .foregroundStyle(lecture.accent).frame(width: 34, height: 34)
                        .background(lecture.accent.opacity(0.10), in: RoundedRectangle(cornerRadius: 10))
                    VStack(alignment: .leading, spacing: 3) {
                        Text(items[i].1).font(.system(size: 12, weight: .medium)).foregroundStyle(muted)
                        Text(items[i].2).font(.system(size: 16, weight: .semibold)).monospacedDigit()
                            .contentTransition(.numericText()).lineLimit(1).minimumScaleFactor(0.7)
                    }
                    Spacer(minLength: 0)
                }.padding(.horizontal, 16).frame(maxWidth: .infinity)
            }
        }
        .padding(.vertical, 12)
        .background(lecture.accent.opacity(0.055), in: RoundedRectangle(cornerRadius: 14))
        .overlay { RoundedRectangle(cornerRadius: 14).strokeBorder(lecture.accent.opacity(0.13)) }
    }
}

// Isometric processor and circuit traces, drawn at the window's actual resolution.
private struct ChipArt: View {
    var body: some View {
        Canvas { c, size in
            c.translateBy(x: size.width - 172, y: size.height / 2 + 12)
            func polygon(_ points: [CGPoint]) -> Path {
                Path { p in
                    p.addLines(points)
                    p.closeSubpath()
                }
            }
            for x in -25...12 {
                for y in -7...7 {
                    c.fill(
                        Path(ellipseIn: CGRect(x: CGFloat(x) * 15, y: CGFloat(y) * 15, width: 1.6, height: 1.6)),
                        with: .color(.white.opacity(0.16)))
                }
            }
            for s: CGFloat in [-1, 1] {
                for t: CGFloat in [-1, 1] {
                    for i in 0...6 {
                        let x = CGFloat(i) * 10 + 12
                        let y = 46 - x / 2
                        let reach = CGFloat([36, 67, 25, 50, 48, 74, 27][i])
                        let end = CGPoint(x: s * (x + reach + 44), y: t * (y + reach / 2))
                        var trace = Path()
                        trace.addLines([CGPoint(x: s * x, y: t * y), CGPoint(x: s * (x + reach), y: end.y), end])
                        c.stroke(trace, with: .color(.cyan.opacity(0.58)), lineWidth: 1.1)
                        c.fill(
                            Path(ellipseIn: CGRect(x: end.x - 2, y: end.y - 2, width: 4, height: 4)),
                            with: .color(.cyan))
                    }
                }
            }
            for i in 0...2 {
                let y = 17 - CGFloat(i) * 23
                func tile(_ r: CGFloat, _ offset: CGFloat) -> Path {
                    polygon([
                        CGPoint(x: -r, y: y + offset), CGPoint(x: 0, y: y - r / 2 + offset),
                        CGPoint(x: r, y: y + offset), CGPoint(x: 0, y: y + r / 2 + offset),
                    ])
                }
                for depth in (1...9).reversed() {
                    c.fill(tile(95, CGFloat(depth)), with: .color(Color(red: 0.10, green: 0.18, blue: 0.63)))
                }
                c.fill(
                    tile(95, 0),
                    with: .linearGradient(
                        Gradient(colors: [.cyan, blue, Color.indigo]), startPoint: CGPoint(x: -74, y: y - 42),
                        endPoint: CGPoint(x: 62, y: y + 46)))
                c.stroke(tile(95, 0), with: .color(.cyan), lineWidth: 1.6)
                c.stroke(tile(78, 0), with: .color(.white.opacity(0.5)), lineWidth: 1)
            }
            c.translateBy(x: 0, y: -29)
            c.scaleBy(x: 1, y: 0.57)
            c.rotate(by: .degrees(-45))
            c.draw(
                Text("OS").font(.system(size: 43, weight: .heavy, design: .rounded)).foregroundStyle(.white), at: .zero)
        }.allowsHitTesting(false).accessibilityHidden(true)
    }
}

private struct ModuleArt: View {
    let lecture: Lecture
    let active: Bool
    var body: some View {
        Canvas { c, size in
            let tone = lecture.accent
            for x in 0...Int(size.width / 14) {
                for y in 0...Int(size.height / 14) {
                    c.fill(
                        Path(ellipseIn: CGRect(x: CGFloat(x) * 14, y: CGFloat(y) * 14, width: 1.4, height: 1.4)),
                        with: .color(tone.opacity(0.17)))
                }
            }
            c.translateBy(x: size.width / 2, y: size.height / 2)
            func line(_ points: [CGPoint], width: CGFloat = 2, alpha: Double = 1) {
                var path = Path()
                path.addLines(points)
                c.stroke(
                    path, with: .color(tone.opacity(alpha)),
                    style: StrokeStyle(lineWidth: width, lineCap: .round, lineJoin: .round))
            }
            func circle(_ x: CGFloat, _ y: CGFloat, _ r: CGFloat) -> Path {
                Path(ellipseIn: CGRect(x: x - r, y: y - r, width: 2 * r, height: 2 * r))
            }
            switch lecture {
            case .scheduling:
                for i in 0..<7 {
                    let x = CGFloat(i) * 25 - 75
                    line([.init(x: x, y: -35), .init(x: x, y: 35)], width: 1, alpha: 0.19)
                }
                for (i, pair) in [(-75, 52), (-23, 46), (23, 52), (-23, 24), (51, 24)].enumerated() {
                    let y = [-28, -8, 12, 12, -28][i]
                    let rect = CGRect(x: pair.0, y: y, width: pair.1, height: 16)
                    c.fill(
                        Path(roundedRect: rect, cornerRadius: 4),
                        with: .color(tone.opacity([1, 0.68, 0.9, 0.32, 0.32][i])))
                }
            case .deadlock:
                let points = [CGPoint(x: -59, y: 0), .init(x: 0, y: -26), .init(x: 59, y: 0), .init(x: 0, y: 26)]
                for i in 0..<4 {
                    let p = points[i]
                    let q = points[(i + 1) % 4]
                    line([p, q], alpha: 0.8)
                    var arrow = c
                    arrow.translateBy(x: (p.x + q.x) / 2, y: (p.y + q.y) / 2)
                    arrow.rotate(by: .radians(atan2(q.y - p.y, q.x - p.x)))
                    var path = Path()
                    path.addLines([.init(x: -4, y: -4), .init(x: 2, y: 0), .init(x: -4, y: 4)])
                    arrow.stroke(path, with: .color(tone), lineWidth: 2)
                }
                for (i, p) in points.enumerated() {
                    let node =
                        i % 2 == 0
                        ? circle(p.x, p.y, 16)
                        : Path(roundedRect: CGRect(x: p.x - 13, y: p.y - 12, width: 26, height: 24), cornerRadius: 5)
                    c.fill(node, with: .color(i % 2 == 0 ? tone : .white))
                    c.stroke(node, with: .color(tone), lineWidth: 2)
                    c.fill(circle(p.x, p.y, 4), with: .color(i % 2 == 0 ? .white : tone))
                }
            case .ioDevices:
                for r: CGFloat in [38, 32, 26, 20, 14] {
                    c.stroke(circle(-18, 0, r), with: .color(tone.opacity(0.8)), lineWidth: 2)
                }
                c.fill(circle(-18, 0, 7), with: .color(tone))
                line([.init(x: 2, y: -9), .init(x: 39, y: -9), .init(x: 63, y: 16)], width: 10)
                c.fill(circle(63, 16, 11), with: .color(tone))
                c.fill(circle(63, 16, 5), with: .color(.white))
                c.fill(circle(2, -9, 4), with: .color(.white))
            }
        }
        .scaleEffect(active ? 1.09 : 1)
        .frame(height: 104)
        .background(lecture.accent.opacity(0.085))
    }
}

private struct ModuleCard: View {
    let lecture: Lecture
    let open: () -> Void
    @State private var hover = false
    @Environment(\.accessibilityReduceMotion) private var reduce
    var body: some View {
        Button(action: open) {
            VStack(alignment: .leading, spacing: 0) {
                ModuleArt(lecture: lecture, active: hover && !reduce)
                VStack(alignment: .leading, spacing: 9) {
                    HStack {
                        Text(lecture.name).font(.system(size: 18, weight: .bold))
                        Spacer()
                        Image(systemName: "arrow.right").foregroundStyle(lecture.accent)
                    }
                    Text(lecture.detail).font(.system(size: 13)).foregroundStyle(muted)
                        .lineLimit(2, reservesSpace: true).fixedSize(horizontal: false, vertical: true)
                    Text("\(lecture.methods) methods   ·   \(lecture.questions) questions")
                        .font(.system(size: 12, weight: .semibold)).foregroundStyle(lecture.accent)
                }.padding(16)
            }
            .background(.white).clipShape(RoundedRectangle(cornerRadius: 16))
            .overlay { RoundedRectangle(cornerRadius: 16).strokeBorder(hover ? lecture.accent : lineColor) }
            .shadow(color: ink.opacity(hover ? 0.10 : 0.035), radius: 7, y: 3)
            .offset(y: hover && !reduce ? -3 : 0)
        }
        .buttonStyle(.plain).onHover { hover = $0 }
        .animation(reduce ? nil : .easeOut(duration: 0.2), value: hover)
    }
}

struct Dashboard: View {
    @ObservedObject var log: PracticeLog
    let history: Bool
    let open: (Lecture) -> Void
    let questions: (Lecture) -> Void
    let resume: (PracticeRecord, Bool) -> Void
    let showAll: () -> Void
    @State private var filter: Lecture?
    @State private var expanded: UUID?
    @State private var deleting: PracticeRecord?
    private var rows: [PracticeRecord] {
        if !history { return Array(log.records.prefix(3)) }
        return log.records.filter { filter == nil || filter == $0.attempt.lecture }
    }
    var body: some View {
        VStack(alignment: .leading, spacing: 20) {
            if history {
                Text("Practice history").font(.system(size: 32, weight: .bold))
                Metrics(
                    lecture: .scheduling,
                    items: [
                        ("list.bullet", "Attempts", "\(rows.count)"),
                        ("checkmark.circle", "Completed", "\(rows.filter(\.solved).count)"),
                        ("clock", "In progress", "\(rows.filter { !$0.solved }.count)"),
                    ])
                Picker("Module", selection: $filter) {
                    Text("All modules").tag(nil as Lecture?)
                    ForEach(Lecture.allCases) { Text($0.name).tag(Optional($0)) }
                }.pickerStyle(.segmented).labelsHidden()
            } else {
                ZStack(alignment: .leading) {
                    LinearGradient(
                        colors: [Color(red: 0.08, green: 0.16, blue: 0.39), blue], startPoint: .leading,
                        endPoint: .trailing)
                    ChipArt()
                    VStack(alignment: .leading, spacing: 9) {
                        Text("OPERATING SYSTEMS").font(.system(size: 11, weight: .bold, design: .monospaced)).tracking(
                            2
                        ).foregroundStyle(.cyan)
                        Text("Practice dashboard").font(.system(size: 32, weight: .bold)).tracking(-0.8)
                        if let pending = log.records.first(where: { !$0.solved }) {
                            Button {
                                resume(pending, false)
                            } label: {
                                Label("Resume \(pending.attempt.method)", systemImage: "play.fill")
                                    .lineLimit(1).font(.system(size: 13, weight: .semibold))
                                    .padding(.horizontal, 14).padding(.vertical, 9).background(.white, in: Capsule())
                                    .foregroundStyle(blue)
                            }.buttonStyle(.plain).padding(.top, 4)
                        } else {
                            Text("Choose a module or try a question from the slides.").font(.system(size: 14))
                                .foregroundStyle(.white.opacity(0.84))
                        }
                    }.padding(.leading, 28).padding(.trailing, 300).foregroundStyle(.white)
                }.frame(height: 166).clipShape(RoundedRectangle(cornerRadius: 18))
                Text("Practice modules").font(.system(size: 21, weight: .bold))
                HStack(spacing: 16) {
                    ForEach(Lecture.allCases) { item in
                        ModuleCard(lecture: item) { open(item) }.frame(maxWidth: .infinity)
                    }
                }
            }
            if rows.isEmpty && !history {
                Text("Lecture questions").font(.system(size: 21, weight: .bold))
                VStack(spacing: 0) {
                    ForEach(Lecture.allCases) { item in
                        if item != .scheduling { Divider() }
                        Button {
                            questions(item)
                        } label: {
                            HStack(spacing: 12) {
                                badge(item)
                                Text(item.name).fontWeight(.semibold)
                                Spacer()
                                Text("\(item.questions) questions").foregroundStyle(muted)
                                Image(systemName: "chevron.right").foregroundStyle(muted)
                            }.padding(.vertical, 11).contentShape(Rectangle())
                        }.buttonStyle(.plain)
                    }
                }.padding(.horizontal, 16).background(.white, in: RoundedRectangle(cornerRadius: 14))
            } else if rows.isEmpty {
                ContentUnavailableView(
                    "No attempts yet", systemImage: "clock.arrow.circlepath",
                    description: Text("Start an exercise to save your progress here.")
                )
                .frame(maxWidth: .infinity, minHeight: 230)
            } else {
                HStack {
                    Text(history ? "Saved attempts" : "Recent practice").font(.system(size: 21, weight: .bold))
                    Spacer()
                    if history {
                        Text("Last 100 attempts on this Mac").foregroundStyle(muted)
                    } else {
                        Button("View history", action: showAll).buttonStyle(.plain).foregroundStyle(blue)
                    }
                }
                VStack(spacing: 0) {
                    ForEach(rows) { record in
                        if record.id != rows.first?.id { Divider() }
                        row(record)
                    }
                }.padding(.horizontal, 16).background(.white, in: RoundedRectangle(cornerRadius: 14))
            }
        }
        .alert(
            "Delete this attempt?", isPresented: Binding(get: { deleting != nil }, set: { if !$0 { deleting = nil } }),
            presenting: deleting
        ) { record in
            Button("Delete", role: .destructive) { log.remove(record.id) }
            Button("Cancel", role: .cancel) {}
        }
    }

    private func badge(_ item: Lecture) -> some View {
        Image(systemName: item.icon).font(.system(size: 15, weight: .medium))
            .foregroundStyle(item.accent).frame(width: 34, height: 34)
            .background(item.accent.opacity(0.09), in: RoundedRectangle(cornerRadius: 9))
    }

    private func row(_ record: PracticeRecord) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 12) {
                badge(record.attempt.lecture)
                VStack(alignment: .leading, spacing: 4) {
                    Text(record.attempt.method).fontWeight(.semibold)
                    Text(record.attempt.title).font(.system(size: 12)).foregroundStyle(muted).lineLimit(1)
                }
                Spacer()
                VStack(alignment: .trailing, spacing: 4) {
                    Text(record.solved ? (record.assisted ? "Guided" : "Completed") : record.progress)
                        .foregroundStyle(record.solved ? green : blue).fontWeight(.medium)
                    Text(record.date.formatted(date: .abbreviated, time: .shortened)).font(.system(size: 11))
                        .foregroundStyle(muted)
                }
                Button(record.solved ? "Retry" : "Resume") { resume(record, record.solved) }.buttonStyle(
                    OutlineButton())
                if history {
                    Button {
                        expanded = expanded == record.id ? nil : record.id
                    } label: {
                        Image(systemName: "info.circle")
                    }.buttonStyle(.plain).help("Attempt details")
                    Button {
                        deleting = record
                    } label: {
                        Image(systemName: "trash")
                    }.buttonStyle(.plain).help("Delete attempt")
                }
            }
            if history && expanded == record.id {
                HStack {
                    Text(
                        "\(record.progress)  ·  \(record.mistakes.count) mistakes"
                            + (record.assisted ? "  ·  Used assistance" : "")
                    ).foregroundStyle(muted)
                    Spacer()
                    Button("Review") { resume(record, false) }.buttonStyle(OutlineButton())
                    Button("Start over") { resume(record, true) }.buttonStyle(OutlineButton())
                }
                ForEach(Array(record.mistakes.enumerated()), id: \.offset) { _, text in Text(text).foregroundStyle(red)
                }
            }
        }.padding(.vertical, 12)
    }
}
