#if os(macOS)
import AVFoundation
import Foundation
import Vision

// Captura de movimiento con la cámara del Mac (integrada, USB, o la del iPhone por Continuidad). No necesita TrueDepth:
// la cara sale de Vision (TraiggerVisionFace, el mismo analizador que usa el iPhone cuando ARKit no está) y el cuerpo
// de TTMacPose (TraiggerMacPose.mm). Unity lee los resultados por las funciones TraiggerMac… de abajo.
@_silgen_name("TTMacPose") private func macPose(_ pixels: CVPixelBuffer, _ output: UnsafeMutablePointer<Float>) -> Int32

func TraiggerFacePushExternal(_ values: UnsafePointer<Float>, _ count: Int32) {
    TraiggerMacTracking.shared.pushFace(values, Int(count))
}

final class TraiggerMacTracking: NSObject, AVCaptureVideoDataOutputSampleBufferDelegate, @unchecked Sendable {
    static let shared = TraiggerMacTracking()
    private let queue = DispatchQueue(label: "traigger.mac.tracking", qos: .userInitiated)
    private let lock = NSLock()
    private let session = AVCaptureSession()
    private var input: AVCaptureDeviceInput?
    private var face = [Float](repeating: 0, count: 40), faceNew = false, faceAt = 0.0
    private var body = [Float](repeating: 0, count: 58), bodyAt = 0.0
    private var status = "Cámara apagada"
    private var wanted = false, denied = false
    private var selected = UserDefaults.standard.string(forKey: "traigger.mac.camera") ?? ""
    private var frames = 0, bodyTurn = 0

    // Lista para la interfaz, que la pide varias veces por segundo desde el hilo que dibuja: buscar cámaras tarda
    // milisegundos y daba tirones. Se devuelve la última y se renueva aparte cada 3 s.
    private let listLock = NSLock()
    private var cachedList: [AVCaptureDevice]?, listAt = 0.0, listing = false
    func listed() -> [AVCaptureDevice] {
        let now = ProcessInfo.processInfo.systemUptime
        listLock.lock(); let list = cachedList; let refresh = list != nil && !listing && now - listAt > 3
        if refresh { listing = true }; listLock.unlock()
        guard let list else {
            let first = devices(); listLock.lock(); cachedList = first; listAt = now; listLock.unlock(); return first
        }
        if refresh {
            DispatchQueue.global(qos: .utility).async {
                let fresh = self.devices()
                self.listLock.lock(); self.cachedList = fresh; self.listAt = ProcessInfo.processInfo.systemUptime; self.listing = false; self.listLock.unlock()
            }
        }
        return list
    }
    // Las cámaras de verdad: se excluye «Traigger» (la cámara virtual propia), que sería mirarse a sí mismo.
    func devices() -> [AVCaptureDevice] {
        var types: [AVCaptureDevice.DeviceType] = [.builtInWideAngleCamera]
        if #available(macOS 14.0, *) { types += [.external, .continuityCamera, .deskViewCamera] }   // USB e iPhone por Continuidad
        else { types += [.externalUnknown] }
        return AVCaptureDevice.DiscoverySession(deviceTypes: types, mediaType: .video, position: .unspecified).devices
            .filter { !$0.localizedName.localizedCaseInsensitiveContains("Traigger") }
    }
    func pushFace(_ values: UnsafePointer<Float>, _ count: Int) {
        lock.lock(); for i in 0..<min(count, 40) { face[i] = values[i] }; faceNew = true; faceAt = ProcessInfo.processInfo.systemUptime; lock.unlock()
    }
    func start() {
        lock.lock(); wanted = true; lock.unlock()
        let go = { [self] in
            switch AVCaptureDevice.authorizationStatus(for: .video) {
            case .authorized: queue.async { self.run() }
            case .notDetermined:
                AVCaptureDevice.requestAccess(for: .video) { granted in
                    if granted { self.queue.async { self.run() } } else { self.fail("Permiso de cámara denegado: actívalo en Ajustes del Sistema → Privacidad → Cámara", denied: true) }
                }
            default: fail("Permiso de cámara denegado: actívalo en Ajustes del Sistema → Privacidad → Cámara", denied: true)
            }
        }
        go()
    }
    private func fail(_ text: String, denied: Bool = false) {
        lock.lock(); status = text; self.denied = denied; lock.unlock()
    }
    private func run() {
        lock.lock(); let proceed = wanted; lock.unlock()
        guard proceed else { return }
        let list = devices()
        guard let camera = list.first(where: { $0.uniqueID == selected }) ?? list.first(where: { $0.position == .front }) ?? list.first else {
            fail("No hay ninguna cámara conectada"); return
        }
        session.beginConfiguration()
        if let old = input { session.removeInput(old); input = nil }
        guard let new = try? AVCaptureDeviceInput(device: camera), session.canAddInput(new) else {
            session.commitConfiguration(); fail("No se pudo abrir «\(camera.localizedName)» (¿la usa otra app?)"); return
        }
        session.addInput(new); input = new
        // 720p basta para cara, cuerpo y manos con Vision y deja que el análisis siga a las 30 imágenes por segundo
        // (en 1080p solo llegaba a 15–24 y Traigger iba con retraso).
        session.sessionPreset = session.canSetSessionPreset(.hd1280x720) ? .hd1280x720 : .high
        if session.outputs.isEmpty {
            let output = AVCaptureVideoDataOutput()
            output.alwaysDiscardsLateVideoFrames = true
            output.setSampleBufferDelegate(self, queue: queue)
            if session.canAddOutput(output) { session.addOutput(output) }
        }
        session.commitConfiguration()
        if !session.isRunning { session.startRunning() }
        lock.lock(); status = "Cámara «\(camera.localizedName)» · buscando la cara…"; denied = false; lock.unlock()
    }
    func stop() {
        lock.lock(); wanted = false; faceNew = false; status = "Cámara apagada"; lock.unlock()
        queue.async { if self.session.isRunning { self.session.stopRunning() } }
    }
    func select(_ index: Int) {
        let list = listed(); guard index >= 0, index < list.count else { return }
        selected = list[index].uniqueID
        UserDefaults.standard.set(selected, forKey: "traigger.mac.camera")
        lock.lock(); let on = wanted; lock.unlock()
        if on { queue.async { self.run() } }
    }
    func captureOutput(_ output: AVCaptureOutput, didOutput sample: CMSampleBuffer, from connection: AVCaptureConnection) {
        guard let pixels = CMSampleBufferGetImageBuffer(sample) else { return }
        TraiggerVisionFace.shared.process(sample)
        TraiggerHands.shared.feed(pixels, .upMirrored)
        bodyTurn += 1
        if bodyTurn % 2 == 0 {   // el cuerpo cambia más despacio: cada dos imágenes basta y ahorra procesador
            var pose = [Float](repeating: 0, count: 58)
            if macPose(pixels, &pose) != 0 { lock.lock(); body = pose; bodyAt = ProcessInfo.processInfo.systemUptime; lock.unlock() }
        }
        frames += 1
        lock.lock()
        let fresh = ProcessInfo.processInfo.systemUptime - faceAt < 0.6
        let name = input?.device.localizedName ?? "cámara"
        status = fresh ? "Cámara «\(name)» · cara rastreada (Vision, sin TrueDepth)" : "Cámara «\(name)» · cara fuera de cámara"
        lock.unlock()
    }
    func readFace(_ out: UnsafeMutablePointer<Float>, _ count: Int) -> Int32 {
        lock.lock(); defer { lock.unlock() }
        if denied { return -1 }
        guard faceNew else { return 0 }
        for i in 0..<min(count, 40) { out[i] = face[i] }
        faceNew = false; return 1
    }
    func readBody(_ out: UnsafeMutablePointer<Float>, _ count: Int) -> Int32 {
        lock.lock(); defer { lock.unlock() }
        guard ProcessInfo.processInfo.systemUptime - bodyAt < 0.35 else { return 0 }
        for i in 0..<min(count, 58) { out[i] = body[i] }
        return 1
    }
    func currentStatus() -> String { lock.lock(); defer { lock.unlock() }; return status }
    func currentIndex() -> Int { listed().firstIndex { $0.uniqueID == selected } ?? 0 }
}

private func copyOut(_ text: String, _ buffer: UnsafeMutablePointer<CChar>?, _ count: Int32) {
    guard let buffer, count > 0 else { return }
    _ = text.withCString { strncpy(buffer, $0, Int(count) - 1) }
    buffer[Int(count) - 1] = 0
}
@_cdecl("TraiggerMacTrackingStart") public func TraiggerMacTrackingStart() { TraiggerMacTracking.shared.start() }
@_cdecl("TraiggerMacTrackingStop") public func TraiggerMacTrackingStop() { TraiggerMacTracking.shared.stop() }
@_cdecl("TraiggerMacTrackingReadFace") public func TraiggerMacTrackingReadFace(_ out: UnsafeMutablePointer<Float>, _ count: Int32) -> Int32 { TraiggerMacTracking.shared.readFace(out, Int(count)) }
@_cdecl("TraiggerMacTrackingReadBody") public func TraiggerMacTrackingReadBody(_ out: UnsafeMutablePointer<Float>, _ count: Int32) -> Int32 { TraiggerMacTracking.shared.readBody(out, Int(count)) }
@_cdecl("TraiggerMacTrackingStatus") public func TraiggerMacTrackingStatus(_ buffer: UnsafeMutablePointer<CChar>?, _ count: Int32) { copyOut(TraiggerMacTracking.shared.currentStatus(), buffer, count) }
@_cdecl("TraiggerMacTrackingDeviceCount") public func TraiggerMacTrackingDeviceCount() -> Int32 { Int32(TraiggerMacTracking.shared.listed().count) }
@_cdecl("TraiggerMacTrackingDeviceName") public func TraiggerMacTrackingDeviceName(_ index: Int32, _ buffer: UnsafeMutablePointer<CChar>?, _ count: Int32) {
    let list = TraiggerMacTracking.shared.listed()
    copyOut(index >= 0 && Int(index) < list.count ? list[Int(index)].localizedName : "", buffer, count)
}
@_cdecl("TraiggerMacTrackingSelect") public func TraiggerMacTrackingSelect(_ index: Int32) { TraiggerMacTracking.shared.select(Int(index)) }
@_cdecl("TraiggerMacTrackingSelected") public func TraiggerMacTrackingSelected() -> Int32 { Int32(TraiggerMacTracking.shared.currentIndex()) }

// Gestos multitáctiles del trackpad (o de una pantalla táctil) que Unity no entrega: pellizco, giro, doble toque con dos
// dedos (zoom inteligente) y desplazamiento con dos dedos. Se leen con un monitor local de eventos de la ventana.
import AppKit
final class TraiggerMacGestures: @unchecked Sendable {
    static let shared = TraiggerMacGestures()
    private let lock = NSLock()
    private var monitor: Any?
    private var magnify: Float = 0, rotate: Float = 0, smart: Float = 0, scrollX: Float = 0, scrollY: Float = 0
    private var preciseAt = -10.0
    func start() {
        DispatchQueue.main.async {
            guard self.monitor == nil else { return }
            self.monitor = NSEvent.addLocalMonitorForEvents(matching: [.magnify, .rotate, .smartMagnify, .scrollWheel]) { event in
                self.lock.lock()
                switch event.type {
                case .magnify: self.magnify += Float(event.magnification)
                case .rotate: self.rotate += event.rotation
                case .smartMagnify: self.smart += 1
                case .scrollWheel:
                    // Dos dedos en el trackpad dan desplazamientos precisos; la rueda de un ratón, no.
                    if event.hasPreciseScrollingDeltas {
                        let factor = Float(event.window?.backingScaleFactor ?? 2)
                        self.scrollX += Float(event.scrollingDeltaX) * factor; self.scrollY += Float(event.scrollingDeltaY) * factor
                        self.preciseAt = ProcessInfo.processInfo.systemUptime
                    }
                default: break
                }
                self.lock.unlock()
                return event
            }
        }
    }
    // [0] pellizco (fracción acumulada), [1] giro en grados, [2][3] desplazamiento en píxeles, [4] dobles toques, [5] 1 si es un trackpad.
    func read(_ out: UnsafeMutablePointer<Float>) {
        lock.lock()
        out[0] = magnify; out[1] = rotate; out[2] = scrollX; out[3] = scrollY; out[4] = smart
        out[5] = ProcessInfo.processInfo.systemUptime - preciseAt < 0.35 ? 1 : 0
        magnify = 0; rotate = 0; scrollX = 0; scrollY = 0; smart = 0
        lock.unlock()
    }
}
@_cdecl("TraiggerMacGestureStart") public func TraiggerMacGestureStart() { TraiggerMacGestures.shared.start() }
@_cdecl("TraiggerMacGestureRead") public func TraiggerMacGestureRead(_ out: UnsafeMutablePointer<Float>) { TraiggerMacGestures.shared.read(out) }
#endif
