package org.openkeyboard

import android.text.InputType
import org.junit.Assert.assertEquals
import org.junit.Test
import org.openkeyboard.engine.OpenKeyboardEngine
import org.openkeyboard.engine.OpenXmlParser
import org.openkeyboard.service.OpenKeyboardService

class OpenKeyboardEngineTest {

    private fun openKeymapStream(filename: String): java.io.InputStream {
        val candidates = listOf(
            java.io.File("../../keymaps/$filename"),
            java.io.File("../keymaps/$filename"),
            java.io.File("keymaps/$filename"),
            java.io.File("src/main/assets/keymaps/$filename"),
            java.io.File("app/src/main/assets/keymaps/$filename"),
            java.io.File("D:/Users/Siva/Desktop/open-keyboard/keymaps/$filename")
        )
        val file = candidates.firstOrNull { it.exists() }
            ?: throw java.io.FileNotFoundException("Missing keymap $filename in ${java.io.File(".").absolutePath}")
        return file.inputStream()
    }

    private val sampleXml = """
        <?xml version="1.0" ?>
        <Table>
            <Header>
                <Language>Tamil</Language>
                <Encoding>Unicode</Encoding>
                <Keyboard>Tamil26</Keyboard>
                <Author>SIVA</Author>
                <Description>SIVA 26-Key layout test</Description>
            </Header>
            <Data>
                <Map><Display>0BA4</Display><Character>0BA4</Character><Keys>61</Keys></Map>
                <Map><Display>0BA40BCD0BA4</Display><Character>0BA40BCD0BA4</Character><Keys>6161</Keys></Map>
                <Map><Display>0BA40BCD</Display><Character>0BA40BCD</Character><Keys>6167</Keys></Map>
                <Map><Display>0BA40BBE</Display><Character>0BA40BBE</Character><Keys>6168</Keys></Map>
                <Map><Display>0B85</Display><Character>0B85</Character><Keys>68</Keys></Map>
                <Map><Display>0B86</Display><Character>0B86</Character><Keys>6868</Keys></Map>
            </Data>
        </Table>
    """.trimIndent()

    @Test
    fun testXmlParsing() {
        val parsed = OpenXmlParser.parse(sampleXml, "Tamil 26.xml")
        assertEquals("Tamil", parsed.info.language)
        assertEquals("Unicode", parsed.info.encoding)
        assertEquals("Tamil26", parsed.info.keyboard)
        assertEquals("SIVA", parsed.info.author)
        assertEquals(6, parsed.info.ruleCount)
    }

    @Test
    fun testTamil26Composition() {
        val parsed = OpenXmlParser.parse(sampleXml, "Tamil 26.xml")
        val engine = OpenKeyboardEngine(parsed)

        // Type 'a' (61) -> "த"
        val res1 = engine.handleKeyPress('a')
        assertEquals("த", res1.insertText)

        // Type 'a' again -> "aa" (6161) -> "த்த"
        val res2 = engine.handleKeyPress('a')
        assertEquals(1, res2.deleteCount)
        assertEquals("த்த", res2.insertText)
    }

    @Test
    fun testTamil26PulliAndVowel() {
        val parsed = OpenXmlParser.parse(sampleXml, "Tamil 26.xml")
        val engine = OpenKeyboardEngine(parsed)

        // Type 'a' (61) -> "த"
        engine.handleKeyPress('a')

        // Type 'g' (67) -> "ag" (6167) -> "த்"
        val res = engine.handleKeyPress('g')
        assertEquals(1, res.deleteCount)
        assertEquals("த்", res.insertText)
    }

    @Test
    fun testTamil26SanskritThirdKeys() {
        val stream = openKeymapStream("Tamil 26.xml")
        val parsed = OpenXmlParser.parse(stream, "Tamil 26.xml")
        val engine = OpenKeyboardEngine(parsed)

        assertEquals("ஸ்ரீ", engine.getLongPressChar('q'))
        assertEquals("க்ஷ்", engine.getLongPressChar('w'))
        assertEquals("ஹ்", engine.getLongPressChar('e'))
        assertEquals("ஷ்", engine.getLongPressChar('r'))
        assertEquals("ஸ்", engine.getLongPressChar('t'))
        assertEquals("ஜ்", engine.getLongPressChar('y'))
        assertEquals("ஶ்", engine.getLongPressChar('u'))
        assertEquals("ௐ", engine.getLongPressChar('i'))
        assertEquals("ஃ", engine.getLongPressChar('m'))
        assertEquals(",", engine.getLongPressChar('.'))
        assertEquals(",", engine.getLongPressBadge('.'))

        // Verify Sanskrit composition after long press:
        // Sequence for "ஜ்" is "yg"
        val seq = engine.findKeySequenceForOutput("ஜ்")
        assertEquals("yg", seq)

        engine.setBufferAndOutput(seq!!, "ஜ்")
        // Type 'h' -> candidate "ygh" -> maps to "ஜ" (replaces 2-char "ஜ்" with 1-char "ஜ")
        val res = engine.handleKeyPress('h')
        assertEquals(2, res.deleteCount)
        assertEquals("ஜ", res.insertText)

        // Type 'h' again -> candidate "yghh" -> maps to "ஜா"
        val res2 = engine.handleKeyPress('h')
        assertEquals(1, res2.deleteCount)
        assertEquals("ஜா", res2.insertText)

        // Key 'g' badge in Tamil 26 is ★
        assertEquals("★", engine.getBadgeForChar('g'))
        engine.reset()
        val resG = engine.handleKeyPress('g')
        assertEquals("★", resG.insertText)
    }

    @Test
    fun testEnglishLongPressPeriodToComma() {
        val stream = openKeymapStream("English.xml")
        val parsed = OpenXmlParser.parse(stream, "English.xml")
        val engine = OpenKeyboardEngine(parsed)

        assertEquals(",", engine.getLongPressChar('.'))
        assertEquals(",", engine.getLongPressBadge('.'))
    }

    @Test
    fun testTamil26DTLogic() {
        val stream = openKeymapStream("Tamil 26DT.xml")
        val parsed = OpenXmlParser.parse(stream, "Tamil 26DT.xml")
        val engine = OpenKeyboardEngine(parsed)

        assertEquals("Tamil 26DT", parsed.info.keyboard)

        // 1. 'a' gives 'த' (no pulli)
        val resA = engine.handleKeyPress('a')
        assertEquals(0, resA.deleteCount)
        assertEquals("த", resA.insertText)

        // 2. 'g' after 'a' gives 'த்' (G makes dot!)
        val resAg = engine.handleKeyPress('g')
        assertEquals(1, resAg.deleteCount)
        assertEquals("த்", resAg.insertText)

        // Reset and test 's' -> 'க', 'sg' -> 'க்'
        engine.reset()
        val resS = engine.handleKeyPress('s')
        assertEquals(0, resS.deleteCount)
        assertEquals("க", resS.insertText)

        val resSg = engine.handleKeyPress('g')
        assertEquals(1, resSg.deleteCount)
        assertEquals("க்", resSg.insertText)

        // Reset and test 's' + 'h' -> 'கா'
        engine.reset()
        engine.handleKeyPress('s')
        val resSh = engine.handleKeyPress('h')
        assertEquals(1, resSh.deleteCount)
        assertEquals("கா", resSh.insertText)

        // User requirement: Stop 's' + 's' from auto-doubling with pulli. 'ss' types 'கக'
        engine.reset()
        val s1 = engine.handleKeyPress('s')
        assertEquals("க", s1.insertText)
        val s2 = engine.handleKeyPress('s')
        assertEquals(0, s2.deleteCount)
        assertEquals("க", s2.insertText)

        // User requirement: 'a' + 'a' types 'தத' (stop aa -> த்த)
        engine.reset()
        val a1 = engine.handleKeyPress('a')
        assertEquals("த", a1.insertText)
        val a2 = engine.handleKeyPress('a')
        assertEquals(0, a2.deleteCount)
        assertEquals("த", a2.insertText)

        // User requirement: 'b' + 'b' types 'லல' (so words like ஜயலலத can be typed without turning into ல்ல)
        engine.reset()
        val b1 = engine.handleKeyPress('b')
        assertEquals("ல", b1.insertText)
        val b2 = engine.handleKeyPress('b')
        assertEquals(0, b2.deleteCount)
        assertEquals("ல", b2.insertText)

        // User requirement: tg MUST NOT make Sanskrit! 'tg' gives 'ன்'
        engine.reset()
        val t1 = engine.handleKeyPress('t')
        assertEquals("ன", t1.insertText)
        val t2 = engine.handleKeyPress('g')
        assertEquals(1, t2.deleteCount)
        assertEquals("ன்", t2.insertText) // strictly 'ன்', NOT Sanskrit 'ஸ்'

        // rg gives 'ப்' (NOT Sanskrit 'ஷ்')
        engine.reset()
        engine.handleKeyPress('r')
        val rg = engine.handleKeyPress('g')
        assertEquals("ப்", rg.insertText)

        // eg gives 'ச்' (NOT Sanskrit 'ஹ்')
        engine.reset()
        engine.handleKeyPress('e')
        val eg = engine.handleKeyPress('g')
        assertEquals("ச்", eg.insertText)

        // wg gives 'ய்' (NOT Sanskrit 'க்ஷ்')
        engine.reset()
        engine.handleKeyPress('w')
        val wg = engine.handleKeyPress('g')
        assertEquals("ய்", wg.insertText)

        // qg gives 'ங்' (NOT Sanskrit 'ஸ்ரீ')
        engine.reset()
        engine.handleKeyPress('q')
        val qg = engine.handleKeyPress('g')
        assertEquals("ங்", qg.insertText)

        // Sanskrit composition (DT mode = NO dot by default; G adds dot, h adds ா):
        // Long-press 'y' gives 'ஜ', followed by 'g' gives 'ஜ்'
        val seqY = engine.findKeySequenceForOutput("ஜ")
        assertEquals("\u00B7y", seqY)
        engine.setBufferAndOutput(seqY!!, "ஜ")
        val jiDotRes = engine.handleKeyPress('g')
        assertEquals(1, jiDotRes.deleteCount)
        assertEquals("ஜ்", jiDotRes.insertText)

        // Long-press 't' gives 'ஸ', followed by 'h' gives 'ஸா'
        val seqT = engine.findKeySequenceForOutput("ஸ")
        assertEquals("\u00B7t", seqT)
        engine.setBufferAndOutput(seqT!!, "ஸ")
        val saaRes = engine.handleKeyPress('h')
        assertEquals(1, saaRes.deleteCount)
        assertEquals("ஸா", saaRes.insertText)

        // User requirement: Test typing "ஜயலலத" (Jayalalitha) seamlessly (no h needed!)
        val wordBuilder = StringBuilder()
        val longY = engine.getLongPressChar('y')!!
        assertEquals("ஜ", longY)
        val seqLongY = engine.findKeySequenceForOutput(longY)!!
        engine.setBufferAndOutput(seqLongY, longY)
        wordBuilder.append(longY)
        val stepW = engine.handleKeyPress('w')
        if (stepW.deleteCount > 0) wordBuilder.delete(wordBuilder.length - stepW.deleteCount, wordBuilder.length)
        wordBuilder.append(stepW.insertText)
        assertEquals("ஜய", wordBuilder.toString())
        val stepB1 = engine.handleKeyPress('b')
        if (stepB1.deleteCount > 0) wordBuilder.delete(wordBuilder.length - stepB1.deleteCount, wordBuilder.length)
        wordBuilder.append(stepB1.insertText)
        assertEquals("ஜயல", wordBuilder.toString())
        val stepB2 = engine.handleKeyPress('b')
        if (stepB2.deleteCount > 0) wordBuilder.delete(wordBuilder.length - stepB2.deleteCount, wordBuilder.length)
        wordBuilder.append(stepB2.insertText)
        assertEquals("ஜயலல", wordBuilder.toString())
        val stepA = engine.handleKeyPress('a')
        if (stepA.deleteCount > 0) wordBuilder.delete(wordBuilder.length - stepA.deleteCount, wordBuilder.length)
        wordBuilder.append(stepA.insertText)
        assertEquals("ஜயலலத", wordBuilder.toString())

        // User requirement: Long-press to Sanskrit ONLY; no long-press to mei (with dotted)
        assertEquals(null, engine.getLongPressChar('a'))
        assertEquals(null, engine.getLongPressChar('s'))
        assertEquals(null, engine.getLongPressChar('b'))
        assertEquals(null, engine.getLongPressChar('d'))

        // Long-press Sanskrit keys (dot removed in DT mode!)
        assertEquals("ஸ்ரீ", engine.getLongPressChar('q'))
        assertEquals("க்ஷ", engine.getLongPressChar('w'))
        assertEquals("ஹ", engine.getLongPressChar('e'))
        assertEquals("ஷ", engine.getLongPressChar('r'))
        assertEquals("ஸ", engine.getLongPressChar('t'))
        assertEquals("ஜ", engine.getLongPressChar('y'))
        assertEquals("ஶ", engine.getLongPressChar('u'))
        assertEquals("ௐ", engine.getLongPressChar('i'))
        assertEquals("ஃ", engine.getLongPressChar('m'))
        assertEquals(",", engine.getLongPressChar('.'))

        // Key 'g' badge in Tamil 26DT is ◌் (\u25CC\u0BCD) and standalone prints nothing ("")
        assertEquals("\u25CC\u0BCD", engine.getBadgeForChar('g'))
        engine.reset()
        val standaloneG = engine.handleKeyPress('g')
        assertEquals(0, standaloneG.deleteCount)
        assertEquals("", standaloneG.insertText)
        // Pressing 'a' after standalone 'g' still types 'த' cleanly
        assertEquals("த", engine.handleKeyPress('a').insertText)
        // Pressing 'g' alone then Backspace deletes cleanly (deleteCount = 1)
        engine.reset()
        assertEquals("", engine.handleKeyPress('g').insertText)
        assertEquals(1, engine.handleBackspace().deleteCount)

        // Tamil 26DT uyir + 'g': hg->அஃ, jg->இஃ, kg->உஃ, lg->எஃ, yg->ஐஃ, ng->ஒஃ (double-tap = long vowel)
        engine.reset()
        assertEquals("அ", engine.handleKeyPress('h').insertText)
        assertEquals("அஃ", engine.handleKeyPress('g').insertText)
        engine.reset()
        assertEquals("அ", engine.handleKeyPress('h').insertText)
        assertEquals("ஆ", engine.handleKeyPress('h').insertText)
        engine.reset()
        assertEquals("இ", engine.handleKeyPress('j').insertText)
        assertEquals("இஃ", engine.handleKeyPress('g').insertText)
        engine.reset()
        assertEquals("இ", engine.handleKeyPress('j').insertText)
        assertEquals("ஈ", engine.handleKeyPress('j').insertText)
        engine.reset()
        assertEquals("உ", engine.handleKeyPress('k').insertText)
        assertEquals("உஃ", engine.handleKeyPress('g').insertText)
        engine.reset()
        assertEquals("உ", engine.handleKeyPress('k').insertText)
        assertEquals("ஊ", engine.handleKeyPress('k').insertText)
        engine.reset()
        assertEquals("எ", engine.handleKeyPress('l').insertText)
        assertEquals("எஃ", engine.handleKeyPress('g').insertText)
        engine.reset()
        assertEquals("எ", engine.handleKeyPress('l').insertText)
        assertEquals("ஏ", engine.handleKeyPress('l').insertText)
        engine.reset()
        assertEquals("ஐ", engine.handleKeyPress('y').insertText)
        assertEquals("ஜ", engine.handleKeyPress('g').insertText)
        assertEquals("ஜ்", engine.handleKeyPress('g').insertText)
        engine.reset()
        assertEquals("ஒ", engine.handleKeyPress('n').insertText)
        assertEquals("ஒஃ", engine.handleKeyPress('g').insertText)
        engine.reset()
        assertEquals("ஒ", engine.handleKeyPress('n').insertText)
        assertEquals("ஓ", engine.handleKeyPress('n').insertText)

        // Double-dot Sanskrit/Grantha (qgg..igg; yg -> ஜ, ygg -> ஜ்) in Tamil 26DT
        for ((seq, exp) in listOf(
            "qgg" to "ஸ்ரீ", "wgg" to "க்ஷ", "egg" to "ஹ", "rgg" to "ஷ",
            "tgg" to "ஸ", "yg" to "ஜ", "ygg" to "ஜ்", "ugg" to "ஶ", "igg" to "ௐ"
        )) {
            engine.reset()
            var last = ""
            for (ch in seq) last = engine.handleKeyPress(ch).insertText
            assertEquals("Tamil 26DT $seq", exp, last)
        }
        engine.reset()
        for (ch in "wgg") engine.handleKeyPress(ch)
        assertEquals("க்ஷ்", engine.handleKeyPress('g').insertText)
        // Consonant + mg -> consonant + ஃ (amg -> தஃ, rmg -> பஃ)
        engine.reset()
        assertEquals("த", engine.handleKeyPress('a').insertText)
        assertEquals("தௌ", engine.handleKeyPress('m').insertText)
        assertEquals("தஃ", engine.handleKeyPress('g').insertText)
        engine.reset()
        assertEquals("ப", engine.handleKeyPress('r').insertText)
        assertEquals("பௌ", engine.handleKeyPress('m').insertText)
        assertEquals("பஃ", engine.handleKeyPress('g').insertText)

        // Consonant + vowel lengthening with 'g' (sjg->கீ, skg->கூ, slg->கே, sng->கோ)
        engine.reset()
        engine.handleKeyPress('s'); engine.handleKeyPress('j')
        assertEquals("கீ", engine.handleKeyPress('g').insertText)
        engine.reset()
        engine.handleKeyPress('s'); engine.handleKeyPress('k')
        assertEquals("கூ", engine.handleKeyPress('g').insertText)
        engine.reset()
        engine.handleKeyPress('s'); engine.handleKeyPress('l')
        assertEquals("கே", engine.handleKeyPress('g').insertText)
        engine.reset()
        engine.handleKeyPress('s'); engine.handleKeyPress('n')
        assertEquals("கோ", engine.handleKeyPress('g').insertText)

        // Post-dot recovery (s->க, sg->க், sgh->க, sghg->கா)
        engine.reset()
        assertEquals("க", engine.handleKeyPress('s').insertText)
        assertEquals("க்", engine.handleKeyPress('g').insertText)
        assertEquals("க", engine.handleKeyPress('h').insertText)
        assertEquals("கா", engine.handleKeyPress('g').insertText)

        // Sanskrit post-dot recovery (·yg->ஜ், ·ygh->ஜ, ·yghg->ஜா)
        engine.setBufferAndOutput(seqY, "ஜ")
        assertEquals("ஜ்", engine.handleKeyPress('g').insertText)
        assertEquals("ஜ", engine.handleKeyPress('h').insertText)
        assertEquals("ஜா", engine.handleKeyPress('g').insertText)

        // Verify typing "பஷப" (r + long-press r + r -> no h needed!)
        val pashaba = StringBuilder()
        engine.reset()
        pashaba.append(engine.handleKeyPress('r').insertText)
        val longR = engine.getLongPressChar('r')!!
        assertEquals("ஷ", longR)
        engine.setBufferAndOutput(engine.findKeySequenceForOutput(longR)!!, longR)
        pashaba.append(longR)
        val p2 = engine.handleKeyPress('r')
        if (p2.deleteCount > 0) pashaba.delete(pashaba.length - p2.deleteCount, pashaba.length)
        pashaba.append(p2.insertText)
        assertEquals("பஷப", pashaba.toString())

        // Verify "பஷ்ப" (r + long-press r + g (dot) + r)
        val pashpa = StringBuilder()
        engine.reset()
        pashpa.append(engine.handleKeyPress('r').insertText)
        engine.setBufferAndOutput(engine.findKeySequenceForOutput(longR)!!, longR)
        pashpa.append(longR)
        val shaDot = engine.handleKeyPress('g')
        if (shaDot.deleteCount > 0) pashpa.delete(pashpa.length - shaDot.deleteCount, pashpa.length)
        pashpa.append(shaDot.insertText)
        assertEquals("பஷ்", pashpa.toString())
        val p3 = engine.handleKeyPress('r')
        if (p3.deleteCount > 0) pashpa.delete(pashpa.length - p3.deleteCount, pashpa.length)
        pashpa.append(p3.insertText)
        assertEquals("பஷ்ப", pashpa.toString())

        // Verify ஷை uses 'y'
        engine.setBufferAndOutput(engine.findKeySequenceForOutput(longR)!!, longR)
        assertEquals("ஷை", engine.handleKeyPress('y').insertText)

        // Verify Backspace cleanly deletes multi-codepoint Sanskrit "க்ஷ"
        val longW = engine.getLongPressChar('w')!!
        engine.setBufferAndOutput(engine.findKeySequenceForOutput(longW)!!, longW)
        val bsW = engine.handleBackspace()
        assertEquals(3, bsW.deleteCount)
        assertEquals("", bsW.insertText)
        assertEquals("", bsW.currentBuffer)
    }

    @Test
    fun testSimpleLayout() {
        val stream = openKeymapStream("Simple.xml")
        val parsed = OpenXmlParser.parse(stream, "Simple.xml")
        val engine = OpenKeyboardEngine(parsed)

        assertEquals("Simple", parsed.info.keyboard)

        // Row 1 (q..p): க் ங் ச் ஞ் ட் ண் த் ந் ப் ம்
        val r1Expected = mapOf(
            'q' to "க்", 'w' to "ங்", 'e' to "ச்", 'r' to "ஞ்", 't' to "ட்",
            'y' to "ண்", 'u' to "த்", 'i' to "ந்", 'o' to "ப்", 'p' to "ம்"
        )
        for ((k, exp) in r1Expected) assertEquals("Row1 $k", exp, engine.getBadgeForChar(k))

        // Row 2 (a..l): ய் ர் ல் வ் ழ் ள் ற் ன் ★
        val r2Expected = mapOf(
            'a' to "ய்", 's' to "ர்", 'd' to "ல்", 'f' to "வ்", 'g' to "ழ்",
            'h' to "ள்", 'j' to "ற்", 'k' to "ன்", 'l' to "★"
        )
        for ((k, exp) in r2Expected) assertEquals("Row2 $k", exp, engine.getBadgeForChar(k))

        // Row 3 (z..m): அ இ உ எ ஐ ஒ ஔ
        val r3Expected = mapOf(
            'z' to "அ", 'x' to "இ", 'c' to "உ", 'v' to "எ",
            'b' to "ஐ", 'n' to "ஒ", 'm' to "ஔ"
        )
        for ((k, exp) in r3Expected) assertEquals("Row3 $k", exp, engine.getBadgeForChar(k))

        // q -> க், qz -> க, qzz -> கா, qq -> க்க், qqz -> க்க
        assertEquals("க்", engine.handleKeyPress('q').insertText)
        assertEquals("க", engine.handleKeyPress('z').insertText)
        assertEquals("கா", engine.handleKeyPress('z').insertText)
        engine.reset()
        assertEquals("க்", engine.handleKeyPress('q').insertText)
        assertEquals("க்க்", engine.handleKeyPress('q').insertText)
        assertEquals("க்க", engine.handleKeyPress('z').insertText)

        // ★ ('l') Sanskrit modifier: tl -> ஸ், tlz -> ஸ
        engine.reset()
        engine.handleKeyPress('t')
        assertEquals("ஸ்", engine.handleKeyPress('l').insertText)
        assertEquals("ஸ", engine.handleKeyPress('z').insertText)

        // Standalone long vowels via double or l
        engine.reset()
        engine.handleKeyPress('z')
        assertEquals("ஆ", engine.handleKeyPress('z').insertText)
        engine.reset()
        engine.handleKeyPress('m')
        assertEquals("ஃ", engine.handleKeyPress('l').insertText)
    }

    @Test
    fun testSimpleDTLayout() {
        val stream = openKeymapStream("SimpleDT.xml")
        val parsed = OpenXmlParser.parse(stream, "SimpleDT.xml")
        val engine = OpenKeyboardEngine(parsed)

        assertEquals("SimpleDT", parsed.info.keyboard)

        // Row 1 (q..p): க ங ச ஞ ட ண த ந ப ம
        val r1Expected = mapOf(
            'q' to "க", 'w' to "ங", 'e' to "ச", 'r' to "ஞ", 't' to "ட",
            'y' to "ண", 'u' to "த", 'i' to "ந", 'o' to "ப", 'p' to "ம"
        )
        for ((k, exp) in r1Expected) assertEquals("Row1 $k", exp, engine.getBadgeForChar(k))

        // Row 2 (a..l): ய ர ல வ ழ ள ற ன .
        val r2Expected = mapOf(
            'a' to "ய", 's' to "ர", 'd' to "ல", 'f' to "வ", 'g' to "ழ",
            'h' to "ள", 'j' to "ற", 'k' to "ன", 'l' to "."
        )
        for ((k, exp) in r2Expected) assertEquals("Row2 $k", exp, engine.getBadgeForChar(k))

        // Row 3 (z..m): அ இ உ எ ஐ ஒ ஔ
        val r3Expected = mapOf(
            'z' to "அ", 'x' to "இ", 'c' to "உ", 'v' to "எ",
            'b' to "ஐ", 'n' to "ஒ", 'm' to "ஔ"
        )
        for ((k, exp) in r3Expected) assertEquals("Row3 $k", exp, engine.getBadgeForChar(k))

        // SimpleDT uyir + 'l': zl->அஃ, xl->இஃ, cl->உஃ, vl->எஃ, bl->ஐஃ, nl->ஒஃ (double-tap = long vowel)
        for ((vKey, shortChar, longChar) in listOf(
            Triple('z', "அ", "ஆ"),
            Triple('x', "இ", "ஈ"),
            Triple('c', "உ", "ஊ"),
            Triple('v', "எ", "ஏ"),
            Triple('n', "ஒ", "ஓ")
        )) {
            engine.reset()
            assertEquals(shortChar, engine.handleKeyPress(vKey).insertText)
            assertEquals("${shortChar}ஃ", engine.handleKeyPress('l').insertText)
            engine.reset()
            assertEquals(shortChar, engine.handleKeyPress(vKey).insertText)
            assertEquals(longChar, engine.handleKeyPress(vKey).insertText)
        }
        engine.reset()
        assertEquals("ஐ", engine.handleKeyPress('b').insertText)
        assertEquals("ஐஃ", engine.handleKeyPress('l').insertText)
        engine.reset()

        // u -> த, ul -> த், kl -> ன் (no Sanskrit on l!), qz -> கா
        assertEquals("த", engine.handleKeyPress('u').insertText)
        assertEquals("த்", engine.handleKeyPress('l').insertText)
        engine.reset()
        assertEquals("ன", engine.handleKeyPress('k').insertText)
        assertEquals("ன்", engine.handleKeyPress('l').insertText)
        engine.reset()
        assertEquals("க", engine.handleKeyPress('q').insertText)
        assertEquals("கா", engine.handleKeyPress('z').insertText)

        // No auto-doubling: dd -> லல, uu -> தத
        engine.reset()
        assertEquals("ல", engine.handleKeyPress('d').insertText)
        val d2 = engine.handleKeyPress('d')
        assertEquals(0, d2.deleteCount)
        assertEquals("ல", d2.insertText)

        // No long-press mei on consonants
        assertEquals(null, engine.getLongPressChar('a'))
        assertEquals(null, engine.getLongPressChar('d'))
        assertEquals(null, engine.getLongPressChar('o'))

        // Double-dot Sanskrit/Grantha (qll..ill) in SimpleDT
        for ((seq, exp) in listOf(
            "qll" to "ஸ்ரீ", "wll" to "க்ஷ", "ell" to "ஹ", "rll" to "ஷ",
            "tll" to "ஸ", "yll" to "ஜ", "ull" to "ஶ", "ill" to "ௐ"
        )) {
            engine.reset()
            var last = ""
            for (ch in seq) last = engine.handleKeyPress(ch).insertText
            assertEquals("SimpleDT $seq", exp, last)
        }
        engine.reset()
        for (ch in "wll") engine.handleKeyPress(ch)
        assertEquals("க்ஷ்", engine.handleKeyPress('l').insertText)

        // Dot-free Sanskrit long-press: ஜ, ஷ, க்ஷ; + l adds dot; ஜயலலத & பஷப
        val longY = engine.getLongPressChar('y')!!
        assertEquals("ஜ", longY)
        engine.setBufferAndOutput(engine.findKeySequenceForOutput(longY)!!, longY)
        assertEquals("ஜ்", engine.handleKeyPress('l').insertText)

        val sb = StringBuilder()
        engine.setBufferAndOutput(engine.findKeySequenceForOutput(longY)!!, longY)
        sb.append(longY)
        for (ch in listOf('a', 'd', 'd', 'u')) {
            val res = engine.handleKeyPress(ch)
            if (res.deleteCount > 0) sb.delete(sb.length - res.deleteCount, sb.length)
            sb.append(res.insertText)
        }
        assertEquals("ஜயலலத", sb.toString())

        val longR = engine.getLongPressChar('r')!!
        assertEquals("ஷ", longR)
        val pb = StringBuilder()
        engine.reset()
        pb.append(engine.handleKeyPress('o').insertText)
        engine.setBufferAndOutput(engine.findKeySequenceForOutput(longR)!!, longR)
        pb.append(longR)
        val o2 = engine.handleKeyPress('o')
        if (o2.deleteCount > 0) pb.delete(pb.length - o2.deleteCount, pb.length)
        pb.append(o2.insertText)
        assertEquals("பஷப", pb.toString())
    }

    @Test
    fun testTamil99AndRowOverrides() {
        val stream = openKeymapStream("Tamil 99.xml")
        val parsed = OpenXmlParser.parse(stream, "Tamil 99.xml")
        val engine = OpenKeyboardEngine(parsed)

        assertEquals("Tamil 99", parsed.info.keyboard)
        assertEquals(12, parsed.info.r1Size)
        assertEquals(11, parsed.info.r2Size)
        assertEquals(8, parsed.info.r3Size)
        assertEquals(7, parsed.info.r4Size)
        assertEquals(listOf("q","w","e","r","t","y","u","i","o","p","[","]"), parsed.info.row1Keys)
        assertEquals(listOf("a","s","d","f","g","h","j","k","l",";","'"), parsed.info.row2Keys)
        assertEquals(listOf("z","x","c","v","b","n","m","/"), parsed.info.row3Keys)
        assertEquals(listOf("SYM","SMILEY","LANG","SPACE",",",".","ENTER"), parsed.info.row4Keys)

        // Consonants including [, ], ;, ', /
        assertEquals("ச", engine.getBadgeForChar('['))
        assertEquals("ஞ", engine.getBadgeForChar(']'))
        assertEquals("ந", engine.getBadgeForChar(';'))
        assertEquals("ய", engine.getBadgeForChar('\''))
        assertEquals("ழ", engine.getBadgeForChar('/'))

        // Pulli via 'f', vowel via 'q'
        assertEquals("க", engine.handleKeyPress('h').insertText)
        assertEquals("க்", engine.handleKeyPress('f').insertText)
        engine.reset()
        assertEquals("க", engine.handleKeyPress('h').insertText)
        assertEquals("கா", engine.handleKeyPress('q').insertText)

        // Tamil 99 auto-doubling: h + h -> க்க, + q -> க்கா, + f -> க்க்
        engine.reset()
        assertEquals("க", engine.handleKeyPress('h').insertText)
        val hh = engine.handleKeyPress('h')
        assertEquals(1, hh.deleteCount)
        assertEquals("க்க", hh.insertText)
        assertEquals("க்கா", engine.handleKeyPress('q').insertText)

        // Break auto-doubling with 'a': h -> a -> h produces கக
        engine.reset()
        assertEquals("க", engine.handleKeyPress('h').insertText)
        assertEquals("க", engine.handleKeyPress('a').insertText)
        val afterBreak = engine.handleKeyPress('h')
        assertEquals(0, afterBreak.deleteCount)
        assertEquals("க", afterBreak.insertText)

        // Tamil 99 auto nasal-stop pairs: ங்க (b+h), ந்த (;+l), ம்ப (k+j), ன்ற (i+u)
        engine.reset()
        engine.handleKeyPress('b')
        assertEquals("ங்க", engine.handleKeyPress('h').insertText)
        engine.reset()
        engine.handleKeyPress(';')
        assertEquals("ந்த", engine.handleKeyPress('l').insertText)
        engine.reset()
        engine.handleKeyPress('k')
        assertEquals("ம்ப", engine.handleKeyPress('j').insertText)
        engine.reset()
        engine.handleKeyPress('i')
        assertEquals("ன்ற", engine.handleKeyPress('u').insertText)

        // Sanskrit long-press: 'e' -> ஜ, + 'f' -> ஜ், + 'q' -> ஜா
        val longE = engine.getLongPressChar('e')!!
        assertEquals("ஜ", longE)
        engine.setBufferAndOutput(engine.findKeySequenceForOutput(longE)!!, longE)
        assertEquals("ஜ்", engine.handleKeyPress('f').insertText)
        engine.setBufferAndOutput(engine.findKeySequenceForOutput(longE)!!, longE)
        assertEquals("ஜா", engine.handleKeyPress('q').insertText)

        // Official Tamil 99 checks: nn -> ல்ல, n+a+n -> லல, pulli ends consonant state (hfq -> க்ஆ), words & ^ rules
        assertEquals("\u25CC\u0BCD", engine.getBadgeForChar('f'))
        engine.reset()
        assertEquals("ல", engine.handleKeyPress('n').insertText)
        assertEquals("ல்ல", engine.handleKeyPress('n').insertText)
        engine.reset()
        assertEquals("ல", engine.handleKeyPress('n').insertText)
        assertEquals("ல", engine.handleKeyPress('a').insertText)
        val nBreak = engine.handleKeyPress('n')
        assertEquals(0, nBreak.deleteCount)
        assertEquals("ல", nBreak.insertText)

        engine.reset()
        engine.handleKeyPress('h')
        assertEquals("க்", engine.handleKeyPress('f').insertText)
        val afterPulli = engine.handleKeyPress('q')
        assertEquals(0, afterPulli.deleteCount)
        assertEquals("ஆ", afterPulli.insertText)

        // Full official Tamil 99 word typing: வணக்கம், நன்றி, பேங்க்
        fun typeT99Word(seq: String): String {
            engine.reset()
            val sb = StringBuilder()
            for (ch in seq) {
                val r = engine.handleKeyPress(ch)
                if (r.deleteCount > 0) sb.delete(sb.length - r.deleteCount, sb.length)
                sb.append(r.insertText)
            }
            return sb.toString()
        }
        assertEquals("வணக்கம்", typeT99Word("vphhkf"))
        assertEquals("நன்றி", typeT99Word(";ius"))
        assertEquals("பேங்க்", typeT99Word("jtbhf"))
        assertEquals("௧", typeT99Word("1~"))
        assertEquals("ா", typeT99Word("^q"))
    }

    @Test
    fun testHoldDotGuardMappingsInTamil26DT() {
        val stream = openKeymapStream("Tamil 26DT.xml")
        val parsed = OpenXmlParser.parse(stream, "Tamil 26DT.xml")
        val engine = OpenKeyboardEngine(parsed)

        // Verify hasKeyMapping for hold-'g' dot placement after consonant and Sanskrit stem
        assertEquals(true, engine.hasKeyMapping("a" + "g"))
        assertEquals(true, engine.hasKeyMapping("\u00B7y" + "g"))
        assertEquals(true, engine.hasKeyMapping("h" + "g"))
    }

    @Test
    fun testBackspaceRecoversPreviousBufferAfterMistypedKeyInTamil26() {
        val stream26 = openKeymapStream("Tamil 26.xml")
        val parsed26 = OpenXmlParser.parse(stream26, "Tamil 26.xml")
        val engine26 = OpenKeyboardEngine(parsed26)

        fun simulateTyping(engine: OpenKeyboardEngine, actions: String): Pair<String, String> {
            val sb = StringBuilder()
            var lastBuf = ""
            for (ch in actions) {
                if (ch == '<') {
                    val r = engine.handleBackspace()
                    if (r.deleteCount > 0 && sb.length >= r.deleteCount) {
                        sb.delete(sb.length - r.deleteCount, sb.length)
                    }
                    sb.append(r.insertText)
                    lastBuf = r.currentBuffer
                } else if (ch == ' ') {
                    engine.reset()
                    sb.append(' ')
                    lastBuf = ""
                } else {
                    val r = engine.handleKeyPress(ch)
                    if (r.deleteCount > 0 && sb.length >= r.deleteCount) {
                        sb.delete(sb.length - r.deleteCount, sb.length)
                    }
                    sb.append(r.insertText)
                    lastBuf = r.currentBuffer
                }
            }
            return sb.toString() to lastBuf
        }

        // Core bug: t (ன்) + mistyped u (ட்) + Backspace + h -> ன
        val (out1, buf1) = simulateTyping(engine26, "tu<h")
        assertEquals("ன", out1)
        assertEquals("th", buf1)

        // Multi-key mistype recovery: t + u + p + Backspace + Backspace + h -> ன
        engine26.reset()
        val (out2, buf2) = simulateTyping(engine26, "tup<<h")
        assertEquals("ன", out2)
        assertEquals("th", buf2)

        // Unmapped non-whitespace key recovery: t + '1' + Backspace + h -> ன
        engine26.reset()
        val (outUnmapped, bufUnmapped) = simulateTyping(engine26, "t1<h")
        assertEquals("ன", outUnmapped)
        assertEquals("th", bufUnmapped)

        // Reset/Space must NOT combine across spaces: t + space + u + Backspace + h -> "ன் அ"
        engine26.reset()
        val (outSpace, _) = simulateTyping(engine26, "t u<h")
        assertEquals("ன் அ", outSpace)

        // Tamil 26DT: a (த) + mistyped s (க) + Backspace + g -> த்
        val stream26dt = openKeymapStream("Tamil 26DT.xml")
        val parsed26dt = OpenXmlParser.parse(stream26dt, "Tamil 26DT.xml")
        val engine26dt = OpenKeyboardEngine(parsed26dt)
        val (outDt, bufDt) = simulateTyping(engine26dt, "as<g")
        assertEquals("த்", outDt)
        assertEquals("ag", bufDt)

        // Tamil 26DT: t (ன) + mistyped u (ட) + Backspace + g -> ன்
        engine26dt.reset()
        val (outDtTu, bufDtTu) = simulateTyping(engine26dt, "tu<g")
        assertEquals("ன்", outDtTu)
        assertEquals("tg", bufDtTu)

        // Tamil 26DT: yg -> ஜ, Backspace reverts back to ஐ cleanly
        engine26dt.reset()
        val (outDtDead, bufDtDead) = simulateTyping(engine26dt, "yg<")
        assertEquals("ஐ", outDtDead)
        assertEquals("y", bufDtDead)

        // Tamil 99: n (ல) + mistyped h (க) + Backspace + n -> ல்ல
        val stream99 = openKeymapStream("Tamil 99.xml")
        val parsed99 = OpenXmlParser.parse(stream99, "Tamil 99.xml")
        val engine99 = OpenKeyboardEngine(parsed99)
        val (out99, buf99) = simulateTyping(engine99, "nh<n")
        assertEquals("ல்ல", out99)
        assertEquals("nn", buf99)
    }

    @Test
    fun testCustomXmlValidationAcceptsValidAndRejectsInvalid() {
        // 1. All bundled keymaps pass validateAndParse cleanly
        for (name in listOf("English.xml", "Tamil 26.xml", "Tamil 26DT.xml", "Simple.xml", "SimpleDT.xml", "Tamil 99.xml")) {
            val bytes = openKeymapStream(name).use { it.readBytes() }
            val parsed = OpenXmlParser.validateAndParse(bytes, name, isBuiltIn = false)
            assertEquals(name, parsed.info.filename)
        }

        // 2. Rejects empty, non-XML, wrong root tag, empty rules, malformed hex, and DOCTYPE
        val invalidCases = listOf(
            ByteArray(0),
            "not xml at all".toByteArray(),
            "<html><body>hi</body></html>".toByteArray(),
            "<Table><Header><Language>Tamil</Language></Header><Data></Data></Table>".toByteArray(),
            "<Table><Header><Language>Tamil</Language></Header><Data><Map><Keys>6Z</Keys><Character>0B85</Character></Map></Data></Table>".toByteArray(),
            "<!DOCTYPE foo><Table><Header><Language>English</Language></Header></Table>".toByteArray()
        )
        for (bad in invalidCases) {
            var thrown = false
            try {
                OpenXmlParser.validateAndParse(bad, "bad.xml", isBuiltIn = false)
            } catch (_: IllegalArgumentException) {
                thrown = true
            }
            assertEquals("Expected invalid XML to be rejected", true, thrown)
        }
    }

    @Test
    fun testSensitiveAndPasswordFieldsBlockedFromLearning() {
        assertEquals(true, OpenKeyboardService.isSensitiveInput(InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_PASSWORD, 0))
        assertEquals(true, OpenKeyboardService.isSensitiveInput(InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_VISIBLE_PASSWORD, 0))
        assertEquals(true, OpenKeyboardService.isSensitiveInput(InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_WEB_PASSWORD, 0))
        assertEquals(true, OpenKeyboardService.isSensitiveInput(InputType.TYPE_CLASS_NUMBER or InputType.TYPE_NUMBER_VARIATION_PASSWORD, 0))
        assertEquals(true, OpenKeyboardService.isSensitiveInput(InputType.TYPE_CLASS_TEXT, 0x1000000)) // IME_FLAG_NO_PERSONALIZED_LEARNING
        assertEquals(false, OpenKeyboardService.isSensitiveInput(InputType.TYPE_CLASS_TEXT, 0))
        assertEquals(false, OpenKeyboardService.isSensitiveInput(InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_SHORT_MESSAGE, 0))
    }
}
