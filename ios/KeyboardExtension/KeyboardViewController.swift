import UIKit
import SwiftUI

class KeyboardViewController: UIInputViewController, KeyboardDelegate {

    private var engine: OpenKeyboardEngine?
    private let viewState = KeyboardViewState()
    private var hostingController: UIHostingController<KeyboardExtensionView>?

    override func viewDidLoad() {
        super.viewDidLoad()
        loadActiveEngine()
        setupKeyboardView()
    }

    override func viewWillAppear(_ animated: Bool) {
        super.viewWillAppear(animated)
        loadActiveEngine()
    }

    override func textDidChange(_ textInput: UITextInput?) {
        super.textDidChange(textInput)
        updateActionKeyType()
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
        viewState.layoutName = parsed.info.keyboard
        viewState.smallShiftSymbol = parsed.info.smallShiftSymbol.isEmpty ? "★" : parsed.info.smallShiftSymbol
        viewState.currentBufferText = ""
        viewState.shiftMode = .base
        viewState.isCapsLock = false
        viewState.isSymbols = false
        viewState.isEmoji = false
        viewState.isDropdownOpen = false
        viewState.showThirdText = KeymapStore.shared.isThirdTextEnabled()
        viewState.isSuggestionsEnabled = KeymapStore.shared.isSuggestionsEnabled(for: parsed.info.id, language: parsed.info.language)
        updateActionKeyType()
        refreshKeymapList()
    }

    private func refreshKeymapList() {
        let activeId = KeymapStore.shared.activeKeymapId
        viewState.keymaps = KeymapStore.shared.availableKeymaps.map {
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

        NSLayoutConstraint.activate([
            host.view.leadingAnchor.constraint(equalTo: view.leadingAnchor),
            host.view.trailingAnchor.constraint(equalTo: view.trailingAnchor),
            host.view.topAnchor.constraint(equalTo: view.topAnchor),
            host.view.bottomAnchor.constraint(equalTo: view.bottomAnchor),
            host.view.heightAnchor.constraint(equalToConstant: 268)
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

        if viewState.isEmoji || text.unicodeScalars.contains(where: { $0.value > 0x1F000 }) {
            eng.reset()
            viewState.currentBufferText = ""
            textDocumentProxy.insertText(text)
            return
        }

        if viewState.isEnglishLayout && !viewState.isSymbols {
            eng.reset()
            viewState.currentBufferText = ""
            let out = (viewState.shiftMode == .capsEnglish) ? text.uppercased() : text.lowercased()
            textDocumentProxy.insertText(out)
            return
        }

        let layer = currentLayer
        for ch in text {
            let res = eng.handleKeyPress(ch, layer: layer)
            if res.deleteCount > 0 {
                deleteBackwardUtf16Count(res.deleteCount)
            }
            if !res.insertText.isEmpty {
                textDocumentProxy.insertText(res.insertText)
            }
            viewState.currentBufferText = res.currentBuffer
        }
    }

    func didTapLongPressKey(_ text: String) {
        guard let eng = engine else { return }
        let layer = currentLayer

        let isMultiOrNonAscii = text.count > 1 || (text.unicodeScalars.first?.value ?? 0) > 127
        if isMultiOrNonAscii, let matchingSeq = eng.findKeySequenceForOutput(text, layer: layer), matchingSeq.count > 1 {
            textDocumentProxy.insertText(text)
            eng.setBufferAndOutput(matchingSeq, output: text, pushPrevious: true)
            viewState.currentBufferText = matchingSeq
            return
        }

        eng.reset()
        viewState.currentBufferText = ""
        textDocumentProxy.insertText(text)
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
    }

    func didTapSpace() {
        engine?.reset()
        viewState.currentBufferText = ""
        textDocumentProxy.insertText(" ")
    }

    func didTapReturn() {
        engine?.reset()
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

    func didToggleSuggestions(_ enabled: Bool) {
        let id = engine?.parsedKeymap.info.id ?? KeymapStore.shared.activeKeymapId
        KeymapStore.shared.setSuggestionsEnabled(enabled, for: id)
        viewState.isSuggestionsEnabled = enabled
    }

    func shiftStateDidChange() {
        engine?.reset()
        viewState.currentBufferText = ""
    }
}
