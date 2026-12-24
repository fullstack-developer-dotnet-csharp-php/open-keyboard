import UIKit
import SwiftUI
import Combine

class KeyboardViewController: UIInputViewController, KeyboardDelegate {

    private var engine: OpenKeyboardEngine?
    private let viewState = KeyboardViewState()
    private var hostingController: UIHostingController<KeyboardExtensionView>?
    private var heightConstraint: NSLayoutConstraint?
    private var cancellables = Set<AnyCancellable>()
    private var currentWordPrefix = ""
    private var activeLanguage = "English"
    private var activeKeymapId = "English"

    override func viewDidLoad() {
        super.viewDidLoad()
        inputView?.allowsSelfSizing = true
        loadActiveEngine()
        setupKeyboardView()
        observeStateLayoutChanges()
    }

    override func viewWillAppear(_ animated: Bool) {
        super.viewWillAppear(animated)
        loadActiveEngine()
        updateResponsiveHeight()
    }

    override func traitCollectionDidChange(_ previousTraitCollection: UITraitCollection?) {
        super.traitCollectionDidChange(previousTraitCollection)
        updateResponsiveHeight()
    }

    override func viewWillTransition(to size: CGSize, with coordinator: UIViewControllerTransitionCoordinator) {
        super.viewWillTransition(to: size, with: coordinator)
        coordinator.animate(alongsideTransition: { _ in
            self.updateResponsiveHeight()
        })
    }

    private func observeStateLayoutChanges() {
        Publishers.CombineLatest4(
            viewState.$isSuggestionsEnabled,
            viewState.$isEmoji,
            viewState.$isSymbols,
            viewState.$isNumberRowEnabled
        )
            .receive(on: RunLoop.main)
            .sink { [weak self] _, _, _, _ in
                self?.updateResponsiveHeight()
            }
            .store(in: &cancellables)
    }

    private func updateResponsiveHeight() {
        let isPad = UIDevice.current.userInterfaceIdiom == .pad
        let bounds = view.window?.screen.bounds ?? UIScreen.main.bounds
        viewState.updateResponsiveMetrics(for: bounds.size, isPad: isPad)
        heightConstraint?.constant = viewState.preferredTotalHeight
        preferredContentSize = CGSize(width: 0, height: viewState.preferredTotalHeight)
    }

    override func textDidChange(_ textInput: UITextInput?) {
        super.textDidChange(textInput)
        if isSensitiveOrPasswordField {
            currentWordPrefix = ""
            viewState.suggestions = []
        }
        updateActionKeyType()
    }

    private var isSensitiveOrPasswordField: Bool {
        if textDocumentProxy.isSecureTextEntry == true {
            return true
        }
        if #available(iOS 12.0, *), let contentType = textDocumentProxy.textContentType {
            if contentType == .password ||
               contentType == .newPassword ||
               contentType == .oneTimeCode ||
               contentType == .creditCardNumber {
                return true
            }
        }
        return false
    }

    private var currentLayer: String {
        switch viewState.shiftMode {
        case .capsEnglish: return "CapsEnglish"
        case .smallEnglish: return "SmallEnglish"
        case .base: return "Base"
        }
    }

    private func loadActiveEngine() {
        KeymapStore.shared.refreshList()
        let parsed = KeymapStore.shared.loadActiveKeymap()
        let eng = OpenKeyboardEngine(parsedKeymap: parsed)
        engine = eng

        viewState.engine = eng
        activeLanguage = parsed.info.language
        activeKeymapId = parsed.info.id
        currentWordPrefix = ""
        viewState.layoutName = parsed.info.keyboard
        viewState.smallShiftSymbol = parsed.info.smallShiftSymbol.isEmpty ? "★" : parsed.info.smallShiftSymbol
        viewState.currentBufferText = ""
        viewState.suggestions = []
        viewState.customEmojiCatalog = KeymapStore.shared.getCustomEmojisList()
        if viewState.emojiPage >= viewState.emojiPageCount {
            viewState.emojiPage = 0
        }
        viewState.shiftMode = .base
        viewState.isCapsLock = false
        viewState.isSymbols = false
        viewState.isSymbolsPage2 = false
        viewState.isEmoji = false
        viewState.isDropdownOpen = false
        viewState.showThirdText = KeymapStore.shared.isThirdTextEnabled()
        viewState.isNumberRowEnabled = KeymapStore.shared.isNumberRowEnabled()
        viewState.isSuggestionsEnabled = KeymapStore.shared.isSuggestionsEnabled(for: parsed.info.id, language: parsed.info.language)
        updateActionKeyType()
        refreshKeymapList()
    }

    private func isWordScalar(_ scalar: UnicodeScalar) -> Bool {
        if (scalar.value >= 0x0B80 && scalar.value <= 0x0BFF) || scalar == "'" {
            return true
        }
        if CharacterSet.letters.contains(scalar) || CharacterSet.nonBaseCharacters.contains(scalar) {
            return true
        }
        return false
    }

    private func isWordPiece(_ text: String) -> Bool {
        return text.unicodeScalars.contains(where: { isWordScalar($0) })
    }

    private func extractTrailingWord(from textBefore: String) -> String {
        guard !textBefore.isEmpty else { return "" }
        let scalars = Array(textBefore.unicodeScalars)
        var startIdx = scalars.count
        while startIdx > 0 && isWordScalar(scalars[startIdx - 1]) {
            startIdx -= 1
        }
        var res = String.UnicodeScalarView()
        res.append(contentsOf: scalars[startIdx...])
        return String(res)
    }

    private func isEmojiText(_ text: String) -> Bool {
        return text.unicodeScalars.contains {
            $0.value > 0x1F000 || $0.value == 0xFE0F || $0.properties.isEmojiPresentation
        }
    }

    private func commitLearnedPrefix() {
        let word = currentWordPrefix.trimmingCharacters(in: .whitespacesAndNewlines)
        if !isSensitiveOrPasswordField && !KeymapStore.shared.isDontLearnFromTyping() && word.count >= 2 {
            SuggestionManager.shared.learnWord(word, language: activeLanguage, isExplicitPick: false)
        }
        currentWordPrefix = ""
    }

    private func updateSuggestions() {
        if isSensitiveOrPasswordField || !viewState.isSuggestionsEnabled {
            currentWordPrefix = ""
            viewState.suggestions = []
            return
        }
        let prefix = currentWordPrefix.trimmingCharacters(in: .whitespacesAndNewlines)
        if prefix.isEmpty {
            viewState.suggestions = []
            return
        }
        let avoid = !KeymapStore.shared.isSuggestionsEnabled(for: activeKeymapId, language: activeLanguage)
        viewState.suggestions = SuggestionManager.shared.getSuggestions(
            prefix: prefix,
            language: activeLanguage,
            isEnglishLayout: viewState.isEnglishLayout,
            avoidSuggestions: avoid
        )
    }

    private func refreshKeymapList() {
        let enabled = KeymapStore.shared.getEnabledKeymaps()
        let list = enabled.isEmpty ? [KeymapStore.shared.loadActiveKeymap().info] : enabled
        let activeId = KeymapStore.shared.activeKeymapId.isEmpty ? (list.first?.id ?? "") : KeymapStore.shared.activeKeymapId
        viewState.keymaps = list.map {
            IOSDropdownItem(id: $0.id, displayName: $0.keyboard, language: $0.language, isActive: $0.id == activeId)
        }
    }

    private func updateActionKeyType() {
        switch textDocumentProxy.returnKeyType {
        case .search: viewState.actionKeyType = .search
        case .go: viewState.actionKeyType = .go
        case .send: viewState.actionKeyType = .send
        case .next: viewState.actionKeyType = .next
        case .done: viewState.actionKeyType = .done
        default: viewState.actionKeyType = .enter
        }
    }

    private func setupKeyboardView() {
        let keyboardView = KeyboardExtensionView(delegate: self, state: viewState)
        let host = UIHostingController(rootView: keyboardView)
        host.view.translatesAutoresizingMaskIntoConstraints = false
        host.view.backgroundColor = .clear

        addChild(host)
        view.addSubview(host.view)
        host.didMove(toParent: self)

        let isPad = UIDevice.current.userInterfaceIdiom == .pad
        let bounds = view.window?.screen.bounds ?? UIScreen.main.bounds
        viewState.updateResponsiveMetrics(for: bounds.size, isPad: isPad)
        let hConstraint = host.view.heightAnchor.constraint(equalToConstant: viewState.preferredTotalHeight)
        heightConstraint = hConstraint
        inputView?.allowsSelfSizing = true
        preferredContentSize = CGSize(width: 0, height: viewState.preferredTotalHeight)

        NSLayoutConstraint.activate([
            host.view.leadingAnchor.constraint(equalTo: view.leadingAnchor),
            host.view.trailingAnchor.constraint(equalTo: view.trailingAnchor),
            host.view.topAnchor.constraint(equalTo: view.topAnchor),
            host.view.bottomAnchor.constraint(equalTo: view.bottomAnchor),
            hConstraint
        ])

        hostingController = host
    }

    private func deleteBackwardUtf16Count(_ targetUtf16Count: Int) {
        guard targetUtf16Count > 0 else { return }
        var removed = 0
        var guardSteps = 0
        while removed < targetUtf16Count && guardSteps < 20 {
            let before = textDocumentProxy.documentContextBeforeInput ?? ""
            if before.isEmpty {
                textDocumentProxy.deleteBackward()
                break
            }
            let lenBefore = before.utf16.count
            textDocumentProxy.deleteBackward()
            let after = textDocumentProxy.documentContextBeforeInput ?? ""
            let step = max(1, lenBefore - after.utf16.count)
            removed += step
            guardSteps += 1
        }
    }

    // MARK: - KeyboardDelegate

    func didTapKey(_ text: String) {
        guard let eng = engine else { return }

        if viewState.isEmoji || viewState.isSymbols || isEmojiText(text) {
            commitLearnedPrefix()
            eng.reset()
            viewState.suggestions = []
            viewState.currentBufferText = ""
            textDocumentProxy.insertText(text)
            return
        }

        if viewState.isEnglishLayout && !viewState.isSymbols {
            eng.reset()
            viewState.currentBufferText = ""
            let out = (viewState.shiftMode == .capsEnglish) ? text.uppercased() : text.lowercased()
            textDocumentProxy.insertText(out)
            if isSensitiveOrPasswordField {
                currentWordPrefix = ""
                viewState.suggestions = []
            } else if out.allSatisfy({ $0.isLetter || $0 == "'" }) {
                currentWordPrefix += out
                updateSuggestions()
            } else {
                commitLearnedPrefix()
                viewState.suggestions = []
            }
            return
        }

        let layer = currentLayer
        for ch in text {
            let res = eng.handleKeyPress(ch, layer: layer)
            if res.deleteCount > 0 {
                deleteBackwardUtf16Count(res.deleteCount)
                let delLen = min(res.deleteCount, currentWordPrefix.utf16.count)
                if delLen > 0 {
                    let utf16 = currentWordPrefix.utf16
                    let endIdx = utf16.index(utf16.endIndex, offsetBy: -delLen)
                    currentWordPrefix = String(utf16[..<endIdx]) ?? ""
                }
            }
            if !res.insertText.isEmpty {
                textDocumentProxy.insertText(res.insertText)
                if isSensitiveOrPasswordField {
                    currentWordPrefix = ""
                } else if isWordPiece(res.insertText) {
                    currentWordPrefix += res.insertText
                } else {
                    commitLearnedPrefix()
                }
            }
            viewState.currentBufferText = res.currentBuffer
        }
        updateSuggestions()
    }

    func didTapLongPressKey(_ text: String) {
        guard let eng = engine else { return }
        let layer = currentLayer

        let isMultiOrNonAscii = text.count > 1 || (text.unicodeScalars.first?.value ?? 0) > 127
        if isMultiOrNonAscii, let matchingSeq = eng.findKeySequenceForOutput(text, layer: layer), matchingSeq.count > 1 {
            textDocumentProxy.insertText(text)
            eng.setBufferAndOutput(matchingSeq, output: text, pushPrevious: true)
            currentWordPrefix = isSensitiveOrPasswordField ? "" : (currentWordPrefix + text)
            viewState.currentBufferText = matchingSeq
            updateSuggestions()
            return
        }

        eng.reset()
        viewState.currentBufferText = ""
        textDocumentProxy.insertText(text)
        if isSensitiveOrPasswordField {
            currentWordPrefix = ""
            viewState.suggestions = []
        } else if isWordPiece(text) {
            currentWordPrefix += text
            updateSuggestions()
        } else {
            commitLearnedPrefix()
            viewState.suggestions = []
        }
    }

    func didTapSuggestion(_ suggestion: String) {
        let cleanWord = suggestion.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !cleanWord.isEmpty else { return }

        let prefixUtf16Count = currentWordPrefix.utf16.count
        if prefixUtf16Count > 0 {
            deleteBackwardUtf16Count(prefixUtf16Count)
        }
        textDocumentProxy.insertText(cleanWord + " ")

        if !isSensitiveOrPasswordField && !KeymapStore.shared.isDontLearnFromTyping() {
            SuggestionManager.shared.learnWord(cleanWord, language: activeLanguage, isExplicitPick: true)
        }
        engine?.reset()
        currentWordPrefix = ""
        viewState.currentBufferText = ""
        viewState.suggestions = []
    }

    func didTapBackspace() {
        guard let eng = engine else { return }
        let res = eng.handleBackspace(layer: currentLayer)
        if res.deleteCount == 1 && res.insertText.isEmpty && res.currentBuffer.isEmpty {
            textDocumentProxy.deleteBackward()
        } else {
            if res.deleteCount > 0 {
                deleteBackwardUtf16Count(res.deleteCount)
            }
            if !res.insertText.isEmpty {
                textDocumentProxy.insertText(res.insertText)
            }
        }
        viewState.currentBufferText = res.currentBuffer
        if isSensitiveOrPasswordField {
            currentWordPrefix = ""
            viewState.suggestions = []
            return
        }
        if res.currentBuffer.isEmpty {
            currentWordPrefix = extractTrailingWord(from: textDocumentProxy.documentContextBeforeInput ?? "")
        } else {
            let delLen = min(res.deleteCount, currentWordPrefix.utf16.count)
            if delLen > 0 {
                let utf16 = currentWordPrefix.utf16
                let endIdx = utf16.index(utf16.endIndex, offsetBy: -delLen)
                currentWordPrefix = String(utf16[..<endIdx]) ?? ""
            }
            if !res.insertText.isEmpty {
                currentWordPrefix += res.insertText
            }
        }
        updateSuggestions()
    }

    func didTapSpace() {
        commitLearnedPrefix()
        engine?.reset()
        viewState.suggestions = []
        viewState.currentBufferText = ""
        textDocumentProxy.insertText(" ")
    }

    func didTapReturn() {
        commitLearnedPrefix()
        engine?.reset()
        viewState.suggestions = []
        viewState.currentBufferText = ""
        textDocumentProxy.insertText("\n")
    }

    func didTapGlobe() {
        advanceToNextInputMode()
    }

    func didSelectKeymap(id: String) {
        KeymapStore.shared.selectKeymap(id: id)
        loadActiveEngine()
    }

    func didToggleThirdText(_ enabled: Bool) {
        KeymapStore.shared.setThirdTextEnabled(enabled)
        viewState.showThirdText = enabled
    }

    func didToggleNumberRow(_ enabled: Bool) {
        KeymapStore.shared.setNumberRowEnabled(enabled)
        viewState.isNumberRowEnabled = enabled
    }

    func didToggleSuggestions(_ enabled: Bool) {
        let id = engine?.parsedKeymap.info.id ?? KeymapStore.shared.activeKeymapId
        KeymapStore.shared.setSuggestionsEnabled(enabled, for: id)
        viewState.isSuggestionsEnabled = enabled
        if !enabled {
            viewState.suggestions = []
        } else {
            updateSuggestions()
        }
    }

    func shiftStateDidChange() {
        commitLearnedPrefix()
        engine?.reset()
        viewState.suggestions = []
        viewState.currentBufferText = ""
    }
}
