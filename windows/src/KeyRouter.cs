namespace OpenTamilKeyboardWindows;

public enum KeyActionKind
{
    Base,
    SmallEnglish,
    CapsEnglish,
    ThirdKey,
    RawShifted, // Pass actual Shift+key char straight into the Trie (for legacy multi-key XMLs)
}

public static class KeyRouter
{
    /// <summary>
    /// Decides which layer handles a key press using independent Left Shift, Right Shift, and CapsLock state.
    /// </summary>
    public static KeyActionKind ResolveAction(
        bool leftShiftDown,
        bool rightShiftDown,
        bool capsLockOn,
        bool shiftFollowsCapsLock,
        bool capsLockSwitchesToEnglish,
        bool isEnglishLayout,
        bool legacyShiftPassthrough = false,
        bool rightShiftTypesSanskrit = false)
    {
        if (isEnglishLayout)
        {
            var upper = capsLockOn ^ (leftShiftDown || rightShiftDown);
            return upper ? KeyActionKind.CapsEnglish : KeyActionKind.SmallEnglish;
        }

        // For imported desktop XMLs (Phonetic, OldTypewriter, Bamini, Tamil99, etc.),
        // Shift+key is part of multi-key XML rules (e.g. Ga, Ja, ;H, Qa, Q;).
        if (legacyShiftPassthrough)
        {
            if (leftShiftDown || rightShiftDown)
                return KeyActionKind.RawShifted;
            return KeyActionKind.Base;
        }

        // Right Shift:
        //   Default (rightShiftTypesSanskrit == false): English small (a-z) — no Sanskrit on Shift.
        //   Opt-in  (rightShiftTypesSanskrit == true):  ThirdKey (Sanskrit / Grantha).
        if (rightShiftDown && !leftShiftDown)
            return rightShiftTypesSanskrit ? KeyActionKind.ThirdKey : KeyActionKind.SmallEnglish;

        // Left Shift:
        //   Default (shiftFollowsCapsLock == false): English CAPS (A-Z).
        //   Opt-in  (shiftFollowsCapsLock == true):  CapsLock ON -> CAPS (A-Z), OFF -> small (a-z).
        if (leftShiftDown)
        {
            if (shiftFollowsCapsLock)
                return capsLockOn ? KeyActionKind.CapsEnglish : KeyActionKind.SmallEnglish;
            return KeyActionKind.CapsEnglish;
        }

        // Optional mode: CapsLock ON without Shift types English CAPS directly
        if (capsLockSwitchesToEnglish && capsLockOn)
            return KeyActionKind.CapsEnglish;

        return KeyActionKind.Base;
    }
}
