package org.openkeyboard

import org.junit.Assert.assertEquals
import org.junit.Test
import org.openkeyboard.engine.OpenKeyboardEngine
import org.openkeyboard.engine.OpenXmlParser

class OpenKeyboardEngineTest {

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
        val stream = java.io.File("D:/Users/Siva/Desktop/open-keyboard/keymaps/Tamil 26.xml").inputStream()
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
    }

    @Test
    fun testEnglishLongPressPeriodToComma() {
        val stream = java.io.File("D:/Users/Siva/Desktop/open-keyboard/keymaps/English.xml").inputStream()
        val parsed = OpenXmlParser.parse(stream, "English.xml")
        val engine = OpenKeyboardEngine(parsed)

        assertEquals(",", engine.getLongPressChar('.'))
        assertEquals(",", engine.getLongPressBadge('.'))
    }

    @Test
    fun testTamil26DTLogic() {
        val stream = java.io.File("D:/Users/Siva/Desktop/open-keyboard/keymaps/Tamil 26DT.xml").inputStream()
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

        // Sanskrit composition: Long-press 'y' gives 'ஜ்', followed by 'h' gives 'ஜ'
        val seqY = engine.findKeySequenceForOutput("ஜ்")
        assertEquals("Yg", seqY)
        engine.setBufferAndOutput(seqY!!, "ஜ்")
        val jaRes = engine.handleKeyPress('h')
        assertEquals(2, jaRes.deleteCount)
        assertEquals("ஜ", jaRes.insertText)

        // Long-press 't' gives 'ஸ்' (internal sequence 'Tg'), followed by 'h' gives 'ஸ'
        val seqT = engine.findKeySequenceForOutput("ஸ்")
        assertEquals("Tg", seqT)
        engine.setBufferAndOutput(seqT!!, "ஸ்")
        val saRes = engine.handleKeyPress('h')
        assertEquals(2, saRes.deleteCount)
        assertEquals("ஸ", saRes.insertText)

        // User requirement: Test typing "ஜயலலத" (Jayalalitha) seamlessly
        val wordBuilder = StringBuilder()
        val longY = engine.getLongPressChar('y')!!
        val seqLongY = engine.findKeySequenceForOutput(longY)!!
        engine.setBufferAndOutput(seqLongY, longY)
        wordBuilder.append(longY)
        val stepH = engine.handleKeyPress('h')
        wordBuilder.delete(wordBuilder.length - stepH.deleteCount, wordBuilder.length)
        wordBuilder.append(stepH.insertText)
        assertEquals("ஜ", wordBuilder.toString())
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

        // Long-press Sanskrit keys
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
    }
}
