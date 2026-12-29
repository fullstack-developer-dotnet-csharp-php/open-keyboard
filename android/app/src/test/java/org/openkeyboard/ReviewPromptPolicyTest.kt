package org.openkeyboard

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import org.openkeyboard.storage.ReviewPromptPolicy
import org.openkeyboard.storage.ReviewPromptState

class ReviewPromptPolicyTest {

    private fun addDays(start: ReviewPromptState, count: Int, offset: Int = 0): ReviewPromptState {
        var s = start
        for (i in 1..count) {
            s = ReviewPromptPolicy.recordActiveDay(s, "day-${offset + i}")
        }
        return s
    }

    @Test
    fun `does not show before 5 distinct active days and deduplicates same day`() {
        var state = addDays(ReviewPromptState(), 4)
        state = ReviewPromptPolicy.recordActiveDay(state, "day-4")
        state = ReviewPromptPolicy.recordActiveDay(state, "day-4")

        assertEquals(4, state.activeDays.size)
        assertFalse(ReviewPromptPolicy.shouldShow(state, isSensitiveField = false))
    }

    @Test
    fun `follows 5th then 10th then 15th active day schedule when closed`() {
        // 5th active day -> shows
        var state = addDays(ReviewPromptState(), 5)
        assertTrue(ReviewPromptPolicy.shouldShow(state, isSensitiveField = false))
        assertFalse(ReviewPromptPolicy.shouldShow(state, isSensitiveField = true))

        // Close on day 5 -> silent on days 5..9
        state = ReviewPromptPolicy.closeForNow(state)
        assertFalse(ReviewPromptPolicy.shouldShow(state, isSensitiveField = false))
        state = addDays(state, 4, offset = 5) // 9 days total
        assertEquals(9, state.activeDays.size)
        assertFalse(ReviewPromptPolicy.shouldShow(state, isSensitiveField = false))

        // 10th active day -> shows again
        state = ReviewPromptPolicy.recordActiveDay(state, "day-10")
        assertTrue(ReviewPromptPolicy.shouldShow(state, isSensitiveField = false))

        // Close on day 10 -> silent on days 10..14
        state = ReviewPromptPolicy.closeForNow(state)
        assertFalse(ReviewPromptPolicy.shouldShow(state, isSensitiveField = false))
        state = addDays(state, 4, offset = 10) // 14 days total
        assertEquals(14, state.activeDays.size)
        assertFalse(ReviewPromptPolicy.shouldShow(state, isSensitiveField = false))

        // 15th active day -> shows one last time
        state = ReviewPromptPolicy.recordActiveDay(state, "day-15")
        assertTrue(ReviewPromptPolicy.shouldShow(state, isSensitiveField = false))

        // Close on day 15 -> never shows again even on day 20
        state = ReviewPromptPolicy.closeForNow(state)
        state = addDays(state, 5, offset = 15)
        assertFalse(ReviewPromptPolicy.shouldShow(state, isSensitiveField = false))
    }

    @Test
    fun `never ask or rate permanently disables review prompt`() {
        var state = addDays(ReviewPromptState(), 5)
        state = ReviewPromptPolicy.dismissForever(state)
        state = addDays(state, 10, offset = 5)

        assertFalse(ReviewPromptPolicy.shouldShow(state, isSensitiveField = false))
    }
}
