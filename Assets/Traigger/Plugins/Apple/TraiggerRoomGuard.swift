import Foundation
#if os(macOS)
import AppKit
#else
import UIKit
#endif

// Protección de las salas privadas (RoomCaptureGuard.cs).
// macOS: sharingType = .none en todas las ventanas: las capturas y grabaciones de otras apps salen en negro.
// iOS/iPadOS/visionOS: no se puede bloquear; se detecta la grabación o el duplicado y se cuentan las capturas.
enum TraiggerRoomGuard {
    static var armed = false
    static var screenshots: Int32 = 0
    static var observer: NSObjectProtocol?
}

@_cdecl("TraiggerRoomGuardSet")
public func TraiggerRoomGuardSet(_ on: Int32) -> Int32 {
    let enable = on != 0
    TraiggerRoomGuard.armed = enable
    TraiggerRoomGuard.screenshots = 0
    #if os(macOS)
    let apply = { for w in NSApplication.shared.windows { w.sharingType = enable ? .none : .readOnly } }
    if Thread.isMainThread { apply() } else { DispatchQueue.main.sync(execute: apply) }
    return enable ? 1 : 0
    #else
    if let o = TraiggerRoomGuard.observer { NotificationCenter.default.removeObserver(o); TraiggerRoomGuard.observer = nil }
    if enable {
        TraiggerRoomGuard.observer = NotificationCenter.default.addObserver(
            forName: UIApplication.userDidTakeScreenshotNotification, object: nil, queue: .main) { _ in
            TraiggerRoomGuard.screenshots += 1
        }
    }
    return 0
    #endif
}

@_cdecl("TraiggerRoomGuardCaptured")
public func TraiggerRoomGuardCaptured() -> Int32 {
    #if os(macOS)
    return 0
    #else
    let check: () -> Bool = {
        for scene in UIApplication.shared.connectedScenes {
            guard let ws = scene as? UIWindowScene else { continue }
            if #available(iOS 17.0, visionOS 1.0, *) {
                if ws.traitCollection.sceneCaptureState == .active { return true }
            }
            #if os(iOS)
            if ws.screen.isCaptured { return true }
            #endif
        }
        return false
    }
    if Thread.isMainThread { return check() ? 1 : 0 }
    return DispatchQueue.main.sync(execute: check) ? 1 : 0
    #endif
}

@_cdecl("TraiggerRoomGuardScreenshots")
public func TraiggerRoomGuardScreenshots() -> Int32 { TraiggerRoomGuard.screenshots }
