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

        // Uyir + 'g' adds ஃ (hg -> அஃ), double-tap lengthens vowel (hh -> ஆ), consonant+vowel+'g' lengthens (sjg -> கீ)
        engine.reset()
        XCTAssertEqual(engine.handleKeyPress("h").insertText, "அ")
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "அஃ")
        engine.reset()
        XCTAssertEqual(engine.handleKeyPress("h").insertText, "அ")
        XCTAssertEqual(engine.handleKeyPress("h").insertText, "ஆ")
        engine.reset()
        _ = engine.handleKeyPress("s")
        _ = engine.handleKeyPress("j")
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "கீ")

        // yg -> ஜ, ygg -> ஜ், consonant + mg -> consonant + ஃ (rmg -> பஃ)
        engine.reset()
        XCTAssertEqual(engine.handleKeyPress("y").insertText, "ஐ")
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "ஜ")
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "ஜ்")
        engine.reset()
        _ = engine.handleKeyPress("r")
        _ = engine.handleKeyPress("m")
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "பஃ")

        // Dotless Sanskrit 'yg' / long-press + 'g' adds dot + Backspace cleanup
        let longY = try XCTUnwrap(engine.getLongPressChar("y"))
        XCTAssertEqual(longY, "ஜ")
        let seqY = try XCTUnwrap(engine.findKeySequenceForOutput(longY))
        XCTAssertTrue(seqY == "yg" || seqY == "\u{00B7}y", "Unexpected sequence for ஜ: \(seqY)")

        engine.setBufferAndOutput("yg", output: longY)
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "ஜ்")
        engine.setBufferAndOutput("yg", output: longY)
        let bs = engine.handleBackspace()
        XCTAssertEqual(bs.deleteCount, 1)
        XCTAssertEqual(bs.insertText, "ஐ")
        XCTAssertEqual(bs.currentBuffer, "y")

        engine.setBufferAndOutput("\u{00B7}y", output: longY)
        XCTAssertEqual(engine.handleKeyPress("g").insertText, "ஜ்")
        engine.setBufferAndOutput("\u{00B7}y", output: longY)
        let bsLong = engine.handleBackspace()
        XCTAssertEqual(bsLong.deleteCount, 1)
        XCTAssertEqual(bsLong.insertText, "")
        XCTAssertEqual(bsLong.currentBuffer, "")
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

    func testBackspaceRecoversPreviousBufferAfterMistypedKeyInTamil26() throws {
        let parsed26 = try loadKeymap("Tamil 26.xml")
        let engine26 = OpenKeyboardEngine(parsedKeymap: parsed26)

        func apply(_ seq: String) -> (String, String) {
            var out = ""
            var buf = ""
            for ch in seq {
                if ch == "<" {
                    let r = engine26.handleBackspace()
                    if r.deleteCount > 0 && out.utf16.count >= r.deleteCount {
                        let utf16 = out.utf16
                        let endIdx = utf16.index(utf16.endIndex, offsetBy: -r.deleteCount)
                        out = String(utf16[..<endIdx]) ?? ""
                    }
                    out += r.insertText
                    buf = r.currentBuffer
                } else {
                    let r = engine26.handleKeyPress(ch)
                    if r.deleteCount > 0 && out.utf16.count >= r.deleteCount {
                        let utf16 = out.utf16
                        let endIdx = utf16.index(utf16.endIndex, offsetBy: -r.deleteCount)
                        out = String(utf16[..<endIdx]) ?? ""
                    }
                    out += r.insertText
                    buf = r.currentBuffer
                }
            }
            return (out, buf)
        }

        let (out1, buf1) = apply("tu<h")
        XCTAssertEqual(out1, "ன")
        XCTAssertEqual(buf1, "th")

        engine26.reset()
        let (out2, buf2) = apply("tup<<h")
        XCTAssertEqual(out2, "ன")
        XCTAssertEqual(buf2, "th")
    }

    func testHoldDotGuardMappingsInTamil26DT() throws {
        let parsed = try loadKeymap("Tamil 26DT.xml")
        let engine = OpenKeyboardEngine(parsedKeymap: parsed)
        XCTAssertTrue(engine.hasKeyMapping("ag"))
        XCTAssertTrue(engine.hasKeyMapping("\u{00B7}yg"))
        XCTAssertTrue(engine.hasKeyMapping("hg"))
    }

    func testAll156EmojisAndCustomization() {
        XCTAssertEqual(KeymapStore.defaultEmojis.count, 156)
        XCTAssertTrue(KeymapStore.defaultEmojis.contains("😉"))
        let saved = KeymapStore.shared.saveCustomEmojisList(["😀", "😉", "🪔"])
        XCTAssertEqual(saved, ["😀", "😉", "🪔"])
        XCTAssertEqual(KeymapStore.shared.getCustomEmojisList(), ["😀", "😉", "🪔"])
        KeymapStore.shared.resetCustomEmojis()
        XCTAssertEqual(KeymapStore.shared.getCustomEmojisList().count, 156)
    }

    func testTamilAndEnglishAdaptiveSuggestions() {
        let suiteName = "test.openkeyboard.suggestions.\(UUID().uuidString)"
        let testDefaults = UserDefaults(suiteName: suiteName)!
        defer { testDefaults.removePersistentDomain(forName: suiteName) }

        let mgr = SuggestionManager(defaults: testDefaults)
        mgr.learnWord("சென்னை", language: "Tamil", isExplicitPick: true)
        let tamSugs = mgr.getSuggestions(prefix: "சென்", language: "Tamil", isEnglishLayout: false)
        XCTAssertTrue(tamSugs.contains("சென்னை"))

        mgr.learnWord("Kavin", language: "English", isExplicitPick: true)
        let engSugs = mgr.getSuggestions(prefix: "Kav", language: "English", isEnglishLayout: true)
        XCTAssertTrue(engSugs.contains("Kavin"))
    }
}
