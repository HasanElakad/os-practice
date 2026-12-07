import AppKit

let source = URL(fileURLWithPath: CommandLine.arguments[1])
let output = URL(fileURLWithPath: CommandLine.arguments[2], isDirectory: true)
guard let crest = NSImage(contentsOf: source) else { throw CocoaError(.fileReadCorruptFile) }
try FileManager.default.createDirectory(at: output, withIntermediateDirectories: true)

let navy = NSColor(srgbRed: 0.07, green: 0.13, blue: 0.29, alpha: 1)

func render(size: Int) throws -> Data {
    let image = NSImage(size: NSSize(width: size, height: size), flipped: false) { bounds in
        let side = bounds.width
        let tile = bounds.insetBy(dx: side * 0.065, dy: side * 0.065)
        let outline = NSBezierPath(roundedRect: tile, xRadius: side * 0.20, yRadius: side * 0.20)
        NSColor.white.setFill()
        outline.fill()

        let crestSize = side * 0.75
        let crestRect = NSRect(x: (side - crestSize) / 2, y: (side - crestSize) / 2,
                               width: crestSize, height: crestSize)
        NSGraphicsContext.current?.imageInterpolation = .high
        crest.draw(in: crestRect, from: .zero, operation: .sourceOver, fraction: 1)

        let badge = NSRect(x: side * 0.23, y: side * 0.345, width: side * 0.54, height: side * 0.29)
        let badgeShape = NSBezierPath(roundedRect: badge, xRadius: side * 0.084, yRadius: side * 0.084)
        navy.setFill()
        badgeShape.fill()
        NSColor.white.setStroke()
        badgeShape.lineWidth = side * 0.013
        badgeShape.stroke()

        let letters = NSAttributedString(string: "OS", attributes: [
            .font: NSFont.systemFont(ofSize: side * 0.21, weight: .black),
            .foregroundColor: NSColor.white
        ])
        let textSize = letters.size()
        letters.draw(at: NSPoint(x: badge.midX - textSize.width / 2, y: badge.midY - textSize.height / 2))
        return true
    }

    guard let tiff = image.tiffRepresentation, let bitmap = NSBitmapImageRep(data: tiff),
          let png = bitmap.representation(using: .png, properties: [:]) else {
        throw CocoaError(.fileWriteUnknown)
    }
    return png
}

for pointSize in [16, 32, 128, 256, 512] {
    for scale in [1, 2] {
        let suffix = scale == 2 ? "@2x" : ""
        let file = output.appendingPathComponent("icon_\(pointSize)x\(pointSize)\(suffix).png")
        try render(size: pointSize * scale).write(to: file)
    }
}
