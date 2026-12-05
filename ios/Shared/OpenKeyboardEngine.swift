import Foundation

public class OpenKeyboardEngine {

    private class TrieNode {
        var children = [Character: TrieNode]()
        var mappedValue: String? = nil
    }

    private struct HistoryEntry {
        let buffer: String
        let output: String
    }

    public let parsedKeymap: ParsedKeymap
    private let defaultRoot = TrieNode()
    private var layerRoots = [String: TrieNode]()
    private var buffer = ""
    private var lastOutput = ""
    private var history = [HistoryEntry]()

    private func pushHistory(_ buf: String, _ out: String) {
        guard !out.isEmpty else { return }
        if history.count >= 16 {
            history.removeFirst()
        }
        history.append(HistoryEntry(buffer: buf, output: out))
    }

    @discardableResult
    private func restorePreviousIfMapped() -> Bool {
        if let last = history.last, !last.buffer.isEmpty {
            history.removeLast()
            buffer = last.buffer
            lastOutput = last.output
            return true
        }
        return false
    }

    public var lastOutputText: String {
        return lastOutput
    }

    public init(parsedKeymap: ParsedKeymap) {
        self.parsedKeymap = parsedKeymap
        buildTries()
    }

    private func buildTries() {
        for (keySeq, target) in parsedKeymap.mappings {
            insertIntoTrie(defaultRoot, keySeq: keySeq, target: target)
        }
        for (layerName, map) in parsedKeymap.layerMappings {
            let lRoot = TrieNode()
            for (keySeq, target) in map {
                insertIntoTrie(lRoot, keySeq: keySeq, target: target)
            }
            layerRoots[layerName] = lRoot
        }
    }

    private func insertIntoTrie(_ targetRoot: TrieNode, keySeq: String, target: String) {
        var curr = targetRoot
        for ch in keySeq {
            if let child = curr.children[ch] {
                curr = child
            } else {
                let newNode = TrieNode()
                curr.children[ch] = newNode
                curr = newNode
            }
        }
        curr.mappedValue = target
    }

    private func getRootForLayer(_ layer: String) -> TrieNode {
        if layer.isEmpty || layer.caseInsensitiveCompare("Base") == .orderedSame {
            return defaultRoot
        }
        if let root = layerRoots[layer] { return root }
        if let root = layerRoots[parsedKeymap.info.language] { return root }
        return defaultRoot
    }

    public func handleKeyPress(_ char: Character, layer: String = "Base") -> EngineResult {
        if layer.caseInsensitiveCompare("CapsEnglish") == .orderedSame && layerRoots["CapsEnglish"] == nil {
            reset()
            return EngineResult(deleteCount: 0, insertText: String(char).uppercased(), currentBuffer: "")
        }
        if layer.caseInsensitiveCompare("SmallEnglish") == .orderedSame && layerRoots["SmallEnglish"] == nil {
            reset()
            return EngineResult(deleteCount: 0, insertText: String(char).lowercased(), currentBuffer: "")
        }

        let root = getRootForLayer(layer)
        let candidate = buffer + String(char)
        if hasPrefix(root, candidate) {
            buffer = candidate
            if let match = getExactMatch(root, buffer) {
                let delCount = lastOutput.utf16.count
                lastOutput = match
                return EngineResult(deleteCount: delCount, insertText: match, currentBuffer: buffer)
            } else {
                return EngineResult(deleteCount: 0, insertText: "", currentBuffer: buffer)
            }
        } else {
            let oldBuffer = buffer
            let oldOutput = lastOutput
            if !oldBuffer.isEmpty && !oldOutput.isEmpty {
                pushHistory(oldBuffer, oldOutput)
            }
            buffer = ""
            lastOutput = ""

            let single = String(char)
            if hasPrefix(root, single) {
                buffer = single
                if let match = getExactMatch(root, single) {
                    lastOutput = match
                    return EngineResult(deleteCount: 0, insertText: match, currentBuffer: buffer)
                } else {
                    return EngineResult(deleteCount: 0, insertText: "", currentBuffer: buffer)
                }
            } else {
                let fallback: String
                if layer.caseInsensitiveCompare("CapsEnglish") == .orderedSame {
                    fallback = single.uppercased()
                } else if layer.caseInsensitiveCompare("SmallEnglish") == .orderedSame {
                    fallback = single.lowercased()
                } else {
                    fallback = single
                }
                if char.isWhitespace {
                    history.removeAll()
                } else {
                    pushHistory("", fallback)
                }
                return EngineResult(deleteCount: 0, insertText: fallback, currentBuffer: "")
            }
        }
    }

    public func handleBackspace(layer: String = "Base") -> EngineResult {
        if layer.caseInsensitiveCompare("CapsEnglish") == .orderedSame ||
           layer.caseInsensitiveCompare("SmallEnglish") == .orderedSame {
            reset()
            return EngineResult(deleteCount: 1, insertText: "", currentBuffer: "")
        }

        let root = getRootForLayer(layer)
        if !buffer.isEmpty {
            let delCount = lastOutput.utf16.count
            buffer.removeLast()
            if !buffer.isEmpty {
                let match = getExactMatch(root, buffer)
                if match == nil && delCount > 0 {
                    buffer = ""
                    lastOutput = ""
                    restorePreviousIfMapped()
                    return EngineResult(deleteCount: delCount, insertText: "", currentBuffer: buffer)
                }
                lastOutput = match ?? ""
                return EngineResult(deleteCount: delCount, insertText: lastOutput, currentBuffer: buffer)
            } else {
                lastOutput = ""
                let restored = restorePreviousIfMapped()
                let effectiveDelete: Int
                if delCount > 0 {
                    effectiveDelete = delCount
                } else if restored {
                    effectiveDelete = 0
                } else {
                    effectiveDelete = 1
                }
                return EngineResult(deleteCount: effectiveDelete, insertText: "", currentBuffer: buffer)
            }
        }
        if let prev = history.popLast() {
            let delCount = max(1, prev.output.utf16.count)
            if prev.buffer.isEmpty {
                restorePreviousIfMapped()
            } else {
                buffer = prev.buffer
                lastOutput = prev.output
            }
            return EngineResult(deleteCount: delCount, insertText: "", currentBuffer: buffer)
        }
        return EngineResult(deleteCount: 1, insertText: "", currentBuffer: "")
    }

    public func reset() {
        buffer = ""
        lastOutput = ""
        history.removeAll()
    }

    public func setBufferAndOutput(_ keySeq: String, output: String, pushPrevious: Bool = false) {
        if pushPrevious {
            if !buffer.isEmpty && !lastOutput.isEmpty {
                pushHistory(buffer, lastOutput)
            }
        } else {
            history.removeAll()
        }
        buffer = keySeq
        lastOutput = output
    }

    public func findKeySequenceForOutput(_ output: String, layer: String = "Base") -> String? {
        let map = parsedKeymap.layerMappings[layer] ?? parsedKeymap.mappings
        if let best = map.filter({ $0.value == output }).min(by: { $0.key.count < $1.key.count })?.key {
            return best
        }
        return parsedKeymap.mappings.filter { $0.value == output }.min(by: { $0.key.count < $1.key.count })?.key
    }

    public func hasKeyMapping(_ keySeq: String, layer: String = "Base") -> Bool {
        let root = getRootForLayer(layer)
        return getExactMatch(root, keySeq) != nil
    }

    private func hasPrefix(_ root: TrieNode, _ prefix: String) -> Bool {
        var curr = root
        for ch in prefix {
            guard let next = curr.children[ch] else { return false }
            curr = next
        }
        return true
    }

    private func getExactMatch(_ root: TrieNode, _ seq: String) -> String? {
        var curr = root
        for ch in seq {
            guard let next = curr.children[ch] else { return nil }
            curr = next
        }
        return curr.mappedValue
    }

    public func getBadgeForChar(_ char: Character, layer: String = "Base") -> String? {
        let key = String(char)
        if let layerBadgeMap = parsedKeymap.layerBadges[layer], let v = layerBadgeMap[key] {
            return v
        }
        if let langBadgeMap = parsedKeymap.layerBadges[parsedKeymap.info.language], let v = langBadgeMap[key] {
            return v
        }
        return parsedKeymap.singleCharBadges[key]
    }

    public func getLongPressChar(_ key: Character, layer: String = "Base") -> String? {
        let k = String(key)
        return parsedKeymap.longPressMappings[k] ?? parsedKeymap.longPressMappings[k.lowercased()]
    }

    public func getLongPressBadge(_ key: Character) -> String? {
        let k = String(key)
        return parsedKeymap.longPressBadges[k] ?? parsedKeymap.longPressBadges[k.lowercased()]
    }
}
