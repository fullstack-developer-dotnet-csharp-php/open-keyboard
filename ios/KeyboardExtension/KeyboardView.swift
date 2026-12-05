import SwiftUI
import Combine

public enum IOSShiftMode: String {
    case base = "BASE"
    case capsEnglish = "CAPS_ENGLISH"
    case smallEnglish = "SMALL_ENGLISH"
}

public enum IOSActionKeyType {
    case enter, search, go, send, next, done

    var label: String {
        switch self {
        case .search: return "🔍"
        case .go: return "Go"
        case .send: return "➤"
        case .next: return "⇥"
        case .done: return "✓"
        case .enter: return "↵"
        }
    }
}

public struct IOSDropdownItem: Identifiable {
    public let id: String
    public let displayName: String
    public let language: String
    public let isActive: Bool
}

public final class KeyboardViewState: ObservableObject {
    @Published public var engine: OpenKeyboardEngine?
    @Published public var layoutName: String = "English"
    @Published public var smallShiftSymbol: String = "★"
    @Published public var currentBufferText: String = ""
    @Published public var shiftMode: IOSShiftMode = .base
    @Published public var isCapsLock: Bool = false
    @Published public var isSymbols: Bool = false
    @Published public var isEmoji: Bool = false
    @Published public var isDropdownOpen: Bool = false
    @Published public var showThirdText: Bool = true
    @Published public var isSuggestionsEnabled: Bool = true
    @Published public var suggestions: [String] = []
    @Published public var customEmojiCatalog: [String] = KeymapStore.defaultEmojis
    @Published public var emojiPage: Int = 0
    @Published public var actionKeyType: IOSActionKeyType = .enter
    @Published public var keymaps: [IOSDropdownItem] = []
    fileprivate var backspaceTimer: Timer? = nil

    public var emojiPageCount: Int {
        return max(1, (customEmojiCatalog.count + 25) / 26)
    }

    public func prevEmojiPage() {
        let count = emojiPageCount
        emojiPage = (emojiPage - 1 + count) % count
    }

    public func nextEmojiPage() {
        let count = emojiPageCount
        emojiPage = (emojiPage + 1) % count
    }

    public var isEnglishLayout: Bool {
        if layoutName.caseInsensitiveCompare("English") == .orderedSame ||
           layoutName.caseInsensitiveCompare("QWERTY") == .orderedSame {
            return true
        }
        return engine?.parsedKeymap.info.language.caseInsensitiveCompare("English") == .orderedSame
    }

    public init() {}
}

public protocol KeyboardDelegate: AnyObject {
    func didTapKey(_ text: String)
    func didTapLongPressKey(_ text: String)
    func didTapSuggestion(_ suggestion: String)
    func didTapBackspace()
    func didTapSpace()
    func didTapReturn()
    func didTapGlobe()
    func didSelectKeymap(id: String)
    func didToggleThirdText(_ enabled: Bool)
    func didToggleSuggestions(_ enabled: Bool)
    func shiftStateDidChange()
}

private extension Color {
    init(hexRgb: UInt32, alpha: Double = 1.0) {
        let r = Double((hexRgb >> 16) & 0xFF) / 255.0
        let g = Double((hexRgb >> 8) & 0xFF) / 255.0
        let b = Double(hexRgb & 0xFF) / 255.0
        self.init(.sRGB, red: r, green: g, blue: b, opacity: alpha)
    }
}

public struct KeyboardExtensionView: View {
    public weak var delegate: KeyboardDelegate?
    @ObservedObject public var state: KeyboardViewState

    @State private var lastShiftTapTime: Date = .distantPast

    // Gboard Dark Material Palette matching Android KeyboardView.kt
    private let bgColor = Color(hexRgb: 0x1C1B1F)
    private let headerBgColor = Color(hexRgb: 0x151417)
    private let headerDividerColor = Color(hexRgb: 0x2B2930)
    private let keyColor = Color(hexRgb: 0x2B2930)
    private let specialKeyColor = Color(hexRgb: 0x1E1D22)
    private let enterKeyColor = Color(hexRgb: 0xA8C7FA)
    private let enterTextColor = Color(hexRgb: 0x062E6F)
    private let primaryTextColor = Color(hexRgb: 0xE6E1E5)
    private let secondaryTextColor = Color(hexRgb: 0xC4C7C5)
    private let hintBadgeColor = Color(hexRgb: 0x8E918F)
    private let thirdKeyAmberColor = Color(hexRgb: 0xFFD54F)
    private let dropdownBgColor = Color(hexRgb: 0x25232A)
    private let dropdownActiveBgColor = Color(hexRgb: 0x26364D)

    private let qwertyRow1 = ["q", "w", "e", "r", "t", "y", "u", "i", "o", "p"]
    private let qwertyRow2 = ["a", "s", "d", "f", "g", "h", "j", "k", "l"]
    private let qwertyRow3 = ["z", "x", "c", "v", "b", "n", "m"]
    private let defaultRow4 = ["SYM", "SMILEY", "LANG", "SPACE", ".", "ENTER"]

    private let extendedRow1 = ["q", "w", "e", "r", "t", "y", "u", "i", "o", "p", "[", "]"]
    private let extendedRow2 = ["a", "s", "d", "f", "g", "h", "j", "k", "l", ";", "'"]
    private let extendedRow3 = ["z", "x", "c", "v", "b", "n", "m", "/", ",", "."]
    private let extendedRow4 = ["SYM", "SMILEY", "LANG", "SPACE", ",", ".", "ENTER"]

    private let symbolRow1 = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0"]
    private let symbolRow2 = ["@", "#", "$", "%", "&", "-", "+", "(", ")", "/"]
    private let symbolRow3 = ["*", "\"", "'", ":", ";", "!", "?"]

    private let thirdTextMap: [String: String] = [
        "q": "1", "w": "2", "e": "3", "r": "4", "t": "5",
        "y": "6", "u": "7", "i": "8", "o": "9", "p": "0",
        "a": "@", "s": "#", "d": "$", "f": "%", "g": "&",
        "h": "-", "j": "+", "k": "(", "l": ")",
        "z": "*", "x": "\"", "c": "'", "v": ":", "b": ";",
        "n": "!", "m": "?",
        ".": ","
    ]

    public init(delegate: KeyboardDelegate? = nil, state: KeyboardViewState) {
        self.delegate = delegate
        self.state = state
    }

    private func resolveRowKeys(_ customKeys: [String]?, sizeOverride: Int, defaultKeys: [String], extendedKeys: [String]) -> [String] {
        if let custom = customKeys, !custom.isEmpty {
            if sizeOverride > 0 && sizeOverride < custom.count {
                return Array(custom.prefix(sizeOverride))
            }
            return custom
        }
        if sizeOverride > 0 && sizeOverride != defaultKeys.count {
            return Array(extendedKeys.prefix(min(sizeOverride, extendedKeys.count)))
        }
        return defaultKeys
    }

    private func resolveRow4Keys(_ customKeys: [String]?, sizeOverride: Int) -> [String] {
        if let custom = customKeys, !custom.isEmpty {
            if sizeOverride > 0 && sizeOverride < custom.count {
                return Array(custom.prefix(sizeOverride))
            }
            return custom
        }
        return sizeOverride >= 7 ? extendedRow4 : defaultRow4
    }

    private var activeRows: (r1: [String], r2: [String], r3: [String], r4: [String], gridCols: Int) {
        let info = state.engine?.parsedKeymap.info
        if state.isEmoji {
            let catalog = state.customEmojiCatalog.isEmpty ? KeymapStore.defaultEmojis : state.customEmojiCatalog
            let pageCount = max(1, (catalog.count + 25) / 26)
            let safePage = min(max(0, state.emojiPage), pageCount - 1)
            let pageSlice = Array(catalog.dropFirst(safePage * 26).prefix(26))
            let r1 = Array(pageSlice.prefix(10))
            let r2 = Array(pageSlice.dropFirst(10).prefix(9))
            let r3 = Array(pageSlice.dropFirst(19).prefix(7))
            return (r1, r2, r3, defaultRow4, 10)
        }
        if state.isSymbols {
            return (symbolRow1, symbolRow2, symbolRow3, defaultRow4, 10)
        }
        let r1 = resolveRowKeys(info?.row1Keys, sizeOverride: info?.r1Size ?? 0, defaultKeys: qwertyRow1, extendedKeys: extendedRow1)
        let r2 = resolveRowKeys(info?.row2Keys, sizeOverride: info?.r2Size ?? 0, defaultKeys: qwertyRow2, extendedKeys: extendedRow2)
        let r3 = resolveRowKeys(info?.row3Keys, sizeOverride: info?.r3Size ?? 0, defaultKeys: qwertyRow3, extendedKeys: extendedRow3)
        let r4 = resolveRow4Keys(info?.row4Keys, sizeOverride: info?.r4Size ?? 0)
        let cols = max(max(info?.r1Size ?? 0, r1.count), max(max(info?.r2Size ?? 0, r2.count), max((info?.r3Size ?? 0) + 2, r3.count + 2)))
        return (r1, r2, r3, r4, max(cols, 10))
    }

    public var body: some View {
        let layout = activeRows
        let showHeader = state.isSuggestionsEnabled || state.isEmoji
        ZStack(alignment: .bottomLeading) {
            VStack(spacing: 5) {
                if showHeader {
                    headerStrip
                }

                // Row 1
                GeometryReader { geo in
                    let spacing: CGFloat = 4
                    let keyW = max(20, (geo.size.width - spacing * CGFloat(layout.gridCols + 1)) / CGFloat(layout.gridCols))
                    HStack(spacing: spacing) {
                        Spacer(minLength: 0)
                        ForEach(Array(layout.r1.enumerated()), id: \.offset) { _, ch in
                            normalKeyView(code: ch, gridCols: layout.gridCols)
                                .frame(width: keyW, height: 42)
                        }
                        Spacer(minLength: 0)
                    }
                    .frame(width: geo.size.width, height: 42)
                }
                .frame(height: 42)

                // Row 2
                GeometryReader { geo in
                    let spacing: CGFloat = 4
                    let keyW = max(20, (geo.size.width - spacing * CGFloat(layout.gridCols + 1)) / CGFloat(layout.gridCols))
                    HStack(spacing: spacing) {
                        Spacer(minLength: 0)
                        ForEach(Array(layout.r2.enumerated()), id: \.offset) { _, ch in
                            normalKeyView(code: ch, gridCols: layout.gridCols)
                                .frame(width: keyW, height: 42)
                        }
                        Spacer(minLength: 0)
                    }
                    .frame(width: geo.size.width, height: 42)
                }
                .frame(height: 42)

                // Row 3 (Shift/ABC + center keys + Backspace)
                GeometryReader { geo in
                    let spacing: CGFloat = 4
                    let keyW = max(20, (geo.size.width - spacing * CGFloat(layout.gridCols + 1)) / CGFloat(layout.gridCols))
                    let wingW = max(keyW * 1.15, (geo.size.width - CGFloat(layout.r3.count) * keyW - CGFloat(layout.r3.count + 3) * spacing) / 2.0)
                    HStack(spacing: spacing) {
                        shiftOrAbcButton
                            .frame(width: wingW, height: 42)
                        ForEach(Array(layout.r3.enumerated()), id: \.offset) { _, ch in
                            normalKeyView(code: ch, gridCols: layout.gridCols)
                                .frame(maxWidth: .infinity)
                                .frame(height: 42)
                        }
                        backspaceButton
                            .frame(width: wingW, height: 42)
                    }
                    .padding(.horizontal, spacing)
                    .frame(height: 42)
                }
                .frame(height: 42)

                // Row 4 (Configurable Bottom Bar)
                row4View(tokens: layout.r4)
                    .padding(.horizontal, 4)
                    .padding(.bottom, 4)
            }
            .padding(.top, showHeader ? 0 : 5)
            .background(bgColor)

            if state.isDropdownOpen {
                Color.black.opacity(0.45)
                    .onTapGesture {
                        state.isDropdownOpen = false
                    }
                dropdownMenu
                    .padding(.leading, 8)
                    .padding(.bottom, 52)
            }
        }
    }

    private var headerStrip: some View {
        let modeSuffix: String = {
            if state.isEmoji { return " [Emoji]" }
            if state.isEnglishLayout {
                if state.isCapsLock { return " [CAPS LOCK]" }
                if state.shiftMode == .capsEnglish { return " [CAPS]" }
                return ""
            }
            switch state.shiftMode {
            case .base: return ""
            case .capsEnglish: return " [CAPS]"
            case .smallEnglish: return " [\(state.smallShiftSymbol)]"
            }
        }()

        return HStack(spacing: 0) {
            if state.isEmoji {
                Button(action: { state.prevEmojiPage() }) {
                    Text("◀")
                        .font(.system(size: 14, weight: .bold))
                        .foregroundColor(secondaryTextColor)
                        .frame(maxWidth: .infinity, maxHeight: 34)
                }

                Rectangle().fill(headerDividerColor).frame(width: 1, height: 18)

                Text("Emojis \(state.emojiPage + 1)/\(state.emojiPageCount)")
                    .font(.system(size: 13, weight: .bold))
                    .foregroundColor(enterKeyColor)
                    .lineLimit(1)
                    .frame(maxWidth: .infinity, maxHeight: 34)

                Rectangle().fill(headerDividerColor).frame(width: 1, height: 18)

                Button(action: { state.nextEmojiPage() }) {
                    Text("▶")
                        .font(.system(size: 14, weight: .bold))
                        .foregroundColor(secondaryTextColor)
                        .frame(maxWidth: .infinity, maxHeight: 34)
                }
            } else if !state.suggestions.isEmpty {
                let s0 = state.suggestions.count > 0 ? state.suggestions[0] : ""
                let s1 = state.suggestions.count > 1 ? state.suggestions[1] : ""
                let s2 = state.suggestions.count > 2 ? state.suggestions[2] : ""

                Button(action: { if !s0.isEmpty { delegate?.didTapSuggestion(s0) } }) {
                    Text(s0)
                        .font(.system(size: 13, weight: .regular))
                        .foregroundColor(secondaryTextColor)
                        .lineLimit(1)
                        .minimumScaleFactor(0.75)
                        .frame(maxWidth: .infinity, maxHeight: 34)
                }
                .disabled(s0.isEmpty)

                Rectangle().fill(headerDividerColor).frame(width: 1, height: 18)

                Button(action: { if !s1.isEmpty { delegate?.didTapSuggestion(s1) } }) {
                    Text(s1)
                        .font(.system(size: 14, weight: .bold))
                        .foregroundColor(primaryTextColor)
                        .lineLimit(1)
                        .minimumScaleFactor(0.75)
                        .frame(maxWidth: .infinity, maxHeight: 34)
                }
                .disabled(s1.isEmpty)

                Rectangle().fill(headerDividerColor).frame(width: 1, height: 18)

                Button(action: { if !s2.isEmpty { delegate?.didTapSuggestion(s2) } }) {
                    Text(s2)
                        .font(.system(size: 13, weight: .regular))
                        .foregroundColor(secondaryTextColor)
                        .lineLimit(1)
                        .minimumScaleFactor(0.75)
                        .frame(maxWidth: .infinity, maxHeight: 34)
                }
                .disabled(s2.isEmpty)
            } else {
                Button(action: { delegate?.didTapKey(",") }) {
                    Text(",")
                        .font(.system(size: 16, weight: .regular))
                        .foregroundColor(secondaryTextColor)
                        .frame(width: 56, height: 34)
                }

                Rectangle().fill(headerDividerColor).frame(width: 1, height: 18)

                Spacer()
                if state.shiftMode == .base && !state.currentBufferText.isEmpty {
                    Text("[\(state.currentBufferText)]")
                        .font(.system(size: 13, weight: .bold))
                        .foregroundColor(enterKeyColor)
                        .lineLimit(1)
                } else {
                    Text("\(state.layoutName)\(modeSuffix)")
                        .font(.system(size: 13, weight: .bold))
                        .foregroundColor(enterKeyColor)
                        .lineLimit(1)
                }
                Spacer()

                Rectangle().fill(headerDividerColor).frame(width: 1, height: 18)

                Button(action: { delegate?.didTapKey(".") }) {
                    Text(".")
                        .font(.system(size: 16, weight: .regular))
                        .foregroundColor(secondaryTextColor)
                        .frame(width: 56, height: 34)
                }
            }
        }
        .frame(height: 36)
        .background(headerBgColor)
        .overlay(Rectangle().fill(headerDividerColor).frame(height: 1), alignment: .bottom)
    }

    @ViewBuilder
    private func normalKeyView(code rawCode: String, gridCols: Int) -> some View {
        let code = (!state.isEmoji && !state.isSymbols && state.shiftMode == .capsEnglish)
            ? rawCode.uppercased()
            : rawCode
        let isBaseMode = (state.shiftMode == .base)
        let xmlBadge: String? = (isBaseMode && !state.isSymbols && !state.isEmoji && rawCode.count == 1)
            ? state.engine?.getBadgeForChar(rawCode.first!, layer: "Base")
            : nil
        let hasXmlMapping = (xmlBadge != nil && xmlBadge != rawCode)

        let primaryLabel: String = {
            if state.isEmoji || state.isSymbols { return rawCode }
            switch state.shiftMode {
            case .capsEnglish: return rawCode.uppercased()
            case .smallEnglish: return rawCode.lowercased()
            case .base: return hasXmlMapping ? (xmlBadge ?? rawCode) : rawCode
            }
        }()

        let customLongBadge: String? = (state.showThirdText && !state.isSymbols && !state.isEmoji && rawCode.count == 1)
            ? state.engine?.getLongPressBadge(rawCode.first!)
            : nil
        let fallbackThird: String? = (state.showThirdText && !state.isSymbols && !state.isEmoji && rawCode.count == 1)
            ? thirdTextMap[rawCode.lowercased()]
            : nil
        let thirdText = customLongBadge ?? fallbackThird
        let isCustomLong = (customLongBadge != nil)

        let denseScale: CGFloat = (!state.isEmoji && !state.isSymbols && gridCols > 10)
            ? min(1.0, max(0.80, 10.0 / CGFloat(gridCols)))
            : 1.0
        let mainFontSize: CGFloat = (state.isEmoji ? 20 : 17.5) * denseScale

        ZStack {
            RoundedRectangle(cornerRadius: 7)
                .fill(keyColor)

            if hasXmlMapping {
                VStack {
                    HStack {
                        Spacer()
                        Text(rawCode.lowercased())
                            .font(.system(size: 9))
                            .foregroundColor(hintBadgeColor)
                            .padding(.top, 2)
                            .padding(.trailing, 3.5)
                    }
                    Spacer()
                }
            }

            if let third = thirdText {
                VStack {
                    HStack {
                        Text(third)
                            .font(.system(size: (isCustomLong && third.count > 1) ? 8.5 : (isCustomLong ? 10 : 8.5), weight: .bold))
                            .foregroundColor(isCustomLong ? thirdKeyAmberColor : hintBadgeColor)
                            .lineLimit(1)
                            .padding(.top, 2)
                            .padding(.leading, 3.5)
                        Spacer()
                    }
                    Spacer()
                }
            }

            Text(primaryLabel)
                .font(.system(size: mainFontSize, weight: .regular))
                .foregroundColor(primaryTextColor)
                .lineLimit(1)
                .minimumScaleFactor(0.6)
                .offset(y: (hasXmlMapping || thirdText != nil) ? 3.5 : 0)
        }
        .contentShape(Rectangle())
        .gesture(
            LongPressGesture(minimumDuration: 0.4)
                .onEnded { _ in
                    triggerLongPress(rawCode: rawCode)
                }
                .exclusively(before: TapGesture().onEnded {
                    triggerNormalTap(code: code)
                })
        )
    }

    private func triggerNormalTap(code: String) {
        if state.isEmoji {
            delegate?.didTapKey(code)
            return
        }
        delegate?.didTapKey(code)
        if state.isEnglishLayout && state.shiftMode == .capsEnglish && !state.isCapsLock {
            state.shiftMode = .base
            delegate?.shiftStateDidChange()
        }
    }

    private func triggerLongPress(rawCode: String) {
        guard !state.isEmoji && !state.isSymbols && rawCode.count == 1, let ch = rawCode.first else {
            triggerNormalTap(code: rawCode)
            return
        }
        let customLong = state.engine?.getLongPressChar(ch)
        let badge = state.engine?.getBadgeForChar(ch, layer: "Base")
        let isPulliKey = (state.shiftMode == .base && badge == "\u{25CC}\u{0BCD}")
        let lower = rawCode.lowercased()
        if customLong == nil && isPulliKey && !state.currentBufferText.isEmpty &&
           state.engine?.hasKeyMapping(state.currentBufferText + lower, layer: "Base") == true {
            // Holding the pulli key (e.g. 'g' in Tamil 26DT) while composing places the dot cleanly
            triggerNormalTap(code: lower)
            return
        }
        if let longChar = customLong ?? thirdTextMap[lower] {
            delegate?.didTapLongPressKey(longChar)
        } else {
            triggerNormalTap(code: rawCode)
        }
    }

    private var shiftOrAbcButton: some View {
        let label: String = {
            if state.isEmoji || state.isSymbols { return "ABC" }
            if state.isEnglishLayout {
                if state.isCapsLock { return "⇪" }
                return state.shiftMode == .capsEnglish ? "▲" : "⇧"
            }
            switch state.shiftMode {
            case .base: return "⇧"
            case .capsEnglish: return "▲"
            case .smallEnglish: return state.smallShiftSymbol
            }
        }()

        let isActive = !state.isSymbols && !state.isEmoji &&
            (state.shiftMode == .capsEnglish || (!state.isEnglishLayout && state.shiftMode == .smallEnglish))

        return ZStack {
            RoundedRectangle(cornerRadius: 7)
                .fill(isActive ? enterKeyColor : specialKeyColor)
            Text(label)
                .font(.system(size: isActive ? 16 : 14, weight: .bold))
                .foregroundColor(isActive ? enterTextColor : secondaryTextColor)
        }
        .contentShape(Rectangle())
        .gesture(
            LongPressGesture(minimumDuration: 0.4)
                .onEnded { _ in
                    if state.isEnglishLayout && !state.isEmoji && !state.isSymbols {
                        state.isCapsLock = true
                        state.shiftMode = .capsEnglish
                        delegate?.shiftStateDidChange()
                    }
                }
                .exclusively(before: TapGesture().onEnded {
                    handleShiftTap()
                })
        )
    }

    private func handleShiftTap() {
        state.isDropdownOpen = false
        if state.isEmoji {
            state.isEmoji = false
            return
        }
        if state.isSymbols {
            state.isSymbols = false
            return
        }
        if state.isEnglishLayout {
            if state.isCapsLock {
                state.isCapsLock = false
                state.shiftMode = .base
            } else if state.shiftMode == .capsEnglish {
                state.shiftMode = .base
            } else {
                let now = Date()
                if now.timeIntervalSince(lastShiftTapTime) < 0.35 {
                    state.isCapsLock = true
                    state.shiftMode = .capsEnglish
                } else {
                    state.isCapsLock = false
                    state.shiftMode = .capsEnglish
                }
                lastShiftTapTime = now
            }
        } else {
            state.isCapsLock = false
            switch state.shiftMode {
            case .base: state.shiftMode = .capsEnglish
            case .capsEnglish: state.shiftMode = .smallEnglish
            case .smallEnglish: state.shiftMode = .base
            }
        }
        delegate?.shiftStateDidChange()
    }

    private var backspaceButton: some View {
        ZStack {
            RoundedRectangle(cornerRadius: 7)
                .fill(specialKeyColor)
            Text("⌫")
                .font(.system(size: 15, weight: .bold))
                .foregroundColor(secondaryTextColor)
        }
        .contentShape(Rectangle())
        .gesture(
            DragGesture(minimumDistance: 0)
                .onChanged { _ in
                    if state.backspaceTimer == nil {
                        delegate?.didTapBackspace()
                        let timerState = state
                        timerState.backspaceTimer = Timer.scheduledTimer(withTimeInterval: 0.38, repeats: false) { _ in
                            timerState.backspaceTimer?.invalidate()
                            timerState.backspaceTimer = Timer.scheduledTimer(withTimeInterval: 0.05, repeats: true) { _ in
                                DispatchQueue.main.async {
                                    delegate?.didTapBackspace()
                                }
                            }
                        }
                    }
                }
                .onEnded { _ in
                    state.backspaceTimer?.invalidate()
                    state.backspaceTimer = nil
                }
        )
    }

    private func row4View(tokens: [String]) -> some View {
        HStack(spacing: 4) {
            ForEach(Array(tokens.enumerated()), id: \.offset) { _, tok in
                switch tok.uppercased() {
                case "SYM":
                    Button(action: {
                        state.isDropdownOpen = false
                        state.isEmoji = false
                        state.isSymbols.toggle()
                    }) {
                        Text((state.isSymbols || state.isEmoji) ? "ABC" : "?123")
                            .font(.system(size: 13, weight: .bold))
                            .foregroundColor(secondaryTextColor)
                            .frame(width: 48, height: 42)
                            .background(RoundedRectangle(cornerRadius: 7).fill(specialKeyColor))
                    }
                case "SMILEY":
                    Button(action: {
                        state.isDropdownOpen = false
                        state.isSymbols = false
                        state.isEmoji.toggle()
                    }) {
                        Text(state.isEmoji ? "ABC" : "😊")
                            .font(.system(size: state.isEmoji ? 12 : 16, weight: .bold))
                            .foregroundColor(state.isEmoji ? enterTextColor : secondaryTextColor)
                            .frame(width: 36, height: 42)
                            .background(RoundedRectangle(cornerRadius: 7).fill(state.isEmoji ? enterKeyColor : specialKeyColor))
                    }
                case "LANG":
                    Button(action: {
                        state.isDropdownOpen.toggle()
                    }) {
                        Text("🔄")
                            .font(.system(size: 15))
                            .foregroundColor(state.isDropdownOpen ? enterTextColor : secondaryTextColor)
                            .frame(width: 36, height: 42)
                            .background(RoundedRectangle(cornerRadius: 7).fill(state.isDropdownOpen ? enterKeyColor : specialKeyColor))
                    }
                case "SPACE":
                    let spaceLabel: String = {
                        if state.isEmoji { return "Emojis 😊 (\(state.emojiPage + 1)/\(state.emojiPageCount))" }
                        if state.isEnglishLayout {
                            if state.isCapsLock { return "English (CAPS LOCK)" }
                            if state.shiftMode == .capsEnglish { return "English (CAPS)" }
                            return "English"
                        }
                        switch state.shiftMode {
                        case .base: return state.layoutName
                        case .capsEnglish: return "English (CAPS)"
                        case .smallEnglish: return "English (\(state.smallShiftSymbol))"
                        }
                    }()
                    Button(action: { delegate?.didTapSpace() }) {
                        Text(spaceLabel)
                            .font(.system(size: 13))
                            .foregroundColor(hintBadgeColor)
                            .lineLimit(1)
                            .frame(maxWidth: .infinity)
                            .frame(height: 42)
                            .background(RoundedRectangle(cornerRadius: 7).fill(keyColor))
                    }
                case "ENTER":
                    Button(action: { delegate?.didTapReturn() }) {
                        Text(state.actionKeyType.label)
                            .font(.system(size: 15, weight: .bold))
                            .foregroundColor(enterTextColor)
                            .frame(width: 54, height: 42)
                            .background(RoundedRectangle(cornerRadius: 7).fill(enterKeyColor))
                    }
                default:
                    normalKeyView(code: tok, gridCols: 10)
                        .frame(width: 34, height: 42)
                }
            }
        }
        .frame(height: 42)
    }

    private var dropdownMenu: some View {
        VStack(spacing: 0) {
            ScrollView {
                LazyVStack(spacing: 0) {
                    ForEach(state.keymaps) { item in
                        Button(action: {
                            state.isDropdownOpen = false
                            delegate?.didSelectKeymap(id: item.id)
                        }) {
                            HStack(spacing: 8) {
                                Text(item.isActive ? "✓" : " ")
                                    .font(.system(size: 13, weight: .bold))
                                    .foregroundColor(enterKeyColor)
                                    .frame(width: 16)
                                VStack(alignment: .leading, spacing: 1) {
                                    Text(item.displayName)
                                        .font(.system(size: 13, weight: item.isActive ? .bold : .regular))
                                        .foregroundColor(item.isActive ? enterKeyColor : primaryTextColor)
                                    Text(item.language)
                                        .font(.system(size: 10))
                                        .foregroundColor(secondaryTextColor)
                                }
                                Spacer()
                            }
                            .padding(.horizontal, 12)
                            .padding(.vertical, 8)
                            .background(item.isActive ? dropdownActiveBgColor : Color.clear)
                        }
                        Divider().background(Color(hexRgb: 0x38363F))
                    }

                    Button(action: {
                        state.showThirdText.toggle()
                        delegate?.didToggleThirdText(state.showThirdText)
                    }) {
                        HStack(spacing: 8) {
                            Text(state.showThirdText ? "☑" : "☐")
                                .font(.system(size: 13, weight: .bold))
                                .foregroundColor(thirdKeyAmberColor)
                                .frame(width: 16)
                            Text("Show 3rd Key Hints")
                                .font(.system(size: 12))
                                .foregroundColor(primaryTextColor)
                            Spacer()
                        }
                        .padding(.horizontal, 12)
                        .padding(.vertical, 8)
                    }
                    Divider().background(Color(hexRgb: 0x38363F))

                    Button(action: {
                        state.isSuggestionsEnabled.toggle()
                        delegate?.didToggleSuggestions(state.isSuggestionsEnabled)
                    }) {
                        HStack(spacing: 8) {
                            Text(state.isSuggestionsEnabled ? "☑" : "☐")
                                .font(.system(size: 13, weight: .bold))
                                .foregroundColor(enterKeyColor)
                                .frame(width: 16)
                            Text("💡 Word Suggestions")
                                .font(.system(size: 12))
                                .foregroundColor(primaryTextColor)
                            Spacer()
                        }
                        .padding(.horizontal, 12)
                        .padding(.vertical, 8)
                    }
                    Divider().background(Color(hexRgb: 0x38363F))

                    Button(action: {
                        state.isDropdownOpen = false
                        delegate?.didTapGlobe()
                    }) {
                        HStack(spacing: 8) {
                            Text("🌐")
                                .frame(width: 16)
                            Text("Next iOS Keyboard")
                                .font(.system(size: 12))
                                .foregroundColor(secondaryTextColor)
                            Spacer()
                        }
                        .padding(.horizontal, 12)
                        .padding(.vertical, 8)
                    }
                }
            }
            .frame(maxHeight: 190)
        }
        .frame(width: 240)
        .background(RoundedRectangle(cornerRadius: 10).fill(dropdownBgColor))
        .overlay(RoundedRectangle(cornerRadius: 10).stroke(Color(hexRgb: 0x3F3D47), lineWidth: 1))
        .shadow(color: Color.black.opacity(0.45), radius: 8, y: 4)
    }
}
