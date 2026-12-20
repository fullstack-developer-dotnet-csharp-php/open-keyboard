namespace OpenTamilKeyboardWindows;

public enum KeyActionKind
{
    Base,
    SmallEnglish,
    CapsEnglish,
    ThirdKey,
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
        bool isEnglishLayout)
    {
        if (isEnglishLayout)
        {
            var upper = capsLockOn ^ (leftShiftDown || rightShiftDown);
            return upper ? KeyActionKind.CapsEnglish : KeyActionKind.SmallEnglish;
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
