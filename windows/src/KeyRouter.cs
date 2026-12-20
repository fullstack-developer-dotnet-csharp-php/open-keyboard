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
        bool legacyShiftPassthrough = false)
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

        // Right Shift always accesses the ThirdKey (Sanskrit / Grantha) layer
        if (rightShiftDown && !leftShiftDown)
            return KeyActionKind.ThirdKey;

        // Left Shift switches temporarily to English:
        //   When shiftFollowsCapsLock is ON (default):
        //     CapsLock ON  + Left Shift -> English CAPS (A-Z)
        //     CapsLock OFF + Left Shift -> English small (a-z)
        //   When shiftFollowsCapsLock is OFF:
        //     Left Shift -> English CAPS (A-Z)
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
