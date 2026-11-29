import XCTest

final class OpenKeyboardEngineTests: XCTestCase {

    private func loadKeymap(_ filename: String) throws -> ParsedKeymap {
        let testBundle = Bundle(for: OpenKeyboardEngineTests.self)
        let id = (filename as NSString).deletingPathExtension
        let url = testBundle.url(forResource: id, withExtension: "xml")
            ?? testBundle.url(forResource: id, withExtension: "xml", subdirectory: "Keymaps")
            ?? Bundle.main.url(forResource: id, withExtension: "xml")
        let unwrappedUrl = try XCTUnwrap(url, "Missing bundled keymap \(filename)")
        let data = try Data(contentsOf: unwrappedUrl)
        return try XCTUnwrap(OpenXmlParser.parse(data: data, filename: filename, isBuiltIn: true))
    }

    func testAllSixBundledKeymapsParseCleanly() throws {
        let expected = ["English.xml", "Tamil 26.xml", "Tamil 26DT.xml", "Simple.xml", "SimpleDT.xml", "Tamil 99.xml"]
        for name in expected {
            let parsed = try loadKeymap(name)
            XCTAssertGreaterThan(parsed.info.ruleCount, 0, "\(name) should contain mappings")
        }
    }

    func testTamil26DTParityAndStandaloneG() throws {
        let parsed = try loadKeymap("Tamil 26DT.xml")
        let engine = OpenKeyboardEngine(parsedKeymap: parsed)

        // Key 'g' shows ◌் and prints nothing standalone
        XCTAssertEqual(engine.getBadgeForChar("g"), "\u{25CC}\u{0BCD}")
        let gAlone = engine.handleKeyPress("g")
        XCTAssertEqual(gAlone.deleteCount, 0)
        XCTAssertEqual(gAlone.insertText, "")

        // Backspace after standalone 'g' deletes 1 char cleanly
        XCTAssertEqual(engine.handleBackspace().deleteCount, 1)

        // Consonant dotless by default, 'g' adds dot, 'h' adds ா, 'sgh' recovers க
        engine.reset()
        XCTAssertEqual(engine.handleKeyPress("a").insertText, "த")
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "த்")
        engine.reset()
        XCTAssertEqual(engine.handleKeyPress("s").insertText, "க")
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "க்")
        XCTAssertEqual(engine.handleKeyPress("h").insertText, "க")
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "கா")

        // tg produces ன் (not Sanskrit ஸ்)
        engine.reset()
        XCTAssertEqual(engine.handleKeyPress("t").insertText, "ன")
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "ன்")

        // Vowel lengthening with 'g' (hg -> ஆ, sjg -> கீ)
        engine.reset()
        XCTAssertEqual(engine.handleKeyPress("h").insertText, "அ")
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "ஆ")
        engine.reset()
        _ = engine.handleKeyPress("s")
        _ = engine.handleKeyPress("j")
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "கீ")

        // Dotless Sanskrit long-press + 'g' adds dot + Backspace cleanup
        let longY = try XCTUnwrap(engine.getLongPressChar("y"))
        XCTAssertEqual(longY, "ஜ")
        let seqY = try XCTUnwrap(engine.findKeySequenceForOutput(longY))
        XCTAssertEqual(seqY, "\u{00B7}y")
        engine.setBufferAndOutput(seqY, output: longY)
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "ஜ்")

        engine.setBufferAndOutput(seqY, output: longY)
        let bs = engine.handleBackspace()
        XCTAssertEqual(bs.deleteCount, 1)
        XCTAssertEqual(bs.insertText, "")
        XCTAssertEqual(bs.currentBuffer, "")
    }

    func testTamil99RowOverridesAndOfficialRules() throws {
        let parsed = try loadKeymap("Tamil 99.xml")
        let engine = OpenKeyboardEngine(parsedKeymap: parsed)

        XCTAssertEqual(parsed.info.r1Size, 12)
        XCTAssertEqual(parsed.info.r2Size, 11)
        XCTAssertEqual(parsed.info.r3Size, 8)
        XCTAssertEqual(parsed.info.r4Size, 7)
        XCTAssertEqual(parsed.info.row1Keys, ["q","w","e","r","t","y","u","i","o","p","[","]"])
        XCTAssertEqual(parsed.info.row2Keys, ["a","s","d","f","g","h","j","k","l",";","'"])
        XCTAssertEqual(parsed.info.row3Keys, ["z","x","c","v","b","n","m","/"])
        XCTAssertEqual(parsed.info.row4Keys, ["SYM","SMILEY","LANG","SPACE",",",".","ENTER"])

        XCTAssertEqual(engine.getBadgeForChar("f"), "\u{25CC}\u{0BCD}")

        // nn -> ல்ல, n+a+n -> லல
        XCTAssertEqual(engine.handleKeyPress("n").insertText, "ல")
        XCTAssertEqual(engine.handleKeyPress("n").insertText, "ல்ல")
        engine.reset()
        XCTAssertEqual(engine.handleKeyPress("n").insertText, "ல")
        XCTAssertEqual(engine.handleKeyPress("a").insertText, "ல")
        XCTAssertEqual(engine.handleKeyPress("n").insertText, "ல")

        // ^q -> ா, 1~ -> ௧
        engine.reset()
        XCTAssertEqual(engine.handleKeyPress("^").insertText, "")
        XCTAssertEqual(engine.handleKeyPress("q").insertText, "ா")
        engine.reset()
        XCTAssertEqual(engine.handleKeyPress("1").insertText, "1")
        XCTAssertEqual(engine.handleKeyPress("~").insertText, "௧")
    }
}
