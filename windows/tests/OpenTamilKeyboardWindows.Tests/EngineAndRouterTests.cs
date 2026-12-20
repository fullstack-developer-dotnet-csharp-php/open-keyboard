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
}
