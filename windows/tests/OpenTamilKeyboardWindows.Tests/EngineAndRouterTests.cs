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
        Assert.Equal(KeyActionKind.Base, KeyRouter.ResolveAction(false, false, false, true, false, false));
        Assert.Equal(KeyActionKind.Base, KeyRouter.ResolveAction(false, false, true, true, false, false));

        // Left Shift follows CapsLock: OFF -> small English, ON -> CAPS English
        Assert.Equal(KeyActionKind.SmallEnglish, KeyRouter.ResolveAction(true, false, false, true, false, false));
        Assert.Equal(KeyActionKind.CapsEnglish, KeyRouter.ResolveAction(true, false, true, true, false, false));

        // When shiftFollowsCapsLock is OFF, Left Shift is always CAPS English
        Assert.Equal(KeyActionKind.CapsEnglish, KeyRouter.ResolveAction(true, false, false, false, false, false));

        // Right Shift always accesses ThirdKey (Sanskrit / Grantha)
        Assert.Equal(KeyActionKind.ThirdKey, KeyRouter.ResolveAction(false, true, false, true, false, false));
        Assert.Equal(KeyActionKind.ThirdKey, KeyRouter.ResolveAction(false, true, true, true, false, false));

        // Optional mode: CapsLock ON alone = English CAPS
        Assert.Equal(KeyActionKind.CapsEnglish, KeyRouter.ResolveAction(false, false, true, true, true, false));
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
        Assert.Equal("ஐஃ", engine.HandleKeyPress('g').InsertText);

        // Standalone aytham on mg
        engine.Reset();
        Assert.Equal("ஔ", engine.HandleKeyPress('m').InsertText);
        Assert.Equal("ஃ", engine.HandleKeyPress('g').InsertText);

        // Right Shift Sanskrit chaining: RShift+y -> ஜ, then g -> ஜ், then h -> ஜா
        engine.Reset();
        Assert.Equal("ஜ", engine.HandleThirdKey('y').InsertText);
        Assert.Equal("ஜ்", engine.HandleKeyPress('g').InsertText);

        engine.Reset();
        Assert.Equal("ஜ", engine.HandleThirdKey('y').InsertText);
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
        // Legacy mode routes both Left and Right Shift directly to RawShifted
        Assert.Equal(KeyActionKind.RawShifted, KeyRouter.ResolveAction(true, false, false, true, false, false, legacyShiftPassthrough: true));
        Assert.Equal(KeyActionKind.RawShifted, KeyRouter.ResolveAction(false, true, true, true, false, false, legacyShiftPassthrough: true));
        Assert.Equal(KeyActionKind.Base, KeyRouter.ResolveAction(false, false, false, true, false, false, legacyShiftPassthrough: true));

        // Simulate Phonetic/OldTypewriter/Tamil99 multi-key Shift + Space/Enter commit rules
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

        // Q -> ஸ, then a -> ஸா
        Assert.Equal("ஸ", engine.HandleKeyPress('Q').InsertText);
        var qa = engine.HandleKeyPress('a');
        Assert.Equal(1, qa.DeleteCount);
        Assert.Equal("ஸா", qa.InsertText);

        // ; -> ';', then H -> கு
        engine.Reset();
        Assert.Equal(";", engine.HandleKeyPress(';').InsertText);
        var semiH = engine.HandleKeyPress('H');
        Assert.Equal(1, semiH.DeleteCount);
        Assert.Equal("கு", semiH.InsertText);

        // Space commit rule: k + ' ' -> க்்
        engine.Reset();
        Assert.Equal("க்", engine.HandleKeyPress('k').InsertText);
        var sp = engine.TryHandleCommitKey(' ');
        Assert.NotNull(sp);
        Assert.Equal(2, sp!.Value.DeleteCount);
        Assert.Equal("க்்", sp.Value.InsertText);

        // Enter commit rule: k + '\r' -> க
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

        // Undo ON (default): s -> க, sg -> க், Backspace -> deletes க் (2) and restores க
        engine.BackspaceAsUndo = true;
        Assert.Equal("க", engine.HandleKeyPress('s').InsertText);
        Assert.Equal("க்", engine.HandleKeyPress('g').InsertText);
        var undoRes = engine.HandleBackspace();
        Assert.Equal(2, undoRes.DeleteCount);
        Assert.Equal("க", undoRes.InsertText);

        // Undo OFF: raw single delete & reset buffer
        engine.Reset();
        engine.BackspaceAsUndo = false;
        Assert.Equal("க", engine.HandleKeyPress('s').InsertText);
        Assert.Equal("க்", engine.HandleKeyPress('g').InsertText);
        var rawRes = engine.HandleBackspace();
        Assert.Equal(1, rawRes.DeleteCount);
        Assert.Equal("", rawRes.InsertText);
        Assert.Equal("", rawRes.CurrentBuffer);
    }
}
