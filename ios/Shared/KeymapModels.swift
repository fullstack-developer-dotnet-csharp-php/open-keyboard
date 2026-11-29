import Foundation

public struct KeymapInfo: Identifiable, Codable, Hashable {
    public var id: String
    public var filename: String
    public var language: String
    public var encoding: String
    public var keyboard: String
    public var author: String
    public var description: String
    public var isBuiltIn: Bool
    public var ruleCount: Int
    public var shiftCycle: [String]
    public var smallShiftSymbol: String
    public var row1Keys: [String]?
    public var row2Keys: [String]?
    public var row3Keys: [String]?
    public var row4Keys: [String]?
    public var r1Size: Int
    public var r2Size: Int
    public var r3Size: Int
    public var r4Size: Int

    public var displayName: String {
        return "[\(language)] \(keyboard) (\(encoding)) - \(author)"
    }

    public init(
        id: String,
        filename: String,
        language: String,
        encoding: String,
        keyboard: String,
        author: String,
        description: String,
        isBuiltIn: Bool,
        ruleCount: Int,
        shiftCycle: [String] = ["Base", "CapsEnglish", "SmallEnglish"],
        smallShiftSymbol: String = "★",
        row1Keys: [String]? = nil,
        row2Keys: [String]? = nil,
        row3Keys: [String]? = nil,
        row4Keys: [String]? = nil,
        r1Size: Int = 0,
        r2Size: Int = 0,
        r3Size: Int = 0,
        r4Size: Int = 0
    ) {
        self.id = id
        self.filename = filename
        self.language = language
        self.encoding = encoding
        self.keyboard = keyboard
        self.author = author
        self.description = description
        self.isBuiltIn = isBuiltIn
        self.ruleCount = ruleCount
        self.shiftCycle = shiftCycle
        self.smallShiftSymbol = smallShiftSymbol
        self.row1Keys = row1Keys
        self.row2Keys = row2Keys
        self.row3Keys = row3Keys
        self.row4Keys = row4Keys
        self.r1Size = r1Size
        self.r2Size = r2Size
        self.r3Size = r3Size
        self.r4Size = r4Size
    }
}

public struct KeyMapping {
    public let keySequence: String
    public let targetCharacters: String
    public let displayCharacters: String?
    public let layer: String

    public init(keySequence: String, targetCharacters: String, displayCharacters: String? = nil, layer: String = "Base") {
        self.keySequence = keySequence
        self.targetCharacters = targetCharacters
        self.displayCharacters = displayCharacters
        self.layer = layer
    }
}

public struct EngineResult {
    public let deleteCount: Int
    public let insertText: String
    public let currentBuffer: String

    public init(deleteCount: Int, insertText: String, currentBuffer: String) {
        self.deleteCount = deleteCount
        self.insertText = insertText
        self.currentBuffer = currentBuffer
    }
}
