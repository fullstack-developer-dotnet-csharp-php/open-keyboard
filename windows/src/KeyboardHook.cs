using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OpenTamilKeyboardWindows;

public sealed class KeyboardHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WH_MOUSE_LL = 14;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_MBUTTONDOWN = 0x0207;

    private const int VK_BACK = 0x08;
    private const int VK_TAB = 0x09;
    private const int VK_RETURN = 0x0D;
    private const int VK_CAPITAL = 0x14;
    private const int VK_ESCAPE = 0x1B;
    private const int VK_SPACE = 0x20;
    private const int VK_PRIOR = 0x21;
    private const int VK_NEXT = 0x22;
    private const int VK_END = 0x23;
    private const int VK_HOME = 0x24;
    private const int VK_LEFT = 0x25;
    private const int VK_UP = 0x26;
    private const int VK_RIGHT = 0x27;
    private const int VK_DOWN = 0x28;
    private const int VK_DELETE = 0x2E;
    private const int VK_LSHIFT = 0xA0;
    private const int VK_RSHIFT = 0xA1;
    private const int VK_LCONTROL = 0xA2;
    private const int VK_RCONTROL = 0xA3;
    private const int VK_LMENU = 0xA4;
    private const int VK_RMENU = 0xA5;
    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;

    private static readonly IntPtr MagicExtraInfo = new(0x4F544B57); // "OTKW"

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    private readonly LowLevelKeyboardProc _proc;
    private readonly LowLevelMouseProc _mouseProc;
    private IntPtr _hookId = IntPtr.Zero;
    private IntPtr _mouseHookId = IntPtr.Zero;
    private IntPtr _lastForegroundWindow = IntPtr.Zero;

    private bool _leftShiftDown;
    private bool _rightShiftDown;
    private bool _ctrlDown;
    private bool _altDown;
    private bool _winDown;

    public OpenKeyboardEngine? ActiveEngine { get; set; }
    public bool ShiftFollowsCapsLock { get; set; } = false;
    public bool RightShiftTypesSanskrit { get; set; } = false;
    public bool CapsLockSwitchesToEnglish { get; set; }
    public bool LegacyShiftInImportedXml { get; set; } = true;
    public bool ClearBrowserAutocomplete { get; set; } = true;
    public Action<int>? OnHotkeyDigit { get; set; }

    public KeyboardHook()
    {
        _proc = HookCallback;
        _mouseProc = MouseHookCallback;
    }

    public void Start()
    {
        if (_hookId != IntPtr.Zero) return;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule!;
        var hMod = GetModuleHandle(curModule.ModuleName);
        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, hMod, 0);
        if (_hookId == IntPtr.Zero)
            throw new InvalidOperationException($"Failed to install keyboard hook (error {Marshal.GetLastWin32Error()}).");
        _mouseHookId = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, hMod, 0);
    }

    public void Dispose()
    {
        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
        if (_mouseHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHookId);
            _mouseHookId = IntPtr.Zero;
        }
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var msg = wParam.ToInt32();
            if (msg is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN)
                ActiveEngine?.Reset();
        }
        return CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            if (info.dwExtraInfo == MagicExtraInfo)
                return CallNextHookEx(_hookId, nCode, wParam, lParam);

            var msg = wParam.ToInt32();
            var isKeyDown = msg is WM_KEYDOWN or WM_SYSKEYDOWN;
            var isKeyUp = msg is WM_KEYUP or WM_SYSKEYUP;
            var vk = (int)info.vkCode;

            // Track modifier keys independently (Left Shift vs Right Shift)
            if (vk == VK_LSHIFT) { _leftShiftDown = isKeyDown; return CallNextHookEx(_hookId, nCode, wParam, lParam); }
            if (vk == VK_RSHIFT) { _rightShiftDown = isKeyDown; return CallNextHookEx(_hookId, nCode, wParam, lParam); }
            if (vk is VK_LCONTROL or VK_RCONTROL) { _ctrlDown = isKeyDown; if (isKeyDown) ActiveEngine?.Reset(); return CallNextHookEx(_hookId, nCode, wParam, lParam); }
            if (vk is VK_LMENU or VK_RMENU) { _altDown = isKeyDown; if (isKeyDown) ActiveEngine?.Reset(); return CallNextHookEx(_hookId, nCode, wParam, lParam); }
            if (vk is VK_LWIN or VK_RWIN) { _winDown = isKeyDown; if (isKeyDown) ActiveEngine?.Reset(); return CallNextHookEx(_hookId, nCode, wParam, lParam); }

            // Layout switching hotkeys: Alt+0 .. Alt+9
            if (isKeyDown && _altDown && !_ctrlDown && !_winDown && vk is >= 0x30 and <= 0x39)
            {
                var digit = vk - 0x30;
                OnHotkeyDigit?.Invoke(digit);
                return new IntPtr(1);
            }

            if (isKeyUp)
                return CallNextHookEx(_hookId, nCode, wParam, lParam);

            var engine = ActiveEngine;
            if (engine is null || !isKeyDown || _ctrlDown || _altDown || _winDown)
                return CallNextHookEx(_hookId, nCode, wParam, lParam);

            // Reset buffer if user switched to a different window (Alt+Tab / taskbar / popup)
            var fg = GetForegroundWindow();
            if (fg != _lastForegroundWindow)
            {
                _lastForegroundWindow = fg;
                engine.Reset();
            }

            // Reset buffer on navigation keys
            if (vk is VK_TAB or VK_ESCAPE or VK_HOME or VK_END or VK_PRIOR or VK_NEXT
                or VK_LEFT or VK_RIGHT or VK_UP or VK_DOWN or VK_DELETE)
            {
                engine.Reset();
                return CallNextHookEx(_hookId, nCode, wParam, lParam);
            }

            // Check Space (0x20) & Enter (0x0D) against the Trie before resetting (fixes Phonetic / Tamil99 rules)
            if (vk is VK_SPACE or VK_RETURN)
            {
                var commitChar = vk == VK_SPACE ? ' ' : '\r';
                var commitRes = engine.TryHandleCommitKey(commitChar, "Base");
                if (commitRes is { } cr)
                {
                    SendBackspacesAndText(cr.DeleteCount, cr.InsertText);
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }
                return CallNextHookEx(_hookId, nCode, wParam, lParam);
            }

            var capsOn = (GetKeyState(VK_CAPITAL) & 0x0001) != 0;
            var isEnglish = engine.ParsedKeymap.Info.Language.Equals("English", StringComparison.OrdinalIgnoreCase);
            var useLegacyShift = LegacyShiftInImportedXml && !engine.ParsedKeymap.Info.IsBuiltIn;

            // Sync modifier states in case a key-up was missed across UAC / lock screen
            var leftShift = _leftShiftDown || (GetAsyncKeyState(VK_LSHIFT) & 0x8000) != 0;
            var rightShift = _rightShiftDown || (GetAsyncKeyState(VK_RSHIFT) & 0x8000) != 0;

            if (vk == VK_BACK)
            {
                var backAction = KeyRouter.ResolveAction(
                    leftShift, rightShift, capsOn,
                    ShiftFollowsCapsLock, CapsLockSwitchesToEnglish,
                    isEnglish, useLegacyShift, RightShiftTypesSanskrit);
                var backLayer = backAction == KeyActionKind.CapsEnglish ? "CapsEnglish"
                    : backAction == KeyActionKind.SmallEnglish ? "SmallEnglish"
                    : "Base";
                var backRes = engine.HandleBackspace(backLayer);
                if (backRes.DeleteCount == 1 && backRes.InsertText.Length == 0)
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);

                SendBackspacesAndText(backRes.DeleteCount, backRes.InsertText);
                return new IntPtr(1);
            }

            var mappedChar = VkToBaseChar(vk, leftShift || rightShift);
            if (mappedChar is null)
                return CallNextHookEx(_hookId, nCode, wParam, lParam);

            var isLetter = vk is >= 0x41 and <= 0x5A;
            var physicalShift = leftShift || rightShift;

            EngineResult res;
            if (!isLetter)
            {
                // Digits & punctuation ALWAYS follow physical Shift (never CapsLock):
                // e.g. Shift+, -> <, Shift+. -> >, Shift+/ -> ?, Shift+; -> :, Shift+' -> ",
                //      Shift+[ -> {, Shift+] -> }, Shift+\ -> |, Shift+` -> ~, Shift+1..0 -> !..)
                // On imported legacy XMLs (or Tamil 99 / ; ' [ ]), pass straight to Base Trie.
                var exactChar = VkToBaseChar(vk, physicalShift) ?? mappedChar.Value;
                res = engine.HandleKeyPress(exactChar, "Base");
            }
            else
            {
                var action = KeyRouter.ResolveAction(
                    leftShift, rightShift, capsOn,
                    ShiftFollowsCapsLock, CapsLockSwitchesToEnglish,
                    isEnglish, useLegacyShift, RightShiftTypesSanskrit);

                switch (action)
                {
                    case KeyActionKind.ThirdKey:
                        var baseForThird = VkToBaseChar(vk, shifted: false) ?? mappedChar.Value;
                        res = engine.HandleThirdKey(baseForThird);
                        break;
                    case KeyActionKind.RawShifted:
                        var rawShifted = VkToBaseChar(vk, shifted: true) ?? mappedChar.Value;
                        res = engine.HandleKeyPress(rawShifted, "Base");
                        break;
                    case KeyActionKind.CapsEnglish:
                        var upperCh = VkToBaseChar(vk, shifted: true) ?? char.ToUpperInvariant(mappedChar.Value);
                        res = engine.HandleKeyPress(upperCh, "CapsEnglish");
                        break;
                    case KeyActionKind.SmallEnglish:
                        var lowerCh = VkToBaseChar(vk, shifted: false) ?? char.ToLowerInvariant(mappedChar.Value);
                        res = engine.HandleKeyPress(lowerCh, "SmallEnglish");
                        break;
                    default:
                        var baseCh = VkToBaseChar(vk, shifted: false) ?? mappedChar.Value;
                        res = engine.HandleKeyPress(baseCh, "Base");
                        break;
                }
            }

            SendBackspacesAndText(res.DeleteCount, res.InsertText);
            return new IntPtr(1);
        }
        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private static char? VkToBaseChar(int vk, bool shifted)
    {
        if (vk is >= 0x41 and <= 0x5A)
        {
            var c = (char)(vk + 32); // 'a'..'z'
            return shifted ? char.ToUpperInvariant(c) : c;
        }
        if (vk is >= 0x30 and <= 0x39)
        {
            if (!shifted) return (char)vk;
            return vk switch
            {
                0x31 => '!',
                0x32 => '@',
                0x33 => '#',
                0x34 => '$',
                0x35 => '%',
                0x36 => '^',
                0x37 => '&',
                0x38 => '*',
                0x39 => '(',
                0x30 => ')',
                _ => null,
            };
        }
        return vk switch
        {
            0xC0 => shifted ? '~' : '`',
            0xBD => shifted ? '_' : '-',
            0xBB => shifted ? '+' : '=',
            0xDB => shifted ? '{' : '[',
            0xDD => shifted ? '}' : ']',
            0xDC => shifted ? '|' : '\\',
            0xBA => shifted ? ':' : ';',
            0xDE => shifted ? '"' : '\'',
            0xBC => shifted ? '<' : ',',
            0xBE => shifted ? '>' : '.',
            0xBF => shifted ? '?' : '/',
            _ => null,
        };
    }

    private void SendBackspacesAndText(int deleteCount, string text)
    {
        if (deleteCount <= 0 && text.Length == 0) return;

        var clearSuggest = deleteCount > 0 && ClearBrowserAutocomplete && IsBrowserForegroundWindow();
        var extra = clearSuggest ? 4 : 0; // VK_SPACE (down/up) + VK_BACK (down/up)
        var inputs = new List<INPUT>(extra + deleteCount * 2 + text.Length * 2);

        if (clearSuggest)
        {
            // Dismiss inline browser autocomplete selection (Chrome/Edge/Brave/Firefox)
            // without closing dialogs (Escape) or eating characters after the cursor (Delete):
            // Space replaces any highlighted suggestion suffix, then Backspace removes that Space.
            inputs.Add(CreateKeyInput(VK_SPACE, keyUp: false));
            inputs.Add(CreateKeyInput(VK_SPACE, keyUp: true));
            inputs.Add(CreateKeyInput(VK_BACK, keyUp: false));
            inputs.Add(CreateKeyInput(VK_BACK, keyUp: true));
        }

        for (int i = 0; i < deleteCount; i++)
        {
            inputs.Add(CreateKeyInput(VK_BACK, keyUp: false));
            inputs.Add(CreateKeyInput(VK_BACK, keyUp: true));
        }

        foreach (var ch in text)
        {
            inputs.Add(CreateUnicodeInput(ch, keyUp: false));
            inputs.Add(CreateUnicodeInput(ch, keyUp: true));
        }

        var arr = inputs.ToArray();
        SendInput((uint)arr.Length, arr, Marshal.SizeOf<INPUT>());
    }

    private static bool IsBrowserForegroundWindow()
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        var sb = new System.Text.StringBuilder(128);
        if (GetClassName(fg, sb, sb.Capacity) <= 0) return false;
        var cls = sb.ToString();
        return cls.StartsWith("Chrome_WidgetWin_", StringComparison.Ordinal)
            || cls.Equals("MozillaWindowClass", StringComparison.Ordinal)
            || cls.Equals("ApplicationFrameWindow", StringComparison.Ordinal);
    }

    private static INPUT CreateKeyInput(ushort vk, bool keyUp) => new()
    {
        type = INPUT_KEYBOARD,
        U = new InputUnion
        {
            ki = new KEYBDINPUT
            {
                wVk = vk,
                wScan = 0,
                dwFlags = keyUp ? KEYEVENTF_KEYUP : 0u,
                time = 0,
                dwExtraInfo = MagicExtraInfo,
            },
        },
    };

    private static INPUT CreateUnicodeInput(char ch, bool keyUp) => new()
    {
        type = INPUT_KEYBOARD,
        U = new InputUnion
        {
            ki = new KEYBDINPUT
            {
                wVk = 0,
                wScan = ch,
                dwFlags = KEYEVENTF_UNICODE | (keyUp ? KEYEVENTF_KEYUP : 0u),
                time = 0,
                dwExtraInfo = MagicExtraInfo,
            },
        },
    };

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_UNICODE = 0x0004;

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int nVirtKey);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int nVirtKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
}
