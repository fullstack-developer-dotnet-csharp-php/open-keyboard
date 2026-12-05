package org.openkeyboard.engine

import org.openkeyboard.model.EngineResult

class OpenKeyboardEngine(val parsedKeymap: ParsedKeymap) {

    private class TrieNode {
        val children = HashMap<Char, TrieNode>()
        var mappedValue: String? = null
    }

    private data class HistoryEntry(val buffer: String, val output: String)

    private val rootDefault = TrieNode()
    private val layerRoots = HashMap<String, TrieNode>()
    private val buffer = StringBuilder()
    private var lastOutput: String = ""
    private val history = ArrayDeque<HistoryEntry>()

    private fun pushHistory(buf: String, out: String) {
        if (out.isEmpty()) return
        if (history.size >= 16) {
            history.removeFirst()
        }
        history.addLast(HistoryEntry(buf, out))
    }

    private fun restorePreviousIfMapped(): Boolean {
        if (history.isNotEmpty() && history.last().buffer.isNotEmpty()) {
            val prev = history.removeLast()
            buffer.clear()
            buffer.append(prev.buffer)
            lastOutput = prev.output
            return true
        }
        return false
    }

    init {
        buildTries()
    }

    private fun buildTries() {
        // Build default/Tamil Trie
        for ((keySeq, target) in parsedKeymap.mappings) {
            var curr = rootDefault
            for (ch in keySeq) {
                curr = curr.children.getOrPut(ch) { TrieNode() }
            }
            curr.mappedValue = target
        }

        // Build Tries for specific layers (e.g. CapsEnglish, SmallEnglish, Tamil)
        for ((layerName, map) in parsedKeymap.layerMappings) {
            val root = layerRoots.getOrPut(layerName) { TrieNode() }
            for ((keySeq, target) in map) {
                var curr = root
                for (ch in keySeq) {
                    curr = curr.children.getOrPut(ch) { TrieNode() }
                }
                curr.mappedValue = target
            }
        }
    }

    private fun getRootForLayer(layer: String): TrieNode {
        return layerRoots[layer]
            ?: if (layer.equals("Base", ignoreCase = true) ||
                   layer.equals("Default", ignoreCase = true) ||
                   layer.equals(parsedKeymap.info.language, ignoreCase = true)) rootDefault
               else rootDefault
    }

    @Synchronized
    fun handleKeyPress(char: Char, layer: String = "Base"): EngineResult {
        // Handle English bypass if no custom Trie rules exist
        if (layer.equals("CapsEnglish", ignoreCase = true) && !layerRoots.containsKey("CapsEnglish")) {
            reset()
            return EngineResult(
                deleteCount = 0,
                insertText = char.uppercaseChar().toString(),
                currentBuffer = ""
            )
        }
        if (layer.equals("SmallEnglish", ignoreCase = true) && !layerRoots.containsKey("SmallEnglish")) {
            reset()
            return EngineResult(
                deleteCount = 0,
                insertText = char.lowercaseChar().toString(),
                currentBuffer = ""
            )
        }

        val root = getRootForLayer(layer)
        val candidate = buffer.toString() + char
        if (hasPrefix(root, candidate)) {
            buffer.append(char)
            val match = getExactMatch(root, buffer.toString())
            if (match != null) {
                val deleteCount = lastOutput.length
                lastOutput = match
                return EngineResult(
                    deleteCount = deleteCount,
                    insertText = match,
                    currentBuffer = buffer.toString()
                )
            } else {
                return EngineResult(
                    deleteCount = 0,
                    insertText = "",
                    currentBuffer = buffer.toString()
                )
            }
        } else {
            val oldBuffer = buffer.toString()
            val oldOutput = lastOutput
            if (oldBuffer.isNotEmpty() && oldOutput.isNotEmpty()) {
                pushHistory(oldBuffer, oldOutput)
            }
            buffer.clear()
            lastOutput = ""

            val charStr = char.toString()
            if (hasPrefix(root, charStr)) {
                buffer.append(char)
                val match = getExactMatch(root, charStr)
                if (match != null) {
                    lastOutput = match
                    return EngineResult(
                        deleteCount = 0,
                        insertText = match,
                        currentBuffer = buffer.toString()
                    )
                } else {
                    return EngineResult(
                        deleteCount = 0,
                        insertText = "",
                        currentBuffer = buffer.toString()
                    )
                }
            } else {
                // If not in root Trie, check if Caps or Small
                val fallback = when {
                    layer.equals("CapsEnglish", ignoreCase = true) -> char.uppercaseChar().toString()
                    layer.equals("SmallEnglish", ignoreCase = true) -> char.lowercaseChar().toString()
                    else -> charStr
                }
                if (char.isWhitespace()) {
                    history.clear()
                } else {
                    pushHistory("", fallback)
                }
                return EngineResult(
                    deleteCount = 0,
                    insertText = fallback,
                    currentBuffer = ""
                )
            }
        }
    }

    @Synchronized
    fun handleBackspace(layer: String = "Base"): EngineResult {
        if (layer.equals("CapsEnglish", ignoreCase = true) || layer.equals("SmallEnglish", ignoreCase = true)) {
            reset()
            return EngineResult(
                deleteCount = 1,
                insertText = "",
                currentBuffer = ""
            )
        }

        val root = getRootForLayer(layer)
        if (buffer.isNotEmpty()) {
            val deleteCount = lastOutput.length
            buffer.deleteCharAt(buffer.length - 1)
            if (buffer.isNotEmpty()) {
                val match = getExactMatch(root, buffer.toString())
                if (match == null && deleteCount > 0) {
                    buffer.clear()
                    lastOutput = ""
                    restorePreviousIfMapped()
                    return EngineResult(
                        deleteCount = deleteCount,
                        insertText = "",
                        currentBuffer = buffer.toString()
                    )
                }
                lastOutput = match ?: ""
                return EngineResult(
                    deleteCount = deleteCount,
                    insertText = lastOutput,
                    currentBuffer = buffer.toString()
                )
            } else {
                lastOutput = ""
                val restored = restorePreviousIfMapped()
                val effectiveDelete = if (deleteCount > 0) {
                    deleteCount
                } else if (restored) {
                    // Cancelling an invisible prefix (e.g. dead key) should keep prior character intact
                    0
                } else {
                    1
                }
                return EngineResult(
                    deleteCount = effectiveDelete,
                    insertText = "",
                    currentBuffer = buffer.toString()
                )
            }
        }
        if (history.isNotEmpty()) {
            val prev = history.removeLast()
            val deleteCount = prev.output.length.coerceAtLeast(1)
            if (prev.buffer.isEmpty()) {
                restorePreviousIfMapped()
            } else {
                buffer.clear()
                buffer.append(prev.buffer)
                lastOutput = prev.output
            }
            return EngineResult(
                deleteCount = deleteCount,
                insertText = "",
                currentBuffer = buffer.toString()
            )
        }
        return EngineResult(
            deleteCount = 1,
            insertText = "",
            currentBuffer = ""
        )
    }

    @Synchronized
    fun reset() {
        buffer.clear()
        lastOutput = ""
        history.clear()
    }

    private fun hasPrefix(root: TrieNode, prefix: String): Boolean {
        var curr = root
        for (ch in prefix) {
            val next = curr.children[ch] ?: return false
            curr = next
        }
        return true
    }

    private fun getExactMatch(root: TrieNode, seq: String): String? {
        var curr = root
        for (ch in seq) {
            val next = curr.children[ch] ?: return null
            curr = next
        }
        return curr.mappedValue
    }

    val lastOutputText: String get() = lastOutput

    @Synchronized
    fun setBufferAndOutput(keySeq: String, output: String, pushPrevious: Boolean = false) {
        if (pushPrevious) {
            if (buffer.isNotEmpty() && lastOutput.isNotEmpty()) {
                pushHistory(buffer.toString(), lastOutput)
            }
        } else {
            history.clear()
        }
        buffer.clear()
        buffer.append(keySeq)
        lastOutput = output
    }

    @Synchronized
    fun findKeySequenceForOutput(output: String, layer: String = "Base"): String? {
        val map = parsedKeymap.layerMappings[layer] ?: parsedKeymap.mappings
        val bestInLayer = map.entries.filter { it.value == output }.minByOrNull { it.key.length }?.key
        if (bestInLayer != null) return bestInLayer
        return parsedKeymap.mappings.entries.filter { it.value == output }.minByOrNull { it.key.length }?.key
    }

    fun hasKeyMapping(keySeq: String, layer: String = "Base"): Boolean {
        val root = getRootForLayer(layer)
        return getExactMatch(root, keySeq) != null
    }

    fun getBadgeForChar(key: Char, layer: String = "Base"): String? {
        val layerBadgeMap = parsedKeymap.layerBadges[layer]
        if (layerBadgeMap != null && layerBadgeMap.containsKey(key.toString())) {
            return layerBadgeMap[key.toString()]
        }
        val langBadgeMap = parsedKeymap.layerBadges[parsedKeymap.info.language]
        if (langBadgeMap != null && langBadgeMap.containsKey(key.toString())) {
            return langBadgeMap[key.toString()]
        }
        return parsedKeymap.singleCharBadges[key.toString()]
    }

    fun getLongPressBadge(key: Char): String? {
        return parsedKeymap.longPressBadges[key.toString()]
            ?: parsedKeymap.longPressBadges[key.lowercaseChar().toString()]
            ?: getLongPressChar(key)
    }

    fun getLongPressChar(key: Char): String? {
        return parsedKeymap.longPressMappings[key.toString()]
            ?: parsedKeymap.longPressMappings[key.lowercaseChar().toString()]
    }
}
