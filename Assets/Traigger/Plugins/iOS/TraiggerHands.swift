import Foundation
import Vision
import CoreVideo
import ImageIO

// Gestos de mano al estilo de las reacciones de FaceTime, con Vision de Apple (gratis, en el propio dispositivo).
// La misma imagen que da la cara (ARKit en iPhone/iPad, la cámara en el Mac) se analiza ~10 veces por segundo y solo
// mientras Unity lo pide (TraiggerHandsRead). Unity convierte cada gesto en el atajo de teclado equivalente.
// 0 nada · 1 corazón con las dos manos · 2 pulgar arriba · 3 pulgar abajo · 4 paz (V) · 5 las dos palmas
// · 6 puño · 7 cuernos (🤘) · 8 palma abierta
final class TraiggerHands: @unchecked Sendable {
    static let shared = TraiggerHands()
    private let lock = NSLock()
    private let queue = DispatchQueue(label: "traigger.hands", qos: .userInitiated)
    private let request: VNDetectHumanHandPoseRequest = { let r = VNDetectHumanHandPoseRequest(); r.maximumHandCount = 2; return r }()
    private var busy = false, last = 0.0, wanted = -10.0, at = -10.0
    private var gesture: Int32 = 0

    func feed(_ pixels: CVPixelBuffer, _ orientation: CGImagePropertyOrientation) {
        let now = ProcessInfo.processInfo.systemUptime
        lock.lock()
        let run = !busy && now - wanted < 1 && now - last > 0.1
        if run { busy = true; last = now }
        lock.unlock()
        guard run else { return }
        queue.async {
            var g: Int32 = 0
            let handler = VNImageRequestHandler(cvPixelBuffer: pixels, orientation: orientation)
            if (try? handler.perform([self.request])) != nil, let hands = self.request.results { g = Self.classify(hands) }
            self.lock.lock(); self.gesture = g; self.at = ProcessInfo.processInfo.systemUptime; self.busy = false; self.lock.unlock()
        }
    }
    func read() -> Int32 {
        lock.lock(); defer { lock.unlock() }
        let now = ProcessInfo.processInfo.systemUptime
        wanted = now
        return now - at < 0.5 ? gesture : 0
    }

    typealias J = VNHumanHandPoseObservation.JointName
    struct Hand { var p: [J: CGPoint]; var size: CGFloat; var fingers: [Bool]; var thumb: Bool }
    static func d(_ a: CGPoint, _ b: CGPoint) -> CGFloat { hypot(a.x - b.x, a.y - b.y) }
    static func hand(_ o: VNHumanHandPoseObservation) -> Hand? {
        guard let all = try? o.recognizedPoints(.all) else { return nil }
        var p = [J: CGPoint]()
        for (k, v) in all where v.confidence > 0.3 { p[k] = v.location }
        guard let w = p[.wrist], let mm = p[.middleMCP] else { return nil }
        let size = d(w, mm); guard size > 0.02 else { return nil }
        func ext(_ tip: J, _ pip: J) -> Bool? {
            guard let t = p[tip], let q = p[pip] else { return nil }
            return d(t, w) > d(q, w) * 1.2
        }
        guard let i = ext(.indexTip, .indexPIP), let m = ext(.middleTip, .middlePIP),
              let r = ext(.ringTip, .ringPIP), let l = ext(.littleTip, .littlePIP),
              let tt = p[.thumbTip], let im = p[.indexMCP] else { return nil }
        return Hand(p: p, size: size, fingers: [i, m, r, l], thumb: d(tt, im) > size * 0.7)
    }
    static func classify(_ list: [VNHumanHandPoseObservation]) -> Int32 {
        let hands = list.compactMap(hand)
        if hands.count >= 2 {
            let a = hands[0], b = hands[1], s = max(a.size, b.size)
            if let ta = a.p[.thumbTip], let tb = b.p[.thumbTip], let ia = a.p[.indexTip], let ib = b.p[.indexTip],
               d(ta, tb) < s * 0.8, d(ia, ib) < s * 0.8, ia.y > ta.y, ib.y > tb.y { return 1 }
            if a.fingers.allSatisfy({ $0 }) && b.fingers.allSatisfy({ $0 }) { return 5 }
        }
        for h in hands {
            let f = h.fingers
            if !f.contains(true) {
                if h.thumb, let t = h.p[.thumbTip], let im = h.p[.indexMCP] {
                    if t.y - im.y > h.size * 0.5 { return 2 }
                    if im.y - t.y > h.size * 0.5 { return 3 }
                }
                return 6
            }
            if f[0] && f[1] && !f[2] && !f[3] { return 4 }
            if f[0] && !f[1] && !f[2] && f[3] { return 7 }
            if f.allSatisfy({ $0 }) { return 8 }
        }
        return 0
    }
}
@_cdecl("TraiggerHandsFeed") public func TraiggerHandsFeed(_ pixels: CVPixelBuffer, _ orientation: UInt32) {
    TraiggerHands.shared.feed(pixels, CGImagePropertyOrientation(rawValue: orientation) ?? .up)
}
@_cdecl("TraiggerHandsRead") public func TraiggerHandsRead() -> Int32 { TraiggerHands.shared.read() }
