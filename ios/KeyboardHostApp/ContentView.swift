import SwiftUI
import UniformTypeIdentifiers
import CoreImage.CIFilterBuiltins

struct ContentView: View {
    @StateObject private var store = KeymapStore.shared
    @State private var showImporter = false
    @State private var importErrorMessage: String? = nil
    @State private var showImportSuccess = false
    @State private var importedName = ""
    @State private var testText = ""
    @State private var showEmojiSheet = false
    @State private var showSupportInfoAlert = false
    @State private var showUpiQrSheet = false
    @State private var currentEmojis: [String] = KeymapStore.shared.getCustomEmojisList()
    @State private var dontLearnFromTyping: Bool = KeymapStore.shared.isDontLearnFromTyping()
    @State private var learnedCounts: (tamil: Int, english: Int) = SuggestionManager.shared.getLearnedCounts()
    @State private var statusBanner: String? = nil

    var body: some View {
        NavigationView {
            List {
                Section(header: Text("iOS Keyboard Setup").font(.subheadline).bold()) {
                    VStack(alignment: .leading, spacing: 8) {
                        Text("To use Open Tamil Keyboard across all apps:")
                            .font(.subheadline)
                            .foregroundColor(.secondary)

                        HStack(alignment: .top, spacing: 10) {
                            Text("1.").bold()
                            Text("Open **Settings > General > Keyboard > Keyboards**")
                        }
                        .font(.footnote)

                        HStack(alignment: .top, spacing: 10) {
                            Text("2.").bold()
                            Text("Tap **Add New Keyboard...** and select **Open Tamil Keyboard**")
                        }
                        .font(.footnote)

                        HStack(alignment: .top, spacing: 10) {
                            Text("3.").bold()
                            Text("Tap Open Tamil Keyboard and toggle **Allow Full Access** (required for custom XML imports)")
                        }
                        .font(.footnote)
                    }
                    .padding(.vertical, 4)
                }

                Section(header: Text("Typing Playground").font(.subheadline).bold()) {
                    VStack(alignment: .leading, spacing: 8) {
                        Text("Active: \(activeKeymapName)")
                            .font(.caption)
                            .foregroundColor(.blue)

                        TextEditor(text: $testText)
                            .frame(height: 80)
                            .overlay(
                                RoundedRectangle(cornerRadius: 8)
                                    .stroke(Color.gray.opacity(0.3), lineWidth: 1)
                            )

                        if testText.isEmpty {
                            Text("Tap here to bring up your keyboard and test typing...")
                                .font(.caption)
                                .foregroundColor(.secondary)
                        } else {
                            Button(action: { testText = "" }) {
                                Text("Clear Text")
                                    .font(.caption)
                                    .foregroundColor(.red)
                            }
                        }
                    }
                    .padding(.vertical, 4)
                }

                Section(header: HStack {
                    Text("Layouts (\(store.enabledKeymapOrder.count)/\(store.availableKeymaps.count))")
                        .font(.subheadline)
                        .bold()
                    Spacer()
                    Button(action: {
                        store.disableAllKeymaps()
                        statusBanner = "All layouts disabled. Enable layouts one by one in priority order."
                    }) {
                        Text("Disable All")
                            .font(.caption)
                            .foregroundColor(.orange)
                    }
                    Button(action: { showImporter = true }) {
                        Label("Import XML", systemImage: "plus.circle.fill")
                            .font(.caption)
                    }
                }) {
                    ForEach(store.sortedAvailableKeymapsForSettings()) { keymap in
                        let isEnabled = store.isKeymapEnabled(keymap.id)
                        let priorityIdx = store.priorityIndex(for: keymap.id)
                        HStack(spacing: 8) {
                            VStack(alignment: .leading, spacing: 4) {
                                HStack(spacing: 6) {
                                    Text(keymap.displayName)
                                        .font(.system(size: 14, weight: .semibold))
                                        .foregroundColor(.primary)
                                    if keymap.id == store.activeKeymapId && isEnabled {
                                        Text("ACTIVE")
                                            .font(.system(size: 9, weight: .bold))
                                            .padding(.horizontal, 5)
                                            .padding(.vertical, 2)
                                            .background(Color.blue.opacity(0.15))
                                            .foregroundColor(.blue)
                                            .cornerRadius(4)
                                    }
                                }

                                let priorityPrefix = priorityIdx != nil ? "#\(priorityIdx! + 1) • " : ""
                                let gridSuffix = keymap.r1Size > 0
                                    ? " • Grid \(keymap.r1Size)-\(keymap.r2Size)-\(keymap.r3Size)-\(keymap.r4Size)"
                                    : ""
                                Text("\(priorityPrefix)\(keymap.ruleCount) mappings\(gridSuffix) • \(keymap.author)")
                                    .font(.caption)
                                    .foregroundColor(.secondary)
                            }
                            .contentShape(Rectangle())
                            .onTapGesture {
                                store.selectKeymap(id: keymap.id)
                            }

                            Spacer()

                            Toggle("", isOn: Binding(
                                get: { store.isKeymapEnabled(keymap.id) },
                                set: { enabled in
                                    store.setKeymapEnabled(keymap.id, enabled: enabled)
                                }
                            ))
                            .labelsHidden()
                        }
                    }
                }

                Section(header: Text("Personalization & Suggestions").font(.subheadline).bold()) {
                    VStack(alignment: .leading, spacing: 6) {
                        let pageCount = max(1, (currentEmojis.count + 25) / 26)
                        let previewSlice = currentEmojis.prefix(18).joined(separator: " ") +
                            (currentEmojis.count > 18 ? " … (+\(currentEmojis.count - 18) more)" : "")
                        Text("\(currentEmojis.count) emojis (\(pageCount) pages): \(previewSlice)")
                            .font(.caption)
                            .foregroundColor(.secondary)

                        HStack(spacing: 12) {
                            Button(action: { showEmojiSheet = true }) {
                                Label("Customize Emojis", systemImage: "face.smiling")
                                    .font(.caption)
                            }
                            .buttonStyle(.bordered)

                            Button(action: {
                                store.resetCustomEmojis()
                                refreshPersonalization()
                                statusBanner = "Restored all \(KeymapStore.defaultEmojis.count) emojis."
                            }) {
                                Text("Reset All")
                                    .font(.caption)
                            }
                            .buttonStyle(.bordered)
                        }
                    }
                    .padding(.vertical, 4)

                    VStack(alignment: .leading, spacing: 6) {
                        Toggle("Don't learn from my typing (learn only if permitted)", isOn: $dontLearnFromTyping)
                            .font(.footnote)
                            .onChange(of: dontLearnFromTyping) { newValue in
                                store.setDontLearnFromTyping(newValue)
                                statusBanner = newValue ? "Typing learning turned OFF." : "On-device word learning permitted."
                            }

                        Text(dontLearnFromTyping
                             ? "Typing learning is OFF (learns only if permitted) • Saved: \(learnedCounts.tamil) Tamil, \(learnedCounts.english) English"
                             : "Learning permitted (on-device only): \(learnedCounts.tamil) Tamil, \(learnedCounts.english) English")
                            .font(.caption)
                            .foregroundColor(.secondary)

                        Button(action: {
                            SuggestionManager.shared.clearLearnedWords()
                            refreshPersonalization()
                            statusBanner = "Learned word history cleared."
                        }) {
                            Label("Clear Learned History", systemImage: "trash")
                                .font(.caption)
                                .foregroundColor(.red)
                        }
                    }
                    .padding(.vertical, 4)

                    if let msg = statusBanner {
                        Text(msg)
                            .font(.caption2)
                            .foregroundColor(.green)
                    }
                }

                Section {
                    if let url = URL(string: "https://www.linkedin.com/in/fullstack-developer-dotnet-csharp-php/") {
                        Link(destination: url) {
                            HStack {
                                Spacer()
                                Text("Developed and maintained By Kavin Tech Services")
                                    .font(.footnote)
                                    .foregroundColor(.blue)
                                    .multilineTextAlignment(.center)
                                Spacer()
                            }
                        }
                    }
                }

                Section {
                    VStack(alignment: .leading, spacing: 6) {
                        HStack(spacing: 6) {
                            Text("☕ Buy Coffee or Toffee for me ❤️")
                                .font(.caption)
                                .foregroundColor(.secondary)
                            Spacer()
                            Button(action: {
                                showSupportInfoAlert = true
                            }) {
                                Image(systemName: "info.circle")
                                    .font(.caption)
                                    .foregroundColor(.blue)
                            }
                            .buttonStyle(.plain)
                            .alert(isPresented: $showSupportInfoAlert) {
                                Alert(
                                    title: Text("☕ Buy Coffee or Toffee ❤️"),
                                    message: Text("We are not collecting any data and we are not selling any ads. We keep this free app updated only through your voluntary support."),
                                    dismissButton: .default(Text("OK"))
                                )
                            }
                        }

                        HStack {
                            Text("siva585@federal")
                                .font(.caption)
                                .bold()
                                .foregroundColor(.blue)
                            Spacer()
                            Button(action: {
                                showUpiQrSheet = true
                            }) {
                                Text("QR")
                                    .font(.caption2)
                            }
                            .buttonStyle(.bordered)
                            .sheet(isPresented: $showUpiQrSheet) {
                                UpiQrSheetView(upiId: "siva585@federal")
                            }

                            Button(action: {
                                UIPasteboard.general.string = "siva585@federal"
                                statusBanner = "UPI ID copied: siva585@federal"
                            }) {
                                Text("Copy")
                                    .font(.caption2)
                            }
                            .buttonStyle(.bordered)
                        }
                    }
                }
            }
            .listStyle(InsetGroupedListStyle())
            .navigationTitle("Open Tamil Keyboard")
            .fileImporter(
                isPresented: $showImporter,
                allowedContentTypes: [UTType.xml, UTType(filenameExtension: "xml") ?? .xml],
                allowsMultipleSelection: false
            ) { result in
                switch result {
                case .success(let urls):
                    guard let url = urls.first else { return }
                    do {
                        let info = try store.importXml(from: url)
                        importedName = info.displayName
                        showImportSuccess = true
                    } catch {
                        importErrorMessage = error.localizedDescription
                    }
                case .failure(let err):
                    importErrorMessage = err.localizedDescription
                }
            }
            .alert(isPresented: $showImportSuccess) {
                Alert(
                    title: Text("Keymap Imported"),
                    message: Text("Successfully loaded '\(importedName)' and set as active keyboard."),
                    dismissButton: .default(Text("OK"))
                )
            }
            .sheet(isPresented: $showEmojiSheet) {
                EmojiCustomizerSheet(
                    initialKept: currentEmojis,
                    onSave: { kept in
                        store.saveCustomEmojisList(kept)
                        refreshPersonalization()
                        statusBanner = "Saved \(currentEmojis.count) emojis."
                    },
                    onReset: {
                        store.resetCustomEmojis()
                        refreshPersonalization()
                        statusBanner = "Restored all \(KeymapStore.defaultEmojis.count) emojis."
                    }
                )
            }
            .onAppear {
                refreshPersonalization()
            }
            .onChange(of: testText) { _ in
                learnedCounts = SuggestionManager.shared.getLearnedCounts()
            }
        }
    }

    private func refreshPersonalization() {
        currentEmojis = store.getCustomEmojisList()
        dontLearnFromTyping = store.isDontLearnFromTyping()
        learnedCounts = SuggestionManager.shared.getLearnedCounts()
    }

    private var activeKeymapName: String {
        store.availableKeymaps.first(where: { $0.id == store.activeKeymapId })?.displayName
            ?? "[English] English (Unicode) - Open Keyboard Community"
    }
}

private struct UpiQrSheetView: View {
    @Environment(\.presentationMode) private var presentationMode
    let upiId: String

    private func makeQrImage(from string: String) -> UIImage? {
        let context = CIContext()
        let filter = CIFilter.qrCodeGenerator()
        filter.setValue(Data(string.utf8), forKey: "inputMessage")
        filter.setValue("M", forKey: "inputCorrectionLevel")
        guard let outputImage = filter.outputImage else { return nil }
        let scaled = outputImage.transformed(by: CGAffineTransform(scaleX: 10, y: 10))
        guard let cgImg = context.createCGImage(scaled, from: scaled.extent) else { return nil }
        return UIImage(cgImage: cgImg)
    }

    private func shareQrImage(_ image: UIImage) {
        let vc = UIActivityViewController(activityItems: [image], applicationActivities: nil)
        if let scene = UIApplication.shared.connectedScenes.first as? UIWindowScene,
           let root = scene.windows.first?.rootViewController {
            root.present(vc, animated: true)
        }
    }

    var body: some View {
        let qrImg = makeQrImage(from: "upi://pay?pa=\(upiId)")
        return NavigationView {
            VStack(spacing: 16) {
                if let img = qrImg {
                    Image(uiImage: img)
                        .interpolation(.none)
                        .resizable()
                        .scaledToFit()
                        .frame(width: 220, height: 220)
                        .padding(14)
                        .background(Color.white)
                        .cornerRadius(12)
                }

                Text(upiId)
                    .font(.headline)
                    .foregroundColor(.blue)

                Text("Scan with any UPI app or save/share the QR image to upload from Photos.")
                    .font(.caption)
                    .foregroundColor(.secondary)
                    .multilineTextAlignment(.center)
                    .padding(.horizontal)

                if let img = qrImg {
                    Button(action: { shareQrImage(img) }) {
                        Label("Save / Share QR", systemImage: "square.and.arrow.up")
                            .font(.subheadline)
                    }
                    .buttonStyle(.borderedProminent)
                }

                Spacer()
            }
            .padding()
            .navigationTitle("Buy Coffee or Toffee")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .confirmationAction) {
                    Button("Done") { presentationMode.wrappedValue.dismiss() }
                }
            }
        }
    }
}

private struct EmojiCustomizerSheet: View {
    @Environment(\.presentationMode) private var presentationMode
    let onSave: ([String]) -> Void
    let onReset: () -> Void

    private let fullCatalog: [String]
    @State private var selectedSet: Set<String>
    @State private var extraInput: String = ""

    init(initialKept: [String], onSave: @escaping ([String]) -> Void, onReset: @escaping () -> Void) {
        self.onSave = onSave
        self.onReset = onReset
        var seen = Set<String>()
        var merged: [String] = []
        for e in KeymapStore.defaultEmojis + initialKept {
            if !seen.contains(e) {
                seen.insert(e)
                merged.append(e)
            }
        }
        self.fullCatalog = merged
        _selectedSet = State(initialValue: Set(initialKept))
    }

    var body: some View {
        NavigationView {
            VStack(alignment: .leading, spacing: 10) {
                let pages = max(1, (selectedSet.count + 25) / 26)
                Text("Keeping \(selectedSet.count) emojis (\(pages) page\(pages > 1 ? "s" : "") of 26 keys). Tap any emoji to keep or remove:")
                    .font(.caption)
                    .foregroundColor(.blue)
                    .padding(.horizontal)

                HStack(spacing: 8) {
                    Button("All (\(fullCatalog.count))") {
                        selectedSet = Set(fullCatalog)
                    }
                    .buttonStyle(.bordered)
                    .font(.caption)

                    Button("Top 26") {
                        selectedSet = Set(fullCatalog.prefix(26))
                    }
                    .buttonStyle(.bordered)
                    .font(.caption)

                    Button("Clear") {
                        selectedSet.removeAll()
                    }
                    .buttonStyle(.bordered)
                    .font(.caption)

                    Spacer()

                    Button("Reset All") {
                        onReset()
                        presentationMode.wrappedValue.dismiss()
                    }
                    .foregroundColor(.orange)
                    .font(.caption)
                }
                .padding(.horizontal)

                ScrollView {
                    LazyVGrid(columns: [GridItem(.adaptive(minimum: 42), spacing: 8)], spacing: 8) {
                        ForEach(fullCatalog, id: \.self) { emoji in
                            let isKept = selectedSet.contains(emoji)
                            Button(action: {
                                if isKept {
                                    selectedSet.remove(emoji)
                                } else {
                                    selectedSet.insert(emoji)
                                }
                            }) {
                                Text(emoji)
                                    .font(.system(size: 24))
                                    .frame(width: 42, height: 42)
                                    .background(isKept ? Color.blue.opacity(0.25) : Color.gray.opacity(0.15))
                                    .overlay(
                                        RoundedRectangle(cornerRadius: 8)
                                            .stroke(isKept ? Color.blue : Color.clear, lineWidth: 1.5)
                                    )
                                    .cornerRadius(8)
                            }
                        }
                    }
                    .padding(.horizontal)
                }

                TextField("Optional: paste extra emojis to add...", text: $extraInput)
                    .textFieldStyle(RoundedBorderTextFieldStyle())
                    .padding(.horizontal)
            }
            .padding(.top, 8)
            .navigationTitle("Customize Emojis")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("Cancel") {
                        presentationMode.wrappedValue.dismiss()
                    }
                }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Save") {
                        let keptOrdered = fullCatalog.filter { selectedSet.contains($0) }
                        let extras = KeymapStore.shared.parseEmojiClusters(extraInput)
                        onSave(keptOrdered + extras)
                        presentationMode.wrappedValue.dismiss()
                    }
                }
            }
        }
    }
}
