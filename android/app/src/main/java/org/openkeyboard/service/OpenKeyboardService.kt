package org.openkeyboard.service

import android.content.Intent
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.inputmethodservice.InputMethodService
import android.net.Uri
import android.os.Build
import android.text.InputType
import android.text.TextUtils
import android.view.Gravity
import android.view.KeyEvent
import android.view.View
import android.view.ViewGroup
import android.view.inputmethod.EditorInfo
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.TextView
import androidx.core.view.ViewCompat
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import org.openkeyboard.engine.OpenKeyboardEngine
import org.openkeyboard.storage.KeymapRepository
import org.openkeyboard.suggestions.SuggestionManager
import org.openkeyboard.ui.KeyboardView
import org.openkeyboard.ui.MainActivity

class OpenKeyboardService : InputMethodService(), KeyboardView.OnKeyboardActionListener {

    private lateinit var repository: KeymapRepository
    private lateinit var suggestionManager: SuggestionManager
    private var engine: OpenKeyboardEngine? = null
    private var keyboardView: KeyboardView? = null
    private var reviewBannerView: View? = null
    private var reviewDismissedThisSession = false

    override fun onCreate() {
        super.onCreate()
        repository = KeymapRepository.getInstance(this)
        suggestionManager = SuggestionManager(this)
    }

    override fun onWindowShown() {
        super.onWindowShown()
        applyEdgeToEdgeWindowInsets()
    }

    private fun applyEdgeToEdgeWindowInsets() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) return
        val win = window?.window ?: return
        WindowCompat.setDecorFitsSystemWindows(win, false)
        WindowInsetsControllerCompat(win, win.decorView).isAppearanceLightNavigationBars = false
    }

    override fun onCreateInputView(): View {
        applyEdgeToEdgeWindowInsets()

        val container = FrameLayout(this).apply {
            setBackgroundColor(Color.parseColor("#1C1B1F"))
            layoutParams = ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT
            )
        }

        val view = KeyboardView(this).apply {
            layoutParams = FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT
            )
            listener = this@OpenKeyboardService
        }
        container.addView(view)

        val banner = buildReviewBannerView()
        container.addView(banner)
        reviewBannerView = banner

        ViewCompat.setOnApplyWindowInsetsListener(container) { v, insets ->
            if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) return@setOnApplyWindowInsetsListener insets
            val sysInsets = insets.getInsets(
                WindowInsetsCompat.Type.navigationBars() or WindowInsetsCompat.Type.displayCutout()
            )
            // Keep bottom keyboard row clear of 3-button / gesture navigation bars (Android 15/16 edge-to-edge)
            v.setPadding(sysInsets.left, 0, sysInsets.right, sysInsets.bottom)
            insets
        }
        container.addOnAttachStateChangeListener(object : View.OnAttachStateChangeListener {
            override fun onViewAttachedToWindow(v: View) {
                ViewCompat.requestApplyInsets(v)
            }
            override fun onViewDetachedFromWindow(v: View) {}
        })

        keyboardView = view
        reloadEngine()
        return container
    }

    override fun onStartInputView(info: EditorInfo?, restarting: Boolean) {
        super.onStartInputView(info, restarting)
        applyEdgeToEdgeWindowInsets()
        keyboardView?.parent?.let { parent ->
            if (parent is View) {
                ViewCompat.requestApplyInsets(parent)
            }
        }
        reloadEngine()
        engine?.reset()
        currentWordPrefix.clear()
        keyboardView?.currentBufferText = ""
        if (isSensitiveOrPasswordField(info)) {
            keyboardView?.currentSuggestions = emptyList()
            reviewBannerView?.visibility = View.GONE
        } else {
            repository.recordKeyboardActiveDay()
            refreshReviewBannerVisibility(info)
        }

        updateActionKey(info)
    }

    private fun dpInt(dp: Int): Int = (resources.displayMetrics.density * dp).toInt()

    private fun makeBannerPill(text: String, bgColor: Int, textColor: Int, onClick: () -> Unit): TextView {
        return TextView(this).apply {
            this.text = text
            textSize = 11.5f
            setTextColor(textColor)
            gravity = Gravity.CENTER
            setPadding(dpInt(10), dpInt(5), dpInt(10), dpInt(5))
            background = GradientDrawable().apply {
                setColor(bgColor)
                cornerRadius = dpInt(14).toFloat()
            }
            layoutParams = LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.WRAP_CONTENT,
                ViewGroup.LayoutParams.WRAP_CONTENT
            ).apply {
                marginStart = dpInt(5)
            }
            setOnClickListener { onClick() }
        }
    }

    private fun buildReviewBannerView(): View {
        return LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setBackgroundColor(Color.parseColor("#242731"))
            setPadding(dpInt(10), dpInt(4), dpInt(8), dpInt(4))
            visibility = View.GONE
            layoutParams = FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                dpInt(40),
                Gravity.TOP
            )

            val label = TextView(this@OpenKeyboardService).apply {
                text = "⭐ Enjoying Open Tamil Keyboard?"
                textSize = 12f
                setTextColor(Color.parseColor("#F1F5F9"))
                maxLines = 1
                ellipsize = TextUtils.TruncateAt.END
                layoutParams = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
            }

            val btnRate = makeBannerPill(
                "Rate",
                Color.parseColor("#38BDF8"),
                Color.parseColor("#0F172A")
            ) {
                repository.dismissReviewPromptForever()
                reviewDismissedThisSession = true
                reviewBannerView?.visibility = View.GONE
                openPlayStoreForReview()
            }

            val btnNever = makeBannerPill(
                "Never ask",
                Color.parseColor("#334155"),
                Color.parseColor("#E2E8F0")
            ) {
                repository.dismissReviewPromptForever()
                reviewDismissedThisSession = true
                reviewBannerView?.visibility = View.GONE
            }

            val btnClose = makeBannerPill(
                "✕",
                Color.parseColor("#334155"),
                Color.parseColor("#CBD5E1")
            ) {
                repository.snoozeReviewPrompt()
                reviewDismissedThisSession = true
                reviewBannerView?.visibility = View.GONE
            }

            addView(label)
            addView(btnRate)
            addView(btnNever)
            addView(btnClose)
        }
    }

    private fun openPlayStoreForReview() {
        val pkg = packageName
        try {
            val intent = Intent(Intent.ACTION_VIEW, Uri.parse("market://details?id=$pkg")).apply {
                addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            }
            startActivity(intent)
        } catch (_: Exception) {
            try {
                val webIntent = Intent(
                    Intent.ACTION_VIEW,
                    Uri.parse("https://play.google.com/store/apps/details?id=$pkg")
                ).apply {
                    addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                }
                startActivity(webIntent)
            } catch (_: Exception) { }
        }
    }

    private fun refreshReviewBannerVisibility(info: EditorInfo? = currentInputEditorInfo) {
        val banner = reviewBannerView ?: return
        val hasSuggestions = keyboardView?.currentSuggestions?.isNotEmpty() == true
        val show = !reviewDismissedThisSession &&
            !hasSuggestions &&
            repository.shouldShowReviewPrompt(isSensitiveOrPasswordField(info))
        banner.visibility = if (show) View.VISIBLE else View.GONE
    }

    override fun onFinishInputView(finishingInput: Boolean) {
        currentWordPrefix.clear()
        super.onFinishInputView(finishingInput)
    }

    private fun isSensitiveOrPasswordField(info: EditorInfo? = currentInputEditorInfo): Boolean {
        return info != null && isSensitiveInput(info.inputType, info.imeOptions)
    }

    private fun updateActionKey(info: EditorInfo?) {
        val actionType = getActionType(info)
        keyboardView?.actionKeyType = actionType
    }

    private fun isWhatsApp(info: EditorInfo?): Boolean {
        if (info == null) return false
        val pkg = info.packageName ?: return false
        return pkg.equals("com.whatsapp", ignoreCase = true) ||
               pkg.equals("com.whatsapp.w4b", ignoreCase = true)
    }

    private fun isSearchField(info: EditorInfo?): Boolean {
        if (info == null) return false
        val action = info.imeOptions and EditorInfo.IME_MASK_ACTION
        if (action == EditorInfo.IME_ACTION_SEARCH) return true
        if (info.actionId == EditorInfo.IME_ACTION_SEARCH) return true
        val variation = info.inputType and InputType.TYPE_MASK_VARIATION
        if (variation == InputType.TYPE_TEXT_VARIATION_FILTER) return true
        if (variation == InputType.TYPE_TEXT_VARIATION_WEB_EDIT_TEXT && action == EditorInfo.IME_ACTION_SEARCH) return true
        if (info.actionLabel?.toString()?.contains("search", ignoreCase = true) == true) return true
        return false
    }

    private fun getActionType(info: EditorInfo?): KeyboardView.ActionKeyType {
        if (info == null) return KeyboardView.ActionKeyType.ENTER
        if (isSearchField(info)) return KeyboardView.ActionKeyType.SEARCH

        // In WhatsApp, multiline text fields, or fields specifying NO_ENTER_ACTION, always stay ENTER
        val hasNoEnterActionFlag = (info.imeOptions and EditorInfo.IME_FLAG_NO_ENTER_ACTION) != 0
        val isMultiLine = (info.inputType and InputType.TYPE_TEXT_FLAG_MULTI_LINE) != 0
        if (isWhatsApp(info) || hasNoEnterActionFlag || isMultiLine) {
            return KeyboardView.ActionKeyType.ENTER
        }

        val action = info.imeOptions and EditorInfo.IME_MASK_ACTION
        return when (action) {
            EditorInfo.IME_ACTION_GO -> KeyboardView.ActionKeyType.GO
            EditorInfo.IME_ACTION_SEND -> KeyboardView.ActionKeyType.SEND
            EditorInfo.IME_ACTION_NEXT -> KeyboardView.ActionKeyType.NEXT
            EditorInfo.IME_ACTION_DONE -> KeyboardView.ActionKeyType.DONE
            else -> KeyboardView.ActionKeyType.ENTER
        }
    }

    private var activeKeymapId: String = "English"
    private var activeLanguage: String = "English"
    private var currentWordPrefix = StringBuilder()

    fun reloadEngine() {
        val activeParsed = repository.loadActiveKeymap()
        activeKeymapId = activeParsed.info.id
        activeLanguage = activeParsed.info.language
        engine = OpenKeyboardEngine(activeParsed)
        val customEmojis = repository.getCustomEmojisList()
        keyboardView?.let { kv ->
            kv.engine = engine
            kv.layoutName = activeParsed.info.keyboard
            kv.currentBufferText = ""
            kv.resetShift()
            kv.showThirdText = repository.isThirdTextEnabled()
            kv.isNumberRowEnabled = repository.isNumberRowEnabled()
            kv.isSuggestionsEnabled = repository.isSuggestionsEnabled(activeKeymapId, activeLanguage)
            kv.setCustomEmojiList(customEmojis)
            updateKeyboardLayoutList()
        }
        currentWordPrefix.clear()
        keyboardView?.currentSuggestions = emptyList()
    }

    private fun updateKeyboardLayoutList() {
        val enabled = repository.getEnabledKeymaps().ifEmpty {
            listOf(repository.loadActiveKeymap().info)
        }
        val currentId = repository.getActiveKeymapId().ifEmpty {
            enabled.firstOrNull()?.id ?: ""
        }
        keyboardView?.enabledKeymaps = enabled.map {
            KeyboardView.DropdownItem(
                id = it.id,
                displayName = it.keyboard,
                isActive = (it.id == currentId)
            )
        }
    }

    private fun extractTrailingWord(textBefore: CharSequence?): String {
        if (textBefore.isNullOrEmpty()) return ""
        var i = textBefore.length
        while (i > 0) {
            val cp = Character.codePointBefore(textBefore, i)
            val charCount = Character.charCount(cp)
            val type = Character.getType(cp)
            val isWordChar = Character.isLetter(cp) ||
                type == Character.NON_SPACING_MARK.toInt() ||
                type == Character.COMBINING_SPACING_MARK.toInt() ||
                type == Character.ENCLOSING_MARK.toInt() ||
                (cp in 0x0B80..0x0BFF) ||
                cp == '\''.code
            if (!isWordChar) break
            i -= charCount
        }
        return textBefore.subSequence(i, textBefore.length).toString()
    }

    private fun commitLearnedPrefix() {
        val word = currentWordPrefix.toString().trim()
        if (!isSensitiveOrPasswordField() && !repository.isDontLearnFromTyping() && word.length >= 2) {
            suggestionManager.learnWord(word, activeLanguage, isExplicitPick = false)
        }
        currentWordPrefix.clear()
    }

    private fun updateSuggestions() {
        val kv = keyboardView ?: return
        if (isSensitiveOrPasswordField() || !kv.isSuggestionsEnabled) {
            currentWordPrefix.clear()
            kv.currentSuggestions = emptyList()
            refreshReviewBannerVisibility()
            return
        }

        val prefix = currentWordPrefix.toString().trim()
        if (prefix.isEmpty()) {
            kv.currentSuggestions = emptyList()
            refreshReviewBannerVisibility()
            return
        }

        val avoid = !repository.isSuggestionsEnabled(activeKeymapId, activeLanguage)
        if (avoid) {
            kv.currentSuggestions = emptyList()
            refreshReviewBannerVisibility()
            return
        }

        val results = suggestionManager.getSuggestions(
            prefix = prefix,
            language = activeLanguage,
            isEnglishLayout = kv.isEnglishLayout,
            avoidSuggestions = avoid
        )
        kv.currentSuggestions = results
        refreshReviewBannerVisibility()
    }

    override fun onSuggestion(suggestion: String) {
        val ic = currentInputConnection ?: return
        val cleanWord = suggestion.trim()
        if (cleanWord.isEmpty()) return

        ic.beginBatchEdit()
        try {
            val prefixLen = currentWordPrefix.length
            if (prefixLen > 0) {
                ic.deleteSurroundingText(prefixLen, 0)
            }
            ic.commitText("$cleanWord ", 1)
        } finally {
            ic.endBatchEdit()
        }

        if (!isSensitiveOrPasswordField() && !repository.isDontLearnFromTyping()) {
            suggestionManager.learnWord(cleanWord, activeLanguage, isExplicitPick = true)
        }
        engine?.reset()
        currentWordPrefix.clear()
        keyboardView?.currentBufferText = ""
        keyboardView?.currentSuggestions = emptyList()
    }

    override fun onToggleThirdText(enabled: Boolean) {
        repository.setThirdTextEnabled(enabled)
        keyboardView?.showThirdText = enabled
    }

    override fun onToggleNumberRow(enabled: Boolean) {
        repository.setNumberRowEnabled(enabled)
        keyboardView?.isNumberRowEnabled = enabled
    }

    override fun onToggleSuggestions(enabled: Boolean) {
        val activeId = repository.getActiveKeymapId()
        repository.setSuggestionsEnabled(activeId, enabled)
        keyboardView?.isSuggestionsEnabled = enabled
        if (!enabled) {
            keyboardView?.currentSuggestions = emptyList()
        } else {
            updateSuggestions()
        }
    }

    override fun onKeyText(text: String) {
        val ic = currentInputConnection ?: return
        val eng = engine ?: return

        // Direct commit for emojis, symbols, and surrogate pairs
        if (keyboardView?.isEmojiMode == true || keyboardView?.isSymbolsMode == true || text.any { Character.isSurrogate(it) }) {
            commitLearnedPrefix()
            eng.reset()
            keyboardView?.currentSuggestions = emptyList()
            keyboardView?.currentBufferText = ""
            ic.commitText(text, 1)
            return
        }

        // Direct commit for English layout (instant, no syllable buffer)
        if (keyboardView?.isEnglishLayout == true) {
            eng.reset()
            keyboardView?.currentBufferText = ""
            ic.commitText(text, 1)
            if (isSensitiveOrPasswordField()) {
                currentWordPrefix.clear()
                keyboardView?.currentSuggestions = emptyList()
            } else if (text.all { it.isLetter() || it == '\'' }) {
                currentWordPrefix.append(text)
                updateSuggestions()
            } else {
                commitLearnedPrefix()
                keyboardView?.currentSuggestions = emptyList()
            }
            return
        }

        val currentLayer = when (keyboardView?.shiftMode) {
            KeyboardView.ShiftMode.CAPS_ENGLISH -> "CapsEnglish"
            KeyboardView.ShiftMode.SMALL_ENGLISH -> "SmallEnglish"
            else -> "Base"
        }

        // Support seamless composition after 3rd key / Sanskrit long-press
        val matchingSeq = if (text.any { it.code > 127 } || text.length > 1) eng.findKeySequenceForOutput(text, currentLayer) else null
        if (matchingSeq != null && matchingSeq.length > 1) {
            ic.commitText(text, 1)
            eng.setBufferAndOutput(matchingSeq, text, pushPrevious = true)
            if (!isSensitiveOrPasswordField()) {
                currentWordPrefix.append(text)
            } else {
                currentWordPrefix.clear()
            }
            keyboardView?.currentBufferText = matchingSeq
            updateSuggestions()
            return
        }

        ic.beginBatchEdit()
        try {
            for (ch in text) {
                val res = eng.handleKeyPress(ch, currentLayer)
                if (res.deleteCount > 0) {
                    ic.deleteSurroundingText(res.deleteCount, 0)
                    val delLen = minOf(res.deleteCount, currentWordPrefix.length)
                    if (delLen > 0) {
                        currentWordPrefix.delete(currentWordPrefix.length - delLen, currentWordPrefix.length)
                    }
                }
                if (res.insertText.isNotEmpty()) {
                    ic.commitText(res.insertText, 1)
                    val isWordPiece = res.insertText.any { c ->
                        val type = Character.getType(c)
                        c.isLetter() ||
                            type == Character.NON_SPACING_MARK.toInt() ||
                            type == Character.COMBINING_SPACING_MARK.toInt() ||
                            c.code in 0x0B80..0x0BFF
                    }
                    if (isSensitiveOrPasswordField()) {
                        currentWordPrefix.clear()
                    } else if (isWordPiece) {
                        currentWordPrefix.append(res.insertText)
                    } else {
                        commitLearnedPrefix()
                    }
                }
                keyboardView?.currentBufferText = res.currentBuffer
            }
        } finally {
            ic.endBatchEdit()
        }
        updateSuggestions()
    }

    private fun deleteSingleUnitBackward(ic: android.view.inputmethod.InputConnection) {
        val before = ic.getTextBeforeCursor(16, 0)
        if (before.isNullOrEmpty()) {
            sendDownUpKeyEvents(KeyEvent.KEYCODE_DEL)
            return
        }
        val len = before.length
        var deleteCount = 1
        val lastChar = before[len - 1]
        if (lastChar == '\uFE0F' && len >= 2) {
            // Emoji variation selector + base char / surrogate pair
            deleteCount = if (Character.isLowSurrogate(before[len - 2]) && len >= 3) 3 else 2
        } else if (Character.isLowSurrogate(lastChar) && len >= 2 && Character.isHighSurrogate(before[len - 2])) {
            deleteCount = 2
        }
        if (!ic.deleteSurroundingText(deleteCount, 0)) {
            sendDownUpKeyEvents(KeyEvent.KEYCODE_DEL)
        }
    }

    override fun onBackspace() {
        val ic = currentInputConnection ?: return
        val eng = engine ?: return

        val currentLayer = when (keyboardView?.shiftMode) {
            KeyboardView.ShiftMode.CAPS_ENGLISH -> "CapsEnglish"
            KeyboardView.ShiftMode.SMALL_ENGLISH -> "SmallEnglish"
            else -> "Base"
        }

        val res = eng.handleBackspace(currentLayer)
        ic.beginBatchEdit()
        try {
            if (res.deleteCount == 1 && res.insertText.isEmpty() && res.currentBuffer.isEmpty()) {
                deleteSingleUnitBackward(ic)
            } else {
                if (res.deleteCount > 0) {
                    ic.deleteSurroundingText(res.deleteCount, 0)
                }
                if (res.insertText.isNotEmpty()) {
                    ic.commitText(res.insertText, 1)
                }
            }
        } finally {
            ic.endBatchEdit()
        }

        keyboardView?.currentBufferText = res.currentBuffer
        if (isSensitiveOrPasswordField()) {
            currentWordPrefix.clear()
            keyboardView?.currentSuggestions = emptyList()
            return
        }
        if (res.currentBuffer.isEmpty()) {
            currentWordPrefix.clear()
            currentWordPrefix.append(extractTrailingWord(ic.getTextBeforeCursor(40, 0)))
        } else {
            val delLen = minOf(res.deleteCount, currentWordPrefix.length)
            if (delLen > 0) {
                currentWordPrefix.delete(currentWordPrefix.length - delLen, currentWordPrefix.length)
            }
            if (res.insertText.isNotEmpty()) {
                currentWordPrefix.append(res.insertText)
            }
        }
        updateSuggestions()
    }

    override fun onSpace() {
        val ic = currentInputConnection ?: return
        commitLearnedPrefix()
        engine?.reset()
        keyboardView?.currentSuggestions = emptyList()
        keyboardView?.currentBufferText = ""
        ic.commitText(" ", 1)
    }

    override fun onEnter() {
        val ic = currentInputConnection ?: return
        commitLearnedPrefix()
        engine?.reset()
        keyboardView?.currentSuggestions = emptyList()
        keyboardView?.currentBufferText = ""

        val info = currentInputEditorInfo
        if (isSearchField(info)) {
            ic.performEditorAction(EditorInfo.IME_ACTION_SEARCH)
            return
        }

        val hasNoEnterActionFlag = info != null && (info.imeOptions and EditorInfo.IME_FLAG_NO_ENTER_ACTION) != 0
        val isMultiLine = info != null && (info.inputType and InputType.TYPE_TEXT_FLAG_MULTI_LINE) != 0
        if (isWhatsApp(info) || hasNoEnterActionFlag || isMultiLine) {
            sendDownUpKeyEvents(KeyEvent.KEYCODE_ENTER)
            return
        }

        val action = if (info != null) info.imeOptions and EditorInfo.IME_MASK_ACTION else EditorInfo.IME_ACTION_NONE
        if (action != EditorInfo.IME_ACTION_NONE && action != EditorInfo.IME_ACTION_UNSPECIFIED) {
            ic.performEditorAction(action)
        } else {
            sendDownUpKeyEvents(KeyEvent.KEYCODE_ENTER)
        }
    }

    override fun onSearch() {
        val ic = currentInputConnection ?: return
        engine?.reset()
        keyboardView?.currentBufferText = ""

        val info = currentInputEditorInfo
        val action = if (info != null) info.imeOptions and EditorInfo.IME_MASK_ACTION else EditorInfo.IME_ACTION_NONE

        if (action == EditorInfo.IME_ACTION_SEARCH || isSearchField(info)) {
            ic.performEditorAction(EditorInfo.IME_ACTION_SEARCH)
        } else if (action != EditorInfo.IME_ACTION_NONE && action != EditorInfo.IME_ACTION_UNSPECIFIED) {
            ic.performEditorAction(action)
        } else {
            ic.performEditorAction(EditorInfo.IME_ACTION_SEARCH)
        }
    }

    override fun onSelectKeymap(keymapId: String) {
        repository.setActiveKeymapId(keymapId)
        reloadEngine()
    }

    override fun onOpenSettings() {
        val intent = Intent(this, MainActivity::class.java).apply {
            addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        }
        startActivity(intent)
    }

    override fun onSwitchLayout() {
        val enabled = repository.getEnabledKeymaps()
        if (enabled.size > 1) {
            val currentId = repository.getActiveKeymapId()
            val currentIndex = enabled.indexOfFirst { it.id == currentId }
            val nextIndex = if (currentIndex >= 0) (currentIndex + 1) % enabled.size else 0
            val next = enabled[nextIndex]
            repository.setActiveKeymapId(next.id)
            reloadEngine()
        } else {
            onOpenSettings()
        }
    }

    override fun onKeyDown(keyCode: Int, event: KeyEvent): Boolean {
        if (event.isPrintingKey && !event.isCtrlPressed && !event.isAltPressed && !event.isMetaPressed) {
            val unicodeChar = event.getUnicodeChar(event.metaState)
            if (unicodeChar > 0) {
                onKeyText(unicodeChar.toChar().toString())
                return true
            }
        } else if (keyCode == KeyEvent.KEYCODE_DEL) {
            onBackspace()
            return true
        } else if (keyCode == KeyEvent.KEYCODE_SPACE) {
            onSpace()
            return true
        } else if (keyCode == KeyEvent.KEYCODE_ENTER) {
            onEnter()
            return true
        }
        return super.onKeyDown(keyCode, event)
    }

    companion object {
        private const val IME_FLAG_NO_PERSONALIZED_LEARNING_COMPAT = 0x1000000

        /**
         * Returns true for any password, PIN, visible-password, web-password, or incognito/no-personalized-learning field
         * so word capture and personalized suggestions are strictly blocked even when learning is permitted.
         */
        internal fun isSensitiveInput(inputType: Int, imeOptions: Int): Boolean {
            if ((imeOptions and IME_FLAG_NO_PERSONALIZED_LEARNING_COMPAT) != 0) {
                return true
            }
            val inputClass = inputType and InputType.TYPE_MASK_CLASS
            val variation = inputType and InputType.TYPE_MASK_VARIATION
            if (inputClass == InputType.TYPE_CLASS_TEXT) {
                return variation == InputType.TYPE_TEXT_VARIATION_PASSWORD ||
                    variation == InputType.TYPE_TEXT_VARIATION_VISIBLE_PASSWORD ||
                    variation == InputType.TYPE_TEXT_VARIATION_WEB_PASSWORD
            }
            if (inputClass == InputType.TYPE_CLASS_NUMBER) {
                return variation == InputType.TYPE_NUMBER_VARIATION_PASSWORD
            }
            return false
        }
    }
}
