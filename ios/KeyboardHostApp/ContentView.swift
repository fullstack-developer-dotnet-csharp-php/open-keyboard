import SwiftUI
import UniformTypeIdentifiers

struct ContentView: View {
    @StateObject private var store = KeymapStore.shared
    @State private var showImporter = false
    @State private var importErrorMessage: String? = nil
    @State private var showImportSuccess = false
    @State private var importedName = ""
    @State private var testText = ""
    @State private var showEmojiSheet = false
    @State private var currentEmojis: [String] = KeymapStore.shared.getCustomEmojisList()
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
                    Text("Installed Keymap Layouts (\(store.availableKeymaps.count))")
                        .font(.subheadline)
                        .bold()
                    Spacer()
                    Button(action: { showImporter = true }) {
                        Label("Import XML", systemImage: "plus.circle.fill")
                            .font(.caption)
                    }
                }) {
                    ForEach(store.availableKeymaps) { keymap in
                        HStack {
                            VStack(alignment: .leading, spacing: 4) {
                                Text(keymap.displayName)
                                    .font(.system(size: 14, weight: .semibold))
                                    .foregroundColor(.primary)

                                let gridSuffix = keymap.r1Size > 0
                                    ? " • Grid \(keymap.r1Size)-\(keymap.r2Size)-\(keymap.r3Size)-\(keymap.r4Size)"
                                    : ""
                                Text("\(keymap.ruleCount) mappings\(gridSuffix) • \(keymap.author)")
                                    .font(.caption)
                                    .foregroundColor(.secondary)
                            }

                            Spacer()

                            if keymap.id == store.activeKeymapId {
                                Image(systemName: "checkmark.circle.fill")
                                    .foregroundColor(.blue)
                                    .font(.title3)
                            }

                            Text(keymap.isBuiltIn ? "BUILT-IN" : "CUSTOM")
                                .font(.system(size: 9, weight: .bold))
                                .padding(.horizontal, 6)
                                .padding(.vertical, 2)
                                .background(keymap.isBuiltIn ? Color.blue.opacity(0.1) : Color.green.opacity(0.1))
                                .foregroundColor(keymap.isBuiltIn ? .blue : .green)
                                .cornerRadius(4)
                        }
                        .contentShape(Rectangle())
                        .onTapGesture {
                            store.selectKeymap(id: keymap.id)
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
                        Text("Auto-learning words: \(learnedCounts.tamil) Tamil, \(learnedCounts.english) English")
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
        learnedCounts = SuggestionManager.shared.getLearnedCounts()
    }

    private var activeKeymapName: String {
        store.availableKeymaps.first(where: { $0.id == store.activeKeymapId })?.displayName
            ?? "[English] English (Unicode) - Open Keyboard Community"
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
