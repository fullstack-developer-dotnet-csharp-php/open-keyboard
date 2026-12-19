import Foundation

public class ParsedKeymap {
    public let info: KeymapInfo
    public let mappings: [String: String]
    public let singleCharBadges: [String: String]
    public let layerMappings: [String: [String: String]]
    public let layerBadges: [String: [String: String]]
    public let longPressMappings: [String: String]
    public let longPressBadges: [String: String]

    public init(
        info: KeymapInfo,
        mappings: [String: String],
        singleCharBadges: [String: String],
        layerMappings: [String: [String: String]] = [:],
        layerBadges: [String: [String: String]] = [:],
        longPressMappings: [String: String] = [:],
        longPressBadges: [String: String] = [:]
    ) {
        self.info = info
        self.mappings = mappings
        self.singleCharBadges = singleCharBadges
        self.layerMappings = layerMappings
        self.layerBadges = layerBadges
        self.longPressMappings = longPressMappings
        self.longPressBadges = longPressBadges
    }
}

public class OpenXmlParser: NSObject, XMLParserDelegate {

    private var language = "Universal"
    private var encoding = "Unicode"
    private var keyboard = "Custom"
    private var author = "Open Keyboard Community"
    private var desc = ""
    private var shiftCycleList: [String] = ["Base", "CapsEnglish", "SmallEnglish"]
    private var smallShiftSymbol = "★"
    private var row1Keys: [String]? = nil
    private var row2Keys: [String]? = nil
    private var row3Keys: [String]? = nil
    private var row4Keys: [String]? = nil
    private var r1Size = 0
    private var r2Size = 0
    private var r3Size = 0
    private var r4Size = 0

    private var mappings = [String: String]()
    private var singleCharBadges = [String: String]()
    private var layerMappings = [String: [String: String]]()
    private var layerBadges = [String: [String: String]]()
    private var longPressMappings = [String: String]()
    private var longPressBadges = [String: String]()

    private var currentElement = ""
    private var currentCharacterHex = ""
    private var hasCharacterTag = false
    private var currentDisplayHex = ""
    private var currentKeysHex = ""
    private var currentLayer = ""
    private var currentThirdKeyHex = ""
    private var currentThirdDisplayHex = ""
    private var currentThirdKeyAttr = ""
    private var currentThirdDisplayAttr = ""
    private var currentText = ""
    private var rootTag = ""
    private var hasHeader = false
    private var hasData = false
    private var malformedMapCount = 0
    private var firstMalformedReason: String? = nil

    public static func validateAndParse(data: Data, filename: String, isBuiltIn: Bool = false) throws -> ParsedKeymap {
        guard !data.isEmpty else {
            throw NSError(domain: "OpenKeyboard", code: 400, userInfo: [NSLocalizedDescriptionKey: "XML file is empty"])
        }
        guard data.count <= 5 * 1024 * 1024 else {
            throw NSError(domain: "OpenKeyboard", code: 400, userInfo: [NSLocalizedDescriptionKey: "XML file exceeds 5 MB limit"])
        }
        guard let rawText = String(data: data, encoding: .utf8) else {
            throw NSError(domain: "OpenKeyboard", code: 400, userInfo: [NSLocalizedDescriptionKey: "XML file must be valid UTF-8 text"])
        }
        let trimmed = rawText.trimmingCharacters(in: CharacterSet(charactersIn: "\u{FEFF} \t\r\n"))
        guard trimmed.hasPrefix("<") else {
            throw NSError(domain: "OpenKeyboard", code: 400, userInfo: [NSLocalizedDescriptionKey: "File is not valid XML"])
        }
        let prefixUpper = String(trimmed.prefix(2048)).uppercased()
        if prefixUpper.contains("<!DOCTYPE") || prefixUpper.contains("<!ENTITY") {
            throw NSError(domain: "OpenKeyboard", code: 400, userInfo: [NSLocalizedDescriptionKey: "DOCTYPE / ENTITY declarations are not allowed in keymap XML"])
        }

        let parser = OpenXmlParser()
        let xmlParser = XMLParser(data: data)
        xmlParser.delegate = parser
        guard xmlParser.parse() else {
            let reason = xmlParser.parserError?.localizedDescription ?? "Malformed XML syntax"
            throw NSError(domain: "OpenKeyboard", code: 400, userInfo: [NSLocalizedDescriptionKey: reason])
        }

        guard parser.rootTag.caseInsensitiveCompare("Table") == .orderedSame ||
              parser.rootTag.caseInsensitiveCompare("Keymap") == .orderedSame else {
            let found = parser.rootTag.isEmpty ? "none" : parser.rootTag
            throw NSError(domain: "OpenKeyboard", code: 400, userInfo: [NSLocalizedDescriptionKey: "Invalid root element <\(found)> (expected <Table>)"])
        }
        guard parser.hasHeader || parser.hasData else {
            throw NSError(domain: "OpenKeyboard", code: 400, userInfo: [NSLocalizedDescriptionKey: "Keymap XML must contain <Header> or <Data> section"])
        }
        if parser.malformedMapCount > 0 {
            let msg = parser.firstMalformedReason ?? "Found \(parser.malformedMapCount) malformed <Map> rule(s) in XML"
            throw NSError(domain: "OpenKeyboard", code: 400, userInfo: [NSLocalizedDescriptionKey: msg])
        }

        let totalRules = parser.layerMappings.isEmpty
            ? parser.mappings.count
            : parser.layerMappings.values.reduce(0) { $0 + $1.count }
        if totalRules == 0 && parser.language.caseInsensitiveCompare("English") != .orderedSame {
            throw NSError(domain: "OpenKeyboard", code: 400, userInfo: [NSLocalizedDescriptionKey: "Keymap XML contains no valid <Map> rules"])
        }

        guard let parsed = parse(data: data, filename: filename, isBuiltIn: isBuiltIn) else {
            throw NSError(domain: "OpenKeyboard", code: 400, userInfo: [NSLocalizedDescriptionKey: "Invalid XML keymap file"])
        }
        return parsed
    }

    public static func parse(data: Data, filename: String, isBuiltIn: Bool = false) -> ParsedKeymap? {
        let parser = OpenXmlParser()
        let xmlParser = XMLParser(data: data)
        xmlParser.delegate = parser
        if xmlParser.parse() {
            if parser.singleCharBadges.isEmpty && !parser.mappings.isEmpty {
                for (k, v) in parser.mappings where k.count == 1 && parser.singleCharBadges[k] == nil {
                    parser.singleCharBadges[k] = v
                }
            }

            // Auto-detect modifier-based Sanskrit 3rd keys only if layout has no explicit long-press mappings
            if parser.longPressMappings.isEmpty {
                for (k, v) in parser.mappings where k.count == 2 && k.hasSuffix("g") {
                    if let firstChar = k.first, firstChar >= "a" && firstChar <= "z" {
                        let first = String(firstChar)
                        if parser.longPressMappings[first] == nil {
                            parser.longPressMappings[first] = v
                            parser.longPressBadges[first] = parser.singleCharBadges[k] ?? v
                        }
                    }
                }
            }

            let totalRules = parser.layerMappings.isEmpty
                ? parser.mappings.count
                : parser.layerMappings.values.reduce(0) { $0 + $1.count }

            let info = KeymapInfo(
                id: (filename as NSString).deletingPathExtension,
                filename: filename,
                language: parser.language,
                encoding: parser.encoding,
                keyboard: parser.keyboard,
                author: parser.author,
                description: parser.desc,
                isBuiltIn: isBuiltIn,
                ruleCount: totalRules,
                shiftCycle: parser.shiftCycleList,
                smallShiftSymbol: parser.smallShiftSymbol,
                row1Keys: parser.row1Keys,
                row2Keys: parser.row2Keys,
                row3Keys: parser.row3Keys,
                row4Keys: parser.row4Keys,
                r1Size: parser.r1Size,
                r2Size: parser.r2Size,
                r3Size: parser.r3Size,
                r4Size: parser.r4Size
            )
            return ParsedKeymap(
                info: info,
                mappings: parser.mappings,
                singleCharBadges: parser.singleCharBadges,
                layerMappings: parser.layerMappings,
                layerBadges: parser.layerBadges,
                longPressMappings: parser.longPressMappings,
                longPressBadges: parser.longPressBadges
            )
        }
        return nil
    }

    public static func parse(string: String, filename: String, isBuiltIn: Bool = false) -> ParsedKeymap? {
        guard let data = string.data(using: .utf8) else { return nil }
        return parse(data: data, filename: filename, isBuiltIn: isBuiltIn)
    }

    public func parser(_ parser: XMLParser, didStartElement elementName: String, namespaceURI: String?, qualifiedName qName: String?, attributes attributeDict: [String: String] = [:]) {
        currentElement = elementName
        currentText = ""
        if rootTag.isEmpty {
            rootTag = elementName
        }
        if elementName.caseInsensitiveCompare("Header") == .orderedSame {
            hasHeader = true
        } else if elementName.caseInsensitiveCompare("Data") == .orderedSame {
            hasData = true
        }
        if elementName.caseInsensitiveCompare("Character") == .orderedSame {
            hasCharacterTag = true
        } else if elementName.caseInsensitiveCompare("Map") == .orderedSame ||
                  elementName.caseInsensitiveCompare("ThirdKey") == .orderedSame ||
                  elementName.caseInsensitiveCompare("LongPress") == .orderedSame {
            hasCharacterTag = false
            currentLayer = attributeDict["Layer"] ?? attributeDict["layer"] ?? (elementName.caseInsensitiveCompare("ThirdKey") == .orderedSame || elementName.caseInsensitiveCompare("LongPress") == .orderedSame ? "ThirdKey" : "")
            currentThirdKeyAttr = attributeDict["ThirdKey"] ?? attributeDict["thirdKey"] ?? attributeDict["LongPress"] ?? attributeDict["longPress"] ?? ""
            currentThirdDisplayAttr = attributeDict["ThirdDisplay"] ?? attributeDict["thirdDisplay"] ?? attributeDict["LongPressDisplay"] ?? ""
        }
    }

    public func parser(_ parser: XMLParser, foundCharacters string: String) {
        currentText += string
    }

    public func parser(_ parser: XMLParser, didEndElement elementName: String, namespaceURI: String?, qualifiedName qName: String?) {
        let trimmed = currentText.trimmingCharacters(in: .whitespacesAndNewlines)
        switch elementName {
        case "Language":
            if !trimmed.isEmpty { language = trimmed }
        case "Encoding":
            if !trimmed.isEmpty { encoding = trimmed }
        case "Keyboard":
            if !trimmed.isEmpty { keyboard = trimmed }
        case "Author":
            if !trimmed.isEmpty { author = trimmed }
        case "Description":
            if !trimmed.isEmpty { desc = trimmed }
        case "ShiftCycle":
            let parts = trimmed.split(separator: ",").map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }.filter { !$0.isEmpty }
            if !parts.isEmpty { shiftCycleList = parts }
        case "SmallShiftSymbol":
            if !trimmed.isEmpty { smallShiftSymbol = OpenXmlParser.parseDisplayOrChar(trimmed) }
        case "R1", "Row1":
            row1Keys = OpenXmlParser.parseRowKeys(trimmed)
        case "R2", "Row2":
            row2Keys = OpenXmlParser.parseRowKeys(trimmed)
        case "R3", "Row3":
            row3Keys = OpenXmlParser.parseRowKeys(trimmed)
        case "R4", "Row4":
            row4Keys = OpenXmlParser.parseRowKeys(trimmed)
        case "R1Size":
            r1Size = max(0, Int(trimmed) ?? 0)
        case "R2Size":
            r2Size = max(0, Int(trimmed) ?? 0)
        case "R3Size":
            r3Size = max(0, Int(trimmed) ?? 0)
        case "R4Size":
            r4Size = max(0, Int(trimmed) ?? 0)
        case "Character":
            currentCharacterHex = trimmed
        case "Display":
            currentDisplayHex = trimmed
        case "Keys":
            currentKeysHex = trimmed
        case "Layer":
            currentLayer = trimmed
        case "ThirdKey", "LongPress", "Key3":
            currentThirdKeyHex = trimmed
        case "ThirdDisplay", "LongPressDisplay":
            currentThirdDisplayHex = trimmed
        case "Map", "ThirdKey", "LongPress":
            let targetHex = hasCharacterTag ? currentCharacterHex : currentDisplayHex
            let hasValidHexKeys = !currentKeysHex.isEmpty && currentKeysHex.count % 2 == 0 && currentKeysHex.allSatisfy({ $0.isHexDigit })
            if hasValidHexKeys && (hasCharacterTag || !targetHex.isEmpty) {
                let keyStr = OpenXmlParser.hexToKeys(currentKeysHex)
                let charStr = OpenXmlParser.parseDisplayOrChar(targetHex)
                let displayStr = !currentDisplayHex.isEmpty ? OpenXmlParser.parseDisplayOrChar(currentDisplayHex) : charStr

                let effectiveLayer = !currentLayer.isEmpty ? currentLayer : language
                let isThirdKeyLayer = effectiveLayer.caseInsensitiveCompare("LongPress") == .orderedSame ||
                                      effectiveLayer.caseInsensitiveCompare("ThirdKey") == .orderedSame ||
                                      effectiveLayer.caseInsensitiveCompare("3rdKey") == .orderedSame ||
                                      effectiveLayer.caseInsensitiveCompare("Key3") == .orderedSame

                if isThirdKeyLayer {
                    let lower = keyStr.lowercased()
                    let upper = keyStr.uppercased()
                    longPressMappings[lower] = charStr
                    longPressMappings[upper] = charStr
                    longPressBadges[lower] = displayStr
                    longPressBadges[upper] = displayStr
                } else {
                    var layerMap = layerMappings[effectiveLayer] ?? [:]
                    layerMap[keyStr] = charStr
                    layerMappings[effectiveLayer] = layerMap

                    if keyStr.count == 1 {
                        var layerBadgeMap = layerBadges[effectiveLayer] ?? [:]
                        if layerBadgeMap[keyStr] == nil {
                            layerBadgeMap[keyStr] = displayStr
                            layerBadges[effectiveLayer] = layerBadgeMap
                        }
                    }

                    if effectiveLayer.caseInsensitiveCompare(language) == .orderedSame ||
                       effectiveLayer.caseInsensitiveCompare("default") == .orderedSame ||
                       effectiveLayer.caseInsensitiveCompare("base") == .orderedSame ||
                       effectiveLayer.isEmpty {
                        mappings[keyStr] = charStr
                        if keyStr.count == 1 {
                            if singleCharBadges[keyStr] == nil {
                                singleCharBadges[keyStr] = displayStr
                            }
                            if let first = keyStr.first, first >= "A" && first <= "Z",
                               let scalar = charStr.unicodeScalars.first, scalar.value > 127 {
                                let lowerKey = keyStr.lowercased()
                                if longPressMappings[lowerKey] == nil {
                                    longPressMappings[lowerKey] = charStr
                                    longPressBadges[lowerKey] = displayStr
                                }
                            }
                        }
                    }
                }

                let thirdHex = !currentThirdKeyHex.isEmpty ? currentThirdKeyHex : currentThirdKeyAttr
                if !thirdHex.isEmpty {
                    let thirdChar = OpenXmlParser.parseDisplayOrChar(thirdHex)
                    let thirdDispHex = !currentThirdDisplayHex.isEmpty ? currentThirdDisplayHex : currentThirdDisplayAttr
                    let thirdDisp = !thirdDispHex.isEmpty ? OpenXmlParser.parseDisplayOrChar(thirdDispHex) : thirdChar
                    let lower = keyStr.lowercased()
                    let upper = keyStr.uppercased()
                    longPressMappings[lower] = thirdChar
                    longPressMappings[upper] = thirdChar
                    longPressBadges[lower] = thirdDisp
                    longPressBadges[upper] = thirdDisp
                }
            } else {
                malformedMapCount += 1
                if firstMalformedReason == nil {
                    firstMalformedReason = !hasValidHexKeys
                        ? "Invalid hex <Keys> value '\(currentKeysHex)'"
                        : "Malformed <\(elementName)> entry missing <Character>/<Display>"
                }
            }
            currentCharacterHex = ""
            hasCharacterTag = false
            currentDisplayHex = ""
            currentKeysHex = ""
            currentLayer = ""
            currentThirdKeyHex = ""
            currentThirdDisplayHex = ""
            currentThirdKeyAttr = ""
            currentThirdDisplayAttr = ""
        default:
            break
        }
        currentElement = ""
    }

    private static func parseRowKeys(_ raw: String) -> [String] {
        let trimmed = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        if trimmed.isEmpty { return [] }
        if trimmed.contains(where: { $0.isWhitespace }) {
            return trimmed.split(whereSeparator: { $0.isWhitespace }).map(String.init)
        }
        return trimmed.map { String($0) }
    }

    public static func hexToKeys(_ hex: String) -> String {
        var str = ""
        var idx = hex.startIndex
        while idx < hex.endIndex {
            let nextIdx = hex.index(idx, offsetBy: 2, limitedBy: hex.endIndex) ?? hex.endIndex
            let sub = String(hex[idx..<nextIdx])
            if let code = UInt32(sub, radix: 16), let scalar = UnicodeScalar(code) {
                str.append(Character(scalar))
            }
            idx = nextIdx
        }
        return str
    }

    public static func parseDisplayOrChar(_ hexOrLiteral: String) -> String {
        let trimmed = hexOrLiteral.trimmingCharacters(in: .whitespacesAndNewlines)
        if trimmed.count >= 2 && trimmed.count % 2 == 0 && trimmed.allSatisfy({ $0.isHexDigit }) {
            let parsed = hexToChar(trimmed)
            if !parsed.isEmpty { return parsed }
        }
        return trimmed
    }

    public static func hexToChar(_ hex: String) -> String {
        var str = ""
        let step = (hex.count % 4 == 0) ? 4 : 2
        var idx = hex.startIndex
        while idx < hex.endIndex {
            let nextIdx = hex.index(idx, offsetBy: step, limitedBy: hex.endIndex) ?? hex.endIndex
            let sub = String(hex[idx..<nextIdx])
            if let code = UInt32(sub, radix: 16), let scalar = UnicodeScalar(code) {
                str.append(Character(scalar))
            }
            idx = nextIdx
        }
        return str
    }
}
