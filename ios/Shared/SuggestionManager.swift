import Foundation

/// Adaptive English + Tamil word prediction and frequency-based user behavior learning engine.
public final class SuggestionManager {
    public static let shared = SuggestionManager()

    private static let keyLearnedEnglish = "learned_english"
    private static let keyLearnedTamil = "learned_tamil"
    private static let maxLearnedWords = 500

    private let lock = NSLock()
    private var defaults: UserDefaults
    private var englishWords: [String] = []
    private var tamilWords: [String] = []
    private var learnedEnglish: [String: Int] = [:]
    private var learnedTamil: [String: Int] = [:]

    public init(defaults: UserDefaults? = UserDefaults(suiteName: KeymapStore.appGroupId) ?? UserDefaults.standard) {
        self.defaults = defaults ?? UserDefaults.standard
        loadDictionaries()
        loadLearnedWords()
    }

    private func findDictionaryUrl(named filename: String) -> URL? {
        let nameParts = (filename as NSString).deletingPathExtension
        let ext = (filename as NSString).pathExtension
        let bundles = [Bundle.main, Bundle(for: SuggestionManager.self)]
        for bundle in bundles {
            if let direct = bundle.url(forResource: nameParts, withExtension: ext) {
                return direct
            }
            if let sub = bundle.url(forResource: nameParts, withExtension: ext, subdirectory: "Dictionaries") {
                return sub
            }
        }
        return nil
    }

    private static func hasInvalidConsecutiveTamilMarks(_ word: String) -> Bool {
        var prevWasMark = false
        for scalar in word.unicodeScalars {
            let isMark = (scalar.value >= 0x0BBE && scalar.value <= 0x0BCD)
            if isMark && prevWasMark { return true }
            prevWasMark = isMark
        }
        return false
    }

    private static func containsTamilChar(_ text: String) -> Bool {
        return text.unicodeScalars.contains { $0.value >= 0x0B80 && $0.value <= 0x0BFF }
    }

    private func loadDictionaries() {
        if let engUrl = findDictionaryUrl(named: "english_words.txt"),
           let content = try? String(contentsOf: engUrl, encoding: .utf8) {
            englishWords = content
                .components(separatedBy: .newlines)
                .map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }
                .filter { !$0.isEmpty }
        } else {
            englishWords = [
                "the", "be", "to", "of", "and", "a", "in", "that", "have", "i", "it", "for", "not", "on", "with",
                "he", "as", "you", "do", "at", "this", "but", "his", "by", "from", "they", "we", "say", "her",
                "she", "or", "an", "will", "my", "one", "all", "would", "there", "their", "what", "so", "up",
                "out", "if", "about", "who", "get", "which", "go", "me", "when", "make", "can", "like", "time",
                "keyboard", "typing", "ios", "iphone", "mobile", "message", "please", "thank", "welcome"
            ]
        }

        var loadedTamil: [String] = []
        if let tamUrl = findDictionaryUrl(named: "tamil_words.txt"),
           let content = try? String(contentsOf: tamUrl, encoding: .utf8) {
            loadedTamil = content
                .components(separatedBy: .newlines)
                .map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }
                .filter { !$0.isEmpty && !SuggestionManager.hasInvalidConsecutiveTamilMarks($0) }
        }

        let essentialTamil = [
            "வணக்கம்", "தமிழ்", "நன்றி", "இந்த", "ஒரு", "நான்", "நீ", "அவர்", "அவர்கள்", "நாம்", "நீங்கள்",
            "வேண்டும்", "இல்லை", "இருக்கிறது", "உள்ளது", "செய்ய", "சொல்லுங்கள்", "வாருங்கள்", "போங்கள்",
            "நல்ல", "பெரிய", "முக்கியமான", "நேரம்", "இடம்", "நாடு", "ஊர்", "மனிதன்", "மக்கள்", "அம்மா", "அப்பா",
            "எப்படி", "இருக்கிறீர்கள்", "நலமா", "காலை", "மாலை", "இரவு", "இன்று", "நாளை", "நேற்று"
        ]
        var tamilSet = Set(loadedTamil)
        for w in essentialTamil where !tamilSet.contains(w) {
            loadedTamil.append(w)
            tamilSet.insert(w)
        }

        englishWords.sort()
        loadedTamil.sort()
        tamilWords = loadedTamil
    }

    private func loadLearnedWords() {
        lock.lock()
        defer { lock.unlock() }
        learnedEnglish = deserializeLearned(defaults.string(forKey: SuggestionManager.keyLearnedEnglish))
        learnedTamil = deserializeLearned(defaults.string(forKey: SuggestionManager.keyLearnedTamil))
    }

    private func deserializeLearned(_ raw: String?) -> [String: Int] {
        guard let raw = raw, !raw.isEmpty else { return [:] }
        var map = [String: Int]()
        for entry in raw.components(separatedBy: "\n") {
            let parts = entry.components(separatedBy: "\t")
            if parts.count == 2 {
                let word = parts[0].trimmingCharacters(in: .whitespacesAndNewlines)
                let score = Int(parts[1]) ?? 1
                if !word.isEmpty && score > 0 {
                    map[word] = score
                }
            }
        }
        return map
    }

    private func persistLearnedLocked(key: String, source: inout [String: Int]) {
        let sorted = source.sorted { a, b in
            if a.value != b.value { return a.value > b.value }
            return a.key < b.key
        }
        let capped = Array(sorted.prefix(SuggestionManager.maxLearnedWords))
        if source.count > SuggestionManager.maxLearnedWords {
            var trimmed = [String: Int]()
            for (k, v) in capped { trimmed[k] = v }
            source = trimmed
        }
        let serialized = capped.map { "\($0.key)\t\($0.value)" }.joined(separator: "\n")
        defaults.set(serialized, forKey: key)
        defaults.synchronize()
    }

    public func learnWord(_ word: String, language: String, isExplicitPick: Bool = false) {
        let clean = word.trimmingCharacters(in: .whitespacesAndNewlines)
        guard clean.count >= 2 else { return }
        let langLower = language.lowercased()
        if langLower.contains("sans") || langLower.contains("sanskrit") || langLower.contains("devanagari") {
            return
        }

        let containsTamil = SuggestionManager.containsTamilChar(clean)
        let isTamil = containsTamil || langLower.contains("tamil")
        let isAsciiWord = !containsTamil && clean.allSatisfy {
            ($0 >= "a" && $0 <= "z") || ($0 >= "A" && $0 <= "Z") || $0 == "'"
        }
        let delta = isExplicitPick ? 3 : 1

        lock.lock()
        defer { lock.unlock() }
        if isTamil && !SuggestionManager.hasInvalidConsecutiveTamilMarks(clean) {
            learnedTamil[clean] = (learnedTamil[clean] ?? 0) + delta
            persistLearnedLocked(key: SuggestionManager.keyLearnedTamil, source: &learnedTamil)
        } else if isAsciiWord {
            let normalized = clean.lowercased()
            learnedEnglish[normalized] = (learnedEnglish[normalized] ?? 0) + delta
            persistLearnedLocked(key: SuggestionManager.keyLearnedEnglish, source: &learnedEnglish)
        }
    }

    public func getLearnedCounts() -> (tamil: Int, english: Int) {
        lock.lock()
        defer { lock.unlock() }
        return (learnedTamil.count, learnedEnglish.count)
    }

    public func clearLearnedWords() {
        lock.lock()
        defer { lock.unlock() }
        learnedTamil.removeAll()
        learnedEnglish.removeAll()
        defaults.removeObject(forKey: SuggestionManager.keyLearnedTamil)
        defaults.removeObject(forKey: SuggestionManager.keyLearnedEnglish)
        defaults.synchronize()
    }

    public func getSuggestions(
        prefix: String,
        language: String,
        isEnglishLayout: Bool,
        avoidSuggestions: Bool = false
    ) -> [String] {
        if avoidSuggestions { return [] }

        let cleanPrefix = prefix.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !cleanPrefix.isEmpty else { return [] }

        let langLower = language.lowercased()
        if langLower.contains("sans") || langLower.contains("sanskrit") || langLower.contains("devanagari") {
            return []
        }

        let hasTamilChars = SuggestionManager.containsTamilChar(cleanPrefix)
        let isEnglish = !hasTamilChars && (isEnglishLayout || langLower.contains("english"))
        let isTamil = hasTamilChars || langLower.contains("tamil")

        lock.lock()
        let currentLearnedEng = learnedEnglish
        let currentLearnedTam = learnedTamil
        lock.unlock()

        var matches: [String] = []
        if isEnglish {
            let lower = cleanPrefix.lowercased()
            let isCapitalized = cleanPrefix.first?.isUppercase ?? false
            let learnedMatches = currentLearnedEng
                .filter { $0.key.hasPrefix(lower) }
                .sorted { a, b in
                    if a.value != b.value { return a.value > b.value }
                    if a.key.count != b.key.count { return a.key.count < b.key.count }
                    return a.key < b.key
                }
                .map { $0.key }

            var seen = Set<String>()
            for w in learnedMatches {
                if matches.count >= 3 { break }
                if !seen.contains(w) {
                    seen.insert(w)
                    matches.append(w)
                }
            }
            if matches.count < 3 {
                for w in englishWords where w.hasPrefix(lower) {
                    if !seen.contains(w) {
                        seen.insert(w)
                        matches.append(w)
                        if matches.count >= 3 { break }
                    }
                }
            }
            if isCapitalized {
                matches = matches.map { word in
                    guard let first = word.first else { return word }
                    return String(first).uppercased() + String(word.dropFirst())
                }
            }
        } else if isTamil {
            let learnedMatches = currentLearnedTam
                .filter { $0.key.hasPrefix(cleanPrefix) }
                .sorted { a, b in
                    if a.value != b.value { return a.value > b.value }
                    if a.key.count != b.key.count { return a.key.count < b.key.count }
                    return a.key < b.key
                }
                .map { $0.key }

            var seen = Set<String>()
            for w in learnedMatches {
                if matches.count >= 3 { break }
                if !seen.contains(w) {
                    seen.insert(w)
                    matches.append(w)
                }
            }
            if matches.count < 3 {
                for w in tamilWords where w.hasPrefix(cleanPrefix) {
                    if !seen.contains(w) {
                        seen.insert(w)
                        matches.append(w)
                        if matches.count >= 3 { break }
                    }
                }
            }
        }

        switch matches.count {
        case 0:
            if isEnglish {
                let first = cleanPrefix.first.map { String($0).uppercased() } ?? ""
                let cap = first + String(cleanPrefix.dropFirst())
                return [cleanPrefix, cap, ""]
            } else {
                return ["", cleanPrefix, ""]
            }
        case 1:
            return ["", matches[0], ""]
        case 2:
            return [matches[0], matches[1], ""]
        default:
            return [matches[0], matches[1], matches[2]]
        }
    }
}
