package org.openkeyboard.storage

import android.content.Context
import android.net.Uri
import org.openkeyboard.engine.OpenKeyboardEngine
import org.openkeyboard.engine.OpenXmlParser
import org.openkeyboard.engine.ParsedKeymap
import org.openkeyboard.model.KeymapInfo
import java.io.File
import java.io.FileOutputStream

class KeymapRepository(private val context: Context) {

    private val prefs = context.getSharedPreferences("open_keyboard_prefs", Context.MODE_PRIVATE)
    private val customDir = File(context.filesDir, "custom_keymaps")

    init {
        if (!customDir.exists()) {
            customDir.mkdirs()
        }
        // One-time migration for default built-in list so user turn-off choices are preserved afterwards
        if (!prefs.getBoolean(PREF_MIGRATED_BUILTINS_V4, false)) {
            val savedRaw = prefs.getString(PREF_ENABLED_KEYMAP_ORDER_LIST, null)
            if (savedRaw.isNullOrBlank()) {
                saveEnabledOrderedList(listOf("English", "Tamil 26", "Tamil 26DT", "Simple", "SimpleDT", "Tamil 99"))
            } else {
                val list = savedRaw.split(",").map { it.trim() }.filter { it.isNotEmpty() && it != "Tamil26ADN" }.toMutableList()
                if (!list.contains("English")) list.add(0, "English")
                if (!list.contains("Tamil 26DT")) {
                    val idx = list.indexOf("Tamil 26")
                    if (idx != -1) list.add(idx + 1, "Tamil 26DT") else list.add("Tamil 26DT")
                }
                for (newLayout in listOf("Simple", "SimpleDT", "Tamil 99")) {
                    if (!list.contains(newLayout)) list.add(newLayout)
                }
                saveEnabledOrderedList(list)
            }
            prefs.edit().putBoolean(PREF_MIGRATED_BUILTINS_V4, true).apply()
        }
    }

    companion object {
        private const val PREF_ACTIVE_KEYMAP_ID = "active_keymap_id"
        private const val PREF_ENABLED_KEYMAP_IDS = "enabled_keymap_ids"
        private const val PREF_ENABLED_KEYMAP_ORDER_LIST = "enabled_keymap_order_list"
        private const val PREF_MIGRATED_BUILTINS_V4 = "migrated_builtins_v4"
        private const val PREF_SHOW_THIRD_TEXT = "pref_show_third_text"
        private const val PREF_SHOW_NUMBER_ROW = "pref_show_number_row"
        private const val PREF_DONT_LEARN_FROM_TYPING = "pref_dont_learn_from_typing"
        private const val PREF_GLOBAL_SUGGESTIONS = "pref_global_suggestions"
        private const val PREF_PREFIX_SUGGESTIONS_KEYMAP = "pref_suggestions_keymap_"
        private const val PREF_CUSTOM_EMOJIS = "pref_custom_emojis_v1"
        private const val PREF_REVIEW_ACTIVE_DAYS = "pref_review_active_days_v1"
        private const val PREF_REVIEW_NEVER_ASK = "pref_review_never_ask_v1"
        private const val PREF_REVIEW_CLOSE_COUNT = "pref_review_close_count_v1"
        private const val DEFAULT_KEYMAP_ID = "English"

        val DEFAULT_EMOJIS = listOf(
            // Page 1: Smileys & Expressions (includes 😉 wink)
            "😀", "😃", "😄", "😁", "😆", "😅", "🤣", "😂", "🙂", "🙃",
            "😉", "😊", "😇", "🥰", "😍", "🤩", "😘", "😗", "😚",
            "😙", "😋", "😛", "😜", "🤪", "😝", "🤑",
            // Page 2: Emotions & Reactions
            "🤗", "🤭", "🤫", "🤔", "🤐", "🤨", "😐", "😑", "😶", "😏",
            "😒", "🙄", "😬", "😌", "😔", "😪", "🤤", "😴", "😷",
            "🤒", "🤕", "🤢", "🤮", "🤧", "🥵", "🥶",
            // Page 3: Expressions, Shock & Celebration
            "🥴", "😵", "🤯", "🤠", "🥳", "😎", "🤓", "🧐", "😕", "😟",
            "🙁", "☹️", "😮", "😯", "😲", "😳", "🥺", "😦", "😧",
            "😨", "😰", "😥", "😢", "😭", "😱", "😤",
            // Page 4: Gestures & Hands
            "😠", "😡", "🤬", "👋", "🤚", "✋", "🖖", "👌", "🤏", "✌️",
            "🤞", "🤟", "🤘", "🤙", "👈", "👉", "👍", "👎", "✊",
            "👊", "👏", "🙌", "👐", "🤲", "🤝", "🙏",
            // Page 5: Hearts, Sparkles & Festive
            "❤️", "🧡", "💛", "💚", "💙", "💜", "🖤", "🤍", "💔", "💕",
            "💖", "💗", "💓", "🔥", "✨", "⭐", "🌟", "💥", "💯",
            "🎉", "🎊", "💐", "🌹", "🌺", "🌸", "🪔",
            // Page 6: Food, Life & Symbols
            "🥥", "🍵", "☕", "🍕", "🍔", "🎂", "🍰", "🏆", "🥇", "🎯",
            "🎮", "🎵", "📱", "💻", "🚀", "✈️", "🚗", "🏠", "☀️",
            "🌙", "🌈", "⚡", "💧", "✅", "❌", "🔔"
        )

        @Volatile
        private var instance: KeymapRepository? = null

        fun getInstance(context: Context): KeymapRepository {
            return instance ?: synchronized(this) {
                instance ?: KeymapRepository(context.applicationContext).also { instance = it }
            }
        }
    }

    fun getActiveKeymapId(): String {
        val enabled = getEnabledOrderedList()
        if (enabled.isEmpty()) return ""
        val active = prefs.getString(PREF_ACTIVE_KEYMAP_ID, DEFAULT_KEYMAP_ID) ?: ""
        return if (enabled.contains(active)) active else enabled.first()
    }

    fun setActiveKeymapId(id: String) {
        prefs.edit().putString(PREF_ACTIVE_KEYMAP_ID, id).apply()
        val current = getEnabledOrderedList().toMutableList()
        if (!current.contains(id)) {
            current.add(id)
            saveEnabledOrderedList(current)
        }
    }

    fun getEnabledOrderedList(): List<String> {
        val raw = prefs.getString(PREF_ENABLED_KEYMAP_ORDER_LIST, null)
        if (raw != null) {
            return raw.split(",").map { it.trim() }.filter { it.isNotEmpty() && it != "Tamil26ADN" }
        }
        val defaults = listOf("English", "Tamil 26", "Tamil 26DT", "Simple", "SimpleDT", "Tamil 99")
        saveEnabledOrderedList(defaults)
        return defaults
    }

    private fun saveEnabledOrderedList(list: List<String>) {
        val raw = list.joinToString(",")
        prefs.edit()
            .putString(PREF_ENABLED_KEYMAP_ORDER_LIST, raw)
            .putStringSet(PREF_ENABLED_KEYMAP_IDS, list.toSet())
            .apply()
    }

    fun getEnabledKeymapIds(): Set<String> {
        return getEnabledOrderedList().toSet()
    }

    fun isKeymapEnabled(id: String): Boolean {
        return getEnabledOrderedList().contains(id)
    }

    fun setKeymapEnabled(id: String, enabled: Boolean): Boolean {
        val current = getEnabledOrderedList().toMutableList()
        val validIds = listAllKeymaps().map { it.id }.toSet()
        current.retainAll { validIds.contains(it) }
        if (enabled) {
            if (!current.contains(id)) {
                // Priority order strictly matches the sequence in which layouts are enabled
                current.add(id)
            }
            saveEnabledOrderedList(current)
            val active = prefs.getString(PREF_ACTIVE_KEYMAP_ID, "") ?: ""
            if (active.isEmpty() || !current.contains(active)) {
                prefs.edit().putString(PREF_ACTIVE_KEYMAP_ID, current.first()).apply()
            }
            return true
        } else {
            current.remove(id)
            saveEnabledOrderedList(current)

            val active = prefs.getString(PREF_ACTIVE_KEYMAP_ID, "") ?: ""
            if (active == id || !current.contains(active)) {
                prefs.edit().putString(PREF_ACTIVE_KEYMAP_ID, current.firstOrNull() ?: "").apply()
            }
            return true
        }
    }

    fun disableAllKeymaps() {
        saveEnabledOrderedList(emptyList())
        prefs.edit().putString(PREF_ACTIVE_KEYMAP_ID, "").apply()
    }

    fun getEnabledKeymaps(): List<KeymapInfo> {
        val orderedIds = getEnabledOrderedList()
        val allMap = listAllKeymaps().associateBy { it.id }
        return orderedIds.mapNotNull { allMap[it] }
    }

    fun enableAllKeymaps() {
        val allIds = listAllKeymaps().map { it.id }
        val current = getEnabledOrderedList().toMutableList()
        for (id in allIds) {
            if (!current.contains(id)) {
                current.add(id)
            }
        }
        saveEnabledOrderedList(current)
    }

    fun resetToDefaultKeymaps() {
        val defaults = listOf("English", "Tamil 26", "Tamil 26DT", "Simple", "SimpleDT", "Tamil 99")
        saveEnabledOrderedList(defaults)
        prefs.edit().putString(PREF_ACTIVE_KEYMAP_ID, "English").apply()
    }

    fun listAllKeymaps(): List<KeymapInfo> {
        val list = ArrayList<KeymapInfo>()

        // 1. Built-in keymaps from assets
        try {
            val assetFiles = context.assets.list("keymaps") ?: emptyArray()
            for (filename in assetFiles) {
                if (filename.endsWith(".xml") && !filename.startsWith("._")) {
                    try {
                        context.assets.open("keymaps/$filename").use { stream ->
                            val parsed = OpenXmlParser.parse(stream, filename, isBuiltIn = true)
                            list.add(parsed.info)
                        }
                    } catch (_: Exception) {}
                }
            }
        } catch (_: Exception) {}

        // 2. User uploaded custom keymaps from customDir
        val customFiles = customDir.listFiles { _, name -> name.endsWith(".xml") } ?: emptyArray()
        for (file in customFiles) {
            try {
                file.inputStream().use { stream ->
                    val parsed = OpenXmlParser.parse(stream, file.name, isBuiltIn = false)
                    list.add(parsed.info)
                }
            } catch (_: Exception) {}
        }

        // Sort priority: English, Tamil 26, Tamil 26DT, Simple, SimpleDT, Tamil 99 first, then custom/rest
        val priority = listOf("English", "Tamil 26", "Tamil 26DT", "Simple", "SimpleDT", "Tamil 99")
        return list.sortedWith(compareBy(
            { val idx = priority.indexOf(it.id); if (idx != -1) idx else priority.size },
            { it.displayName }
        ))
    }

    fun importXmlFromUri(uri: Uri, originalFilename: String): Result<KeymapInfo> {
        return try {
            val baseName = File(originalFilename).name.ifBlank { "custom_keymap.xml" }
            val safeName = if (baseName.endsWith(".xml", ignoreCase = true)) {
                baseName
            } else {
                "$baseName.xml"
            }

            val rawBytes = context.contentResolver.openInputStream(uri)?.use { input ->
                val out = java.io.ByteArrayOutputStream()
                val buf = ByteArray(8192)
                var total = 0
                val maxBytes = 5 * 1024 * 1024 + 1
                while (true) {
                    val read = input.read(buf)
                    if (read <= 0) break
                    total += read
                    if (total >= maxBytes) {
                        return Result.failure(IllegalArgumentException("XML file exceeds 5 MB limit"))
                    }
                    out.write(buf, 0, read)
                }
                out.toByteArray()
            } ?: return Result.failure(Exception("Cannot open file stream"))

            // Strictly validate uploaded XML BEFORE writing anything to customDir
            val parsed = OpenXmlParser.validateAndParse(rawBytes, safeName, isBuiltIn = false)

            val targetFile = File(customDir, safeName)
            FileOutputStream(targetFile).use { output ->
                output.write(rawBytes)
            }

            // Automatically enable imported custom keymap and set as active
            setKeymapEnabled(parsed.info.id, true)
            setActiveKeymapId(parsed.info.id)

            Result.success(parsed.info)
        } catch (e: Exception) {
            Result.failure(e)
        }
    }

    fun loadActiveKeymap(): ParsedKeymap {
        val activeId = getActiveKeymapId().ifEmpty { DEFAULT_KEYMAP_ID }

        // Check custom dir first
        val customFile = File(customDir, "$activeId.xml")
        if (customFile.exists()) {
            try {
                return customFile.inputStream().use {
                    OpenXmlParser.parse(it, customFile.name, isBuiltIn = false)
                }
            } catch (_: Exception) {}
        }

        // Check assets
        try {
            val assetPath = "keymaps/$activeId.xml"
            context.assets.open(assetPath).use { stream ->
                return OpenXmlParser.parse(stream, "$activeId.xml", isBuiltIn = true)
            }
        } catch (_: Exception) {}

        // Fallback to English, then Tamil 26
        return try {
            context.assets.open("keymaps/English.xml").use { stream ->
                OpenXmlParser.parse(stream, "English.xml", isBuiltIn = true)
            }
        } catch (_: Exception) {
            try {
                context.assets.open("keymaps/Tamil 26.xml").use { stream ->
                    OpenXmlParser.parse(stream, "Tamil 26.xml", isBuiltIn = true)
                }
            } catch (_: Exception) {
                OpenXmlParser.parse("<Table><Header><Language>Universal</Language></Header><Data></Data></Table>", "fallback.xml")
            }
        }
    }

    fun createActiveEngine(): OpenKeyboardEngine {
        return OpenKeyboardEngine(loadActiveKeymap())
    }

    // --- 3rd Text & Suggestions Preferences ---

    fun isThirdTextEnabled(): Boolean {
        return prefs.getBoolean(PREF_SHOW_THIRD_TEXT, true)
    }

    fun setThirdTextEnabled(enabled: Boolean) {
        prefs.edit().putBoolean(PREF_SHOW_THIRD_TEXT, enabled).apply()
    }

    fun isNumberRowEnabled(): Boolean {
        return prefs.getBoolean(PREF_SHOW_NUMBER_ROW, false)
    }

    fun setNumberRowEnabled(enabled: Boolean) {
        prefs.edit().putBoolean(PREF_SHOW_NUMBER_ROW, enabled).apply()
    }

    fun isDontLearnFromTyping(): Boolean {
        return prefs.getBoolean(PREF_DONT_LEARN_FROM_TYPING, true)
    }

    fun setDontLearnFromTyping(dontLearn: Boolean) {
        prefs.edit().putBoolean(PREF_DONT_LEARN_FROM_TYPING, dontLearn).apply()
    }

    fun isGlobalSuggestionsEnabled(): Boolean {
        return prefs.getBoolean(PREF_GLOBAL_SUGGESTIONS, true)
    }

    fun setGlobalSuggestionsEnabled(enabled: Boolean) {
        prefs.edit().putBoolean(PREF_GLOBAL_SUGGESTIONS, enabled).apply()
    }

    /**
     * Checks if suggestions are enabled for a specific keymap.
     * Sanskrit / Sanscrit keymaps avoid suggestions by default unless explicitly enabled.
     */
    fun isSuggestionsEnabled(keymapId: String, language: String = ""): Boolean {
        if (!isGlobalSuggestionsEnabled()) return false

        // Check explicit user preference for this keymap
        val prefKey = PREF_PREFIX_SUGGESTIONS_KEYMAP + keymapId
        if (prefs.contains(prefKey)) {
            return prefs.getBoolean(prefKey, true)
        }

        // Default behavior: Sanskrit avoids suggestions; English and Tamil have suggestions enabled
        val idLower = keymapId.lowercase()
        val langLower = language.lowercase()
        if (idLower.contains("sans") || idLower.contains("sanskrit") ||
            langLower.contains("sans") || langLower.contains("sanskrit")) {
            return false // Avoid text suggestions for Sanskrit by default
        }

        return true
    }

    fun setSuggestionsEnabled(keymapId: String, enabled: Boolean) {
        val prefKey = PREF_PREFIX_SUGGESTIONS_KEYMAP + keymapId
        prefs.edit().putBoolean(prefKey, enabled).apply()
    }

    // --- Custom Emoji Rows ---

    fun parseEmojiClusters(raw: String): List<String> {
        val cleaned = raw.trim()
        if (cleaned.isEmpty()) return emptyList()
        if (cleaned.contains("\t")) {
            return cleaned.split("\t").map { it.trim() }.filter { it.isNotEmpty() }
        }
        val clusters = mutableListOf<String>()
        val it = java.text.BreakIterator.getCharacterInstance()
        it.setText(cleaned)
        var start = it.first()
        var end = it.next()
        while (end != java.text.BreakIterator.DONE) {
            val token = cleaned.substring(start, end).trim()
            if (token.isNotEmpty()) {
                clusters.add(token)
            }
            start = end
            end = it.next()
        }
        return clusters
    }

    fun getCustomEmojisList(): List<String> {
        val saved = prefs.getString("pref_custom_emojis_v2", null)
        if (!saved.isNullOrBlank()) {
            val parsed = parseEmojiClusters(saved)
            if (parsed.isNotEmpty()) return parsed
        }
        return DEFAULT_EMOJIS
    }

    fun getCustomEmojiRows(): Triple<List<String>, List<String>, List<String>> {
        val list = getCustomEmojisList()
        val page = if (list.isNotEmpty()) list.take(26) else DEFAULT_EMOJIS.take(26)
        val r1 = page.take(10)
        val r2 = page.drop(10).take(9)
        val r3 = page.drop(19).take(7)
        return Triple(r1, r2, r3)
    }

    fun saveCustomEmojisList(emojis: List<String>): List<String> {
        val cleaned = emojis.map { it.trim() }.filter { it.isNotEmpty() }.distinct()
        if (cleaned.isEmpty()) {
            resetCustomEmojis()
            return DEFAULT_EMOJIS
        }
        prefs.edit().putString("pref_custom_emojis_v2", cleaned.joinToString("\t")).apply()
        return cleaned
    }

    fun saveCustomEmojis(rawInput: String): List<String> {
        val parsed = parseEmojiClusters(rawInput).distinct()
        if (parsed.isEmpty()) {
            resetCustomEmojis()
            return DEFAULT_EMOJIS
        }
        prefs.edit().putString("pref_custom_emojis_v2", parsed.joinToString("\t")).apply()
        return parsed
    }

    fun resetCustomEmojis() {
        prefs.edit()
            .remove("pref_custom_emojis_v2")
            .remove(PREF_CUSTOM_EMOJIS)
            .apply()
    }

    private fun todayDayKey(): String {
        val cal = java.util.Calendar.getInstance()
        val y = cal.get(java.util.Calendar.YEAR)
        val m = cal.get(java.util.Calendar.MONTH) + 1
        val d = cal.get(java.util.Calendar.DAY_OF_MONTH)
        return "%04d-%02d-%02d".format(y, m, d)
    }

    private fun loadReviewPromptState(): ReviewPromptState {
        val rawDays = prefs.getString(PREF_REVIEW_ACTIVE_DAYS, "") ?: ""
        val days = rawDays.split(",").map { it.trim() }.filter { it.isNotEmpty() }.toSet()
        return ReviewPromptState(
            activeDays = days,
            neverAsk = prefs.getBoolean(PREF_REVIEW_NEVER_ASK, false),
            closeCount = prefs.getInt(PREF_REVIEW_CLOSE_COUNT, 0),
        )
    }

    private fun saveReviewPromptState(state: ReviewPromptState) {
        prefs.edit()
            .putString(PREF_REVIEW_ACTIVE_DAYS, state.activeDays.joinToString(","))
            .putBoolean(PREF_REVIEW_NEVER_ASK, state.neverAsk)
            .putInt(PREF_REVIEW_CLOSE_COUNT, state.closeCount)
            .apply()
    }

    fun recordKeyboardActiveDay() {
        val current = loadReviewPromptState()
        val updated = ReviewPromptPolicy.recordActiveDay(current, todayDayKey())
        if (updated != current) {
            saveReviewPromptState(updated)
        }
    }

    fun shouldShowReviewPrompt(isSensitiveField: Boolean): Boolean =
        ReviewPromptPolicy.shouldShow(loadReviewPromptState(), isSensitiveField)

    fun snoozeReviewPrompt() {
        val updated = ReviewPromptPolicy.closeForNow(loadReviewPromptState())
        saveReviewPromptState(updated)
    }

    fun dismissReviewPromptForever() {
        val updated = ReviewPromptPolicy.dismissForever(loadReviewPromptState())
        saveReviewPromptState(updated)
    }
}
