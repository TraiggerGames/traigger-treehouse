import SwiftUI

// Traigger Control: la interfaz nativa de Traigger como app de Mac, conectada por red local a Traigger en el editor de
// Unity (modo Play) o en Traigger para Mac. Sirve para usar y depurar la misma interfaz que ven el iPad y Vision Pro.
@main struct TraiggerControlApp: App {
    @StateObject private var store = TraiggerStore(transport: TraiggerSocketTransport())
    var body: some Scene {
        WindowGroup("Traigger Control") {
            Group {
                if store.hidden {
                    Button { store.hidden = false } label: { Label("Mostrar la interfaz", systemImage: "eye") }.padding(40)
                } else {
                    TraiggerPanel(store: store)
                }
            }
            // Controles de reproducción abajo, como en QuickTime: aparecen al mover el ratón y se ocultan solos.
            .overlay(alignment: .bottom) {
                if store.playerControlsVisible { TraiggerPlayerControls(store: store).padding(14).transition(.move(edge: .bottom).combined(with: .opacity)) }
            }
            .animation(.easeOut(duration: 0.25), value: store.playerControlsVisible)
            .onContinuousHover { phase in if case .active = phase, store.state.moviePlaying == true, !store.playerControlsShown { store.showPlayerControls() } }
            .frame(minWidth: 420, minHeight: 640)
            .onDisappear { store.setWebcam(false) }
        }
        .defaultSize(width: 460, height: 780)
    }
}

import AVFoundation
import Vision

@_silgen_name("TTMacPose")
private func macPose(_ pixels: CVPixelBuffer, _ output: UnsafeMutablePointer<Float>) -> Int32

// La cola serie conserva un solo fotograma en proceso y descarta los atrasados.
final class MacMotionCamera: NSObject, AVCaptureVideoDataOutputSampleBufferDelegate, @unchecked Sendable {
    static let shared = MacMotionCamera()
    private let queue = DispatchQueue(label: "traigger.mac.motion", qos: .userInitiated)
    private let session = AVCaptureSession()
    private var last = 0.0
    private var callback: (@Sendable (String) -> Void)?
    func start(_ callback: @escaping @Sendable (String) -> Void) {
        queue.async {
            self.callback = callback
            AVCaptureDevice.requestAccess(for: .video) { granted in
                self.queue.async {
                    guard self.callback != nil else { return }
                    guard granted else { callback("Permiso de cámara denegado"); return }
                    if self.session.inputs.isEmpty {
                        guard let camera = AVCaptureDevice.default(for: .video),
                              let input = try? AVCaptureDeviceInput(device: camera),
                              self.session.canAddInput(input) else { callback("Sin cámara"); return }
                        self.session.sessionPreset = .high
                        self.session.addInput(input)
                        let output = AVCaptureVideoDataOutput()
                        output.alwaysDiscardsLateVideoFrames = true
                        output.setSampleBufferDelegate(self, queue: self.queue)
                        guard self.session.canAddOutput(output) else {
                            self.session.removeInput(input)
                            callback("No se pudo leer la cámara"); return
                        }
                        self.session.addOutput(output)
                    }
                    self.session.startRunning()
                    callback("Cámara activa")
                }
            }
        }
    }
    func stop() { queue.async { self.callback = nil; self.session.stopRunning() } }
    func captureOutput(_ output: AVCaptureOutput, didOutput sample: CMSampleBuffer, from connection: AVCaptureConnection) {
        let now = ProcessInfo.processInfo.systemUptime
        guard now-last > 0.066, let pixels = CMSampleBufferGetImageBuffer(sample) else { return }
        last = now
        var points = [Float](repeating: 0, count: 58)
        var packet: [String: Any] = ["version": 1]
        if macPose(pixels, &points) != 0 { packet["joints"] = points }
        // Aproximar apertura de boca y párpados con las proporciones de la cara.
        let face = VNDetectFaceLandmarksRequest()
        try? VNImageRequestHandler(cvPixelBuffer: pixels, orientation: .upMirrored).perform([face])
        if let f = face.results?.first, let features = f.landmarks {
            let aspect = f.boundingBox.height * CGFloat(CVPixelBufferGetHeight(pixels)) /
                max(0.001, f.boundingBox.width * CGFloat(CVPixelBufferGetWidth(pixels)))
            func ratio(_ region: VNFaceLandmarkRegion2D?, fallback: CGFloat) -> CGFloat {
                guard let p = region?.normalizedPoints, p.count > 2 else { return fallback }
                let xs = p.map(\.x), ys = p.map(\.y)
                return (ys.max()! - ys.min()!) * aspect / max(0.001, xs.max()! - xs.min()!)
            }
            func blink(_ eye: VNFaceLandmarkRegion2D?) -> CGFloat { min(1,max(0,(0.28-ratio(eye,fallback: 0.3))*5)) }
            var values: [String: Any] = ["version": 1, "eyeBlinkLeft": blink(features.leftEye), "eyeBlinkRight": blink(features.rightEye)]
            values["jawOpen"] = min(1,ratio(features.innerLips,fallback: 0)*2)
            values["headYaw"] = (f.yaw?.doubleValue ?? 0)*180 / Double.pi
            values["headRoll"] = (f.roll?.doubleValue ?? 0)*180 / Double.pi
            values["headPitch"] = (f.pitch?.doubleValue ?? 0)*180 / Double.pi
            packet["face"] = values
        }
        guard packet.count > 1, let bytes = try? JSONSerialization.data(withJSONObject: packet),
              let json = String(data: bytes, encoding: .utf8) else { return }
        callback?(json)
    }
}
