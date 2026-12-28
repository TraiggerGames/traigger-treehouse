import ARKit
import GameController
import Foundation
import QuartzCore
import simd

// Pose de la cabeza (WorldTrackingProvider) y de las manos (HandTrackingProvider), 30 veces por segundo.
// Se envía a Unity como JSON pequeño: {"head":{...},"left":{...},"right":{...}} en metros, espacio del mundo.
@MainActor final class TraiggerSensors {
    static let shared = TraiggerSensors()
    private var session = ARKitSession()
    private var world = WorldTrackingProvider()
    private var hands = HandTrackingProvider()
    // 0 combina mandos y manos, 1 solo manos, 2 solo mandos.
    private var accessoryProvider: (any DataProvider)?
    private weak var leftController: GCController?
    private weak var rightController: GCController?
    private var source = 0
    private var headSamples = 0
    private var status = "Sensores apagados (modo compartido)"
    func reportMode(_ on: Bool) { if !on { status = "Sensores apagados (modo compartido)" }; sendStatus() }
    private func sendStatus() { TraiggerUnity.shared.send("{\"sensors\":\"\(status)\",\"immersive\":\(running)}") }
    func stop() {
        running = false; leftController = nil; rightController = nil; accessoryProvider = nil; session.stop(); session = ARKitSession(); world = WorldTrackingProvider(); hands = HandTrackingProvider()
        left = ["tracked": false]; right = ["tracked": false]; reportMode(false)
    }
    private var left: [String: Any] = ["tracked": false], right: [String: Any] = ["tracked": false]
    private var running = false

    func start() async {
        guard !running else { return }
        running = true
        var providers: [any DataProvider] = []
        if WorldTrackingProvider.isSupported { providers.append(world) }
        source = UserDefaults.standard.integer(forKey: "traigger.wrists")
        if #available(visionOS 26.0, *), AccessoryTrackingProvider.isSupported {
            var devices: [Accessory] = []
            for controller in GCController.controllers() {
                if let accessory = try? await Accessory(device: controller) {
                    if accessory.inherentChirality == .left { leftController = controller }
                    if accessory.inherentChirality == .right { rightController = controller }
                    if source != 1 { devices.append(accessory) }
                }
            }
            if !devices.isEmpty {
                let permissions = AccessoryTrackingProvider.requiredAuthorizations
                let auth = await session.requestAuthorization(for: permissions)
                if permissions.allSatisfy({ auth[$0] == .allowed }) {
                    let provider = AccessoryTrackingProvider(accessories: devices)
                    providers.append(provider)
                    accessoryProvider = provider
                }
            }
        }
        if source != 2 && HandTrackingProvider.isSupported {
            let auth = await session.requestAuthorization(for: [.handTracking])
            if auth[.handTracking] == .allowed { providers.append(hands) }
        }
        guard running else { return }
        guard !providers.isEmpty else { status = "ARKit no disponible"; running = false; sendStatus(); return }
        do {
            do { try await session.run(providers) }
            catch {
                // En automático todavía podemos usar las manos si falla el mando.
                guard running, source == 0, accessoryProvider != nil,
                      providers.contains(where: { $0 is HandTrackingProvider }) else { throw error }
                session.stop()
                accessoryProvider = nil
                session = ARKitSession()
                hands = HandTrackingProvider()
                world = WorldTrackingProvider()
                providers = [hands]
                if WorldTrackingProvider.isSupported { providers.append(world) }
                try await session.run(providers)
            }
        } catch { status = "ARKit: \(error.localizedDescription)"; running = false; sendStatus(); return }
        guard running else { return }
        status = accessoryProvider != nil ? "Mandos espaciales activos" : source == 2 ? "Sin mandos compatibles. Conecta y reinicia sensores." : "Sensores activos"
        sendStatus()
        if providers.contains(where: { $0 is HandTrackingProvider }) { Task { await watchHands() } }
        Task { await loop() }
    }

    private func watchHands() async {
        for await update in hands.anchorUpdates {
            let anchor = update.anchor
            var sample: [String: Any] = ["tracked": anchor.isTracked]
            if anchor.isTracked, let skeleton = anchor.handSkeleton {
                let wrist = anchor.originFromAnchorTransform * skeleton.joint(.wrist).anchorFromJointTransform
                let index = anchor.originFromAnchorTransform * skeleton.joint(.indexFingerTip).anchorFromJointTransform
                let thumb = anchor.originFromAnchorTransform * skeleton.joint(.thumbTip).anchorFromJointTransform
                sample["wrist"] = point(wrist.columns.3)
                // Orientación de la mano (hacia los dedos y de meñique a índice) y el antebrazo, para el codo y la muñeca.
                func at(_ n: HandSkeleton.JointName) -> SIMD4<Float> { (anchor.originFromAnchorTransform * skeleton.joint(n).anchorFromJointTransform).columns.3 }
                sample["fwd"] = point(at(.middleFingerKnuckle) - wrist.columns.3)
                sample["across"] = point(at(.indexFingerKnuckle) - at(.littleFingerKnuckle))
                if skeleton.joint(.forearmArm).isTracked { sample["elbow"] = point(at(.forearmArm)) }
                sample["thumbTip"] = point(at(.thumbTip)); sample["indexTip"] = point(at(.indexFingerTip))
                // Todos los puntos conservan su nombre ARKit, estado y posición en metros.
                sample["joints"] = HandSkeleton.JointName.allCases.map { name -> [String: Any] in
                    let joint = skeleton.joint(name)
                    let transform = anchor.originFromAnchorTransform * joint.anchorFromJointTransform
                    return ["name": String(describing: name), "tracked": joint.isTracked, "position": point(transform.columns.3)]
                }
                let chains: [[HandSkeleton.JointName]] = [
                    [.thumbKnuckle, .thumbIntermediateBase, .thumbIntermediateTip, .thumbTip],
                    [.indexFingerKnuckle, .indexFingerIntermediateBase, .indexFingerIntermediateTip, .indexFingerTip],
                    [.middleFingerKnuckle, .middleFingerIntermediateBase, .middleFingerIntermediateTip, .middleFingerTip],
                    [.ringFingerKnuckle, .ringFingerIntermediateBase, .ringFingerIntermediateTip, .ringFingerTip],
                    [.littleFingerKnuckle, .littleFingerIntermediateBase, .littleFingerIntermediateTip, .littleFingerTip]
                ]
                sample["curls"] = chains.enumerated().map { digit, chain -> Float in
                    let joints = chain.map { skeleton.joint($0) }
                    // Al cerrar el puño se pueden ocultar las puntas. Usar también el nudillo.
                    guard joints[0].isTracked, joints[1].isTracked else { return -1 }
                    let p = joints.map { j -> SIMD3<Float> in
                        let v = j.anchorFromJointTransform.columns.3
                        return SIMD3(v.x, v.y, v.z)
                    }
                    let segments = [p[1]-p[0], p[2]-p[1], p[3]-p[2]]
                    let w = skeleton.joint(.wrist).anchorFromJointTransform.columns.3
                    let palm = p[0] - SIMD3<Float>(w.x,w.y,w.z)
                    func angle(_ u: SIMD3<Float>, _ v: SIMD3<Float>) -> Float {
                        guard simd_length(u) > 0.0001, simd_length(v) > 0.0001 else { return 0 }
                        return acos(max(-1, min(1, simd_dot(simd_normalize(u), simd_normalize(v)))))
                    }
                    let base = max(0, angle(palm, segments[0]) - (digit == 0 ? 0.55 : 0.18))
                    let middle = joints[2].isTracked ? angle(segments[0], segments[1]) : 0
                    let tip = joints[2].isTracked && joints[3].isTracked ? angle(segments[1], segments[2]) : 0
                    return min(1, max(base / 1.45, (middle + tip) / 2.45))
                }
                sample["sampleTime"] = CACurrentMediaTime()

                sample["pinch"] = simd_distance(SIMD3(index.columns.3.x, index.columns.3.y, index.columns.3.z),
                                                SIMD3(thumb.columns.3.x, thumb.columns.3.y, thumb.columns.3.z))
            }
            if anchor.chirality == .left { left = sample } else { right = sample }
        }
    }

    private func loop() async {
        while running {
            var l = left, r = right
            let now = CACurrentMediaTime()
            l["sampleAge"] = now - (l["sampleTime"] as? Double ?? 0)
            r["sampleAge"] = now - (r["sampleTime"] as? Double ?? 0)
            // La posición del mando aproxima la muñeca. Conservar los dedos ópticos solo si son recientes.
            if #available(visionOS 26.0, *), let provider = accessoryProvider as? AccessoryTrackingProvider {
                for anchor in provider.latestAnchors where anchor.isTracked {
                    guard anchor.trackingState == .positionOrientationTracked || anchor.trackingState == .positionOrientationTrackedLowAccuracy else { continue }
                    let side = anchor.heldChirality ?? anchor.accessory.inherentChirality
                    guard side == .left || side == .right else { continue }
                    var sample = side == .left ? l : r
                    if (sample["sampleAge"] as? Double ?? 1) > 0.25 || sample["tracked"] as? Bool != true {
                        sample = ["pinch": 1.0]
                    }
                    // Distinguir siempre el mando de la mano óptica que sirve de respaldo.
                    sample["controller"] = true
                    sample["precise"] = anchor.trackingState == .positionOrientationTracked
                    if let wrist = sample["wrist"], (sample["sampleAge"] as? Double ?? 1) < 0.1 {
                        sample["opticalWrist"] = wrist
                    }
                    sample["tracked"] = true
                    sample["sampleAge"] = 0.0
                    let m = anchor.originFromAnchorTransform
                    sample["wrist"] = point(m.columns.3)
                    // El mando apunta a -Z; el gatillo (índice) queda arriba.
                    sample["fwd"] = point(-m.columns.2)
                    sample["across"] = point(m.columns.1)
                    sample.removeValue(forKey: "elbow")
                    if side == .left { l = sample } else { r = sample }
                }
            }
            var message: [String: Any] = ["left": l, "right": r]
            // Los Sense individuales exponen un joystick cada uno. Separar pasos y mirada.
            var actions = 0
            for controller in GCController.controllers() {
                let profile = controller.physicalInputProfile
                let pad = controller.extendedGamepad
                var move = pad?.leftThumbstick
                var gaze = pad?.rightThumbstick
                let left = controller === leftController
                if #available(visionOS 26.0, *) {
                    let single = profile.dpads[__GCInputDirectionPadName.thumbstick.rawValue]
                    if left { move = single ?? move; gaze = nil }
                    if controller === rightController { gaze = single ?? gaze; move = nil }
                    if source != 1 && profile.buttons[__GCInputButtonName.thumbstickButton.rawValue]?.isPressed == true {
                        actions |= left ? 4 : 1
                    }
                }
                if let gaze, abs(gaze.xAxis.value)+abs(gaze.yAxis.value) > 0.12 {
                    message["stickX"] = gaze.xAxis.value
                    message["stickY"] = gaze.yAxis.value
                }
                guard source != 1 else { continue }
                if let move, abs(move.xAxis.value)+abs(move.yAxis.value) > 0.12 {
                    message["moveX"] = move.xAxis.value
                    message["moveY"] = move.yAxis.value
                }
                func pressed(_ key: String) -> Bool { profile.buttons[key]?.isPressed == true }
                if pressed(__GCInputButtonName.a.rawValue) { actions |= left ? 2 : 1 }
                if pressed(__GCInputButtonName.b.rawValue) { actions |= left ? 4 : 2 }
                if pressed(__GCInputButtonName.x.rawValue) { actions |= 2 }
                if pressed(__GCInputButtonName.y.rawValue) || pad?.leftThumbstickButton?.isPressed == true { actions |= 4 }
            }
            message["actions"] = actions
            message["controls"] = true
            // queryDeviceAnchor con la hora actual a veces no tiene muestra; se pide una pose ligeramente futura.
            if let device = world.queryDeviceAnchor(atTimestamp: CACurrentMediaTime() + 0.02) {
                headSamples += 1
                let m = device.originFromAnchorTransform
                let q = simd_quatf(m)
                message["headSamples"] = headSamples
                message["head"] = ["position": point(m.columns.3), "rotation": ["x": q.imag.x, "y": q.imag.y, "z": q.imag.z, "w": q.real]]
            }
            if let data = try? JSONSerialization.data(withJSONObject: message), let json = String(data: data, encoding: .utf8) {
                TraiggerUnity.shared.send(json)
            }
            try? await Task.sleep(nanoseconds: 33_000_000)
        }
    }

    private func point(_ v: SIMD4<Float>) -> [String: Float] { ["x": v.x, "y": v.y, "z": v.z] }
}
