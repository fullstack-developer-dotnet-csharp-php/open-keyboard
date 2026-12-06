import Foundation
import Combine

public class KeymapStore: ObservableObject {
    public static let shared = KeymapStore()

    public static let appGroupId = "group.org.openkeyboard"
    private static let activeKeymapPref = "active_keymap_id"
    private static let showThirdTextPref = "show_third_text"
    private static let showNumberRowPref = "pref_show_number_row"
    private static let suggestionsPrefPrefix = "suggestions_enabled_"
    private static let customEmojisPref = "pref_custom_emojis_v2"
    private static let defaultKeymapId = "English"

    public static let defaultEmojis: [String] = [
        // Page 1: Smileys & Expressions (includes 😉 wink)
        "😀", "😃", "😄", "😁", "😆", "😅", "🤣", "😂", "🙂", "🙃",
        "😉", "😊", "😇", "🥰", "😍", "🤩", "😘", "😗", "😚",
        "😙", "😋", "😛", "😜", "🤪", "😝", "🤑",
        // Page 2: Emotions & Reactions
        "🤗", "🤭", "🤫", "🤔", "🤐", "🤨", "😐", "😑", "😶", "😏",
        "😒", "🙄", "😬", "😌", "😔", "😪", "🤤", "😴", "😷",
        "🤒", "🤕", "🤢", "🤮", "🤧", "🥵", "🥶",
        // Page 3: Expressions, Shock & Celebration
        "🥴", "😵", "🤯", "🤠", "🥳", "😎", "🤓", "🧐", "😕", "😟",
        "🙁", "☹️", "😮", "😯", "😲", "😳", "🥺", "😦", "😧",
        "😨", "😰", "😥", "😢", "😭", "😱", "😤",
        // Page 4: Gestures & Hands
        "😠", "😡", "🤬", "👋", "🤚", "✋", "🖖", "👌", "🤏", "✌️",
        "🤞", "🤟", "🤘", "🤙", "👈", "👉", "👍", "👎", "✊",
        "👊", "👏", "🙌", "👐", "🤲", "🤝", "🙏",
        // Page 5: Hearts, Sparkles & Festive
        "❤️", "🧡", "💛", "💚", "💙", "💜", "🖤", "🤍", "💔", "💕",
        "💖", "💗", "💓", "🔥", "✨", "⭐", "🌟", "💥", "💯",
        "🎉", "🎊", "💐", "🌹", "🌺", "🌸", "🪔",
        // Page 6: Food, Life & Symbols
        "🥥", "🍵", "☕", "🍕", "🍔", "🎂", "🍰", "🏆", "🥇", "🎯",
        "🎮", "🎵", "📱", "💻", "🚀", "✈️", "🚗", "🏠", "☀️",
        "🌙", "🌈", "⚡", "💧", "✅", "❌", "🔔"
    ]

    public static let supportedBuiltInOrder = ["English", "Tamil 26", "Tamil 26DT", "Simple", "SimpleDT", "Tamil 99"]

    @Published public var availableKeymaps: [KeymapInfo] = []
    @Published public var activeKeymapId: String = defaultKeymapId

    private var sharedDefaults: UserDefaults? {
        return UserDefaults(suiteName: KeymapStore.appGroupId) ?? UserDefaults.standard
    }

    private var sharedContainerUrl: URL? {
        return FileManager.default.containerURL(forSecurityApplicationGroupIdentifier: KeymapStore.appGroupId)
    }

    private init() {
        let saved = sharedDefaults?.string(forKey: KeymapStore.activeKeymapPref)
        if let saved = saved, !saved.isEmpty {
            self.activeKeymapId = saved
        } else {
            self.activeKeymapId = KeymapStore.defaultKeymapId
        }
        setupDirectories()
        refreshList()
    }

    private func setupDirectories() {
        guard let container = sharedContainerUrl else { return }
        let customDir = container.appendingPathComponent("custom_keymaps", isDirectory: true)
        if !FileManager.default.fileExists(atPath: customDir.path) {
            try? FileManager.default.createDirectory(at: customDir, withIntermediateDirectories: true)
        }
    }

    private func bundledXmlUrls() -> [URL] {
        var urls: [URL] = []
        let bundles = [Bundle.main, Bundle(for: KeymapStore.self)]
        for bundle in bundles {
            if let flat = bundle.urls(forResourcesWithExtension: "xml", subdirectory: nil) {
                urls.append(contentsOf: flat)
            }
            if let sub = bundle.urls(forResourcesWithExtension: "xml", subdirectory: "Keymaps") {
                urls.append(contentsOf: sub)
            }
        }
        var seen = Set<String>()
        return urls.filter { url in
            let name = url.lastPathComponent
            if seen.contains(name) { return false }
            seen.insert(name)
            return true
        }
    }

    public func refreshList() {
        var result = [KeymapInfo]()
        var seenIds = Set<String>()

        // 1. Always load built-in keymaps directly from Bundle so app updates reflect immediately
        for url in bundledXmlUrls() {
            let id = (url.lastPathComponent as NSString).deletingPathExtension
            if !KeymapStore.supportedBuiltInOrder.contains(id) { continue }
            if let data = try? Data(contentsOf: url),
               let parsed = OpenXmlParser.parse(data: data, filename: url.lastPathComponent, isBuiltIn: true) {
                result.append(parsed.info)
                seenIds.insert(parsed.info.id)
            }
        }

        // 2. Load user-imported custom XMLs from App Group shared container
        if let container = sharedContainerUrl {
            let customDir = container.appendingPathComponent("custom_keymaps", isDirectory: true)
            if let files = try? FileManager.default.contentsOfDirectory(at: customDir, includingPropertiesForKeys: nil) {
                for fileUrl in files where fileUrl.pathExtension.lowercased() == "xml" {
                    let id = (fileUrl.lastPathComponent as NSString).deletingPathExtension
                    if seenIds.contains(id) { continue }
                    if let data = try? Data(contentsOf: fileUrl),
                       let parsed = OpenXmlParser.parse(data: data, filename: fileUrl.lastPathComponent, isBuiltIn: false) {
                        result.append(parsed.info)
                        seenIds.insert(parsed.info.id)
                    }
                }
            }
        }

        result.sort { a, b in
            let idxA = KeymapStore.supportedBuiltInOrder.firstIndex(of: a.id) ?? KeymapStore.supportedBuiltInOrder.count
            let idxB = KeymapStore.supportedBuiltInOrder.firstIndex(of: b.id) ?? KeymapStore.supportedBuiltInOrder.count
            if idxA != idxB { return idxA < idxB }
            return a.displayName < b.displayName
        }

        let resolvedActive = seenIds.contains(activeKeymapId) ? activeKeymapId : (result.first?.id ?? KeymapStore.defaultKeymapId)

        let assignBlock = {
            self.availableKeymaps = result
            self.activeKeymapId = resolvedActive
        }
        if Thread.isMainThread {
            assignBlock()
        } else {
            DispatchQueue.main.async(execute: assignBlock)
        }
    }

    public func selectKeymap(id: String) {
        activeKeymapId = id
        sharedDefaults?.set(id, forKey: KeymapStore.activeKeymapPref)
        sharedDefaults?.synchronize()
    }

    public func isThirdTextEnabled() -> Bool {
        guard let defaults = sharedDefaults else { return true }
        if defaults.object(forKey: KeymapStore.showThirdTextPref) == nil { return true }
        return defaults.bool(forKey: KeymapStore.showThirdTextPref)
    }

    public func setThirdTextEnabled(_ enabled: Bool) {
        sharedDefaults?.set(enabled, forKey: KeymapStore.showThirdTextPref)
        sharedDefaults?.synchronize()
    }

    public func isNumberRowEnabled() -> Bool {
        guard let defaults = sharedDefaults else { return false }
        return defaults.bool(forKey: KeymapStore.showNumberRowPref)
    }

    public func setNumberRowEnabled(_ enabled: Bool) {
        sharedDefaults?.set(enabled, forKey: KeymapStore.showNumberRowPref)
        sharedDefaults?.synchronize()
    }

    public func isSuggestionsEnabled(for keymapId: String, language: String) -> Bool {
        let key = KeymapStore.suggestionsPrefPrefix + keymapId
        if let defaults = sharedDefaults, defaults.object(forKey: key) != nil {
            return defaults.bool(forKey: key)
        }
        return !language.lowercased().contains("sanskrit")
    }

    public func setSuggestionsEnabled(_ enabled: Bool, for keymapId: String) {
        sharedDefaults?.set(enabled, forKey: KeymapStore.suggestionsPrefPrefix + keymapId)
        sharedDefaults?.synchronize()
    }

    // MARK: - Custom Emoji Catalog (App Group Shared)

    public func parseEmojiClusters(_ raw: String) -> [String] {
        let cleaned = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !cleaned.isEmpty else { return [] }
        if cleaned.contains("\t") {
            return cleaned
                .components(separatedBy: "\t")
                .map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }
                .filter { !$0.isEmpty }
        }
        var clusters: [String] = []
        for ch in cleaned {
            let token = String(ch).trimmingCharacters(in: .whitespacesAndNewlines)
            if !token.isEmpty {
                clusters.append(token)
            }
        }
        return clusters
    }

    public func getCustomEmojisList() -> [String] {
        if let defaults = sharedDefaults,
           let saved = defaults.string(forKey: KeymapStore.customEmojisPref),
           !saved.isEmpty {
            let parsed = parseEmojiClusters(saved)
            if !parsed.isEmpty { return parsed }
        }
        return KeymapStore.defaultEmojis
    }

    @discardableResult
    public func saveCustomEmojisList(_ emojis: [String]) -> [String] {
        var seen = Set<String>()
        var cleaned: [String] = []
        for e in emojis {
            let t = e.trimmingCharacters(in: .whitespacesAndNewlines)
            if !t.isEmpty && !seen.contains(t) {
                seen.insert(t)
                cleaned.append(t)
            }
        }
        if cleaned.isEmpty {
            resetCustomEmojis()
            return KeymapStore.defaultEmojis
        }
        sharedDefaults?.set(cleaned.joined(separator: "\t"), forKey: KeymapStore.customEmojisPref)
        sharedDefaults?.synchronize()
        return cleaned
    }

    @discardableResult
    public func saveCustomEmojis(_ rawInput: String) -> [String] {
        return saveCustomEmojisList(parseEmojiClusters(rawInput))
    }

    public func resetCustomEmojis() {
        sharedDefaults?.removeObject(forKey: KeymapStore.customEmojisPref)
        sharedDefaults?.synchronize()
    }

    public func importXml(from sourceUrl: URL) throws -> KeymapInfo {
        let isSecured = sourceUrl.startAccessingSecurityScopedResource()
        defer {
            if isSecured { sourceUrl.stopAccessingSecurityScopedResource() }
        }

        let data = try Data(contentsOf: sourceUrl)
        let filename = sourceUrl.lastPathComponent

        guard let parsed = OpenXmlParser.parse(data: data, filename: filename, isBuiltIn: false) else {
            throw NSError(domain: "OpenKeyboard", code: 400, userInfo: [NSLocalizedDescriptionKey: "Invalid XML keymap file"])
        }

        if let container = sharedContainerUrl {
            let customDir = container.appendingPathComponent("custom_keymaps", isDirectory: true)
            try? FileManager.default.createDirectory(at: customDir, withIntermediateDirectories: true)
            let destUrl = customDir.appendingPathComponent(filename)
            try? FileManager.default.removeItem(at: destUrl)
            try data.write(to: destUrl)
        }

        selectKeymap(id: parsed.info.id)
        refreshList()
        return parsed.info
    }

    public func loadActiveKeymap() -> ParsedKeymap {
        let activeId = sharedDefaults?.string(forKey: KeymapStore.activeKeymapPref) ?? activeKeymapId
        return loadKeymap(byId: activeId)
    }

    public func loadKeymap(byId id: String) -> ParsedKeymap {
        if let container = sharedContainerUrl {
            let fileUrl = container.appendingPathComponent("custom_keymaps/\(id).xml")
            if let data = try? Data(contentsOf: fileUrl),
               let parsed = OpenXmlParser.parse(data: data, filename: "\(id).xml", isBuiltIn: false) {
                return parsed
            }
        }

        for url in bundledXmlUrls() {
            let urlId = (url.lastPathComponent as NSString).deletingPathExtension
            if urlId == id,
               let data = try? Data(contentsOf: url),
               let parsed = OpenXmlParser.parse(data: data, filename: url.lastPathComponent, isBuiltIn: true) {
                return parsed
            }
        }

        if let fallbackUrl = bundledXmlUrls().first(where: { ($0.lastPathComponent as NSString).deletingPathExtension == KeymapStore.defaultKeymapId }) ?? bundledXmlUrls().first,
           let data = try? Data(contentsOf: fallbackUrl),
           let parsed = OpenXmlParser.parse(data: data, filename: fallbackUrl.lastPathComponent, isBuiltIn: true) {
            return parsed
        }

        let fallbackXml = "<Table><Header><Language>English</Language><Keyboard>English</Keyboard></Header><Data></Data></Table>"
        return OpenXmlParser.parse(string: fallbackXml, filename: "English.xml", isBuiltIn: true)!
    }
}
