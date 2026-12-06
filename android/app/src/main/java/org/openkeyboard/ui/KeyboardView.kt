package org.openkeyboard.ui

import android.content.Context
import android.graphics.*
import android.os.Handler
import android.os.Looper
import android.os.SystemClock
import android.util.AttributeSet
import android.view.HapticFeedbackConstants
import android.view.MotionEvent
import android.view.View
import org.openkeyboard.engine.OpenKeyboardEngine

class KeyboardView @JvmOverloads constructor(
    context: Context,
    attrs: AttributeSet? = null,
    defStyleAttr: Int = 0
) : View(context, attrs, defStyleAttr) {

    interface OnKeyboardActionListener {
        fun onKeyText(text: String)
        fun onBackspace()
        fun onSpace()
        fun onEnter()
        fun onSwitchLayout()
        fun onSelectKeymap(keymapId: String)
        fun onOpenSettings()
        fun onSearch()
        fun onSuggestion(suggestion: String)
        fun onToggleThirdText(enabled: Boolean)
        fun onToggleNumberRow(enabled: Boolean)
        fun onToggleSuggestions(enabled: Boolean)
    }

    data class DropdownItem(val id: String, val displayName: String, val isActive: Boolean)

    var listener: OnKeyboardActionListener? = null
    var engine: OpenKeyboardEngine? = null
        set(value) {
            field = value
            smallShiftSymbol = value?.parsedKeymap?.info?.smallShiftSymbol?.ifBlank { "★" } ?: "★"
            computeKeyLayout()
            invalidate()
        }

    var layoutName: String = "English"
        set(value) {
            field = value
            computeKeyLayout()
            invalidate()
        }

    var smallShiftSymbol: String = "★"
        set(value) {
            field = if (value.isBlank()) "★" else value
            computeKeyLayout()
            invalidate()
        }

    var currentBufferText: String = ""
        set(value) {
            field = value
            invalidate()
        }

    // Text suggestions for header suggestion strip
    var currentSuggestions: List<String> = emptyList()
        set(value) {
            field = value
            invalidate()
        }

    val isEnglishLayout: Boolean
        get() = layoutName.equals("English", ignoreCase = true) ||
                layoutName.equals("QWERTY", ignoreCase = true) ||
                (engine?.parsedKeymap?.info?.language?.equals("English", ignoreCase = true) == true)

    // Dropdown list of enabled keymaps
    var enabledKeymaps: List<DropdownItem> = emptyList()
        set(value) {
            field = value
            computeDropdownMenuRect()
            invalidate()
        }

    var isDropdownOpen = false
        private set

    private var pressedDropdownIndex = -1
    private val dropdownMenuRect = RectF()
    private val langKeyRect = RectF()
    private var dropdownScrollOffset = 0f
    private var dropdownMaxScroll = 0f
    private var dropdownDownX = 0f
    private var dropdownDownY = 0f
    private var dropdownLastY = 0f
    private var isDropdownDragging = false

    // Shift Modes:
    // English layout: Standard Shift toggle (BASE = lowercase a-z, CAPS_ENGLISH = uppercase A-Z)
    // Non-English layouts: 3-Stage cycle (BASE -> CAPS_ENGLISH -> SMALL_ENGLISH ★ -> BASE)
    enum class ShiftMode {
        BASE,           // Normal native / lowercase English mode
        CAPS_ENGLISH,   // CAPS English (A, B, C...)
        SMALL_ENGLISH   // Small English (a, b, c...) with star symbol
    }

    var shiftMode = ShiftMode.BASE
        private set

    var isCapsLock: Boolean = false
        private set

    // Gboard Action Key Types (Enter vs Search vs Go vs Send etc.)
    enum class ActionKeyType {
        ENTER, SEARCH, GO, SEND, NEXT, DONE
    }

    var actionKeyType: ActionKeyType = ActionKeyType.ENTER
        set(value) {
            field = value
            computeKeyLayout()
            invalidate()
        }

    private var isSymbols = false
    private var isSymbolsPage2 = false
    private var isEmoji = false
    val isEmojiMode: Boolean get() = isEmoji
    val isSymbolsMode: Boolean get() = isSymbols

    // Gboard Official Dark Palette
    private val bgPaint = Paint().apply { color = Color.parseColor("#1C1B1F") }
    private val headerBgPaint = Paint().apply { color = Color.parseColor("#151417") }
    private val headerDividerPaint = Paint().apply { color = Color.parseColor("#2B2930") }
    private val chipBgPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.parseColor("#2B2930") }

    private val keyPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.parseColor("#2B2930") }
    private val specialKeyPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.parseColor("#1E1D22") }
    private val spaceKeyPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.parseColor("#2B2930") }
    private val enterKeyPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.parseColor("#A8C7FA") } // Google Blue
    private val keyPressedPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.parseColor("#44424A") }
    private val shiftActivePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.parseColor("#A8C7FA") }

    // Dropdown Palette
    private val dropdownBgPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.parseColor("#25232A") }
    private val dropdownBorderPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#3F3D47")
        style = Paint.Style.STROKE
    }
    private val dropdownActiveBgPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.parseColor("#26364D") }
    private val dropdownPressedBgPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.parseColor("#3D3A45") }
    private val dropdownTextPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#E6E1E5")
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.NORMAL)
    }
    private val dropdownActiveTextPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#A8C7FA")
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.BOLD)
    }
    private val dropdownSubTextPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#C4C7C5")
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.NORMAL)
    }
    private val dropdownDividerPaint = Paint().apply {
        color = Color.parseColor("#38363F")
    }
    private val dropdownScrollBarPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#8E918F")
        alpha = 160
        style = Paint.Style.FILL
    }
    private val scrimPaint = Paint().apply { color = Color.parseColor("#77000000") }

    // Text paints
    private val textPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#E6E1E5")
        textAlign = Paint.Align.CENTER
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.NORMAL)
    }
    private val specialTextPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#C4C7C5")
        textAlign = Paint.Align.CENTER
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.BOLD)
    }
    private val enterTextPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#062E6F")
        textAlign = Paint.Align.CENTER
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.BOLD)
    }
    private val badgePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#7FCFFF") // Subtle cyan hint badge
        textAlign = Paint.Align.RIGHT
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.BOLD)
    }
    private val spaceSubTextPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#8E918F")
        textAlign = Paint.Align.CENTER
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.NORMAL)
    }
    private val suggestionTextPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#C4C7C5")
        textAlign = Paint.Align.CENTER
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.NORMAL)
    }
    private val suggestionCenterTextPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#A8C7FA")
        textAlign = Paint.Align.CENTER
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.BOLD)
    }

    // 3rd Text Paint (Top-Left corner space for Sanskrit / Number hints)
    private val thirdTextPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#FFD54F") // Distinct warm amber for Sanskrit
        textAlign = Paint.Align.LEFT
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.BOLD)
    }

    var showThirdText: Boolean = true
        set(value) {
            field = value
            invalidate()
        }

    var isNumberRowEnabled: Boolean = false
        set(value) {
            if (field != value) {
                field = value
                computeKeyLayout()
                computeDropdownMenuRect()
                requestLayout()
                invalidate()
            }
        }

    var isSuggestionsEnabled: Boolean = true
        set(value) {
            field = value
            computeKeyLayout()
            computeDropdownMenuRect()
            requestLayout()
            invalidate()
        }

    private val thirdTextMap = mapOf(
        "q" to "1", "w" to "2", "e" to "3", "r" to "4", "t" to "5",
        "y" to "6", "u" to "7", "i" to "8", "o" to "9", "p" to "0",
        "a" to "@", "s" to "#", "d" to "$", "f" to "%", "g" to "&",
        "h" to "-", "j" to "+", "k" to "(", "l" to ")",
        "z" to "*", "x" to "\"", "c" to "'", "v" to ":", "b" to ";",
        "n" to "!", "m" to "?",
        "." to ","
    )

    // Redesigned long-press symbol sets when dedicated Top Number Row (1–0) is active
    private val numberRowThirdTextMap = mapOf(
        "1" to "!", "2" to "@", "3" to "#", "4" to "$", "5" to "%",
        "6" to "^", "7" to "&", "8" to "*", "9" to "(", "0" to ")"
    )

    private val extendedLetterThirdTextMap = mapOf(
        "q" to "~", "w" to "`", "e" to "|", "r" to "=", "t" to "\\",
        "y" to "^", "u" to "{", "i" to "}", "o" to "[", "p" to "]",
        "a" to "@", "s" to "#", "d" to "₹", "f" to "_", "g" to "&",
        "h" to "-", "j" to "+", "k" to "<", "l" to ">",
        "z" to "*", "x" to "\"", "c" to "'", "v" to ":", "b" to ";",
        "n" to "/", "m" to "?",
        "." to ","
    )

    private fun resolveLongPressHintAndOutput(code: String): Triple<String?, String?, Boolean> {
        if (code.length != 1) return Triple(null, null, false)
        val ch = code[0]
        val lower = code.lowercase()
        if (isNumberRowEnabled && lower in numberRowThirdTextMap) {
            val sym = numberRowThirdTextMap[lower]
            return Triple(sym, sym, false)
        }
        val customBadge = engine?.getLongPressBadge(ch)
        val customChar = engine?.getLongPressChar(ch)
        if (customBadge != null || customChar != null) {
            return Triple(customBadge ?: customChar, customChar ?: customBadge, true)
        }
        val fallback = if (isNumberRowEnabled) extendedLetterThirdTextMap[lower] else thirdTextMap[lower]
        return Triple(fallback, fallback, false)
    }

    private val keyHandler = Handler(Looper.getMainLooper())
    private var isDelRepeating = false
    private var isLongPressTriggered = false
    private var lastShiftTapTime = 0L
    private var downX = 0f
    private var downY = 0f

    private var delRepeatCount = 0

    private val delRepeatRunnable = object : Runnable {
        override fun run() {
            if (pressedKey?.type == KeyType.DEL) {
                isDelRepeating = true
                delRepeatCount++
                performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                listener?.onBackspace()
                // Gboard accelerated repeat deletion: starts at 45ms, accelerates to 22ms after 12 deletions
                val interval = if (delRepeatCount > 12) 22L else 45L
                keyHandler.postDelayed(this, interval)
            }
        }
    }

    private val keyLongPressRunnable = Runnable {
        pressedKey?.let { pk ->
            if (pk.type == KeyType.SHIFT && isEnglishLayout) {
                isLongPressTriggered = true
                performHapticFeedback(HapticFeedbackConstants.LONG_PRESS)
                isCapsLock = true
                shiftMode = ShiftMode.CAPS_ENGLISH
                computeKeyLayout()
                invalidate()
            } else if (pk.type == KeyType.NORMAL && pk.code.length == 1) {
                val ch = pk.code[0]
                val lowerCode = pk.code.lowercase()
                val customLong = engine?.getLongPressChar(ch)
                val isPulliKey = (shiftMode == ShiftMode.BASE && !isSymbols && !isEmoji && engine?.getBadgeForChar(ch) == "\u25CC\u0BCD")
                if (customLong == null && isPulliKey && currentBufferText.isNotEmpty() && engine?.hasKeyMapping(currentBufferText + lowerCode) == true) {
                    // Holding the pulli key (e.g. 'g' in Tamil 26DT) while composing places the dot cleanly
                    isLongPressTriggered = true
                    performHapticFeedback(HapticFeedbackConstants.LONG_PRESS)
                    listener?.onKeyText(lowerCode)
                    invalidate()
                } else {
                    val (_, longChar, _) = resolveLongPressHintAndOutput(pk.code)
                    if (longChar != null) {
                        isLongPressTriggered = true
                        performHapticFeedback(HapticFeedbackConstants.LONG_PRESS)
                        listener?.onKeyText(longChar)
                        invalidate()
                    }
                }
            }
        }
    }

    // Vector Stroke Paint for Gboard Search Magnifying Glass
    private val iconStrokePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE
    }

    // Popup Key Preview Bubble
    private val popupBgPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.parseColor("#38363D")
        style = Paint.Style.FILL
    }
    private val popupTextPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.WHITE
        textAlign = Paint.Align.CENTER
        typeface = Typeface.create(Typeface.DEFAULT, Typeface.BOLD)
    }

    private class KeyRect(
        val rect: RectF,
        val code: String,
        val label: String,
        val type: KeyType = KeyType.NORMAL,
        var isPressed: Boolean = false
    )

    private enum class KeyType {
        NORMAL, SPECIAL, SPACE, ENTER, SHIFT, DEL, SYM, SYM_PAGE, SMILEY, LANG, EMOJI_PREV, EMOJI_NEXT
    }

    private val keyRects = ArrayList<KeyRect>()
    private var pressedKey: KeyRect? = null

    private val HEADER_HEIGHT_DP = 40f
    private val KEY_H_MARGIN_DP = 3.5f
    private val KEY_V_MARGIN_DP = 4.5f
    private val KEY_CORNER_RADIUS_DP = 8f

    private fun isLandscapeScreen(): Boolean {
        val cfg = resources.configuration
        if (cfg.orientation == android.content.res.Configuration.ORIENTATION_LANDSCAPE) return true
        val dm = resources.displayMetrics
        return dm.widthPixels > dm.heightPixels
    }

    private fun isTabletScreen(): Boolean {
        return resources.configuration.smallestScreenWidthDp >= 600
    }

    private fun effectiveHeaderHeightDp(): Float {
        return when {
            isLandscapeScreen() && !isTabletScreen() -> 34f
            isTabletScreen() -> 42f
            else -> HEADER_HEIGHT_DP
        }
    }

    private fun isShowingTopNumberRow(): Boolean {
        return isNumberRowEnabled && !isSymbols && !isEmoji
    }

    private fun effectiveTargetHeightDp(withHeader: Boolean): Float {
        val dm = resources.displayMetrics
        val screenHdp = dm.heightPixels / dm.density
        val tablet = isTabletScreen()
        val landscape = isLandscapeScreen()
        val baseFullDp = when {
            tablet && landscape -> (screenHdp * 0.38f).coerceIn(290f, 330f)
            tablet -> (screenHdp * 0.30f).coerceIn(295f, 335f)
            landscape -> (screenHdp * 0.44f).coerceIn(196f, 224f)
            else -> (screenHdp * 0.34f).coerceIn(255f, 285f)
        }
        val headerDp = if (withHeader) effectiveHeaderHeightDp() else 0f
        val bodyDp = (baseFullDp - effectiveHeaderHeightDp()).coerceAtLeast(155f)
        val scaledBodyDp = if (isShowingTopNumberRow()) bodyDp * 1.21f else bodyDp
        return headerDp + scaledBodyDp
    }

    private val qwertyRow1 = listOf("q", "w", "e", "r", "t", "y", "u", "i", "o", "p")
    private val qwertyRow2 = listOf("a", "s", "d", "f", "g", "h", "j", "k", "l")
    private val qwertyRow3 = listOf("z", "x", "c", "v", "b", "n", "m")
    private val defaultRow4 = listOf("SYM", "SMILEY", "LANG", "SPACE", ".", "ENTER")

    private val extendedRow1 = listOf("q", "w", "e", "r", "t", "y", "u", "i", "o", "p", "[", "]")
    private val extendedRow2 = listOf("a", "s", "d", "f", "g", "h", "j", "k", "l", ";", "'")
    private val extendedRow3 = listOf("z", "x", "c", "v", "b", "n", "m", "/", ",", ".")
    private val extendedRow4 = listOf("SYM", "SMILEY", "LANG", "SPACE", ",", ".", "ENTER")

    private var activeGridCols = 10

    private fun resolveRowKeys(
        customKeys: List<String>?,
        sizeOverride: Int,
        defaultKeys: List<String>,
        extendedKeys: List<String>
    ): List<String> {
        if (!customKeys.isNullOrEmpty()) {
            return if (sizeOverride in 1 until customKeys.size) customKeys.take(sizeOverride) else customKeys
        }
        if (sizeOverride > 0 && sizeOverride != defaultKeys.size) {
            return extendedKeys.take(sizeOverride.coerceAtMost(extendedKeys.size))
        }
        return defaultKeys
    }

    private fun resolveRow4Keys(customKeys: List<String>?, sizeOverride: Int): List<String> {
        if (!customKeys.isNullOrEmpty()) {
            return if (sizeOverride in 1 until customKeys.size) customKeys.take(sizeOverride) else customKeys
        }
        if (sizeOverride >= 7) return extendedRow4
        return defaultRow4
    }

    private val numberRowKeys = listOf("1", "2", "3", "4", "5", "6", "7", "8", "9", "0")
    private val symbolRow1 = listOf("1", "2", "3", "4", "5", "6", "7", "8", "9", "0")
    private val symbolRow2 = listOf("@", "#", "$", "%", "&", "-", "+", "(", ")", "/")
    private val symbolRow3 = listOf("*", "\"", "'", ":", ";", "!", "?")

    private val symbolPage2Row1 = listOf("~", "`", "|", "<", ">", "{", "}", "[", "]", "=")
    private val symbolPage2Row2 = listOf("₹", "€", "£", "¥", "_", "\\", "^", "°", "•")
    private val symbolPage2Row3 = listOf("©", "®", "™", "✓", "÷", "×", "§")

    // Smiley / Emoji Catalog (paginated 26 per page across 3 rows, customizable from settings)
    private var customEmojiCatalog: List<String> = org.openkeyboard.storage.KeymapRepository.DEFAULT_EMOJIS
    private var emojiPage = 0
    private val emojiPageCount: Int
        get() = ((customEmojiCatalog.size + 25) / 26).coerceAtLeast(1)

    private val emojiRow1: List<String>
        get() = customEmojiCatalog.drop(emojiPage * 26).take(10)
    private val emojiRow2: List<String>
        get() = customEmojiCatalog.drop(emojiPage * 26 + 10).take(9)
    private val emojiRow3: List<String>
        get() = customEmojiCatalog.drop(emojiPage * 26 + 19).take(7)

    fun setCustomEmojiList(emojis: List<String>) {
        customEmojiCatalog = if (emojis.isNotEmpty()) emojis else org.openkeyboard.storage.KeymapRepository.DEFAULT_EMOJIS
        emojiPage = emojiPage.coerceIn(0, (emojiPageCount - 1).coerceAtLeast(0))
        if (isEmoji) {
            computeKeyLayout()
            invalidate()
        }
    }

    fun setCustomEmojis(row1: List<String>, row2: List<String>, row3: List<String>) {
        setCustomEmojiList(row1 + row2 + row3)
    }

    private fun prevEmojiPage() {
        emojiPage = if (emojiPage <= 0) (emojiPageCount - 1) else emojiPage - 1
        computeKeyLayout()
        invalidate()
    }

    private fun nextEmojiPage() {
        emojiPage = (emojiPage + 1) % emojiPageCount
        computeKeyLayout()
        invalidate()
    }

    private val headerRect = RectF()
    private val suggestionRects = Array(3) { RectF() }
    private val searchHeaderRect = RectF()

    override fun onMeasure(widthMeasureSpec: Int, heightMeasureSpec: Int) {
        val width = MeasureSpec.getSize(widthMeasureSpec)
        val density = resources.displayMetrics.density
        val targetHeightDp = effectiveTargetHeightDp(isSuggestionsEnabled)
        val targetHeight = (density * targetHeightDp).toInt()
        setMeasuredDimension(width, targetHeight)
    }

    override fun onConfigurationChanged(newConfig: android.content.res.Configuration?) {
        super.onConfigurationChanged(newConfig)
        computeKeyLayout()
        computeDropdownMenuRect()
        requestLayout()
        invalidate()
    }

    override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
        super.onSizeChanged(w, h, oldw, oldh)
        computeKeyLayout()
        computeDropdownMenuRect()
    }

    fun toggleSymbols() {
        if (isDropdownOpen) isDropdownOpen = false
        if (isEmoji) isEmoji = false
        isSymbols = !isSymbols
        isSymbolsPage2 = false
        computeKeyLayout()
        requestLayout()
        invalidate()
    }

    fun toggleSymbolsPage() {
        if (!isSymbols) return
        isSymbolsPage2 = !isSymbolsPage2
        computeKeyLayout()
        invalidate()
    }

    fun toggleEmoji() {
        if (isDropdownOpen) isDropdownOpen = false
        if (isSymbols) {
            isSymbols = false
            isSymbolsPage2 = false
        }
        isEmoji = !isEmoji
        computeKeyLayout()
        requestLayout()
        invalidate()
    }

    fun toggleShift() {
        if (isDropdownOpen) isDropdownOpen = false
        if (isEmoji) isEmoji = false
        if (isEnglishLayout) {
            if (isCapsLock) {
                isCapsLock = false
                shiftMode = ShiftMode.BASE
            } else if (shiftMode == ShiftMode.CAPS_ENGLISH) {
                shiftMode = ShiftMode.BASE
            } else {
                val now = SystemClock.uptimeMillis()
                if (now - lastShiftTapTime < 350) {
                    isCapsLock = true
                    shiftMode = ShiftMode.CAPS_ENGLISH
                } else {
                    isCapsLock = false
                    shiftMode = ShiftMode.CAPS_ENGLISH
                }
                lastShiftTapTime = now
            }
        } else {
            isCapsLock = false
            shiftMode = when (shiftMode) {
                ShiftMode.BASE -> ShiftMode.CAPS_ENGLISH
                ShiftMode.CAPS_ENGLISH -> ShiftMode.SMALL_ENGLISH
                ShiftMode.SMALL_ENGLISH -> ShiftMode.BASE
            }
        }
        computeKeyLayout()
        invalidate()
    }

    fun resetShift() {
        shiftMode = ShiftMode.BASE
        isCapsLock = false
        isEmoji = false
        isSymbols = false
        isDropdownOpen = false
        computeKeyLayout()
        invalidate()
    }

    private fun dp(dpVal: Float): Float {
        return dpVal * resources.displayMetrics.density
    }

    private val DROPDOWN_FOOTER_COUNT = 4

    private fun computeDropdownMenuRect() {
        val itemH = dp(36f)
        val dividerH = dp(6f)
        val padV = dp(6f)
        val totalContentH = padV * 2 + enabledKeymaps.size * itemH + dividerH + DROPDOWN_FOOTER_COUNT * itemH
        val headerOffset = if (isSuggestionsEnabled) dp(effectiveHeaderHeightDp()) else 0f
        val topLimit = headerOffset + dp(4f)
        val bottom = (langKeyRect.top - dp(4f)).coerceAtLeast(topLimit + dp(80f))
        val maxAvailH = (bottom - topLimit).coerceAtLeast(dp(80f))
        val menuH = totalContentH.coerceAtMost(maxAvailH)
        val menuW = dp(235f).coerceAtMost(width - dp(16f))
        val left = langKeyRect.left.coerceAtMost(width - menuW - dp(8f)).coerceAtLeast(dp(8f))
        val top = (bottom - menuH).coerceAtLeast(topLimit)
        dropdownMenuRect.set(left, top, left + menuW, bottom)
        dropdownMaxScroll = (totalContentH - dropdownMenuRect.height()).coerceAtLeast(0f)
        dropdownScrollOffset = dropdownScrollOffset.coerceIn(0f, dropdownMaxScroll)
    }

    private fun scrollActiveDropdownItemIntoView() {
        val activeIdx = enabledKeymaps.indexOfFirst { it.isActive }
        if (activeIdx < 0 || dropdownMaxScroll <= 0f) {
            dropdownScrollOffset = 0f
            return
        }
        val itemH = dp(36f)
        val padV = dp(6f)
        val itemTop = padV + activeIdx * itemH
        val itemBottom = itemTop + itemH
        val viewH = dropdownMenuRect.height()
        if (itemBottom > viewH - padV) {
            dropdownScrollOffset = (itemBottom - viewH + padV).coerceIn(0f, dropdownMaxScroll)
        } else {
            dropdownScrollOffset = 0f
        }
    }

    private fun getDropdownItemAtY(screenY: Float): Int {
        val itemH = dp(36f)
        val dividerH = dp(6f)
        val padV = dp(6f)
        val contentY = screenY - (dropdownMenuRect.top + padV) + dropdownScrollOffset
        if (contentY < 0f) return -1
        val keymapSectionH = enabledKeymaps.size * itemH
        if (contentY < keymapSectionH) {
            return (contentY / itemH).toInt().coerceIn(0, (enabledKeymaps.size - 1).coerceAtLeast(0))
        }
        val footerStart = keymapSectionH + dividerH
        if (contentY >= footerStart) {
            val footerIdx = ((contentY - footerStart) / itemH).toInt()
            if (footerIdx in 0 until DROPDOWN_FOOTER_COUNT) {
                return enabledKeymaps.size + footerIdx
            }
        }
        return -1
    }

    private fun computeKeyLayout() {
        keyRects.clear()
        val fullW = width.toFloat()
        val totalH = height.toFloat()
        if (fullW <= 0 || totalH <= 0) return

        // Center keys ergonomically on ultra-wide tablets while background spans edge-to-edge
        val maxContentW = dp(820f)
        val totalW = fullW.coerceAtMost(maxContentW)
        val xOrigin = (fullW - totalW) / 2f

        val headerHeightDp = effectiveHeaderHeightDp()
        val headerH = if (isSuggestionsEnabled) dp(headerHeightDp) else 0f
        val keyboardH = totalH - headerH
        val hMargin = dp(if (isTabletScreen()) 5f else KEY_H_MARGIN_DP)
        val vMargin = dp(if (isLandscapeScreen() && !isTabletScreen()) 3.5f else KEY_V_MARGIN_DP)
        val showNumTop = isShowingTopNumberRow()
        val numRows = if (showNumTop) 5 else 4
        val rowH = (keyboardH - (numRows + 1) * vMargin) / numRows.toFloat()

        if (isSuggestionsEnabled) {
            // Top Header Rect (Dedicated for Text Suggestions!)
            headerRect.set(0f, 0f, fullW, headerH)
            val searchChipW = dp(36f)
            searchHeaderRect.set(xOrigin + totalW - hMargin - searchChipW, dp(5f), xOrigin + totalW - hMargin, headerH - dp(5f))

            // Divide Suggestion Strip into 3 Slots
            val availSuggestW = totalW - (if (actionKeyType == ActionKeyType.SEARCH) searchChipW + 2 * hMargin else 2 * hMargin)
            val slotW = availSuggestW / 3f
            for (i in 0..2) {
                suggestionRects[i].set(xOrigin + hMargin + i * slotW, 0f, xOrigin + hMargin + (i + 1) * slotW, headerH)
            }
        } else {
            headerRect.setEmpty()
            searchHeaderRect.setEmpty()
            for (i in 0..2) {
                suggestionRects[i].setEmpty()
            }
        }

        val info = engine?.parsedKeymap?.info

        // Row 1..4 keys resolved from XML header overrides (R1..R4, R1Size..R4Size) or default 10-9-7-6 layout
        val r1 = when {
            isEmoji -> emojiRow1
            isSymbols -> if (isSymbolsPage2) symbolPage2Row1 else symbolRow1
            else -> resolveRowKeys(info?.row1Keys, info?.r1Size ?: 0, qwertyRow1, extendedRow1)
        }
        val r2 = when {
            isEmoji -> emojiRow2
            isSymbols -> if (isSymbolsPage2) symbolPage2Row2 else symbolRow2
            else -> resolveRowKeys(info?.row2Keys, info?.r2Size ?: 0, qwertyRow2, extendedRow2)
        }
        val r3 = when {
            isEmoji -> emojiRow3
            isSymbols -> if (isSymbolsPage2) symbolPage2Row3 else symbolRow3
            else -> resolveRowKeys(info?.row3Keys, info?.r3Size ?: 0, qwertyRow3, extendedRow3)
        }
        val r4 = when {
            isEmoji -> listOf("SYM", "EMOJI_PREV", "LANG", "SPACE", "EMOJI_NEXT", "ENTER")
            isSymbols -> defaultRow4
            else -> resolveRow4Keys(info?.row4Keys, info?.r4Size ?: 0)
        }

        val r1Cols = if (!isEmoji && !isSymbols && (info?.r1Size ?: 0) > 0) maxOf(info!!.r1Size, r1.size) else r1.size
        val r2Cols = if (!isEmoji && !isSymbols && (info?.r2Size ?: 0) > 0) maxOf(info!!.r2Size, r2.size) else r2.size
        val r3Cols = if (!isEmoji && !isSymbols && (info?.r3Size ?: 0) > 0) maxOf(info!!.r3Size, r3.size) else r3.size
        activeGridCols = maxOf(r1Cols, r2Cols, r3Cols + 2, 10)

        val keyW = (totalW - (activeGridCols + 1) * hMargin) / activeGridCols.toFloat()

        // Optional Top Number Row (1–0)
        var y1Top = headerH + vMargin
        if (showNumTop) {
            val numKeyW = (totalW - (numberRowKeys.size + 1) * hMargin) / numberRowKeys.size.toFloat()
            val y0Top = headerH + vMargin
            val y0Bottom = y0Top + rowH
            for (i in numberRowKeys.indices) {
                val digit = numberRowKeys[i]
                val xLeft = xOrigin + hMargin + i * (numKeyW + hMargin)
                keyRects.add(KeyRect(RectF(xLeft, y0Top, xLeft + numKeyW, y0Bottom), digit, digit))
            }
            y1Top = y0Bottom + vMargin
        }

        // Row 1
        val r1TotalW = r1.size * keyW + (r1.size - 1).coerceAtLeast(0) * hMargin
        val r1Indent = xOrigin + ((totalW - r1TotalW) / 2f).coerceAtLeast(hMargin)
        val y1Bottom = y1Top + rowH
        for (i in r1.indices) {
            val key = r1[i]
            val xLeft = r1Indent + i * (keyW + hMargin)
            val code = if (!isEmoji && !isSymbols && shiftMode == ShiftMode.CAPS_ENGLISH) key.uppercase() else key
            keyRects.add(KeyRect(RectF(xLeft, y1Top, xLeft + keyW, y1Bottom), code, code))
        }

        // Row 2 - Automatically centered stagger matching activeGridCols!
        val r2TotalW = r2.size * keyW + (r2.size - 1).coerceAtLeast(0) * hMargin
        val r2Indent = xOrigin + ((totalW - r2TotalW) / 2f).coerceAtLeast(hMargin)
        val y2Top = y1Bottom + vMargin
        val y2Bottom = y2Top + rowH
        for (i in r2.indices) {
            val key = r2[i]
            val xLeft = r2Indent + i * (keyW + hMargin)
            val code = if (!isEmoji && !isSymbols && shiftMode == ShiftMode.CAPS_ENGLISH) key.uppercase() else key
            keyRects.add(KeyRect(RectF(xLeft, y2Top, xLeft + keyW, y2Bottom), code, code))
        }

        // Row 3: Shift/ABC/Page2 (left), center keys, Backspace (right)
        val y3Top = y2Bottom + vMargin
        val y3Bottom = y3Top + rowH
        val minWingW = keyW * 1.15f
        val maxCenterAvail = (totalW - 4 * hMargin - 2 * minWingW).coerceAtLeast(keyW * 4f)
        val r3KeyW = if (r3.isNotEmpty() && (r3.size * keyW + (r3.size - 1) * hMargin) > maxCenterAvail) {
            (maxCenterAvail - (r3.size - 1) * hMargin) / r3.size.toFloat()
        } else keyW
        val shiftW = ((totalW - (r3.size * r3KeyW + (r3.size - 1).coerceAtLeast(0) * hMargin) - 4 * hMargin) / 2f).coerceAtLeast(minWingW)

        // Shift / ABC / Extra Symbols Page 2 key
        val shiftKeyRect = RectF(xOrigin + hMargin, y3Top, xOrigin + hMargin + shiftW, y3Bottom)
        if (isEmoji) {
            keyRects.add(KeyRect(shiftKeyRect, "ABC", "ABC", KeyType.SYM))
        } else if (isSymbols) {
            val pageLabel = if (isSymbolsPage2) "?123" else "=\\<"
            keyRects.add(KeyRect(shiftKeyRect, "SYM_PAGE", pageLabel, KeyType.SYM_PAGE))
        } else {
            val shiftLabel = if (isEnglishLayout) {
                if (isCapsLock) "\u21EA" // ⇪ (CAPS LOCK)
                else if (shiftMode == ShiftMode.CAPS_ENGLISH) "\u25B2" // ▲ (Single Caps)
                else "\u21E7" // ⇧ (lowercase)
            } else {
                when (shiftMode) {
                    ShiftMode.BASE -> "\u21E7"          // ⇧
                    ShiftMode.CAPS_ENGLISH -> "\u25B2"   // ▲ (CAPS)
                    ShiftMode.SMALL_ENGLISH -> smallShiftSymbol // Star sign ★ by default, or XML-specified!
                }
            }
            keyRects.add(KeyRect(shiftKeyRect, "SHIFT", shiftLabel, KeyType.SHIFT))
        }

        // Row 3 Center keys
        var currentX = xOrigin + hMargin + shiftW + hMargin
        for (i in r3.indices) {
            val key = r3[i]
            val code = if (!isEmoji && !isSymbols && shiftMode == ShiftMode.CAPS_ENGLISH) key.uppercase() else key
            keyRects.add(KeyRect(RectF(currentX, y3Top, currentX + r3KeyW, y3Bottom), code, code))
            currentX += r3KeyW + hMargin
        }

        // Backspace
        val delKeyRect = RectF(currentX, y3Top, xOrigin + totalW - hMargin, y3Bottom)
        keyRects.add(KeyRect(delKeyRect, "DEL", "\u232B", KeyType.DEL))

        // Row 4 (Configurable bottom bar via R4 / R4Size tokens)
        val y4Top = y3Bottom + vMargin
        val y4Bottom = y4Top + rowH
        val baseWingW = shiftW.coerceAtMost(keyW * 1.6f)
        val enterLabel = when (actionKeyType) {
            ActionKeyType.SEARCH -> "\uD83D\uDD0D"
            ActionKeyType.GO -> "Go"
            ActionKeyType.SEND -> "\u27A4"
            ActionKeyType.NEXT -> "\u21E5"
            ActionKeyType.DONE -> "\u2713"
            ActionKeyType.ENTER -> "\u21B5"
        }

        val fixedWidths = r4.map { tok ->
            when (tok.uppercase()) {
                "SPACE" -> 0f
                "SYM", "DEL", "SHIFT", "ENTER" -> baseWingW
                "SMILEY", "LANG", "EMOJI_PREV", "EMOJI_NEXT" -> keyW * 0.92f
                else -> keyW
            }
        }
        val fixedSum = fixedWidths.sum() + (r4.size + 1) * hMargin
        val spaceCount = r4.count { it.equals("SPACE", ignoreCase = true) }.coerceAtLeast(1)
        val rawSpaceW = (totalW - fixedSum) / spaceCount.toFloat()
        val r4Scale = if (rawSpaceW < keyW * 2.2f && fixedWidths.sum() > 0f) {
            ((totalW - (r4.size + 1) * hMargin - keyW * 2.2f * spaceCount) / fixedWidths.sum()).coerceIn(0.65f, 1.0f)
        } else 1.0f
        val actualFixedSum = fixedWidths.sum() * r4Scale + (r4.size + 1) * hMargin
        val actualSpaceW = ((totalW - actualFixedSum) / spaceCount.toFloat()).coerceAtLeast(keyW * 1.5f)

        var x4 = xOrigin + hMargin
        langKeyRect.setEmpty()
        r4.forEachIndexed { idx, tok ->
            val w = if (tok.equals("SPACE", ignoreCase = true)) actualSpaceW else fixedWidths[idx] * r4Scale
            val rect = if (idx == r4.lastIndex) RectF(x4, y4Top, xOrigin + totalW - hMargin, y4Bottom) else RectF(x4, y4Top, x4 + w, y4Bottom)
            when (tok.uppercase()) {
                "SYM" -> keyRects.add(KeyRect(rect, "SYM", if (isSymbols || isEmoji) "ABC" else "?123", KeyType.SYM))
                "SMILEY" -> keyRects.add(KeyRect(rect, "SMILEY", if (isEmoji) "ABC" else "\uD83D\uDE0A", KeyType.SMILEY))
                "EMOJI_PREV" -> keyRects.add(KeyRect(rect, "EMOJI_PREV", "\u25C0", KeyType.EMOJI_PREV))
                "EMOJI_NEXT" -> keyRects.add(KeyRect(rect, "EMOJI_NEXT", "\u25B6", KeyType.EMOJI_NEXT))
                "LANG" -> {
                    langKeyRect.set(rect)
                    keyRects.add(KeyRect(rect, "LANG", "\uD83D\uDD04", KeyType.LANG))
                }
                "SPACE" -> keyRects.add(KeyRect(rect, "SPACE", "space", KeyType.SPACE))
                "ENTER" -> keyRects.add(KeyRect(rect, "ENTER", enterLabel, KeyType.ENTER))
                else -> keyRects.add(KeyRect(rect, tok, tok, KeyType.NORMAL))
            }
            x4 += w + hMargin
        }
    }

    override fun onDraw(canvas: Canvas) {
        super.onDraw(canvas)
        canvas.drawRect(0f, 0f, width.toFloat(), height.toFloat(), bgPaint)

        val cornerRadius = dp(KEY_CORNER_RADIUS_DP)

        // 1. Draw Header / Suggestion Strip (if enabled)
        if (isSuggestionsEnabled) {
            canvas.drawRect(headerRect, headerBgPaint)
            headerDividerPaint.strokeWidth = dp(1f)
            canvas.drawLine(0f, headerRect.bottom, width.toFloat(), headerRect.bottom, headerDividerPaint)

            // Draw Vertical dividers between suggestions
            val divPaint = Paint().apply {
                color = Color.parseColor("#2B2930")
                strokeWidth = dp(1f)
            }
            for (i in 1..2) {
                val divX = suggestionRects[i].left
                canvas.drawLine(divX, dp(8f), divX, headerRect.bottom - dp(8f), divPaint)
            }

            // Suggestions or Live Buffer
            val displaySuggestions = if (isEmoji) {
                listOf("\u25C0", "Emojis ${emojiPage + 1}/$emojiPageCount", "\u25B6")
            } else if (currentSuggestions.isNotEmpty()) {
                currentSuggestions
            } else if (shiftMode == ShiftMode.BASE && currentBufferText.isNotEmpty()) {
                listOf("", "[$currentBufferText]", "")
            } else {
                val modeSuffix = when {
                    isEnglishLayout -> if (isCapsLock) " [CAPS LOCK]" else if (shiftMode == ShiftMode.CAPS_ENGLISH) " [CAPS]" else ""
                    shiftMode == ShiftMode.BASE -> ""
                    shiftMode == ShiftMode.CAPS_ENGLISH -> " [CAPS]"
                    shiftMode == ShiftMode.SMALL_ENGLISH -> " [$smallShiftSymbol]"
                    else -> ""
                }
                listOf(",", "$layoutName$modeSuffix", ".")
            }

            for (i in 0 until 3.coerceAtMost(displaySuggestions.size)) {
                val text = displaySuggestions[i]
                if (text.isEmpty()) continue
                val rect = suggestionRects[i]
                val isCenter = (i == 1)
                val p = if (isCenter) suggestionCenterTextPaint else suggestionTextPaint
                p.textSize = if (isCenter) dp(14f) else dp(12.5f)
                val textY = rect.centerY() - (p.descent() + p.ascent()) / 2
                canvas.drawText(text, rect.centerX(), textY, p)
            }

            // Header Search Icon Button (if search field)
            if (actionKeyType == ActionKeyType.SEARCH) {
                val chipRadius = dp(12f)
                canvas.drawRoundRect(searchHeaderRect, chipRadius, chipRadius, chipBgPaint)
                val sCx = searchHeaderRect.centerX()
                val sCy = searchHeaderRect.centerY()
                val sR = dp(4.2f)
                iconStrokePaint.color = Color.parseColor("#A8C7FA")
                iconStrokePaint.style = Paint.Style.STROKE
                iconStrokePaint.strokeWidth = dp(1.8f)
                canvas.drawCircle(sCx - dp(1.5f), sCy - dp(1.5f), sR, iconStrokePaint)
                iconStrokePaint.strokeCap = Paint.Cap.ROUND
                val sHandleStart = sR * 0.707f
                canvas.drawLine(sCx - dp(1.5f) + sHandleStart, sCy - dp(1.5f) + sHandleStart, sCx + dp(5f), sCy + dp(5f), iconStrokePaint)
            }
        }

        // 2. Draw Keys
        specialTextPaint.textSize = dp(14f)
        enterTextPaint.textSize = dp(17f)
        badgePaint.textSize = dp(9.5f)
        spaceSubTextPaint.textSize = dp(11f)

        for (k in keyRects) {
            val paint = when {
                k.isPressed -> keyPressedPaint
                k.type == KeyType.ENTER -> enterKeyPaint
                k.type == KeyType.SHIFT && (shiftMode == ShiftMode.CAPS_ENGLISH || (!isEnglishLayout && shiftMode == ShiftMode.SMALL_ENGLISH)) -> shiftActivePaint
                k.type == KeyType.SMILEY && isEmoji -> shiftActivePaint
                k.type == KeyType.LANG && isDropdownOpen -> shiftActivePaint
                k.type == KeyType.NORMAL -> keyPaint
                k.type == KeyType.SPACE -> spaceKeyPaint
                else -> specialKeyPaint
            }

            canvas.drawRoundRect(k.rect, cornerRadius, cornerRadius, paint)

            // Draw Label
            when (k.type) {
                KeyType.ENTER -> {
                    if (actionKeyType == ActionKeyType.SEARCH) {
                        val cx = k.rect.centerX()
                        val cy = k.rect.centerY()
                        val r = dp(5.5f)
                        iconStrokePaint.color = Color.parseColor("#062E6F")
                        iconStrokePaint.style = Paint.Style.STROKE
                        iconStrokePaint.strokeWidth = dp(2.2f)
                        canvas.drawCircle(cx - dp(2f), cy - dp(2f), r, iconStrokePaint)

                        iconStrokePaint.strokeCap = Paint.Cap.ROUND
                        val handleStart = r * 0.707f
                        canvas.drawLine(cx - dp(2f) + handleStart, cy - dp(2f) + handleStart, cx + dp(6.5f), cy + dp(6.5f), iconStrokePaint)
                    } else {
                        val y = k.rect.centerY() - (enterTextPaint.descent() + enterTextPaint.ascent()) / 2
                        canvas.drawText(k.label, k.rect.centerX(), y, enterTextPaint)
                    }
                }
                KeyType.SPACE -> {
                    val y = k.rect.centerY() - (spaceSubTextPaint.descent() + spaceSubTextPaint.ascent()) / 2
                    val displayLayout = when {
                        isEmoji -> "Emojis \uD83D\uDE0A (${emojiPage + 1}/$emojiPageCount)"
                        isEnglishLayout -> if (isCapsLock) "English (CAPS LOCK)" else if (shiftMode == ShiftMode.CAPS_ENGLISH) "English (CAPS)" else "English"
                        shiftMode == ShiftMode.BASE -> layoutName
                        shiftMode == ShiftMode.CAPS_ENGLISH -> "English (CAPS)"
                        shiftMode == ShiftMode.SMALL_ENGLISH -> "English ($smallShiftSymbol)"
                        else -> layoutName
                    }
                    canvas.drawText(displayLayout, k.rect.centerX(), y, spaceSubTextPaint)
                }
                KeyType.SMILEY -> {
                    val tPaint = if (isEmoji) enterTextPaint else specialTextPaint
                    val y = k.rect.centerY() - (tPaint.descent() + tPaint.ascent()) / 2
                    tPaint.textSize = if (isEmoji) dp(13f) else dp(16f)
                    canvas.drawText(k.label, k.rect.centerX(), y, tPaint)
                }
                KeyType.EMOJI_PREV, KeyType.EMOJI_NEXT -> {
                    val y = k.rect.centerY() - (specialTextPaint.descent() + specialTextPaint.ascent()) / 2
                    specialTextPaint.textSize = dp(13f)
                    canvas.drawText(k.label, k.rect.centerX(), y, specialTextPaint)
                }
                KeyType.LANG -> {
                    val tPaint = if (isDropdownOpen) enterTextPaint else specialTextPaint
                    val y = k.rect.centerY() - (tPaint.descent() + tPaint.ascent()) / 2
                    tPaint.textSize = dp(15f)
                    canvas.drawText(k.label, k.rect.centerX(), y, tPaint)
                }
                KeyType.SPECIAL, KeyType.SYM, KeyType.SYM_PAGE, KeyType.DEL, KeyType.SHIFT -> {
                    val isShiftActive = (k.type == KeyType.SHIFT && (shiftMode == ShiftMode.CAPS_ENGLISH || (!isEnglishLayout && shiftMode == ShiftMode.SMALL_ENGLISH)))
                    val tPaint = if (isShiftActive) enterTextPaint else specialTextPaint
                    val y = k.rect.centerY() - (tPaint.descent() + tPaint.ascent()) / 2
                    tPaint.textSize = if (k.type == KeyType.SHIFT && !isEnglishLayout && shiftMode == ShiftMode.SMALL_ENGLISH) dp(17f) else dp(14f)
                    canvas.drawText(k.label, k.rect.centerX(), y, tPaint)
                }
                KeyType.NORMAL -> {
                    val denseScale = if (!isEmoji && !isSymbols && activeGridCols > 10) (10f / activeGridCols).coerceIn(0.82f, 1.0f) else 1.0f
                    val fontSize = (if (isEmoji) dp(20f) else dp(17.5f)) * denseScale
                    textPaint.textSize = fontSize

                    val isBaseMode = (shiftMode == ShiftMode.BASE)
                    val isTopNumberDigit = isShowingTopNumberRow() && k.code in numberRowThirdTextMap
                    val xmlBadge = if (isBaseMode && !isSymbols && !isEmoji && k.code.length == 1 && !isTopNumberDigit) {
                        engine?.getBadgeForChar(k.code[0], "Base")
                    } else null
                    val hasXmlMapping = (xmlBadge != null && xmlBadge != k.code)

                    val primaryLabel = when {
                        isEmoji || isSymbols -> k.label
                        shiftMode == ShiftMode.CAPS_ENGLISH -> k.code.uppercase()
                        shiftMode == ShiftMode.SMALL_ENGLISH -> k.code.lowercase()
                        hasXmlMapping -> xmlBadge ?: k.label
                        else -> k.label
                    }

                    // Position center label with dedicated vertical space below top badges
                    val yOffset = if (hasXmlMapping) dp(3.5f) else dp(1.5f)
                    val y = k.rect.centerY() - (textPaint.descent() + textPaint.ascent()) / 2 + yOffset
                    canvas.drawText(primaryLabel, k.rect.centerX(), y, textPaint)

                    // Secondary key badge (reference ASCII key letter, top-right, whenever there is an XML mapping!)
                    if (hasXmlMapping) {
                        badgePaint.color = Color.parseColor("#8E918F")
                        badgePaint.textSize = dp(9f)
                        val badgeX = k.rect.right - dp(4f)
                        val badgeY = k.rect.top + dp(10.5f)
                        canvas.drawText(k.code.lowercase(), badgeX, badgeY, badgePaint)
                    }

                    // 3rd Text (Dedicated Top-Left corner space): XML-defined LongPress / 3rd character or Number/Symbol hints
                    if (showThirdText && !isSymbols && !isEmoji && k.code.length == 1) {
                        val (thirdText, _, isCustomLongPress) = resolveLongPressHintAndOutput(k.code)
                        if (thirdText != null) {
                            thirdTextPaint.color = if (isCustomLongPress) Color.parseColor("#FFD54F") else Color.parseColor("#8E918F")
                            // Sizing with dedicated room: multi-char glyphs (e.g. ஸ்ரீ, க்ஷ) use 9dp so they never collide with center
                            thirdTextPaint.textSize = if (isCustomLongPress && thirdText.length > 1) dp(9f) else if (isCustomLongPress) dp(10.5f) else dp(9f)
                            val tX = k.rect.left + dp(4f)
                            val tY = k.rect.top + dp(10.5f)
                            canvas.drawText(thirdText, tX, tY, thirdTextPaint)
                        }
                    }
                }
            }
        }

        // 3. Draw Gboard Key Popup Preview Bubble when finger is pressed (letters only)
        pressedKey?.let { pk ->
            if (pk.type == KeyType.NORMAL && pk.code.length == 1 && !isEmoji && !isDropdownOpen) {
                val popW = pk.rect.width() * 1.25f
                val popH = pk.rect.height() * 1.35f
                val popLeft = (pk.rect.centerX() - popW / 2f).coerceIn(dp(4f), (width - popW - dp(4f)).coerceAtLeast(dp(4f)))
                val popRight = popLeft + popW
                val popBottom = pk.rect.top - dp(2f)
                val popTop = popBottom - popH

                val popRect = RectF(popLeft, popTop, popRight, popBottom)
                val popRadius = dp(10f)
                canvas.drawRoundRect(popRect, popRadius, popRadius, popupBgPaint)

                popupTextPaint.textSize = dp(24f)
                val isBaseMode = (shiftMode == ShiftMode.BASE)
                val isTopNumberDigit = isShowingTopNumberRow() && pk.code in numberRowThirdTextMap
                val xmlBadge = if (isBaseMode && !isSymbols && !isEmoji && pk.code.length == 1 && !isTopNumberDigit) {
                    engine?.getBadgeForChar(pk.code[0], "Base")
                } else null
                val previewText = when {
                    isEmoji || isSymbols -> pk.label
                    shiftMode == ShiftMode.CAPS_ENGLISH -> pk.code.uppercase()
                    shiftMode == ShiftMode.SMALL_ENGLISH -> pk.code.lowercase()
                    xmlBadge != null && xmlBadge != pk.code -> xmlBadge
                    else -> pk.label
                }
                val popTextY = popRect.centerY() - (popupTextPaint.descent() + popupTextPaint.ascent()) / 2
                canvas.drawText(previewText, popRect.centerX(), popTextY, popupTextPaint)
            }
        }

        // 4. Draw Dropdown Overlay Menu (if open)
        if (isDropdownOpen) {
            drawDropdownMenu(canvas)
        }
    }

    private fun drawDropdownMenu(canvas: Canvas) {
        // Scrim over keyboard
        canvas.drawRect(0f, 0f, width.toFloat(), height.toFloat(), scrimPaint)

        computeDropdownMenuRect()
        val menuRadius = dp(10f)

        // Dropdown Card Background
        canvas.drawRoundRect(dropdownMenuRect, menuRadius, menuRadius, dropdownBgPaint)
        dropdownBorderPaint.strokeWidth = dp(1.2f)
        canvas.drawRoundRect(dropdownMenuRect, menuRadius, menuRadius, dropdownBorderPaint)

        val itemH = dp(36f)
        val dividerH = dp(6f)
        val padV = dp(6f)
        val rightPad = if (dropdownMaxScroll > 0f) dp(10f) else dp(4f)

        dropdownTextPaint.textSize = dp(13f)
        dropdownActiveTextPaint.textSize = dp(13f)
        dropdownSubTextPaint.textSize = dp(12f)

        canvas.save()
        canvas.clipRect(
            dropdownMenuRect.left + dp(2f),
            dropdownMenuRect.top + dp(2f),
            dropdownMenuRect.right - dp(2f),
            dropdownMenuRect.bottom - dp(2f)
        )

        var yTop = dropdownMenuRect.top + padV - dropdownScrollOffset

        for (i in enabledKeymaps.indices) {
            val item = enabledKeymaps[i]
            val itemRect = RectF(dropdownMenuRect.left + dp(4f), yTop, dropdownMenuRect.right - rightPad, yTop + itemH)

            if (itemRect.bottom >= dropdownMenuRect.top && itemRect.top <= dropdownMenuRect.bottom) {
                if (item.isActive) {
                    canvas.drawRoundRect(itemRect, dp(6f), dp(6f), dropdownActiveBgPaint)
                } else if (pressedDropdownIndex == i) {
                    canvas.drawRoundRect(itemRect, dp(6f), dp(6f), dropdownPressedBgPaint)
                }

                val p = if (item.isActive) dropdownActiveTextPaint else dropdownTextPaint
                val checkmark = if (item.isActive) "\u2713  " else "    "
                val textY = itemRect.centerY() - (p.descent() + p.ascent()) / 2
                canvas.drawText("$checkmark${item.displayName}", itemRect.left + dp(10f), textY, p)
            }

            yTop += itemH
        }

        // Divider above Toggles & Manage Keyboards
        val divY = yTop + dividerH / 2f
        dropdownDividerPaint.strokeWidth = dp(1f)
        canvas.drawLine(dropdownMenuRect.left + dp(8f), divY, dropdownMenuRect.right - rightPad - dp(4f), divY, dropdownDividerPaint)
        yTop += dividerH

        // 1. Toggle 3rd Text Hints (Generic XML LongPress / Symbols)
        val thirdRect = RectF(dropdownMenuRect.left + dp(4f), yTop, dropdownMenuRect.right - rightPad, yTop + itemH)
        if (thirdRect.bottom >= dropdownMenuRect.top && thirdRect.top <= dropdownMenuRect.bottom) {
            if (pressedDropdownIndex == enabledKeymaps.size) {
                canvas.drawRoundRect(thirdRect, dp(6f), dp(6f), dropdownPressedBgPaint)
            }
            val thirdMark = if (showThirdText) "[✓] " else "[  ] "
            val thirdY = thirdRect.centerY() - (dropdownSubTextPaint.descent() + dropdownSubTextPaint.ascent()) / 2
            canvas.drawText("$thirdMark\uD83D\uDD24 3rd Text Hints", thirdRect.left + dp(10f), thirdY, dropdownSubTextPaint)
        }
        yTop += itemH

        // 2. Toggle Top Number Row (1–0)
        val numRowRect = RectF(dropdownMenuRect.left + dp(4f), yTop, dropdownMenuRect.right - rightPad, yTop + itemH)
        if (numRowRect.bottom >= dropdownMenuRect.top && numRowRect.top <= dropdownMenuRect.bottom) {
            if (pressedDropdownIndex == enabledKeymaps.size + 1) {
                canvas.drawRoundRect(numRowRect, dp(6f), dp(6f), dropdownPressedBgPaint)
            }
            val numMark = if (isNumberRowEnabled) "[✓] " else "[  ] "
            val numY = numRowRect.centerY() - (dropdownSubTextPaint.descent() + dropdownSubTextPaint.ascent()) / 2
            canvas.drawText("$numMark\uD83D\uDD22 Top Number Row", numRowRect.left + dp(10f), numY, dropdownSubTextPaint)
        }
        yTop += itemH

        // 3. Toggle Word Suggestions
        val sugRect = RectF(dropdownMenuRect.left + dp(4f), yTop, dropdownMenuRect.right - rightPad, yTop + itemH)
        if (sugRect.bottom >= dropdownMenuRect.top && sugRect.top <= dropdownMenuRect.bottom) {
            if (pressedDropdownIndex == enabledKeymaps.size + 2) {
                canvas.drawRoundRect(sugRect, dp(6f), dp(6f), dropdownPressedBgPaint)
            }
            val sugMark = if (isSuggestionsEnabled) "[✓] " else "[  ] "
            val sugY = sugRect.centerY() - (dropdownSubTextPaint.descent() + dropdownSubTextPaint.ascent()) / 2
            canvas.drawText("$sugMark\uD83D\uDCA1 Word Suggestions", sugRect.left + dp(10f), sugY, dropdownSubTextPaint)
        }
        yTop += itemH

        // 4. Manage Keyboards option
        val manageRect = RectF(dropdownMenuRect.left + dp(4f), yTop, dropdownMenuRect.right - rightPad, yTop + itemH)
        if (manageRect.bottom >= dropdownMenuRect.top && manageRect.top <= dropdownMenuRect.bottom) {
            if (pressedDropdownIndex == enabledKeymaps.size + 3) {
                canvas.drawRoundRect(manageRect, dp(6f), dp(6f), dropdownPressedBgPaint)
            }
            val manageY = manageRect.centerY() - (dropdownSubTextPaint.descent() + dropdownSubTextPaint.ascent()) / 2
            canvas.drawText("\u2699 Manage Keyboards...", manageRect.left + dp(10f), manageY, dropdownSubTextPaint)
        }

        // Scrollbar thumb when menu exceeds visible height
        if (dropdownMaxScroll > 0f) {
            val viewH = dropdownMenuRect.height() - dp(12f)
            val totalContentH = viewH + dropdownMaxScroll
            val thumbH = (viewH * (viewH / totalContentH)).coerceAtLeast(dp(24f)).coerceAtMost(viewH)
            val thumbTravel = viewH - thumbH
            val thumbTop = dropdownMenuRect.top + dp(6f) + (dropdownScrollOffset / dropdownMaxScroll) * thumbTravel
            val thumbRect = RectF(
                dropdownMenuRect.right - dp(6f),
                thumbTop,
                dropdownMenuRect.right - dp(3f),
                thumbTop + thumbH
            )
            canvas.drawRoundRect(thumbRect, dp(2f), dp(2f), dropdownScrollBarPaint)
        }

        canvas.restore()
    }

    override fun onTouchEvent(event: MotionEvent): Boolean {
        if (isDropdownOpen) {
            when (event.action) {
                MotionEvent.ACTION_DOWN -> {
                    dropdownDownX = event.x
                    dropdownDownY = event.y
                    dropdownLastY = event.y
                    isDropdownDragging = false
                    if (langKeyRect.contains(event.x, event.y)) {
                        performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                        isDropdownOpen = false
                        pressedDropdownIndex = -1
                        invalidate()
                        return true
                    }
                    if (dropdownMenuRect.contains(event.x, event.y)) {
                        pressedDropdownIndex = getDropdownItemAtY(event.y)
                        invalidate()
                        return true
                    }
                    // Tapped outside dropdown -> dismiss dropdown
                    isDropdownOpen = false
                    pressedDropdownIndex = -1
                    invalidate()
                    return true
                }
                MotionEvent.ACTION_MOVE -> {
                    val totalDy = event.y - dropdownDownY
                    val stepDy = event.y - dropdownLastY
                    if (!isDropdownDragging && dropdownMaxScroll > 0f &&
                        dropdownMenuRect.contains(dropdownDownX, dropdownDownY) &&
                        kotlin.math.abs(totalDy) > dp(8f)
                    ) {
                        isDropdownDragging = true
                        pressedDropdownIndex = -1
                    }
                    if (isDropdownDragging) {
                        dropdownScrollOffset = (dropdownScrollOffset - stepDy).coerceIn(0f, dropdownMaxScroll)
                        dropdownLastY = event.y
                        invalidate()
                        return true
                    }
                    if (dropdownMenuRect.contains(event.x, event.y)) {
                        val idx = getDropdownItemAtY(event.y)
                        if (pressedDropdownIndex != idx) {
                            pressedDropdownIndex = idx
                            invalidate()
                        }
                    } else if (pressedDropdownIndex != -1) {
                        pressedDropdownIndex = -1
                        invalidate()
                    }
                    return true
                }
                MotionEvent.ACTION_UP -> {
                    if (isDropdownDragging) {
                        isDropdownDragging = false
                        pressedDropdownIndex = -1
                        invalidate()
                        return true
                    }
                    val idx = pressedDropdownIndex
                    isDropdownOpen = false
                    pressedDropdownIndex = -1
                    invalidate()
                    if (idx in enabledKeymaps.indices) {
                        performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                        val selected = enabledKeymaps[idx]
                        listener?.onSelectKeymap(selected.id)
                    } else if (idx == enabledKeymaps.size) {
                        performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                        showThirdText = !showThirdText
                        listener?.onToggleThirdText(showThirdText)
                    } else if (idx == enabledKeymaps.size + 1) {
                        performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                        isNumberRowEnabled = !isNumberRowEnabled
                        listener?.onToggleNumberRow(isNumberRowEnabled)
                    } else if (idx == enabledKeymaps.size + 2) {
                        performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                        isSuggestionsEnabled = !isSuggestionsEnabled
                        listener?.onToggleSuggestions(isSuggestionsEnabled)
                    } else if (idx == enabledKeymaps.size + 3) {
                        performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                        listener?.onOpenSettings()
                    }
                    return true
                }
                MotionEvent.ACTION_CANCEL -> {
                    isDropdownOpen = false
                    isDropdownDragging = false
                    pressedDropdownIndex = -1
                    invalidate()
                    return true
                }
            }
            return true
        }

        // Standard Touch Handling when Dropdown is closed
        when (event.action) {
            MotionEvent.ACTION_DOWN -> {
                downX = event.x
                downY = event.y
                isDelRepeating = false
                isLongPressTriggered = false

                // Check if tapped on Suggestion Strip (only when suggestions are enabled)
                if (isSuggestionsEnabled && event.y <= headerRect.bottom) {
                    if (searchHeaderRect.contains(event.x, event.y) && actionKeyType == ActionKeyType.SEARCH) {
                        performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                        listener?.onSearch()
                        return true
                    }

                    if (isEmoji) {
                        if (suggestionRects[0].contains(event.x, event.y)) {
                            performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                            prevEmojiPage()
                            return true
                        } else if (suggestionRects[2].contains(event.x, event.y)) {
                            performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                            nextEmojiPage()
                            return true
                        }
                        return true
                    }

                    val displaySuggestions = if (currentSuggestions.isNotEmpty()) {
                        currentSuggestions
                    } else if (shiftMode == ShiftMode.BASE && currentBufferText.isNotEmpty()) {
                        listOf("", "[$currentBufferText]", "")
                    } else {
                        listOf(",", "", ".")
                    }

                    for (i in 0 until 3.coerceAtMost(displaySuggestions.size)) {
                        if (suggestionRects[i].contains(event.x, event.y)) {
                            val word = displaySuggestions[i]
                            if (word.isNotEmpty() && !word.startsWith("[")) {
                                performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                                listener?.onSuggestion(word)
                                return true
                            }
                        }
                    }
                    return true
                }

                val key = findKeyAt(event.x, event.y)
                if (key != null) {
                    pressedKey = key
                    key.isPressed = true
                    performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)

                    if (key.type == KeyType.DEL) {
                        delRepeatCount = 0
                        // Continuous Gboard backspace: Delete 1 immediately on down
                        listener?.onBackspace()
                        // Start repeating continuous deletion after 300ms
                        keyHandler.postDelayed(delRepeatRunnable, 300)
                    } else if (key.type == KeyType.NORMAL && key.code.length == 1) {
                        // Start long-press timer for Sanskrit / Number / Symbol hints
                        keyHandler.postDelayed(keyLongPressRunnable, 400)
                    } else if (key.type == KeyType.SHIFT && isEnglishLayout) {
                        // Start long-press timer for Caps Lock in English
                        keyHandler.postDelayed(keyLongPressRunnable, 400)
                    }

                    invalidate()
                }
                return true
            }
            MotionEvent.ACTION_MOVE -> {
                if (Math.abs(event.x - downX) > dp(14f) || Math.abs(event.y - downY) > dp(14f)) {
                    keyHandler.removeCallbacks(keyLongPressRunnable)
                }

                val key = findKeyAt(event.x, event.y)
                if (key != pressedKey) {
                    if (pressedKey?.type == KeyType.DEL) {
                        keyHandler.removeCallbacks(delRepeatRunnable)
                    }
                    keyHandler.removeCallbacks(keyLongPressRunnable)
                    pressedKey?.isPressed = false
                    pressedKey = key
                    key?.isPressed = true
                    invalidate()
                }
                return true
            }
            MotionEvent.ACTION_UP -> {
                keyHandler.removeCallbacks(delRepeatRunnable)
                keyHandler.removeCallbacks(keyLongPressRunnable)

                pressedKey?.let { k ->
                    k.isPressed = false
                    if (k.type == KeyType.DEL) {
                        // Continuous delete already executed on down & repeating
                    } else if (!isLongPressTriggered) {
                        handleKeyAction(k)
                    }
                    pressedKey = null
                    isLongPressTriggered = false
                    invalidate()
                }
                return true
            }
            MotionEvent.ACTION_CANCEL -> {
                keyHandler.removeCallbacks(delRepeatRunnable)
                keyHandler.removeCallbacks(keyLongPressRunnable)
                pressedKey?.isPressed = false
                pressedKey = null
                isLongPressTriggered = false
                invalidate()
                return true
            }
        }
        return super.onTouchEvent(event)
    }

    private fun findKeyAt(x: Float, y: Float): KeyRect? {
        val touchRadius = dp(15f)
        val tLeft = x - touchRadius
        val tTop = y - touchRadius
        val tRight = x + touchRadius
        val tBottom = y + touchRadius

        var bestKey: KeyRect? = null
        var maxOverlap = 0f

        for (k in keyRects) {
            val iLeft = maxOf(k.rect.left, tLeft)
            val iRight = minOf(k.rect.right, tRight)
            val iTop = maxOf(k.rect.top, tTop)
            val iBottom = minOf(k.rect.bottom, tBottom)

            if (iRight > iLeft && iBottom > iTop) {
                val area = (iRight - iLeft) * (iBottom - iTop)
                if (area > maxOverlap) {
                    maxOverlap = area
                    bestKey = k
                }
            }
        }

        return bestKey ?: keyRects.firstOrNull { it.rect.contains(x, y) }
    }

    private fun handleKeyAction(key: KeyRect) {
        when (key.type) {
            KeyType.SHIFT -> toggleShift()
            KeyType.SYM -> {
                if (isEmoji) toggleEmoji() else toggleSymbols()
            }
            KeyType.SYM_PAGE -> toggleSymbolsPage()
            KeyType.SMILEY -> toggleEmoji()
            KeyType.EMOJI_PREV -> prevEmojiPage()
            KeyType.EMOJI_NEXT -> nextEmojiPage()
            KeyType.LANG -> {
                isDropdownOpen = !isDropdownOpen
                computeDropdownMenuRect()
                if (isDropdownOpen) {
                    scrollActiveDropdownItemIntoView()
                }
                invalidate()
            }
            KeyType.DEL -> { /* Already executed on ACTION_DOWN and repeat handler */ }
            KeyType.SPACE -> listener?.onSpace()
            KeyType.ENTER -> {
                if (actionKeyType == ActionKeyType.SEARCH) {
                    listener?.onSearch()
                } else {
                    listener?.onEnter()
                }
            }
            KeyType.NORMAL -> {
                if (isEmoji || isSymbols) {
                    listener?.onKeyText(key.code)
                } else if (isEnglishLayout) {
                    val out = if (shiftMode == ShiftMode.CAPS_ENGLISH) key.code.uppercase() else key.code.lowercase()
                    listener?.onKeyText(out)
                    if (shiftMode == ShiftMode.CAPS_ENGLISH && !isCapsLock) {
                        // Single caps: auto-revert to lowercase BASE after typing 1 letter
                        shiftMode = ShiftMode.BASE
                        computeKeyLayout()
                        invalidate()
                    }
                } else {
                    when (shiftMode) {
                        ShiftMode.CAPS_ENGLISH -> listener?.onKeyText(key.code.uppercase())
                        ShiftMode.SMALL_ENGLISH -> listener?.onKeyText(key.code.lowercase())
                        ShiftMode.BASE -> listener?.onKeyText(key.code)
                    }
                }
            }
            else -> listener?.onKeyText(key.code)
        }
    }
}
