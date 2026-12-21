import SwiftUI
#if os(macOS)
import AppKit
#else
import UIKit
#endif

// Pestaña «Sala»: salas privadas por Internet (Runtime/Rooms). Solo muestra y pide; la red y el cifrado viven en C#.
struct TraiggerRoomPeer: Decodable, Hashable { var id: String; var name: String?; var guarded: Bool?; var live: Bool? }
struct TraiggerRoomState: Decodable {
    var active: Bool?; var host: Bool?; var status: String?; var invite: String?; var reply: String?; var name: String?
    var blocks: Bool?; var hidden: Bool?; var peers: [TraiggerRoomPeer]?; var alerts: [String]?
}

struct RoomTab: View {
    @ObservedObject var store: TraiggerStore
    @State private var link = ""
    @State private var name = ""
    private var room: TraiggerRoomState { store.state.room ?? TraiggerRoomState() }

    var body: some View {
        Form {
            Section {
                Text(room.status ?? "Fuera de la sala").font(.headline)
                if room.active == true { protection }
            } footer: {
                Text("Todo va cifrado de extremo a extremo y sin servidor propio. Nada impide filmar la pantalla con otro dispositivo: invita solo a gente de confianza.")
            }
            if room.active != true { outside } else { inside }
        }
        .formStyle(.grouped)
        .onAppear { if name.isEmpty { name = room.name ?? "" } }
    }

    @ViewBuilder private var protection: some View {
        if room.blocks == true {
            Label("Las capturas y grabaciones de este dispositivo salen en negro", systemImage: "lock.shield")
        } else {
            Label("Este sistema no deja bloquear las capturas: se ocultará la sala al grabar y se avisará a todos", systemImage: "eye.trianglebadge.exclamationmark")
                .foregroundStyle(.orange)
        }
        if room.hidden == true { Label("Grabación detectada: sala oculta", systemImage: "record.circle").foregroundStyle(.red) }
    }

    @ViewBuilder private var outside: some View {
        Section("Tu nombre en la sala") {
            TextField("Nombre", text: $name).onSubmit { store.send("room.name", s: name) }
        }
        Section("Crear") {
            Button { store.send("room.name", s: name); store.send("room.create") } label: { Label("Crear sala privada", systemImage: "plus.circle") }
        }
        Section("Unirse") {
            TextField("Pega la invitación traigger://room…", text: $link)
            HStack {
                Button("Pegar") { link = Self.paste() }
                Spacer()
                Button("Entrar") { store.send("room.name", s: name); store.send("room.join", s: link) }.disabled(!link.hasPrefix("traigger://room"))
            }
        }
    }

    @ViewBuilder private var inside: some View {
        if room.host == true {
            Section("Invitación") {
                if let invite = room.invite, !invite.isEmpty {
                    Text(invite).font(.caption.monospaced()).textSelection(.enabled).lineLimit(3)
                    HStack { Button("Copiar") { Self.copy(invite) }; Spacer(); ShareLink(item: invite) { Label("Compartir", systemImage: "square.and.arrow.up") } }
                } else { ProgressView("Preparando la invitación…") }
                TextField("Respuesta de un invitado que no conecta", text: $link)
                Button("Abrir paso") { store.send("room.reply", s: link); link = "" }.disabled(!link.hasPrefix("traigger://reply"))
            }
        } else if let reply = room.reply, !reply.isEmpty, (room.peers ?? []).isEmpty {
            Section("¿No conecta?") {
                Text("Manda esta respuesta al anfitrión para abrir paso entre los dos routers.")
                Text(reply).font(.caption.monospaced()).textSelection(.enabled)
                Button("Copiar respuesta") { Self.copy(reply) }
            }
        }
        Section("Dentro (\((room.peers ?? []).count))") {
            ForEach(room.peers ?? [], id: \.self) { p in
                HStack {
                    Image(systemName: p.live == true ? "face.smiling" : "person")
                    Text(p.name?.isEmpty == false ? p.name! : "Sin nombre")
                    if p.guarded != true { Image(systemName: "exclamationmark.shield").foregroundStyle(.orange).help("Su dispositivo no bloquea las capturas") }
                    Spacer()
                    if room.host == true { Button("Expulsar", role: .destructive) { store.send("room.kick", s: p.id) } }
                }
            }
        }
        if let alerts = room.alerts, !alerts.isEmpty {
            Section("Avisos") { ForEach(alerts, id: \.self) { Text($0).foregroundStyle(.red) } }
        }
        Section { Button("Salir de la sala", role: .destructive) { store.send("room.leave") } }
    }

    static func copy(_ s: String) {
        #if os(macOS)
        NSPasteboard.general.clearContents(); NSPasteboard.general.setString(s, forType: .string)
        #else
        UIPasteboard.general.string = s
        #endif
    }
    static func paste() -> String {
        #if os(macOS)
        return NSPasteboard.general.string(forType: .string) ?? ""
        #else
        return UIPasteboard.general.string ?? ""
        #endif
    }
}
