import ImageIO
import PhotosUI
import SwiftUI
import UniformTypeIdentifiers

// Pantallas «de estudio» de Traigger, iguales en iPhone/iPad, Vision Pro y Traigger Control (Mac):
//  · Fuentes: tarjetas grandes para elegir qué mostrar (vídeo, capturadora, navegador); cada una abre su pantalla con
//    «Explorar» (elegir qué) y «Opciones» (cómo se ve), separadas.
//  · Editor de escena: lienzo grande con capas, guías magnéticas e inspector, para componer lo que se ve y se emite.

// MARK: - Presentación a pantalla completa (hoja grande en Mac y Vision Pro)
extension View {
    @ViewBuilder func studioScreen<Content: View>(isPresented: Binding<Bool>, @ViewBuilder content: @escaping () -> Content) -> some View {
        #if os(iOS)
        fullScreenCover(isPresented: isPresented, content: content)
        #else
        sheet(isPresented: isPresented) { content().frame(minWidth: 900, minHeight: 680) }
        #endif
    }
    // Ventana centrada que no ocupa toda la pantalla (configuración de cada fuente). En iPad es una hoja en el centro
    // con Traigger visible alrededor; en iPhone, una hoja que se cierra deslizando hacia abajo.
    @ViewBuilder func studioModal<Content: View>(isPresented: Binding<Bool>, @ViewBuilder content: @escaping () -> Content) -> some View {
        #if os(iOS)
        sheet(isPresented: isPresented) {
            if #available(iOS 18.0, *) { content().presentationSizing(.page) } else { content() }
        }
        #else
        sheet(isPresented: isPresented) { content().frame(minWidth: 720, idealWidth: 780, minHeight: 560, idealHeight: 620) }
        #endif
    }
}

// Barra superior común: icono, título y «Listo».
private struct StudioHeader<Trailing: View>: View {
    let icon: String, title: String, tint: Color
    var close: () -> Void
    @ViewBuilder var trailing: Trailing
    var body: some View {
        HStack(spacing: 12) {
            Image(systemName: icon).font(.title2).foregroundStyle(.white).frame(width: 44, height: 44)
                .background(LinearGradient(colors: [tint, tint.opacity(0.7)], startPoint: .topLeading, endPoint: .bottomTrailing), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
            Text(title).font(.title2.bold())
            Spacer()
            trailing
            Button("Listo", action: close).buttonStyle(.borderedProminent)
        }
        .padding(.horizontal, 20).padding(.vertical, 14)
    }
}

// MARK: - Pestaña Fuentes
struct SourcesTab: View {
    @ObservedObject var store: TraiggerStore
    @ObservedObject var library: TraiggerLibrary
    @State private var open: String?
    @State private var editor = false
    var body: some View {
        let st = store.state
        Page {
            VStack(alignment: .leading, spacing: 4) {
                Text("¿Qué quieres mostrar?").font(.title2.bold())
                Text("Elige una fuente. Aparece detrás de Traigger, en su propia ventana o en lo que compartas y emitas.").font(.callout).foregroundStyle(.secondary)
            }
            LazyVGrid(columns: [GridItem(.adaptive(minimum: 150), spacing: 12)], spacing: 12) {
                SourceCard(icon: "film", title: "Vídeo", tint: .blue,
                           status: st.moviePlaying == true ? (st.movieTitle ?? "Reproduciendo") : "Películas, fototeca o tu NAS",
                           live: st.moviePlaying == true) { open = "video" }
                if st.captureAvailable == true || st.platform == "VisionOS" {
                    SourceCard(icon: "cable.connector", title: "Capturadora", tint: .orange,
                               status: st.captureOn == true ? "Capturando" : st.platform == "VisionOS" ? "Recibe la del iPad o el Mac" : "Consola o cámara por HDMI",
                               live: st.captureOn == true) { open = "hdmi" }
                }
                SourceCard(icon: "globe", title: "Navegador", tint: .teal,
                           status: (st.webTitle?.isEmpty == false ? st.webTitle! : "Webs, vídeos, chats…"),
                           live: st.webUrl?.isEmpty == false) { open = "web" }
            }
            Button { editor = true } label: {
                HStack(spacing: 14) {
                    Image(systemName: "rectangle.3.group").font(.title2)
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Editor de escena").font(.headline)
                        Text("Coloca a Traigger y cada fuente donde quieras").font(.caption).foregroundStyle(.secondary)
                    }
                    Spacer()
                    Image(systemName: "chevron.right").foregroundStyle(.secondary)
                }
                .padding(16).frame(maxWidth: .infinity)
                .background(Color.purple.opacity(0.15), in: RoundedRectangle(cornerRadius: 18, style: .continuous))
            }
            .buttonStyle(.plain)
        }
        .studioModal(isPresented: Binding(get: { open != nil }, set: { if !$0 { open = nil } })) {
            SourceScreen(kind: open ?? "video", store: store, library: library) { open = nil }
        }
        .studioScreen(isPresented: $editor) { SceneEditor(store: store) { editor = false } }
    }
}

private struct SourceCard: View {
    let icon: String, title: String, tint: Color, status: String, live: Bool
    let action: () -> Void
    var body: some View {
        Button(action: action) {
            VStack(alignment: .leading, spacing: 10) {
                HStack {
                    Image(systemName: icon).font(.title).foregroundStyle(.white)
                    Spacer()
                    if live {
                        Text("EN USO").font(.caption2.bold()).padding(.horizontal, 7).padding(.vertical, 3)
                            .background(.white.opacity(0.9), in: Capsule()).foregroundStyle(tint)
                    }
                }
                Spacer(minLength: 6)
                Text(title).font(.headline).foregroundStyle(.white)
                Text(status).font(.caption).foregroundStyle(.white.opacity(0.85)).lineLimit(2)
            }
            .padding(16).frame(maxWidth: .infinity, minHeight: 140, alignment: .leading)
            .background(LinearGradient(colors: [tint, tint.opacity(0.7)], startPoint: .topLeading, endPoint: .bottomTrailing), in: RoundedRectangle(cornerRadius: 20, style: .continuous))
        }
        .buttonStyle(.plain)
    }
}

// MARK: - Pantalla de cada fuente: «Explorar» y «Opciones» separadas
struct SourceScreen: View {
    let kind: String
    @ObservedObject var store: TraiggerStore
    @ObservedObject var library: TraiggerLibrary
    var close: () -> Void
    @State private var page = "browse"
    private var info: (String, String, Color) {
        switch kind {
        case "hdmi": ("cable.connector", "Capturadora", .orange)
        case "web": ("globe", "Navegador", .teal)
        default: ("film", "Vídeo", .blue)
        }
    }
    var body: some View {
        let st = store.state
        VStack(spacing: 0) {
            StudioHeader(icon: info.0, title: info.1, tint: info.2, close: close) {
                if kind == "video" {
                    Picker("", selection: $page) { Text("Explorar").tag("browse"); Text("Opciones").tag("options") }
                        .pickerStyle(.segmented).frame(width: 240)
                }
            }
            Divider()
            Group {
                switch kind {
                case "hdmi": Page { HDMISection(store: store) }
                case "web":
                    Page {
                        Button { store.send("web.show") } label: { Label("Abrir el navegador", systemImage: "safari").frame(maxWidth: .infinity) }
                            .buttonStyle(.borderedProminent).controlSize(.large)
                    }
                    WebTab(store: store)
                default:
                    if page == "browse" { CinemaTab(store: store, library: library, browseOnly: true) }
                    else if st.moviePlaying == true { Page { NowPlaying(store: store) } }
                    else {
                        EmptyHint(icon: "film", title: "Aún no hay nada reproduciéndose", text: "Elige un vídeo en «Explorar»; aquí podrás cambiar el idioma, los subtítulos, el tamaño y dónde se ve.") { page = "browse" }
                    }
                }
            }
            .frame(maxHeight: .infinity, alignment: .top)
        }
        .background(.background)
        // Al empezar un vídeo, se pasa solo a sus opciones.
        .onChange(of: st.moviePlaying ?? false) { playing in if playing && kind == "video" { page = "options" } }
    }
}

private struct EmptyHint: View {
    let icon: String, title: String, text: String
    var action: (() -> Void)?
    var body: some View {
        VStack(spacing: 14) {
            Image(systemName: icon).font(.system(size: 46)).foregroundStyle(.secondary)
            Text(title).font(.title3.bold())
            Text(text).multilineTextAlignment(.center).foregroundStyle(.secondary).frame(maxWidth: 420)
            if let action { Button("Ir a Explorar", action: action).buttonStyle(.bordered) }
        }
        .padding(40).frame(maxWidth: .infinity, maxHeight: .infinity)
    }
}

// MARK: - Editor de escena
struct SceneEditor: View {
    @ObservedObject var store: TraiggerStore
    var close: () -> Void
    @State private var selected = "avatar"
    @State private var live: [String: CGRect] = [:]
    @State private var start: [String: CGRect] = [:]
    @State private var guides: (x: CGFloat?, y: CGFloat?) = (nil, nil)
    @State private var locked: Set<String> = []
    @State private var safeAreas = true
    @State private var sceneName = ""
    // Formato del lienzo: la salida 16:9 (lo que se emite, se comparte y ve la cámara «Traigger»), vertical o la pantalla.
    @AppStorage("traigger.editor.format") private var format = "16:9"
    private var canvasAspect: Double {
        switch format { case "9:16": 9.0 / 16.0; case "screen": max(0.3, store.state.screenAspect ?? 16.0 / 9.0); default: 16.0 / 9.0 }
    }
    private let layers: [(String, String, String, Color)] = [("avatar", "Traigger", "pawprint.fill", .pink), ("capture", "Capturadora", "cable.connector", .orange), ("movie", "Vídeo", "film", .blue)]

    private func rect(_ key: String) -> CGRect {
        if let r = live[key] { return r }
        let v = key == "avatar" ? store.state.layerAvatar : key == "movie" ? store.state.layerMovie : store.state.layerCapture
        guard let v, v.count == 4 else { return CGRect(x: 0, y: 0, width: 1, height: 1) }
        return CGRect(x: v[0], y: v[1], width: v[2], height: v[3])
    }
    private func visible(_ key: String) -> Bool {
        let st = store.state
        switch key {
        case "avatar": return st.avatarHidden != true
        case "movie": return st.movieBackground != false
        default: return st.captureBackground != false
        }
    }
    private func setVisible(_ key: String, _ on: Bool) {
        switch key {
        case "avatar": store.send("avatarHidden", b: !on)
        case "movie": store.send("movie.background", b: on)
        default: store.send("capture.background", b: on)
        }
    }
    private func send(_ key: String, _ r: CGRect) {
        live[key] = r
        // La ventana para compartir de Vision Pro (y el modo compartir) usan la misma colocación de Traigger.
        if key == "avatar" {
            UserDefaults.standard.set(Double(r.midX), forKey: "traigger.share.x")
            UserDefaults.standard.set(Double(r.midY), forKey: "traigger.share.y")
            UserDefaults.standard.set(Double(r.height), forKey: "traigger.share.size")
        }
        store.send("layer.rect", s: String(format: "%@|%.4f,%.4f,%.4f,%.4f", key, r.minX, r.minY, r.width, r.height))
    }

    var body: some View {
        VStack(spacing: 0) {
            StudioHeader(icon: "rectangle.3.group", title: "Editor de escena", tint: .purple, close: close) {
                Picker("Formato", selection: $format) {
                    Text("16:9").tag("16:9"); Text("Vertical").tag("9:16"); Text("Pantalla").tag("screen")
                }.pickerStyle(.segmented).frame(width: 240)
                Toggle("Guías", isOn: $safeAreas).toggleStyle(.button)
                Button("Restablecer") { live = [:]; store.send("layer.reset") }
            }
            Divider()
            GeometryReader { geometry in
                let wide = geometry.size.width > 760
                if wide {
                    HStack(spacing: 0) { canvas.padding(20).frame(maxWidth: .infinity, maxHeight: .infinity); Divider(); sidebar.frame(width: 320) }
                } else {
                    VStack(spacing: 0) { canvas.padding(20).frame(maxWidth: .infinity, maxHeight: .infinity); Divider(); sidebar.frame(maxHeight: 360) }
                }
            }
        }
        .background(.background)
    }

    // Lienzo: la pantalla en grande. Arrastrar mueve, la esquina escala (sin deformar); se ajusta a bordes y centro.
    private var canvas: some View {
        let aspect = canvasAspect
        return GeometryReader { geometry in
            let size = geometry.size
            ZStack(alignment: .topLeading) {
                RoundedRectangle(cornerRadius: 14).fill(Color.black.opacity(0.85))
                // Zonas seguras: lo que queda dentro de un 16:9 y de un 9:16 centrados (emisión horizontal y vertical).
                if safeAreas && format != "9:16" { safeArea(9.0 / 16.0, size, "9:16") }
                if safeAreas && format == "9:16" { safeArea(1, size, "1:1") }
                ForEach(layers.reversed(), id: \.0) { layer in layerBox(layer, size) }
                if let x = guides.x { Rectangle().fill(Color.yellow).frame(width: 1, height: size.height).position(x: x * size.width, y: size.height / 2) }
                if let y = guides.y { Rectangle().fill(Color.yellow).frame(width: size.width, height: 1).position(x: size.width / 2, y: y * size.height) }
            }
            .contentShape(Rectangle())
        }
        .aspectRatio(aspect, contentMode: .fit)
    }
    private func safeArea(_ ratio: Double, _ size: CGSize, _ label: String) -> some View {
        let canvasRatio = size.width / max(1, size.height)
        let w = ratio < canvasRatio ? size.height * ratio : size.width, h = w / ratio
        return RoundedRectangle(cornerRadius: 4).stroke(Color.white.opacity(0.25), style: StrokeStyle(lineWidth: 1, dash: [6, 5]))
            .frame(width: w, height: h).overlay(alignment: .topLeading) { Text(label).font(.caption2).foregroundStyle(.white.opacity(0.4)).padding(4) }
            .position(x: size.width / 2, y: size.height / 2)
    }
    private func layerBox(_ layer: (String, String, String, Color), _ size: CGSize) -> some View {
        let r = rect(layer.0), isSelected = selected == layer.0, shown = visible(layer.0)
        let frame = CGRect(x: r.minX * size.width, y: r.minY * size.height, width: r.width * size.width, height: r.height * size.height)
        return ZStack(alignment: .bottomTrailing) {
            RoundedRectangle(cornerRadius: 8).fill(layer.3.opacity(shown ? 0.25 : 0.06))
                .overlay(RoundedRectangle(cornerRadius: 8).stroke(layer.3, style: StrokeStyle(lineWidth: isSelected ? 3 : 1.5, dash: shown ? [] : [5, 4])))
                .overlay { Label(layer.1, systemImage: layer.2).font(.caption.bold()).foregroundStyle(.white).opacity(shown ? 1 : 0.5) }
            if isSelected && !locked.contains(layer.0) {
                Image(systemName: "arrow.up.left.and.arrow.down.right").font(.caption.bold()).foregroundStyle(.white)
                    .frame(width: 30, height: 30).background(layer.3, in: Circle()).offset(x: 10, y: 10)
                    .gesture(drag(layer.0, size, resize: true))
            }
        }
        .frame(width: max(14, frame.width), height: max(14, frame.height))
        .position(x: frame.midX, y: frame.midY)
        .onTapGesture { selected = layer.0 }
        .gesture(locked.contains(layer.0) ? nil : drag(layer.0, size, resize: false))
    }
    // Ajuste magnético: bordes y centro de la pantalla (a menos de un 2 %), con la guía amarilla a la vista.
    private func snap(_ value: CGFloat, _ targets: [CGFloat]) -> (CGFloat, CGFloat?) {
        for t in targets where abs(value - t) < 0.02 { return (t, t) }
        return (value, nil)
    }
    private func drag(_ key: String, _ size: CGSize, resize: Bool) -> some Gesture {
        DragGesture(minimumDistance: 1)
            .onChanged { value in
                selected = key
                let base = start[key] ?? rect(key); start[key] = base
                var r = base
                let dx = value.translation.width / size.width, dy = value.translation.height / size.height
                if resize {
                    var factor = max(0.08, (base.width + dx) / max(0.01, base.width))
                    let (right, gx) = snap(base.minX + base.width * factor, [0.5, 1])
                    if gx != nil { factor = (right - base.minX) / base.width }
                    r.size = CGSize(width: base.width * factor, height: base.height * factor)
                    guides = (gx, nil)
                } else {
                    let (cx, gx) = snap(base.midX + dx, [0.5]), (cy, gy) = snap(base.midY + dy, [0.5])
                    var x = cx - base.width / 2, y = cy - base.height / 2
                    var ex: CGFloat? = gx, ey: CGFloat? = gy
                    if gx == nil { let (l, g1) = snap(x, [0]); let (rr, g2) = snap(x + base.width, [1]); if g1 != nil { x = l; ex = 0 } else if g2 != nil { x = rr - base.width; ex = 1 } }
                    if gy == nil { let (t, g1) = snap(y, [0]); let (b, g2) = snap(y + base.height, [1]); if g1 != nil { y = t; ey = 0 } else if g2 != nil { y = b - base.height; ey = 1 } }
                    r.origin = CGPoint(x: x, y: y)
                    guides = (ex, ey)
                }
                send(key, r)
            }
            .onEnded { _ in start[key] = nil; guides = (nil, nil); DispatchQueue.main.asyncAfter(deadline: .now() + 0.6) { live[key] = nil } }
    }

    // Capas e inspector.
    private var sidebar: some View {
        let st = store.state
        return ScrollView {
            VStack(alignment: .leading, spacing: 18) {
                Text(format == "16:9" ? "Estás viendo la imagen que se emite, se comparte y recibe la cámara «Traigger»." : format == "9:16" ? "Vista vertical (para directos en vertical)." : "Vista con la forma de esta pantalla.")
                    .font(.caption).foregroundStyle(.secondary)
                Text("Capas").font(.headline)
                VStack(spacing: 6) {
                    ForEach(layers, id: \.0) { layer in
                        HStack(spacing: 10) {
                            Image(systemName: layer.2).foregroundStyle(layer.3).frame(width: 24)
                            Text(layer.1).fontWeight(selected == layer.0 ? .semibold : .regular)
                            Spacer()
                            Button { if locked.contains(layer.0) { locked.remove(layer.0) } else { locked.insert(layer.0) } } label: {
                                Image(systemName: locked.contains(layer.0) ? "lock.fill" : "lock.open").foregroundStyle(.secondary)
                            }.buttonStyle(.plain).help("Bloquear")
                            Button { setVisible(layer.0, !visible(layer.0)) } label: {
                                Image(systemName: visible(layer.0) ? "eye" : "eye.slash").foregroundStyle(visible(layer.0) ? .primary : .secondary)
                            }.buttonStyle(.plain).help("Mostrar u ocultar")
                        }
                        .padding(10)
                        .background(selected == layer.0 ? layer.3.opacity(0.18) : Color.secondary.opacity(0.08), in: RoundedRectangle(cornerRadius: 10, style: .continuous))
                        .contentShape(Rectangle())
                        .onTapGesture { selected = layer.0 }
                    }
                }
                Toggle("Capturadora delante del vídeo", isOn: Binding(get: { st.captureFront ?? false }, set: { store.send("capture.front", b: $0) }))

                Divider()
                Text(layers.first { $0.0 == selected }?.1 ?? "").font(.headline)
                let r = rect(selected)
                HStack {
                    quick("Centrar", "plus.viewfinder") { var n = r; n.origin = CGPoint(x: 0.5 - r.width / 2, y: 0.5 - r.height / 2); send(selected, n) }
                    quick("Llenar", "arrow.up.left.and.arrow.down.right") { send(selected, CGRect(x: 0, y: 0, width: 1, height: 1)) }
                }
                HStack {
                    quick("Izquierda", "rectangle.lefthalf.filled") { send(selected, CGRect(x: 0, y: 0, width: 0.5, height: 1)) }
                    quick("Derecha", "rectangle.righthalf.filled") { send(selected, CGRect(x: 0.5, y: 0, width: 0.5, height: 1)) }
                }
                if selected == "avatar" {
                    HStack {
                        quick("Esquina", "rectangle.inset.bottomright.filled") { send("avatar", CGRect(x: 0.72, y: 0.55, width: 0.26, height: 0.43)) }
                        quick("Abajo", "rectangle.bottomhalf.filled") { send("avatar", CGRect(x: 0.3, y: 0.45, width: 0.4, height: 0.55)) }
                    }
                }
                field("Horizontal", r.minX, -0.5...1) { var n = r; n.origin.x = $0; send(selected, n) }
                field("Vertical", r.minY, -0.5...1) { var n = r; n.origin.y = $0; send(selected, n) }
                field("Tamaño", r.width, 0.05...1.5) { value in
                    let k = value / max(0.01, r.width); send(selected, CGRect(x: r.minX, y: r.minY, width: r.width * k, height: r.height * k))
                }
                if selected == "movie" { field("Opacidad", CGFloat(st.movieOpacity ?? 1), 0.2...1) { store.send("movie.opacity", f: Double($0)) } }
                if selected == "capture" { field("Opacidad", CGFloat(st.captureOpacity ?? 1), 0...1) { store.send("capture.opacity", f: Double($0)) } }

                Divider()
                Text("Guardar como escena").font(.headline)
                HStack {
                    TextField("Nombre", text: $sceneName).textFieldStyle(.roundedBorder)
                    Button("Guardar") { store.send("scene.save", s: sceneName); sceneName = "" }
                        .buttonStyle(.borderedProminent).disabled(sceneName.trimmingCharacters(in: .whitespaces).isEmpty)
                }
                Text("La encontrarás en Directo → Escenas, para cambiar a ella con un toque.").font(.caption).foregroundStyle(.secondary)
            }
            .padding(20)
        }
    }
    private func quick(_ title: String, _ icon: String, _ action: @escaping () -> Void) -> some View {
        Button(action: action) { Label(title, systemImage: icon).frame(maxWidth: .infinity) }.buttonStyle(.bordered).disabled(locked.contains(selected))
    }
    private func field(_ title: String, _ value: CGFloat, _ range: ClosedRange<CGFloat>, _ set: @escaping (CGFloat) -> Void) -> some View {
        HStack {
            Text(title).frame(width: 90, alignment: .leading)
            Slider(value: Binding(get: { min(max(value, range.lowerBound), range.upperBound) }, set: set), in: range).disabled(locked.contains(selected))
            Text("\(Int((value * 100).rounded())) %").monospacedDigit().font(.caption).frame(width: 50, alignment: .trailing)
        }
    }
}

// MARK: - Personajes (paquetes de personaje)
// Traigger y los personajes que hayas importado. Cambiar de personaje reinicia el estudio con él.
struct CharactersSection: View {
    @ObservedObject var store: TraiggerStore
    @State private var importing = false
    @State private var confirm: TraiggerCharacter?
    @State private var confirmOutfit: TraiggerOutfit?
    var body: some View {
        let st = store.state, current = st.character ?? ""
        VStack(alignment: .leading, spacing: 10) {
            HStack {
                Text("Personaje").font(.headline)
                Spacer()
                Button { importing = true } label: { Label("Importar…", systemImage: "square.and.arrow.down") }
            }
            ScrollView(.horizontal, showsIndicators: false) {
                HStack(spacing: 12) {
                    ForEach(st.characters ?? [], id: \.self) { character in
                        let active = (character.path ?? "") == current
                        Button { if !active { confirm = character } } label: {
                            VStack(spacing: 6) {
                                preview(character).frame(width: 96, height: 110)
                                    .background(Color.secondary.opacity(0.12), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                                    .overlay(RoundedRectangle(cornerRadius: 14).stroke(active ? Color.accentColor : .clear, lineWidth: 3))
                                Text(character.name ?? "").font(.caption.bold()).lineLimit(1)
                                Text(active ? "En uso" : (character.author ?? "")).font(.caption2).foregroundStyle(active ? Color.accentColor : .secondary).lineLimit(1)
                            }
                            .frame(width: 104)
                        }
                        .buttonStyle(.plain)
                        .contextMenu {
                            if character.builtIn != true { Button("Borrar", role: .destructive) { store.send("character.delete", s: character.path ?? "") } }
                            if let license = character.license, !license.isEmpty { Text("Licencia: " + license) }
                        }
                    }
                }
            }
            if current == "3d:PerridanCustom", st.shirtDesign?.isEmpty == false { KouShirtEditor(store: store) }
            ClothesColorSection(store: store, kou: current == "3d:PerridanCustom")
            // Outfits del personaje en uso: la misma cara, pelo, orejas y cola con otra ropa (y sus opciones).
            if let outfits = st.outfits, outfits.count > 1 {
                Text("Outfit").font(.headline).padding(.top, 4)
                ScrollView(.horizontal, showsIndicators: false) {
                    HStack(spacing: 12) {
                        ForEach(outfits, id: \.self) { outfit in
                            let active = (outfit.id ?? "") == (st.outfit ?? "")
                            Button { if !active { confirmOutfit = outfit } } label: {
                                VStack(spacing: 6) {
                                    outfitPreview(outfit).frame(width: 84, height: 96)
                                        .background(Color.secondary.opacity(0.12), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                                        .overlay(RoundedRectangle(cornerRadius: 14).stroke(active ? Color.accentColor : .clear, lineWidth: 3))
                                    Text(outfit.name ?? "").font(.caption.bold()).lineLimit(1)
                                    if active { Text("Puesto").font(.caption2).foregroundStyle(Color.accentColor) }
                                }
                                .frame(width: 92)
                            }
                            .buttonStyle(.plain)
                        }
                    }
                }
                ForEach(st.outfitOptions ?? [], id: \.self) { option in
                    Toggle(option.label ?? "", isOn: Binding(get: { option.on ?? false }, set: { store.send("outfit.option", b: $0, s: option.id ?? "") }))
                }
                if !(st.outfitOptions ?? []).isEmpty { Text("Cambiar el outfit o sus opciones reinicia el estudio un momento.").font(.caption2).foregroundStyle(.secondary) }
            }
            if let message = st.characterMessage, !message.isEmpty { Text(message).font(.caption).foregroundStyle(.secondary) }
            Text("Importa un paquete de personaje (carpeta o .zip/.traigger) hecho por ti o por otro creador. Cómo crear el tuyo: docs/PAQUETES_DE_PERSONAJE.md en el repositorio.")
                .font(.caption).foregroundStyle(.secondary)
        }
        .fileImporter(isPresented: $importing, allowedContentTypes: [.folder, .zip, .data]) { result in
            guard case .success(let url) = result, let copy = TraiggerMediaStore.copy(url, folder: "Importar") else { return }
            store.send("character.import", s: copy)
        }
        .alert("¿Cambiar a «\(confirm?.name ?? "")»?", isPresented: Binding(get: { confirm != nil }, set: { if !$0 { confirm = nil } })) {
            Button("Cambiar") { store.send("character.load", s: confirm?.path ?? ""); confirm = nil }
            Button("Cancelar", role: .cancel) { confirm = nil }
        } message: { Text("El estudio se reinicia con el nuevo personaje (la película o el directo en curso se detienen).") }
        .alert("¿Ponerse el outfit «\(confirmOutfit?.name ?? "")»?", isPresented: Binding(get: { confirmOutfit != nil }, set: { if !$0 { confirmOutfit = nil } })) {
            Button("Cambiar") { store.send("outfit.select", s: confirmOutfit?.id ?? ""); confirmOutfit = nil }
            Button("Cancelar", role: .cancel) { confirmOutfit = nil }
        } message: { Text("El estudio se reinicia un momento con la ropa nueva.") }
    }
    @ViewBuilder private func outfitPreview(_ outfit: TraiggerOutfit) -> some View {
        #if os(macOS)
        if let path = outfit.preview, !path.isEmpty, let image = NSImage(contentsOfFile: path) { Image(nsImage: image).resizable().scaledToFit().padding(6) }
        else { Image(systemName: "tshirt.fill").font(.largeTitle).foregroundStyle(.secondary) }
        #else
        if let path = outfit.preview, !path.isEmpty, let image = UIImage(contentsOfFile: path) { Image(uiImage: image).resizable().scaledToFit().padding(6) }
        else { Image(systemName: "tshirt.fill").font(.largeTitle).foregroundStyle(.secondary) }
        #endif
    }
    @ViewBuilder private func preview(_ character: TraiggerCharacter) -> some View {
        #if os(macOS)
        if let path = character.preview, !path.isEmpty, let image = NSImage(contentsOfFile: path) { Image(nsImage: image).resizable().scaledToFit().padding(6) }
        else { Image(systemName: character.builtIn == true ? "pawprint.fill" : "person.crop.square").font(.largeTitle).foregroundStyle(.secondary) }
        #else
        if let path = character.preview, !path.isEmpty, let image = UIImage(contentsOfFile: path) { Image(uiImage: image).resizable().scaledToFit().padding(6) }
        else { Image(systemName: character.builtIn == true ? "pawprint.fill" : "person.crop.square").font(.largeTitle).foregroundStyle(.secondary) }
        #endif
    }
}

// El dibujo se pega a la camiseta sin recargar la escena ni cambiar el personaje.
private struct KouShirtEditor: View {
    @ObservedObject var store: TraiggerStore
    @State private var choosing = false
    @State private var message = ""
    @State private var size = 1.0
    @State private var horizontal = 0.0
    @State private var tint = 0x4A80AD
    @State private var height = 0.0
    @State private var loading = false
    @State private var deleting: String?

    var body: some View {
        let st = store.state
        VStack(alignment: .leading, spacing: 10) {
            Label("Camiseta", systemImage: "tshirt").font(.headline)
            // Usar RGB también en el panel de Mac, que se comunica con Unity por JSON.
            DisclosureGroup {
                ForEach([16,8,0], id: \.self) { shift in
                    HStack {
                        Text(shift == 16 ? "Rojo" : shift == 8 ? "Verde" : "Azul")
                        Slider(value: Binding(get: { Double((tint >> shift) & 255) }, set: { v in
                            tint = (tint & ~(255 << shift)) | (Int(v) << shift)
                        }), in: 0...255, step: 1)
                    }
                }
                Button("Azul original") { tint = 0x4A80AD }
            } label: {
                HStack {
                    Circle().fill(Color(red: Double(tint >> 16)/255, green: Double((tint >> 8) & 255)/255, blue: Double(tint & 255)/255))
                        .frame(width: 16, height: 16).overlay(Circle().stroke(.secondary))
                    Text("Color de la camiseta")
                }
            }
            Picker("Estampado", selection: Binding(get: { st.shirtDesign ?? "plain" },
                set: { store.send("shirt.design", s: $0) })) {
                Text("Lisa").tag("plain")
                Text("Huella").tag("paw")
                if st.shirtImage == true { Text("Mi dibujo").tag("custom") }
            }.pickerStyle(.segmented)
            // Decals guardados: tocar para ponérselo; mantener pulsado (o clic derecho) para borrarlo.
            let decals = st.shirtDecals ?? []
            if !decals.isEmpty {
                Text("Mis decals").font(.subheadline.bold())
                ScrollView(.horizontal, showsIndicators: false) {
                    HStack(spacing: 10) {
                        ForEach(decals, id: \.self) { path in
                            let name = (path as NSString).lastPathComponent
                            let active = st.shirtDesign == "custom" && name == (st.shirtDecal ?? "")
                            Button { store.send("shirt.decal", s: name) } label: {
                                decalThumbnail(path)
                                    .frame(width: 72, height: 72)
                                    .background(Color.secondary.opacity(0.12), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
                                    .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).stroke(active ? Color.accentColor : .clear, lineWidth: 3))
                            }
                            .buttonStyle(.plain)
                            .accessibilityLabel(active ? "Decal puesto" : "Ponerse este decal")
                            .contextMenu {
                                Button("Ponérmelo") { store.send("shirt.decal", s: name) }
                                Button("Borrar", role: .destructive) { deleting = name }
                            }
                        }
                    }
                    .padding(.vertical, 2)
                }
            }
            HStack {
                if #available(iOS 16.0, macOS 13.0, *) {
                    DecalPhotoButton(loading: $loading) { data in importDecal(data: data) }
                }
                Button { choosing = true } label: { Label("Archivos…", systemImage: "folder") }
                if loading { ProgressView().controlSize(.small) }
            }
            .buttonStyle(.bordered)
            Text("Cada imagen que añadas se guarda en «Mis decals». PNG o JPG; usa un PNG transparente para que se vea la tela alrededor.")
                .font(.caption).foregroundStyle(.secondary)
            if let error = message.isEmpty ? st.shirtError : message, !error.isEmpty {
                Text(error).font(.caption).foregroundStyle(.red)
            }
            if st.shirtDesign != "plain" {
                HStack {
                    Text("Tamaño")
                    Slider(value: $size, in: 0.5...2, step: 0.01).accessibilityLabel("Tamaño del estampado")
                    Text(size.formatted(.percent.precision(.fractionLength(0)))).monospacedDigit()
                }
                HStack {
                    Text("Altura")
                    Slider(value: $height, in: -1...1, step: 0.01).accessibilityLabel("Altura del estampado")
                    Button("Centrar") { horizontal = 0; height = 0 }
                }
                HStack {
                    Text("Horizontal")
                    Slider(value: $horizontal, in: -1...1, step: 0.01)
                }
            }
        }
        .onAppear { size = st.shirtSize ?? 1; height = st.shirtHeight ?? 0; horizontal = st.shirtX ?? 0; tint = st.shirtColor ?? 0x4A80AD }
        .onChange(of: horizontal) { _ in fit() }
        .onChange(of: tint) { value in store.send("shirt.color", i: value) }
        .onChange(of: size) { _ in fit() }
        .onChange(of: height) { _ in fit() }
        .fileImporter(isPresented: $choosing, allowedContentTypes: [.png, .jpeg, .heic]) { result in
            guard case .success(let url) = result else { return }
            // El permiso solo dura mientras leemos el archivo. Unity guarda su propia copia.
            let scoped = url.startAccessingSecurityScopedResource()
            defer { if scoped { url.stopAccessingSecurityScopedResource() } }
            importDecal(source: CGImageSourceCreateWithURL(url as CFURL, nil))
        }
        .alert("¿Borrar este decal?", isPresented: Binding(get: { deleting != nil }, set: { if !$0 { deleting = nil } })) {
            Button("Borrar", role: .destructive) { if let name = deleting { store.send("shirt.decal.delete", s: name) }; deleting = nil }
            Button("Cancelar", role: .cancel) { deleting = nil }
        } message: { Text("Se quita de «Mis decals». Si lo llevas puesto, la camiseta vuelve a ser lisa.") }
    }

    private func importDecal(data: Data) { importDecal(source: CGImageSourceCreateWithData(data as CFData, nil)) }

    // Se reduce a 1536 px como máximo y se pasa a PNG (Unity no lee HEIC). Unity lo guarda en la biblioteca.
    private func importDecal(source: CGImageSource?) {
        message = ""
        let options: [CFString: Any] = [kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceCreateThumbnailWithTransform: true, kCGImageSourceThumbnailMaxPixelSize: 1536]
        let target = FileManager.default.temporaryDirectory.appendingPathComponent("Kou-Print.png")
        guard let source, let image = CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary),
              let destination = CGImageDestinationCreateWithURL(target as CFURL, UTType.png.identifier as CFString, 1, nil)
        else { message = "No se pudo leer la imagen."; return }
        CGImageDestinationAddImage(destination, image, nil)
        guard CGImageDestinationFinalize(destination) else { message = "No se pudo preparar la imagen."; return }
        store.send("shirt.import", s: target.path)
    }

    @ViewBuilder private func decalThumbnail(_ path: String) -> some View {
        #if os(macOS)
        if let image = NSImage(contentsOfFile: path) { Image(nsImage: image).resizable().scaledToFit().padding(6) }
        else { Image(systemName: "photo").foregroundStyle(.secondary) }
        #else
        if let image = UIImage(contentsOfFile: path) { Image(uiImage: image).resizable().scaledToFit().padding(6) }
        else { Image(systemName: "photo").foregroundStyle(.secondary) }
        #endif
    }

    private func fit() {
        store.send("shirt.fit", i: Int((height * 100).rounded()), f: size, s: String(Int((horizontal * 100).rounded())))
    }
}

// Elegir el decal en la fototeca. Llega como datos (JPG, PNG o HEIC) y se convierte a PNG.
@available(iOS 16.0, macOS 13.0, *)
private struct DecalPhotoButton: View {
    @Binding var loading: Bool
    var failed: () -> Void = {}
    let picked: (Data) -> Void
    @State private var item: PhotosPickerItem?
    var body: some View {
        PhotosPicker(selection: $item, matching: .images) { Label("Fototeca…", systemImage: "photo.on.rectangle") }
            .onChange(of: item) { value in
                guard let value else { return }
                loading = true
                Task {
                    let data = try? await value.loadTransferable(type: Data.self)
                    await MainActor.run { loading = false; item = nil; if let data { picked(data) } else { failed() } }
                }
            }
    }
}

// Cada prenda conserva sus ajustes aunque se cambie de pestaña o se cierre la aplicación.
private struct FabricEditor: View {
    @ObservedObject var store: TraiggerStore
    let part: Int
    @State private var choosing = false
    @State private var loading = false
    @State private var message = ""
    @State private var deleting: String?
    private var selected: FabricState? {
        guard let items = store.state.fabrics, items.indices.contains(part) else { return nil }
        return items[part]
    }
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack {
                if #available(iOS 16.0, macOS 13.0, *) {
                    DecalPhotoButton(loading: $loading, failed: { message = "No se pudo leer la foto." }) { data in
                        prepare(CGImageSourceCreateWithData(data as CFData, nil))
                    }
                }
                Button { choosing = true } label: { Label("Archivos…", systemImage: "folder") }
                if loading { ProgressView() }
            }.buttonStyle(.bordered).disabled(loading)
            let files = store.state.fabricFiles ?? []
            if !files.isEmpty {
                Text("Mis texturas").font(.subheadline.bold())
                ScrollView(.horizontal, showsIndicators: false) {
                    LazyHStack(spacing: 10) {
                        ForEach(files, id: \.self) { path in
                            let name = (path as NSString).lastPathComponent
                            let active = name == selected?.name
                            Button { message = ""; store.send("fabric.use", i: part, s: name) } label: {
                                FabricThumbnail(path: path).frame(width: 68, height: 68)
                                    .background(Color.secondary.opacity(0.12))
                                    .clipShape(RoundedRectangle(cornerRadius: 10))
                                    .overlay(RoundedRectangle(cornerRadius: 10).stroke(active ? Color.accentColor : .clear, lineWidth: 3))
                            }.buttonStyle(.plain)
                            .accessibilityLabel(active ? "Textura puesta" : "Aplicar textura")
                            .contextMenu { Button("Borrar de Mis texturas", role: .destructive) { deleting = name } }
                        }
                    }.padding(3)
                }.frame(height: 76)
            }
            if let f = selected, !f.name.isEmpty {
                Toggle("Repetir por toda la prenda", isOn: Binding(get: { f.repeat }, set: { store.send("fabric.repeat", i: part, b: $0) }))
                slider("Tamaño", "size", f.size, 0.2...4)
                slider("Horizontal", "x", f.x, -1...1)
                slider("Vertical", "y", f.y, -1...1)
                HStack {
                    Button("Restablecer ajuste") { store.send("fabric.center", i: part) }
                    Button("Quitar textura") { store.send("fabric.clear", i: part) }
                }.buttonStyle(.bordered)
            }
            Text("Al importar se guarda una copia en este dispositivo. Las zonas transparentes dejan ver el color de la prenda.").font(.caption).foregroundStyle(.secondary)
            if let error = message.isEmpty ? store.state.fabricError : message, !error.isEmpty {
                Text(error).font(.caption).foregroundStyle(.red)
            }
        }
        .fileImporter(isPresented: $choosing, allowedContentTypes: [.image]) { result in
            guard case .success(let url) = result else { return }
            let access = url.startAccessingSecurityScopedResource()
            defer { if access { url.stopAccessingSecurityScopedResource() } }
            prepare(CGImageSourceCreateWithURL(url as CFURL, nil))
        }
        .alert("¿Borrar la textura de la galería?", isPresented: Binding(get: { deleting != nil }, set: { if !$0 { deleting = nil } })) {
            Button("Borrar", role: .destructive) { if let name = deleting { store.send("fabric.delete", i: part, s: name) }; deleting = nil }
            Button("Cancelar", role: .cancel) { deleting = nil }
        } message: { Text("Se quitará de todos los personajes que la usen. El original en Fotos o Archivos se conserva.") }
    }
    private func slider(_ label: String, _ key: String, _ value: Double, _ range: ClosedRange<Double>) -> some View {
        HStack {
            Text(label).frame(width: 84, alignment: .leading)
            Slider(value: Binding(get: { value }, set: { store.send("fabric." + key, i: part, f: $0) }), in: range, step: 0.01)
            Text(value.formatted(.percent.precision(.fractionLength(0)))).monospacedDigit()
        }
    }
    private func prepare(_ source: CGImageSource?) {
        message = ""
        // Corregir la orientación de la foto antes de pasarla a Unity. El PNG conserva el alfa.
        let options: [CFString: Any] = [kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceCreateThumbnailWithTransform: true, kCGImageSourceThumbnailMaxPixelSize: 1536]
        let url = FileManager.default.temporaryDirectory.appendingPathComponent("TraiggerFabric-" + UUID().uuidString + ".png")
        guard let source, let image = CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary),
              let dest = CGImageDestinationCreateWithURL(url as CFURL, UTType.png.identifier as CFString, 1, nil)
        else { message = "No se pudo leer la imagen."; return }
        CGImageDestinationAddImage(dest, image, nil)
        guard CGImageDestinationFinalize(dest) else { message = "No se pudo preparar la textura."; return }
        store.send("fabric.import", i: part, s: url.path)
    }
}

// Leer una miniatura una sola vez, sin decodificar la foto grande en cada actualización del avatar.
private struct FabricThumbnail: View {
    let path: String
    @State private var image: CGImage?
    var body: some View {
        Group {
            if let image { Image(decorative: image, scale: 1).resizable().scaledToFit() }
            else { Image(systemName: "photo") }
        }.onAppear {
            let options: [CFString: Any] = [kCGImageSourceCreateThumbnailFromImageAlways: true, kCGImageSourceThumbnailMaxPixelSize: 160]
            if image == nil, let src = CGImageSourceCreateWithURL(URL(fileURLWithPath: path) as CFURL, nil) {
                image = CGImageSourceCreateThumbnailAtIndex(src, 0, options as CFDictionary)
            }
        }
    }
}

// Color de camiseta y pantalón (Traigger 2D y Kou 3D). -1 = color original del personaje.
struct ClothesColorSection: View {
    @ObservedObject var store: TraiggerStore
    var kou: Bool
    @State private var part = 0
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            Label("Ropa y texturas", systemImage: "paintpalette").font(.headline)
            Picker("Prenda", selection: $part) {
                Text("Camiseta").tag(0)
                Text("Pantalón").tag(1)
            }.pickerStyle(.segmented)
            if part == 1 { row("Color del pantalón", part: "shorts", value: store.state.clothesShorts) }
            else if !kou { row("Color de la camiseta", part: "shirt", value: store.state.clothesShirt) }
            else { Text("La textura queda debajo del estampado del pecho.").font(.caption) }
            FabricEditor(store: store, part: part).id(part)
        }
        .padding(12).frame(maxWidth: .infinity, alignment: .leading)
        .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 18, style: .continuous))
    }
    private static let swatches = [0x2E3A59, 0x1F1F24, 0x7A4B2A, 0x3E6B48, 0x8E2F3C, 0xD8C7A6, 0x5B7FBF, 0xE07A9A]
    @ViewBuilder private func row(_ title: String, part: String, value: Int?) -> some View {
        let rgb = value ?? -1
        HStack(spacing: 8) {
            Text(title)
            ColorPicker(title, selection: Binding(get: { Self.cg(rgb < 0 ? 0x808080 : rgb) }, set: { store.send("clothes.color", i: Self.rgb($0), s: part) }), supportsOpacity: false).labelsHidden()
            Spacer()
            Button("Color original") { store.send("clothes.color", i: -1, s: part) }.buttonStyle(.bordered).disabled(rgb < 0)
        }
        HStack(spacing: 8) {
            ForEach(Self.swatches, id: \.self) { c in
                Button { store.send("clothes.color", i: c, s: part) } label: {
                    Circle().fill(Color(Self.cg(c))).frame(width: 22, height: 22).overlay(Circle().stroke(c == rgb ? Color.accentColor : .clear, lineWidth: 2))
                }.buttonStyle(.plain)
            }

        }
    }
    private static func cg(_ rgb: Int) -> CGColor {
        CGColor(srgbRed: CGFloat(rgb >> 16 & 255) / 255, green: CGFloat(rgb >> 8 & 255) / 255, blue: CGFloat(rgb & 255) / 255, alpha: 1)
    }
    private static func rgb(_ color: CGColor) -> Int {
        let c = color.converted(to: CGColorSpace(name: CGColorSpace.sRGB)!, intent: .defaultIntent, options: nil)?.components ?? [0.5, 0.5, 0.5]
        func b(_ i: Int) -> Int { Int((min(max(c.count > i ? c[i] : 0, 0), 1) * 255).rounded()) }
        return b(0) << 16 | b(1) << 8 | b(2)
    }
}
