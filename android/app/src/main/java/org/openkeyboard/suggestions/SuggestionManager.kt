package org.openkeyboard.suggestions

import android.content.Context
import java.io.BufferedReader
import java.io.InputStreamReader
import java.util.concurrent.ConcurrentHashMap

class SuggestionManager(private val context: Context) {

    private val prefs = context.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)
    private val englishWords = mutableListOf<String>()
    private val tamilWords = mutableListOf<String>()
    private val learnedEnglish = ConcurrentHashMap<String, Int>()
    private val learnedTamil = ConcurrentHashMap<String, Int>()
    private var isLoaded = false

    companion object {
        private const val PREFS_NAME = "open_keyboard_learned_words"
        private const val KEY_LEARNED_ENGLISH = "learned_english"
        private const val KEY_LEARNED_TAMIL = "learned_tamil"
        private const val MAX_LEARNED_WORDS = 500
        private val INVALID_TAMIL_MARKS = Regex("[\u0BBE-\u0BCD]{2,}")
        private val TAMIL_CHAR_REGEX = Regex("[\u0B80-\u0BFF]")
    }

    init {
        loadDictionaries()
        loadLearnedWords()
    }

    private fun loadDictionaries() {
        try {
            context.assets.open("dictionaries/english_words.txt").use { stream ->
                BufferedReader(InputStreamReader(stream, Charsets.UTF_8)).useLines { lines ->
                    englishWords.addAll(lines.map { it.trim() }.filter { it.isNotEmpty() })
                }
            }
        } catch (_: Exception) {
            englishWords.addAll(listOf(
                "the", "be", "to", "of", "and", "a", "in", "that", "have", "i", "it", "for", "not", "on", "with",
                "he", "as", "you", "do", "at", "this", "but", "his", "by", "from", "they", "we", "say", "her",
                "she", "or", "an", "will", "my", "one", "all", "would", "there", "their", "what", "so", "up",
                "out", "if", "about", "who", "get", "which", "go", "me", "when", "make", "can", "like", "time",
                "keyboard", "typing", "android", "device", "mobile", "message", "please", "thank", "welcome"
            ))
        }

        try {
            context.assets.open("dictionaries/tamil_words.txt").use { stream ->
                BufferedReader(InputStreamReader(stream, Charsets.UTF_8)).useLines { lines ->
                    tamilWords.addAll(
                        lines.map { it.trim() }
                            .filter { it.isNotEmpty() && !INVALID_TAMIL_MARKS.containsMatchIn(it) }
                    )
                }
            }
        } catch (_: Exception) {
            // Fallback handled below
        }

        val essentialTamil = listOf(
            "வணக்கம்", "தமிழ்", "நன்றி", "இந்த", "ஒரு", "நான்", "நீ", "அவர்", "அவர்கள்", "நாம்", "நீங்கள்",
            "வேண்டும்", "இல்லை", "இருக்கிறது", "உள்ளது", "செய்ய", "சொல்லுங்கள்", "வாருங்கள்", "போங்கள்",
            "நல்ல", "பெரிய", "முக்கியமான", "நேரம்", "இடம்", "நாடு", "ஊர்", "மனிதன்", "மக்கள்", "அம்மா", "அப்பா",
            "எப்படி", "இருக்கிறீர்கள்", "நலமா", "காலை", "மாலை", "இரவு", "இன்று", "நாளை", "நேற்று"
        )
        val existingSet = tamilWords.toHashSet()
        for (w in essentialTamil) {
            if (!existingSet.contains(w)) tamilWords.add(w)
        }

        englishWords.sort()
        tamilWords.sort()
        isLoaded = true
    }

    private fun loadLearnedWords() {
        deserializeLearned(prefs.getString(KEY_LEARNED_ENGLISH, ""), learnedEnglish)
        deserializeLearned(prefs.getString(KEY_LEARNED_TAMIL, ""), learnedTamil)
    }

    private fun deserializeLearned(raw: String?, target: ConcurrentHashMap<String, Int>) {
        if (raw.isNullOrBlank()) return
        for (entry in raw.split("\n")) {
            val parts = entry.split("\t")
            if (parts.size == 2) {
                val word = parts[0].trim()
                val score = parts[1].toIntOrNull() ?: 1
                if (word.isNotEmpty() && score > 0) {
                    target[word] = score
                }
            }
        }
    }

    private fun persistLearned(key: String, source: ConcurrentHashMap<String, Int>) {
        val entries = source.entries
            .sortedByDescending { it.value }
            .take(MAX_LEARNED_WORDS)
        if (source.size > MAX_LEARNED_WORDS) {
            val keep = entries.map { it.key }.toHashSet()
            source.keys.filter { !keep.contains(it) }.forEach { source.remove(it) }
        }
        val serialized = entries.joinToString("\n") { "${it.key}\t${it.value}" }
        prefs.edit().putString(key, serialized).apply()
    }

    /**
     * Automatically learn a completed or selected word so future suggestions adapt to user behavior.
     */
    fun learnWord(word: String, language: String, isExplicitPick: Boolean = false) {
        val clean = word.trim()
        if (clean.length < 2) return
        val langLower = language.lowercase()
        if (langLower.contains("sans") || langLower.contains("sanskrit") || langLower.contains("devanagari")) {
            return
        }

        val containsTamil = TAMIL_CHAR_REGEX.containsMatchIn(clean)
        val isTamil = containsTamil || langLower.contains("tamil")
        val isAsciiWord = !containsTamil && clean.all { it in 'a'..'z' || it in 'A'..'Z' || it == '\'' }
        val delta = if (isExplicitPick) 3 else 1

        if (isTamil && !INVALID_TAMIL_MARKS.containsMatchIn(clean)) {
            val updated = (learnedTamil[clean] ?: 0) + delta
            learnedTamil[clean] = updated
            persistLearned(KEY_LEARNED_TAMIL, learnedTamil)
        } else if (isAsciiWord) {
            val normalized = clean.lowercase()
            val updated = (learnedEnglish[normalized] ?: 0) + delta
            learnedEnglish[normalized] = updated
            persistLearned(KEY_LEARNED_ENGLISH, learnedEnglish)
        }
    }

    fun getLearnedCounts(): Pair<Int, Int> {
        return Pair(learnedTamil.size, learnedEnglish.size)
    }

    fun clearLearnedWords() {
        learnedTamil.clear()
        learnedEnglish.clear()
        prefs.edit()
            .remove(KEY_LEARNED_TAMIL)
            .remove(KEY_LEARNED_ENGLISH)
            .apply()
    }

    /**
     * Look up word predictions for the given prefix and active language.
     * Learned user words are prioritized by frequency before static dictionary matches.
     */
    fun getSuggestions(
        prefix: String,
        language: String,
        isEnglishLayout: Boolean,
        avoidSuggestions: Boolean = false
    ): List<String> {
        if (avoidSuggestions) return emptyList()

        val cleanPrefix = prefix.trim()
        if (cleanPrefix.isEmpty()) return emptyList()

        val langLower = language.lowercase()
        if (langLower.contains("sans") || langLower.contains("sanskrit") || langLower.contains("devanagari")) {
            return emptyList()
        }

        val hasTamilChars = TAMIL_CHAR_REGEX.containsMatchIn(cleanPrefix)
        val isEnglish = !hasTamilChars && (isEnglishLayout || langLower.contains("english"))
        val isTamil = hasTamilChars || langLower.contains("tamil")

        val matches: List<String> = when {
            isEnglish -> {
                val lower = cleanPrefix.lowercase()
                val isCapitalized = cleanPrefix.first().isUpperCase()
                val learnedMatches = learnedEnglish.entries
                    .filter { it.key.startsWith(lower) }
                    .sortedWith(compareByDescending<Map.Entry<String, Int>> { it.value }.thenBy { it.key.length }.thenBy { it.key })
                    .map { it.key }
                val combined = LinkedHashSet<String>()
                for (w in learnedMatches) {
                    if (combined.size >= 3) break
                    combined.add(w)
                }
                if (combined.size < 3) {
                    for (w in englishWords) {
                        if (w.startsWith(lower)) {
                            combined.add(w)
                            if (combined.size >= 3) break
                        }
                    }
                }
                if (isCapitalized) {
                    combined.map { it.replaceFirstChar { c -> c.uppercase() } }
                } else {
                    combined.toList()
                }
            }
            isTamil -> {
                val learnedMatches = learnedTamil.entries
                    .filter { it.key.startsWith(cleanPrefix) }
                    .sortedWith(compareByDescending<Map.Entry<String, Int>> { it.value }.thenBy { it.key.length }.thenBy { it.key })
                    .map { it.key }
                val combined = LinkedHashSet<String>()
                for (w in learnedMatches) {
                    if (combined.size >= 3) break
                    combined.add(w)
                }
                if (combined.size < 3) {
                    for (w in tamilWords) {
                        if (w.startsWith(cleanPrefix)) {
                            combined.add(w)
                            if (combined.size >= 3) break
                        }
                    }
                }
                combined.toList()
            }
            else -> emptyList()
        }

        return when (matches.size) {
            0 -> {
                if (isEnglish) {
                    val cap = cleanPrefix.replaceFirstChar { it.uppercase() }
                    listOf(cleanPrefix, cap, "")
                } else {
                    listOf("", cleanPrefix, "")
                }
            }
            1 -> listOf("", matches[0], "")
            2 -> listOf(matches[0], matches[1], "")
            else -> listOf(matches[0], matches[1], matches[2])
        }
    }
}
