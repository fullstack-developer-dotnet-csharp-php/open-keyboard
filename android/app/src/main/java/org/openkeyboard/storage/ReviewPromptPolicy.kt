package org.openkeyboard.storage

data class ReviewPromptState(
    val activeDays: Set<String> = emptySet(),
    val neverAsk: Boolean = false,
    val closeCount: Int = 0,
)

object ReviewPromptPolicy {
    val PROMPT_DAY_MILESTONES = intArrayOf(5, 10, 15)

    fun recordActiveDay(state: ReviewPromptState, dayKey: String): ReviewPromptState {
        if (state.neverAsk || dayKey.isBlank() || dayKey in state.activeDays) {
            return state
        }
        val updated = (state.activeDays + dayKey)
            .toList()
            .takeLast(30)
            .toSet()
        return state.copy(activeDays = updated)
    }

    fun shouldShow(
        state: ReviewPromptState,
        isSensitiveField: Boolean,
    ): Boolean {
        if (isSensitiveField || state.neverAsk) return false
        if (state.closeCount >= PROMPT_DAY_MILESTONES.size) return false
        val requiredDays = PROMPT_DAY_MILESTONES[state.closeCount]
        return state.activeDays.size >= requiredDays
    }

    fun closeForNow(state: ReviewPromptState): ReviewPromptState {
        val nextCount = (state.closeCount + 1).coerceAtMost(PROMPT_DAY_MILESTONES.size)
        return state.copy(
            closeCount = nextCount,
            neverAsk = state.neverAsk || nextCount >= PROMPT_DAY_MILESTONES.size,
        )
    }

    fun dismissForever(state: ReviewPromptState): ReviewPromptState =
        state.copy(neverAsk = true)
}
