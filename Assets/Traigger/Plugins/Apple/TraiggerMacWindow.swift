#if os(macOS)
import AppKit
import QuartzCore

// Mac: ventana 100 % transparente sobre el escritorio, como en Vision Pro. Solo se ve a Traigger, siempre encima de
// las demás apps; los clics fuera de él pasan a lo que haya detrás. Con ⌥ (Opción) pulsada la ventana entera atiende
// al ratón y se puede arrastrar desde cualquier punto. Unity manda cada fotograma la zona de Traigger (0–1, y arriba).
final class TraiggerMacWindow: @unchecked Sendable {
    static let shared = TraiggerMacWindow()
    private var on = false
    private var area = CGRect(x: 0.3, y: 0.05, width: 0.4, height: 0.9)
    private var timer: Timer?
    private struct Saved { var mask: NSWindow.StyleMask; var opaque: Bool; var color: NSColor?; var level: NSWindow.Level; var shadow: Bool; var title: NSWindow.TitleVisibility; var clearBar: Bool; var movable: Bool; var behavior: NSWindow.CollectionBehavior }
    private var saved: Saved?
    private weak var window: NSWindow?

    private func unityWindow() -> NSWindow? {
        if let w = window { return w }
        let w = NSApp.windows.first { $0.isVisible && !($0 is NSPanel) && $0.contentView?.layer != nil } ?? NSApp.mainWindow
        window = w; return w
    }
    private func clearLayers(_ view: NSView, _ clear: Bool) {
        view.layer?.isOpaque = !clear
        if clear { view.layer?.backgroundColor = NSColor.clear.cgColor }
        for v in view.subviews { clearLayers(v, clear) }
    }
    func set(_ value: Bool) {
        DispatchQueue.main.async {
            guard value != self.on, let w = self.unityWindow() else { return }
            self.on = value
            if value {
                self.saved = Saved(mask: w.styleMask, opaque: w.isOpaque, color: w.backgroundColor, level: w.level, shadow: w.hasShadow,
                                   title: w.titleVisibility, clearBar: w.titlebarAppearsTransparent, movable: w.isMovableByWindowBackground, behavior: w.collectionBehavior)
                w.styleMask.insert(.fullSizeContentView)
                w.titlebarAppearsTransparent = true; w.titleVisibility = .hidden
                for b in [NSWindow.ButtonType.closeButton, .miniaturizeButton, .zoomButton] { w.standardWindowButton(b)?.isHidden = true }
                w.isOpaque = false; w.backgroundColor = .clear; w.hasShadow = false
                w.level = .floating; w.isMovableByWindowBackground = true
                w.collectionBehavior.insert([.canJoinAllSpaces, .fullScreenAuxiliary])
                if let v = w.contentView { self.clearLayers(v, true) }
                self.timer = Timer.scheduledTimer(withTimeInterval: 1.0 / 30, repeats: true) { _ in self.tick() }
            } else {
                self.timer?.invalidate(); self.timer = nil
                w.ignoresMouseEvents = false
                if let s = self.saved {
                    w.styleMask = s.mask; w.isOpaque = s.opaque; w.backgroundColor = s.color; w.level = s.level; w.hasShadow = s.shadow
                    w.titleVisibility = s.title; w.titlebarAppearsTransparent = s.clearBar; w.isMovableByWindowBackground = s.movable; w.collectionBehavior = s.behavior
                }
                for b in [NSWindow.ButtonType.closeButton, .miniaturizeButton, .zoomButton] { w.standardWindowButton(b)?.isHidden = false }
                if let v = w.contentView { self.clearLayers(v, false) }
            }
        }
    }
    func setArea(_ x: Float, _ y: Float, _ width: Float, _ height: Float) {
        guard width > 0.01, height > 0.01 else { return }
        let r = CGRect(x: CGFloat(x), y: CGFloat(y), width: CGFloat(width), height: CGFloat(height))
        DispatchQueue.main.async { self.area = r }
    }
    private func tick() {
        guard on, let w = window else { return }
        if NSEvent.modifierFlags.contains(.option) { w.ignoresMouseEvents = false; return }
        let m = NSEvent.mouseLocation, f = w.frame
        guard f.width > 0, f.height > 0 else { return }
        let p = CGPoint(x: (m.x - f.minX) / f.width, y: (m.y - f.minY) / f.height)
        let inside = area.insetBy(dx: -0.02, dy: -0.02).contains(p)
        // Mientras se arrastra no cambiar, para no soltar a Traigger a medio camino.
        if NSEvent.pressedMouseButtons != 0 && !w.ignoresMouseEvents { return }
        if w.ignoresMouseEvents == inside { w.ignoresMouseEvents = !inside }
    }
}
@_cdecl("TraiggerMacWindowTransparent") public func TraiggerMacWindowTransparent(_ on: Int32) { TraiggerMacWindow.shared.set(on != 0) }
@_cdecl("TraiggerMacWindowArea") public func TraiggerMacWindowArea(_ x: Float, _ y: Float, _ w: Float, _ h: Float) { TraiggerMacWindow.shared.setArea(x, y, w, h) }
#endif
