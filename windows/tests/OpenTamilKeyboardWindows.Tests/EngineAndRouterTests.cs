using OpenTamilKeyboardWindows;
using Xunit;

namespace OpenTamilKeyboardWindows.Tests;

public class EngineAndRouterTests
{
    private static string KeymapPath(string filename) =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "keymaps", filename));

    private static OpenKeyboardEngine LoadEngine(string filename)
    {
        var xml = File.ReadAllText(KeymapPath(filename));
        var parsed = OpenXmlParser.Parse(xml, filename, isBuiltIn: true);
        return new OpenKeyboardEngine(parsed);
    }

    [Theory]
    [InlineData("English.xml")]
    [InlineData("Simple.xml")]
    [InlineData("SimpleDT.xml")]
    [InlineData("Tamil 26.xml")]
    [InlineData("Tamil 26DT.xml")]
    [InlineData("Tamil 99.xml")]
    public void AllSixBundledKeymapsParseCleanly(string filename)
    {
        var bytes = File.ReadAllBytes(KeymapPath(filename));
        var parsed = OpenXmlParser.ValidateAndParse(bytes, filename, isBuiltIn: true);
        Assert.True(parsed.Info.RuleCount > 10, $"{filename} should have rules.");
    }

    [Fact]
    public void KeyRouterSeparatesCapsLockLeftShiftAndRightShift()
    {
        // Normal Tamil typing
        Assert.Equal(KeyActionKind.Base, KeyRouter.ResolveAction(false, false, false, false, false, false));
        Assert.Equal(KeyActionKind.Base, KeyRouter.ResolveAction(false, false, true, false, false, false));

        // Default across all 4 layouts: Left Shift = English CAPS (A-Z), Right Shift = English small (a-z)
        Assert.Equal(KeyActionKind.CapsEnglish, KeyRouter.ResolveAction(true, false, false, false, false, false));
        Assert.Equal(KeyActionKind.CapsEnglish, KeyRouter.ResolveAction(true, false, true, false, false, false));
        Assert.Equal(KeyActionKind.SmallEnglish, KeyRouter.ResolveAction(false, true, false, false, false, false));
        Assert.Equal(KeyActionKind.SmallEnglish, KeyRouter.ResolveAction(false, true, true, false, false, false));

        // Optional mode: shiftFollowsCapsLock ON -> Left Shift follows CapsLock
        Assert.Equal(KeyActionKind.SmallEnglish, KeyRouter.ResolveAction(true, false, false, true, false, false));
        Assert.Equal(KeyActionKind.CapsEnglish, KeyRouter.ResolveAction(true, false, true, true, false, false));

        // Optional mode: rightShiftTypesSanskrit ON -> Right Shift accesses ThirdKey
        Assert.Equal(KeyActionKind.ThirdKey, KeyRouter.ResolveAction(false, true, false, false, false, false, rightShiftTypesSanskrit: true));
        Assert.Equal(KeyActionKind.ThirdKey, KeyRouter.ResolveAction(false, true, true, false, false, false, rightShiftTypesSanskrit: true));

        // Optional mode: CapsLock ON alone = English CAPS
        Assert.Equal(KeyActionKind.CapsEnglish, KeyRouter.ResolveAction(false, false, true, false, true, false));
    }

    [Theory]
    [InlineData("Tamil 26.xml")]
    [InlineData("Tamil 26DT.xml")]
    [InlineData("Simple.xml")]
    [InlineData("SimpleDT.xml")]
    public void AllFourLayoutsLeftShiftCapsRightShiftSmallNoSanskrit(string filename)
    {
        var engine = LoadEngine(filename);
        var defaults = new AppSettings();
        var leftAction = KeyRouter.ResolveAction(true, false, false, defaults.ShiftFollowsCapsLock, defaults.CapsLockSwitchesToEnglish, false, false, defaults.RightShiftTypesSanskrit);
        var rightAction = KeyRouter.ResolveAction(false, true, false, defaults.ShiftFollowsCapsLock, defaults.CapsLockSwitchesToEnglish, false, false, defaults.RightShiftTypesSanskrit);

        Assert.Equal(KeyActionKind.CapsEnglish, leftAction);
        Assert.Equal(KeyActionKind.SmallEnglish, rightAction);

        foreach (var ch in "qwertyui")
        {
            engine.Reset();
            Assert.Equal(char.ToUpperInvariant(ch).ToString(), engine.HandleKeyPress(ch, "CapsEnglish").InsertText);
            engine.Reset();
            Assert.Equal(ch.ToString(), engine.HandleKeyPress(ch, "SmallEnglish").InsertText);
        }
    }

    [Fact]
    public void Tamil26DtUyirDotAndDoubleTapAndRightShiftSanskrit()
    {
        var engine = LoadEngine("Tamil 26DT.xml");

        foreach (var (k, shortCh, longCh) in new[]
        {
            ('h', "அ", "ஆ"), ('j', "இ", "ஈ"), ('k', "உ", "ஊ"),
            ('l', "எ", "ஏ"), ('n', "ஒ", "ஓ")
        })
        {
            engine.Reset();
            Assert.Equal(shortCh, engine.HandleKeyPress(k).InsertText);
            Assert.Equal(shortCh + "ஃ", engine.HandleKeyPress('g').InsertText);

            engine.Reset();
            Assert.Equal(shortCh, engine.HandleKeyPress(k).InsertText);
            Assert.Equal(longCh, engine.HandleKeyPress(k).InsertText);
        }

        engine.Reset();
        Assert.Equal("ஐ", engine.HandleKeyPress('y').InsertText);
        Assert.Equal("ஜ", engine.HandleKeyPress('g').InsertText);
        Assert.Equal("ஜ்", engine.HandleKeyPress('g').InsertText);
        engine.Reset();
        Assert.Equal("ஐ", engine.HandleKeyPress('y').InsertText);
        Assert.Equal("ஜ", engine.HandleKeyPress('g').InsertText);
        Assert.Equal("ஜா", engine.HandleKeyPress('h').InsertText);

        // Standalone aytham on mg + aytham after consonant (e.g. amg -> தஃ, rmg -> பஃ)
        engine.Reset();
        Assert.Equal("ஔ", engine.HandleKeyPress('m').InsertText);
        Assert.Equal("ஃ", engine.HandleKeyPress('g').InsertText);
        engine.Reset();
        Assert.Equal("த", engine.HandleKeyPress('a').InsertText);
        Assert.Equal("தௌ", engine.HandleKeyPress('m').InsertText);
        Assert.Equal("தஃ", engine.HandleKeyPress('g').InsertText);
        engine.Reset();
        Assert.Equal("ப", engine.HandleKeyPress('r').InsertText);
        Assert.Equal("பௌ", engine.HandleKeyPress('m').InsertText);
        Assert.Equal("பஃ", engine.HandleKeyPress('g').InsertText);

        // Right Shift Sanskrit chaining: RShift+y -> ஜ, then g -> ஜ், then h -> ஜா
        engine.Reset();
        Assert.Equal("ஜ", engine.HandleThirdKey('y').InsertText);
        Assert.Equal("ஜ்", engine.HandleKeyPress('g').InsertText);

        engine.Reset();
        Assert.Equal("ஜ", engine.HandleThirdKey('y').InsertText);
        Assert.Equal("ஜா", engine.HandleKeyPress('h').InsertText);

        // Double-dot Sanskrit/Grantha (qgg..igg; yg -> ஜ, ygg -> ஜ் in Tamil 26DT)
        foreach (var (prefix, expected) in new[]
        {
            ("qgg", "ஸ்ரீ"), ("wgg", "க்ஷ"), ("egg", "ஹ"), ("rgg", "ஷ"),
            ("tgg", "ஸ"), ("yg", "ஜ"), ("ygg", "ஜ்"), ("ugg", "ஶ"), ("igg", "ௐ")
        })
        {
            engine.Reset();
            var lastText = "";
            foreach (var ch in prefix) lastText = engine.HandleKeyPress(ch).InsertText;
            Assert.Equal(expected, lastText);
        }
        engine.Reset();
        foreach (var ch in "wgg") engine.HandleKeyPress(ch);
        Assert.Equal("க்ஷ்", engine.HandleKeyPress('g').InsertText);
        engine.Reset();
        foreach (var ch in "yg") engine.HandleKeyPress(ch);
        Assert.Equal("ஜா", engine.HandleKeyPress('h').InsertText);

        // No auto-doubling in DT mode
        engine.Reset();
        Assert.Equal("க", engine.HandleKeyPress('s').InsertText);
        var s2 = engine.HandleKeyPress('s');
        Assert.Equal(0, s2.DeleteCount);
        Assert.Equal("க", s2.InsertText);
    }

    [Fact]
    public void SimpleDtUyirDotAndRightShiftSanskrit()
    {
        var engine = LoadEngine("SimpleDT.xml");

        foreach (var (k, shortCh, longCh) in new[]
        {
            ('z', "அ", "ஆ"), ('x', "இ", "ஈ"), ('c', "உ", "ஊ"),
            ('v', "எ", "ஏ"), ('n', "ஒ", "ஓ")
        })
        {
            engine.Reset();
            Assert.Equal(shortCh, engine.HandleKeyPress(k).InsertText);
            Assert.Equal(shortCh + "ஃ", engine.HandleKeyPress('l').InsertText);

            engine.Reset();
            Assert.Equal(shortCh, engine.HandleKeyPress(k).InsertText);
            Assert.Equal(longCh, engine.HandleKeyPress(k).InsertText);
        }

        engine.Reset();
        Assert.Equal("ஐ", engine.HandleKeyPress('b').InsertText);
        Assert.Equal("ஐஃ", engine.HandleKeyPress('l').InsertText);

        // Right Shift Sanskrit chaining: RShift+y -> ஜ, then l -> ஜ்
        engine.Reset();
        Assert.Equal("ஜ", engine.HandleThirdKey('y').InsertText);
        Assert.Equal("ஜ்", engine.HandleKeyPress('l').InsertText);

        // Right Shift Q -> ஸ்ரீ, I -> ௐ, M -> ஃ
        engine.Reset();
        Assert.Equal("ஸ்ரீ", engine.HandleThirdKey('q').InsertText);
        engine.Reset();
        Assert.Equal("ௐ", engine.HandleThirdKey('i').InsertText);
        engine.Reset();
        Assert.Equal("ஃ", engine.HandleThirdKey('m').InsertText);
        // Consonant + ml -> consonant + ஃ
        engine.Reset();
        Assert.Equal("த", engine.HandleKeyPress('u').InsertText);
        Assert.Equal("தௌ", engine.HandleKeyPress('m').InsertText);
        Assert.Equal("தஃ", engine.HandleKeyPress('l').InsertText);
        engine.Reset();
        Assert.Equal("க", engine.HandleKeyPress('q').InsertText);
        Assert.Equal("கௌ", engine.HandleKeyPress('m').InsertText);
        Assert.Equal("கஃ", engine.HandleKeyPress('l').InsertText);

        // Double-dot Sanskrit/Grantha (qll..ill) works alongside Right Shift & long-press
        foreach (var (prefix, expected) in new[]
        {
            ("qll", "ஸ்ரீ"), ("wll", "க்ஷ"), ("ell", "ஹ"), ("rll", "ஷ"),
            ("tll", "ஸ"), ("yll", "ஜ"), ("ull", "ஶ"), ("ill", "ௐ")
        })
        {
            engine.Reset();
            var lastText = "";
            foreach (var ch in prefix) lastText = engine.HandleKeyPress(ch).InsertText;
            Assert.Equal(expected, lastText);
        }
        engine.Reset();
        foreach (var ch in "wll") engine.HandleKeyPress(ch);
        Assert.Equal("க்ஷ்", engine.HandleKeyPress('l').InsertText);
        engine.Reset();
        foreach (var ch in "yll") engine.HandleKeyPress(ch);
        Assert.Equal("ஜா", engine.HandleKeyPress('z').InsertText);
    }

    [Fact]
    public void ValidatorRejectsInvalidXmlAndDoctype()
    {
        Assert.Throws<ArgumentException>(() => OpenXmlParser.ValidateAndParse([], "empty.xml"));
        Assert.Throws<ArgumentException>(() => OpenXmlParser.ValidateAndParse("<!DOCTYPE x><Table/>"u8.ToArray(), "xxe.xml"));
        Assert.Throws<ArgumentException>(() => OpenXmlParser.ValidateAndParse("<Root/>"u8.ToArray(), "bad.xml"));
    }

    [Fact]
    public void LegacyShiftPassthroughAndCommitKeysWork()
    {
        Assert.Equal(KeyActionKind.RawShifted, KeyRouter.ResolveAction(true, false, false, true, false, false, legacyShiftPassthrough: true));
        Assert.Equal(KeyActionKind.RawShifted, KeyRouter.ResolveAction(false, true, true, true, false, false, legacyShiftPassthrough: true));
        Assert.Equal(KeyActionKind.Base, KeyRouter.ResolveAction(false, false, false, true, false, false, legacyShiftPassthrough: true));

        const string legacyXml = """
            <?xml version="1.0" ?>
            <Table>
              <Header>
                <Language>Tamil</Language>
                <Encoding>Unicode</Encoding>
                <Keyboard>LegacyTest</Keyboard>
              </Header>
              <Data>
                <Map><Character>0BB8</Character><Keys>51</Keys></Map>
                <Map><Character>0BB80BBE</Character><Keys>5161</Keys></Map>
                <Map><Character>0B950BCD</Character><Keys>6B</Keys></Map>
                <Map><Character>0B950BCD0BCD</Character><Keys>6B20</Keys></Map>
                <Map><Character>0B95</Character><Keys>6B0D</Keys></Map>
                <Map><Character>003B</Character><Keys>3B</Keys></Map>
                <Map><Character>0B950BC1</Character><Keys>3B48</Keys></Map>
              </Data>
            </Table>
            """;

        var engine = new OpenKeyboardEngine(OpenXmlParser.Parse(legacyXml, "legacy.xml", isBuiltIn: false));

        Assert.Equal("ஸ", engine.HandleKeyPress('Q').InsertText);
        var qa = engine.HandleKeyPress('a');
        Assert.Equal(1, qa.DeleteCount);
        Assert.Equal("ஸா", qa.InsertText);

        engine.Reset();
        Assert.Equal(";", engine.HandleKeyPress(';').InsertText);
        var semiH = engine.HandleKeyPress('H');
        Assert.Equal(1, semiH.DeleteCount);
        Assert.Equal("கு", semiH.InsertText);

        engine.Reset();
        Assert.Equal("க்", engine.HandleKeyPress('k').InsertText);
        var sp = engine.TryHandleCommitKey(' ');
        Assert.NotNull(sp);
        Assert.Equal(2, sp!.Value.DeleteCount);
        Assert.Equal("க்்", sp.Value.InsertText);

        engine.Reset();
        Assert.Equal("க்", engine.HandleKeyPress('k').InsertText);
        var ent = engine.TryHandleCommitKey('\r');
        Assert.NotNull(ent);
        Assert.Equal(2, ent!.Value.DeleteCount);
        Assert.Equal("க", ent.Value.InsertText);
    }

    [Fact]
    public void BackspaceAsUndoToggleChangesBehavior()
    {
        var engine = LoadEngine("Tamil 26DT.xml");

        engine.BackspaceAsUndo = true;
        Assert.Equal("க", engine.HandleKeyPress('s').InsertText);
        Assert.Equal("க்", engine.HandleKeyPress('g').InsertText);
        var undoRes = engine.HandleBackspace();
        Assert.Equal(2, undoRes.DeleteCount);
        Assert.Equal("க", undoRes.InsertText);

        engine.Reset();
        engine.BackspaceAsUndo = false;
        Assert.Equal("க", engine.HandleKeyPress('s').InsertText);
        Assert.Equal("க்", engine.HandleKeyPress('g').InsertText);
        var rawRes = engine.HandleBackspace();
        Assert.Equal(1, rawRes.DeleteCount);
        Assert.Equal("", rawRes.InsertText);
        Assert.Equal("", rawRes.CurrentBuffer);
    }

    [Theory]
    [InlineData("English.xml")]
    [InlineData("Simple.xml")]
    [InlineData("SimpleDT.xml")]
    [InlineData("Tamil 26.xml")]
    [InlineData("Tamil 26DT.xml")]
    public void AllPunctuationAndSymbolsWorkVerbatim(string filename)
    {
        var engine = LoadEngine(filename);
        const string symbols = ",<.>/?;:'\"[{]}\\|`~!@#$%^&*()-_=+0123456789";
        foreach (var ch in symbols)
        {
            engine.Reset();
            var res = engine.HandleKeyPress(ch, "Base");
            Assert.Equal(ch.ToString(), res.InsertText);
        }
    }

    [Fact]
    public void DefaultSettingsStartKeymapOff()
    {
        var defaults = new AppSettings();
        Assert.Null(defaults.ActiveLayout);
        Assert.True(defaults.StartKeymapOff);
        Assert.False(defaults.ShiftFollowsCapsLock);
        Assert.False(defaults.RightShiftTypesSanskrit);
        Assert.Equal(2, defaults.ShiftModeVersion);
        Assert.True(defaults.BackspaceAsUndo);
    }

    [Theory]
    [InlineData("Tamil_TACE_Simple.xml", "Simple", 913)]
    [InlineData("Tamil_TACE_SimpleDT.xml", "SimpleDT", 548)]
    [InlineData("Tamil_TACE_Tamil26.xml", "Tamil26", 571)]
    [InlineData("Tamil_TACE_Tamil26DT.xml", "Tamil26DT", 547)]
    public void AllFourTaceLayoutsParseAndOutputTace16(string filename, string expectedKb, int expectedRules)
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "keymaps", "tace", filename));
        var bytes = File.ReadAllBytes(path);
        var parsed = OpenXmlParser.ValidateAndParse(bytes, filename, isBuiltIn: true);
        Assert.Equal("TACE", parsed.Info.Encoding);
        Assert.Equal(expectedKb, parsed.Info.Keyboard);
        Assert.Equal(expectedRules, parsed.Info.RuleCount);

        var engine = new OpenKeyboardEngine(parsed);
        if (expectedKb == "Tamil26DT")
        {
            Assert.Equal("\uE211", engine.HandleKeyPress('s').InsertText);      // க
            Assert.Equal("\uE210", engine.HandleKeyPress('g').InsertText);      // க்
            engine.Reset();
            Assert.Equal("\uE201", engine.HandleKeyPress('h').InsertText);      // அ
            Assert.Equal("\uE201\uE20D", engine.HandleKeyPress('g').InsertText); // அஃ
            engine.Reset();
            string sri = "";
            foreach (var ch in "qgg") sri = engine.HandleKeyPress(ch).InsertText;
            Assert.Equal("\uE38D", sri);                                        // ஸ்ரீ
            engine.Reset();
            string om = "";
            foreach (var ch in "igg") om = engine.HandleKeyPress(ch).InsertText;
            Assert.Equal("\uE10D", om);                                         // ௐ
        }
        else if (expectedKb == "SimpleDT")
        {
            Assert.Equal("\uE211", engine.HandleKeyPress('q').InsertText);      // க
            Assert.Equal("\uE210", engine.HandleKeyPress('l').InsertText);      // க்
            engine.Reset();
            string ksha = "";
            foreach (var ch in "wll") ksha = engine.HandleKeyPress(ch).InsertText;
            Assert.Equal("\uE381", ksha);                                       // க்ஷ
        }
        else if (expectedKb == "Simple")
        {
            Assert.Equal("\uE210", engine.HandleKeyPress('q').InsertText);      // க்
            Assert.Equal("\uE211", engine.HandleKeyPress('z').InsertText);      // க
            engine.Reset();
            Assert.Equal("\uE210", engine.HandleKeyPress('q').InsertText);
            Assert.Equal("\uE38D", engine.HandleKeyPress('l').InsertText);      // ஸ்ரீ
        }
    }
}
