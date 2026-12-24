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
    @Published public var isSymbolsPage2: Bool = false
    @Published public var isEmoji: Bool = false
    @Published public var isDropdownOpen: Bool = false
    @Published public var showThirdText: Bool = true
    @Published public var isNumberRowEnabled: Bool = false
    @Published public var isSuggestionsEnabled: Bool = true
    @Published public var suggestions: [String] = []
    @Published public var customEmojiCatalog: [String] = KeymapStore.defaultEmojis
    @Published public var emojiPage: Int = 0
    @Published public var actionKeyType: IOSActionKeyType = .enter
    @Published public var keymaps: [IOSDropdownItem] = []
    @Published public var headerHeight: CGFloat = 36
    @Published public var rowHeight: CGFloat = 46
    @Published public var vSpacing: CGFloat = 5
    @Published public var hSpacing: CGFloat = 4
    @Published public var fontScale: CGFloat = 1.0
    fileprivate var backspaceTimer: Timer? = nil

    public var isShowingTopNumberRow: Bool {
        return isNumberRowEnabled && !isSymbols && !isEmoji
    }

    public var effectiveRowHeight: CGFloat {
        if !isShowingTopNumberRow { return rowHeight }
        // Slightly compact 5 rows so keyboard remains balanced and fits comfortably above bottom insets
        return max(28, (rowHeight * 4.84) / 5.0)
    }

    public var preferredTotalHeight: CGFloat {
        let showHeader = isSuggestionsEnabled || isEmoji
        let hH = showHeader ? headerHeight : 0
        let rows: CGFloat = isShowingTopNumberRow ? 5 : 4
        return hH + (effectiveRowHeight * rows) + (vSpacing * rows) + 6
    }

    public func updateResponsiveMetrics(for size: CGSize, isPad: Bool) {
        let w = size.width
        let h = size.height
        let isLandscape = w > h
        let compactLandscape = isLandscape && !isPad
        let smallPortraitPhone = !isLandscape && !isPad && h < 680

        let nextHeaderH: CGFloat = compactLandscape ? 32 : (isPad ? 42 : (smallPortraitPhone ? 34 : 36))
        let nextRowH: CGFloat = {
            if isPad { return isLandscape ? 52 : 56 }
            if compactLandscape { return 35 }
            if smallPortraitPhone { return 42 }
            return 46
        }()
        let nextVSpacing: CGFloat = compactLandscape ? 4 : (isPad ? 7 : 5)
        let nextHSpacing: CGFloat = isPad ? 6 : 4
        let nextScale: CGFloat = compactLandscape ? 0.90 : (isPad ? 1.10 : (smallPortraitPhone ? 0.95 : 1.0))

        if headerHeight != nextHeaderH { headerHeight = nextHeaderH }
        if rowHeight != nextRowH { rowHeight = nextRowH }
        if vSpacing != nextVSpacing { vSpacing = nextVSpacing }
        if hSpacing != nextHSpacing { hSpacing = nextHSpacing }
        if fontScale != nextScale { fontScale = nextScale }
    }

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
    func didToggleNumberRow(_ enabled: Bool)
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

private struct KeyPressGestureModifier: ViewModifier {
    let onTap: () -> Void
    let onLongPress: () -> Void

    @State private var isPressed = false
    @State private var longPressFired = false
    @State private var longPressTimer: Timer? = nil

    func body(content: Content) -> some View {
        content
            .opacity(isPressed ? 0.65 : 1.0)
            .contentShape(Rectangle())
            .gesture(
                DragGesture(minimumDistance: 0)
                    .onChanged { _ in
                        if !isPressed {
                            isPressed = true
                            longPressFired = false
                            longPressTimer?.invalidate()
                            longPressTimer = Timer.scheduledTimer(withTimeInterval: 0.4, repeats: false) { _ in
                                DispatchQueue.main.async {
                                    if isPressed && !longPressFired {
                                        longPressFired = true
                                        onLongPress()
                                    }
                                }
                            }
                        }
                    }
                    .onEnded { _ in
                        longPressTimer?.invalidate()
                        longPressTimer = nil
                        let shouldTap = !longPressFired
                        isPressed = false
                        longPressFired = false
                        if shouldTap {
                            onTap()
                        }
                    }
            )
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

    private let numberRowKeys = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0"]

    private let symbolRow1 = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0"]
    private let symbolRow2 = ["@", "#", "$", "%", "&", "-", "+", "(", ")", "/"]
    private let symbolRow3 = ["*", "\"", "'", ":", ";", "!", "?"]

    // Page 2 extra symbols (26 keys matching Row 1..3 grid cleanly)
    private let symbolPage2Row1 = ["~", "`", "|", "<", ">", "{", "}", "[", "]", "="]
    private let symbolPage2Row2 = ["₹", "€", "£", "¥", "_", "\\", "^", "°", "•"]
    private let symbolPage2Row3 = ["©", "®", "™", "✓", "÷", "×", "§"]

    private let thirdTextMap: [String: String] = [
        "q": "1", "w": "2", "e": "3", "r": "4", "t": "5",
        "y": "6", "u": "7", "i": "8", "o": "9", "p": "0",
        "a": "@", "s": "#", "d": "$", "f": "%", "g": "&",
        "h": "-", "j": "+", "k": "(", "l": ")",
        "z": "*", "x": "\"", "c": "'", "v": ":", "b": ";",
        "n": "!", "m": "?",
        ".": ","
    ]

    // Redesigned long-press map when Top Number Row (1–0) is enabled alongside 4 main rows:
    // Digits 1–0 carry shifted symbol outputs; QWERTY keys replace duplicate 1–0 with Page-2/punctuation symbols
    private let numberRowThirdTextMap: [String: String] = [
        "1": "!", "2": "@", "3": "#", "4": "$", "5": "%",
        "6": "^", "7": "&", "8": "*", "9": "(", "0": ")"
    ]
    private let extendedLetterThirdTextMap: [String: String] = [
        "q": "~", "w": "`", "e": "|", "r": "=", "t": "\\",
        "y": "^", "u": "{", "i": "}", "o": "[", "p": "]",
        "a": "@", "s": "#", "d": "₹", "f": "_", "g": "&",
        "h": "-", "j": "+", "k": "<", "l": ">",
        "z": "*", "x": "\"", "c": "'", "v": ":", "b": ";",
        "n": "/", "m": "?",
        ".": ","
    ]

    private func resolveLongPressHintAndOutput(for rawCode: String) -> (hint: String?, output: String?, isCustomLong: Bool) {
        guard !state.isSymbols && !state.isEmoji && rawCode.count == 1, let ch = rawCode.first else {
            return (nil, nil, false)
        }
        let lower = rawCode.lowercased()
        if state.isNumberRowEnabled && numberRowThirdTextMap[lower] != nil {
            let sym = numberRowThirdTextMap[lower]
            return (sym, sym, false)
        }
        let customHint = state.engine?.getLongPressBadge(ch)
        let customOut = state.engine?.getLongPressChar(ch)
        let fallbackMap = state.isNumberRowEnabled ? extendedLetterThirdTextMap : thirdTextMap
        if customHint != nil || customOut != nil {
            return (customHint ?? customOut, customOut ?? customHint, true)
        }
        let fallback = fallbackMap[lower]
        return (fallback, fallback, false)
    }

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
            let s1 = state.isSymbolsPage2 ? symbolPage2Row1 : symbolRow1
            let s2 = state.isSymbolsPage2 ? symbolPage2Row2 : symbolRow2
            let s3 = state.isSymbolsPage2 ? symbolPage2Row3 : symbolRow3
            return (s1, s2, s3, defaultRow4, 10)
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
        let showNumTop = state.isShowingTopNumberRow
        GeometryReader { rootGeo in
            let fullW = max(100, rootGeo.size.width)
            let contentW = min(fullW, 820)
            let spacing = state.hSpacing
            let rowH = state.effectiveRowHeight
            let numKeyW = max(20, (contentW - spacing * CGFloat(numberRowKeys.count + 1)) / CGFloat(numberRowKeys.count))
            let keyW = max(20, (contentW - spacing * CGFloat(layout.gridCols + 1)) / CGFloat(layout.gridCols))
            let minWingW = keyW * 1.15
            let maxCenterAvail = max(keyW * 4, contentW - 4 * spacing - 2 * minWingW)
            let rawR3W = CGFloat(layout.r3.count) * keyW + CGFloat(max(0, layout.r3.count - 1)) * spacing
            let r3KeyW = (layout.r3.count > 0 && rawR3W > maxCenterAvail)
                ? (maxCenterAvail - CGFloat(max(0, layout.r3.count - 1)) * spacing) / CGFloat(layout.r3.count)
                : keyW
            let wingW = max(
                minWingW,
                (contentW - (CGFloat(layout.r3.count) * r3KeyW + CGFloat(max(0, layout.r3.count - 1)) * spacing) - 4 * spacing) / 2.0
            )

            ZStack(alignment: .bottomLeading) {
                VStack(spacing: state.vSpacing) {
                    if showHeader {
                        headerStrip
                            .frame(width: fullW, height: state.headerHeight)
                    }

                    if showNumTop {
                        HStack(spacing: spacing) {
                            Spacer(minLength: 0)
                            ForEach(numberRowKeys, id: \.self) { digit in
                                normalKeyView(code: digit, gridCols: numberRowKeys.count)
                                    .frame(width: numKeyW, height: rowH)
                            }
                            Spacer(minLength: 0)
                        }
                        .frame(width: contentW, height: rowH)
                    }

                    // Row 1
                    HStack(spacing: spacing) {
                        Spacer(minLength: 0)
                        ForEach(Array(layout.r1.enumerated()), id: \.offset) { _, ch in
                            normalKeyView(code: ch, gridCols: layout.gridCols)
                                .frame(width: keyW, height: rowH)
                        }
                        Spacer(minLength: 0)
                    }
                    .frame(width: contentW, height: rowH)

                    // Row 2
                    HStack(spacing: spacing) {
                        Spacer(minLength: 0)
                        ForEach(Array(layout.r2.enumerated()), id: \.offset) { _, ch in
                            normalKeyView(code: ch, gridCols: layout.gridCols)
                                .frame(width: keyW, height: rowH)
                        }
                        Spacer(minLength: 0)
                    }
                    .frame(width: contentW, height: rowH)

                    // Row 3 (Shift/ABC + center keys + Backspace)
                    HStack(spacing: spacing) {
                        shiftOrAbcButton
                            .frame(width: wingW, height: rowH)
                        ForEach(Array(layout.r3.enumerated()), id: \.offset) { _, ch in
                            normalKeyView(code: ch, gridCols: layout.gridCols)
                                .frame(width: r3KeyW, height: rowH)
                        }
                        backspaceButton
                            .frame(width: wingW, height: rowH)
                    }
                    .padding(.horizontal, spacing)
                    .frame(width: contentW, height: rowH)

                    // Row 4 (Configurable Bottom Bar)
                    row4View(tokens: layout.r4, contentW: contentW, keyW: keyW, shiftW: wingW, rowH: rowH, spacing: spacing)
                        .frame(width: contentW, height: rowH)
                        .padding(.bottom, 4)
                }
                .padding(.top, showHeader ? 0 : state.vSpacing)
                .frame(width: fullW, height: rootGeo.size.height, alignment: .top)
                .background(bgColor)

                if state.isDropdownOpen {
                    Color.black.opacity(0.45)
                        .onTapGesture {
                            state.isDropdownOpen = false
                        }
                    dropdownMenu(maxWidth: min(250, fullW - 16), maxHeight: min(190, max(96, rootGeo.size.height - rowH - 18)))
                        .padding(.leading, max(8, (fullW - contentW) / 2 + 8))
                        .padding(.bottom, rowH + 10)
                }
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
        let isTopNumberDigit = state.isShowingTopNumberRow && numberRowThirdTextMap[rawCode] != nil
        let xmlBadge: String? = (isBaseMode && !state.isSymbols && !state.isEmoji && rawCode.count == 1 && !isTopNumberDigit)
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

        let longMeta = state.showThirdText
            ? resolveLongPressHintAndOutput(for: rawCode)
            : (hint: nil, output: nil, isCustomLong: false)
        let thirdText = longMeta.hint
        let isCustomLong = longMeta.isCustomLong

        let denseScale: CGFloat = (!state.isEmoji && !state.isSymbols && gridCols > 10)
            ? min(1.0, max(0.80, 10.0 / CGFloat(gridCols)))
            : 1.0
        let mainFontSize: CGFloat = (state.isEmoji ? 20 : 17.5) * denseScale * state.fontScale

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
        .modifier(KeyPressGestureModifier(
            onTap: { triggerNormalTap(code: code) },
            onLongPress: { triggerLongPress(rawCode: rawCode) }
        ))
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
        let lower = rawCode.lowercased()
        let isTopNumberDigit = state.isNumberRowEnabled && numberRowThirdTextMap[lower] != nil
        if isTopNumberDigit, let sym = numberRowThirdTextMap[lower] {
            delegate?.didTapLongPressKey(sym)
            return
        }
        let customLong = state.engine?.getLongPressChar(ch)
        let badge = state.engine?.getBadgeForChar(ch, layer: "Base")
        let isPulliKey = (state.shiftMode == .base && badge == "\u{25CC}\u{0BCD}")
        if customLong == nil && isPulliKey && !state.currentBufferText.isEmpty &&
           state.engine?.hasKeyMapping(state.currentBufferText + lower, layer: "Base") == true {
            // Holding the pulli key (e.g. 'g' in Tamil 26DT) while composing places the dot cleanly
            triggerNormalTap(code: lower)
            return
        }
        let resolved = resolveLongPressHintAndOutput(for: rawCode)
        if let longChar = resolved.output {
            delegate?.didTapLongPressKey(longChar)
        } else {
            triggerNormalTap(code: rawCode)
        }
    }

    private var shiftOrAbcButton: some View {
        let label: String = {
            if state.isEmoji { return "ABC" }
            if state.isSymbols { return state.isSymbolsPage2 ? "?123" : "=\\<" }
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
        .modifier(KeyPressGestureModifier(
            onTap: { handleShiftTap() },
            onLongPress: {
                if state.isEnglishLayout && !state.isEmoji && !state.isSymbols {
                    state.isCapsLock = true
                    state.shiftMode = .capsEnglish
                    delegate?.shiftStateDidChange()
                }
            }
        ))
    }

    private func handleShiftTap() {
        state.isDropdownOpen = false
        if state.isEmoji {
            state.isEmoji = false
            return
        }
        if state.isSymbols {
            state.isSymbolsPage2.toggle()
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

    private func row4View(tokens: [String], contentW: CGFloat, keyW: CGFloat, shiftW: CGFloat, rowH: CGFloat, spacing: CGFloat) -> some View {
        let baseWingW = min(shiftW, keyW * 1.6)
        let fixedWidths: [CGFloat] = tokens.map { tok in
            switch tok.uppercased() {
            case "SPACE": return 0
            case "SYM", "DEL", "SHIFT", "ENTER": return baseWingW
            case "SMILEY", "LANG", "EMOJI_PREV", "EMOJI_NEXT": return keyW * 0.92
            default: return keyW
            }
        }
        let fixedSum = fixedWidths.reduce(0, +)
        let spaceCount = max(1, tokens.filter { $0.uppercased() == "SPACE" }.count)
        let totalSpacing = CGFloat(tokens.count + 1) * spacing
        let rawSpaceW = (contentW - fixedSum - totalSpacing) / CGFloat(spaceCount)
        let r4Scale: CGFloat = (rawSpaceW < keyW * 2.2 && fixedSum > 0)
            ? min(1.0, max(0.65, (contentW - totalSpacing - keyW * 2.2 * CGFloat(spaceCount)) / fixedSum))
            : 1.0

        return HStack(spacing: spacing) {
            ForEach(Array(tokens.enumerated()), id: \.offset) { idx, tok in
                let w = fixedWidths[idx] * r4Scale
                switch tok.uppercased() {
                case "SYM":
                    Button(action: {
                        state.isDropdownOpen = false
                        state.isEmoji = false
                        state.isSymbols.toggle()
                        if !state.isSymbols {
                            state.isSymbolsPage2 = false
                        }
                    }) {
                        Text((state.isSymbols || state.isEmoji) ? "ABC" : "?123")
                            .font(.system(size: 13 * state.fontScale, weight: .bold))
                            .foregroundColor(secondaryTextColor)
                            .frame(width: w, height: rowH)
                            .background(RoundedRectangle(cornerRadius: 7).fill(specialKeyColor))
                    }
                case "SMILEY":
                    Button(action: {
                        state.isDropdownOpen = false
                        state.isSymbols = false
                        state.isSymbolsPage2 = false
                        state.isEmoji.toggle()
                    }) {
                        Text(state.isEmoji ? "ABC" : "😊")
                            .font(.system(size: (state.isEmoji ? 12 : 16) * state.fontScale, weight: .bold))
                            .foregroundColor(state.isEmoji ? enterTextColor : secondaryTextColor)
                            .frame(width: w, height: rowH)
                            .background(RoundedRectangle(cornerRadius: 7).fill(state.isEmoji ? enterKeyColor : specialKeyColor))
                    }
                case "LANG":
                    Button(action: {
                        state.isDropdownOpen.toggle()
                    }) {
                        Text("🔄")
                            .font(.system(size: 15 * state.fontScale))
                            .foregroundColor(state.isDropdownOpen ? enterTextColor : secondaryTextColor)
                            .frame(width: w, height: rowH)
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
                            .font(.system(size: 13 * state.fontScale))
                            .foregroundColor(hintBadgeColor)
                            .lineLimit(1)
                            .minimumScaleFactor(0.75)
                            .frame(maxWidth: .infinity)
                            .frame(height: rowH)
                            .background(RoundedRectangle(cornerRadius: 7).fill(keyColor))
                    }
                case "ENTER":
                    Button(action: { delegate?.didTapReturn() }) {
                        Text(state.actionKeyType.label)
                            .font(.system(size: 15 * state.fontScale, weight: .bold))
                            .foregroundColor(enterTextColor)
                            .frame(width: w, height: rowH)
                            .background(RoundedRectangle(cornerRadius: 7).fill(enterKeyColor))
                    }
                default:
                    normalKeyView(code: tok, gridCols: 10)
                        .frame(width: w, height: rowH)
                }
            }
        }
        .padding(.horizontal, spacing)
        .frame(height: rowH)
    }

    private func dropdownMenu(maxWidth: CGFloat, maxHeight: CGFloat) -> some View {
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
                        state.isNumberRowEnabled.toggle()
                        delegate?.didToggleNumberRow(state.isNumberRowEnabled)
                    }) {
                        HStack(spacing: 8) {
                            Text(state.isNumberRowEnabled ? "☑" : "☐")
                                .font(.system(size: 13, weight: .bold))
                                .foregroundColor(enterKeyColor)
                                .frame(width: 16)
                            Text("🔢 Top Number Row")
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
            .frame(maxHeight: maxHeight)
        }
        .frame(width: maxWidth)
        .background(RoundedRectangle(cornerRadius: 10).fill(dropdownBgColor))
        .overlay(RoundedRectangle(cornerRadius: 10).stroke(Color(hexRgb: 0x3F3D47), lineWidth: 1))
        .shadow(color: Color.black.opacity(0.45), radius: 8, y: 4)
    }
}
