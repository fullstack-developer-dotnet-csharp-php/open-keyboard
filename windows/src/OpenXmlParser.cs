using System.Globalization;
using System.Text;
using System.Xml;

namespace OpenTamilKeyboardWindows;

public sealed record KeymapInfo(
    string Filename,
    string Language,
    string Encoding,
    string Keyboard,
    string Author,
    string Description,
    IReadOnlyList<string> ShiftCycle,
    int RuleCount,
    bool IsBuiltIn
);

public sealed record ParsedKeymap(
    KeymapInfo Info,
    Dictionary<string, string> Mappings,
    Dictionary<string, string> SingleCharBadges,
    Dictionary<string, Dictionary<string, string>> LayerMappings,
    Dictionary<string, Dictionary<string, string>> LayerBadges,
    Dictionary<string, string> LongPressMappings,
    Dictionary<string, string> LongPressBadges
);

public static class OpenXmlParser
{
    public static ParsedKeymap Parse(string xmlContent, string filename = "custom.xml", bool isBuiltIn = false)
    {
        return ParseInternal(xmlContent, filename, isBuiltIn, strictValidation: false);
    }

    public static ParsedKeymap ValidateAndParse(byte[] bytes, string filename = "custom.xml", bool isBuiltIn = false)
    {
        if (bytes.Length == 0)
            throw new ArgumentException("XML file is empty.");
        const int maxBytes = 5 * 1024 * 1024;
        if (bytes.Length > maxBytes)
            throw new ArgumentException("XML file exceeds the 5 MB limit.");

        var xmlContent = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        if (string.IsNullOrEmpty(xmlContent) || !xmlContent.StartsWith('<'))
            throw new ArgumentException("File is not valid XML.");

        var prefix = xmlContent.Length > 2048 ? xmlContent[..2048].ToUpperInvariant() : xmlContent.ToUpperInvariant();
        if (prefix.Contains("<!DOCTYPE", StringComparison.Ordinal) || prefix.Contains("<!ENTITY", StringComparison.Ordinal))
            throw new ArgumentException("DOCTYPE / ENTITY declarations are not allowed in keymap XML.");

        return ParseInternal(xmlContent, filename, isBuiltIn, strictValidation: true);
    }

    private static ParsedKeymap ParseInternal(string xmlContent, string filename, bool isBuiltIn, bool strictValidation)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            XmlResolver = null,
        };

        var rootTag = "";
        var hasHeader = false;
        var hasData = false;
        var malformedCount = 0;
        string? firstMalformedReason = null;

        var language = "Universal";
        var encoding = "Unicode";
        var keyboard = Path.GetFileNameWithoutExtension(filename);
        var author = "Open Tamil Keyboard";
        var description = "";
        var shiftCycle = new List<string> { "Base", "CapsEnglish", "SmallEnglish" };

        var mappings = new Dictionary<string, string>(StringComparer.Ordinal);
        var singleCharBadges = new Dictionary<string, string>(StringComparer.Ordinal);
        var layerMappings = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        var layerBadges = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        var longPressMappings = new Dictionary<string, string>(StringComparer.Ordinal);
        var longPressBadges = new Dictionary<string, string>(StringComparer.Ordinal);

        var currentTag = "";
        var inMap = false;
        var hasCharacterTag = false;
        var currentCharHex = "";
        var currentDisplayHex = "";
        var currentKeysHex = "";
        var currentLayer = "";
        var currentThirdKeyHex = "";
        var currentThirdDisplayHex = "";
        var currentThirdKeyAttr = "";
        var currentThirdDisplayAttr = "";

        using (var sr = new StringReader(xmlContent))
        using (var reader = XmlReader.Create(sr, settings))
        {
            while (reader.Read())
            {
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element:
                        currentTag = reader.Name;
                        if (rootTag.Length == 0)
                            rootTag = currentTag;

                        if (currentTag.Equals("Header", StringComparison.OrdinalIgnoreCase))
                            hasHeader = true;
                        else if (currentTag.Equals("Data", StringComparison.OrdinalIgnoreCase))
                            hasData = true;
                        else if (currentTag.Equals("Character", StringComparison.OrdinalIgnoreCase))
                            hasCharacterTag = true;
                        else if (IsMapElement(currentTag))
                        {
                            inMap = true;
                            hasCharacterTag = false;
                            currentCharHex = "";
                            currentDisplayHex = "";
                            currentKeysHex = "";
                            currentThirdKeyHex = "";
                            currentThirdDisplayHex = "";
                            currentLayer = reader.GetAttribute("Layer")
                                ?? reader.GetAttribute("layer")
                                ?? (currentTag.Equals("Map", StringComparison.OrdinalIgnoreCase) ? "" : "ThirdKey");
                            currentThirdKeyAttr = reader.GetAttribute("ThirdKey")
                                ?? reader.GetAttribute("thirdKey")
                                ?? reader.GetAttribute("LongPress")
                                ?? reader.GetAttribute("longPress")
                                ?? "";
                            currentThirdDisplayAttr = reader.GetAttribute("ThirdDisplay")
                                ?? reader.GetAttribute("thirdDisplay")
                                ?? reader.GetAttribute("LongPressDisplay")
                                ?? "";

                            if (reader.IsEmptyElement)
                                FinalizeMap();
                        }
                        break;

                    case XmlNodeType.Text:
                        var text = reader.Value.Trim();
                        if (text.Length == 0) break;
                        switch (currentTag)
                        {
                            case "Language": language = text; break;
                            case "Encoding": encoding = text; break;
                            case "Keyboard": keyboard = text; break;
                            case "Author": author = text; break;
                            case "Description": description = text; break;
                            case "ShiftCycle":
                                var parts = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                                if (parts.Length > 0) shiftCycle = [.. parts];
                                break;
                            case "Character": currentCharHex = text; break;
                            case "Display": currentDisplayHex = text; break;
                            case "Keys": currentKeysHex = text; break;
                            case "Layer": currentLayer = text; break;
                            case "ThirdKey":
                            case "LongPress":
                            case "Key3":
                                currentThirdKeyHex = text;
                                break;
                            case "ThirdDisplay":
                            case "LongPressDisplay":
                                currentThirdDisplayHex = text;
                                break;
                        }
                        break;

                    case XmlNodeType.EndElement:
                        if (inMap && IsMapElement(reader.Name))
                            FinalizeMap();
                        break;
                }
            }
        }

        void FinalizeMap()
        {
            inMap = false;
            var targetHex = hasCharacterTag ? currentCharHex : currentDisplayHex;
            if (currentKeysHex.Length > 0 && (hasCharacterTag || targetHex.Length > 0))
            {
                try
                {
                    if (strictValidation && currentKeysHex.Length % 2 != 0)
                        throw new ArgumentException($"Invalid hex <Keys> value '{currentKeysHex}'.");

                    var keyStr = HexToKeyString(currentKeysHex);
                    var charStr = ParseDisplayOrChar(targetHex);
                    var displayStr = currentDisplayHex.Length > 0 ? ParseDisplayOrChar(currentDisplayHex) : charStr;

                    var effectiveLayer = currentLayer.Length > 0 ? currentLayer : language;
                    var isThirdKey = effectiveLayer.Equals("LongPress", StringComparison.OrdinalIgnoreCase)
                        || effectiveLayer.Equals("ThirdKey", StringComparison.OrdinalIgnoreCase)
                        || effectiveLayer.Equals("3rdKey", StringComparison.OrdinalIgnoreCase)
                        || effectiveLayer.Equals("Key3", StringComparison.OrdinalIgnoreCase);

                    if (isThirdKey)
                    {
                        var lower = keyStr.ToLowerInvariant();
                        var upper = keyStr.ToUpperInvariant();
                        longPressMappings[lower] = charStr;
                        longPressMappings[upper] = charStr;
                        longPressBadges[lower] = displayStr;
                        longPressBadges[upper] = displayStr;
                    }
                    else
                    {
                        if (!layerMappings.TryGetValue(effectiveLayer, out var layerMap))
                        {
                            layerMap = new Dictionary<string, string>(StringComparer.Ordinal);
                            layerMappings[effectiveLayer] = layerMap;
                        }
                        layerMap[keyStr] = charStr;

                        if (keyStr.Length == 1)
                        {
                            if (!layerBadges.TryGetValue(effectiveLayer, out var badgeMap))
                            {
                                badgeMap = new Dictionary<string, string>(StringComparer.Ordinal);
                                layerBadges[effectiveLayer] = badgeMap;
                            }
                            badgeMap.TryAdd(keyStr, displayStr);
                        }

                        if (effectiveLayer.Equals(language, StringComparison.OrdinalIgnoreCase)
                            || effectiveLayer.Equals("default", StringComparison.OrdinalIgnoreCase)
                            || effectiveLayer.Equals("base", StringComparison.OrdinalIgnoreCase)
                            || effectiveLayer.Length == 0)
                        {
                            mappings[keyStr] = charStr;
                            if (keyStr.Length == 1)
                            {
                                singleCharBadges.TryAdd(keyStr, displayStr);
                                if (keyStr[0] is >= 'A' and <= 'Z' && charStr.Length > 0 && charStr[0] > 127)
                                {
                                    var lowerKey = keyStr.ToLowerInvariant();
                                    if (!longPressMappings.ContainsKey(lowerKey))
                                    {
                                        longPressMappings[lowerKey] = charStr;
                                        longPressBadges[lowerKey] = displayStr;
                                    }
                                }
                            }
                        }
                    }

                    var thirdHex = currentThirdKeyHex.Length > 0 ? currentThirdKeyHex : currentThirdKeyAttr;
                    if (thirdHex.Length > 0)
                    {
                        var thirdChar = ParseDisplayOrChar(thirdHex);
                        var thirdDisp = currentThirdDisplayHex.Length > 0
                            ? ParseDisplayOrChar(currentThirdDisplayHex)
                            : (currentThirdDisplayAttr.Length > 0 ? ParseDisplayOrChar(currentThirdDisplayAttr) : thirdChar);
                        var lower = keyStr.ToLowerInvariant();
                        var upper = keyStr.ToUpperInvariant();
                        longPressMappings[lower] = thirdChar;
                        longPressMappings[upper] = thirdChar;
                        longPressBadges[lower] = thirdDisp;
                        longPressBadges[upper] = thirdDisp;
                    }
                }
                catch (Exception ex)
                {
                    malformedCount++;
                    firstMalformedReason ??= $"Malformed <Map> rule: {ex.Message}";
                }
            }
            else if (strictValidation)
            {
                malformedCount++;
                firstMalformedReason ??= "Malformed <Map> entry missing <Keys> or <Character>/<Display>.";
            }

            currentCharHex = "";
            currentDisplayHex = "";
            currentKeysHex = "";
            currentLayer = "";
            currentThirdKeyHex = "";
            currentThirdDisplayHex = "";
            currentThirdKeyAttr = "";
            currentThirdDisplayAttr = "";
            hasCharacterTag = false;
        }

        var totalRules = mappings.Count + longPressMappings.Count;
        if (strictValidation)
        {
            if (!rootTag.Equals("Table", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"Root XML tag must be <Table>, found <{rootTag}>.");
            if (!hasHeader)
                throw new ArgumentException("Missing <Header> section in keymap XML.");
            if (!hasData)
                throw new ArgumentException("Missing <Data> section in keymap XML.");
            if (totalRules == 0)
                throw new ArgumentException(firstMalformedReason ?? "Keymap contains no valid <Map> rules.");
            if (malformedCount > 0 && malformedCount >= totalRules)
                throw new ArgumentException(firstMalformedReason ?? "All <Map> entries in the XML are malformed.");
        }

        var info = new KeymapInfo(filename, language, encoding, keyboard, author, description, shiftCycle, totalRules, isBuiltIn);
        return new ParsedKeymap(info, mappings, singleCharBadges, layerMappings, layerBadges, longPressMappings, longPressBadges);
    }

    private static bool IsMapElement(string name) =>
        name.Equals("Map", StringComparison.OrdinalIgnoreCase)
        || name.Equals("ThirdKey", StringComparison.OrdinalIgnoreCase)
        || name.Equals("LongPress", StringComparison.OrdinalIgnoreCase);

    public static string HexToKeyString(string hex)
    {
        var sb = new StringBuilder(hex.Length / 2);
        for (int i = 0; i + 1 < hex.Length; i += 2)
        {
            var code = int.Parse(hex.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            sb.Append((char)code);
        }
        return sb.ToString();
    }

    public static string ParseDisplayOrChar(string hexOrText)
    {
        if (hexOrText.Length == 0) return "";
        if (hexOrText.Length % 4 == 0 && IsHex(hexOrText))
        {
            var sb = new StringBuilder(hexOrText.Length / 4);
            for (int i = 0; i + 3 < hexOrText.Length; i += 4)
            {
                var cp = int.Parse(hexOrText.AsSpan(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                sb.Append((char)cp);
            }
            return sb.ToString();
        }
        if (hexOrText.Length % 2 == 0 && IsHex(hexOrText))
        {
            return HexToKeyString(hexOrText);
        }
        return hexOrText;
    }

    private static bool IsHex(string s)
    {
        foreach (var ch in s)
        {
            if (!Uri.IsHexDigit(ch)) return false;
        }
        return true;
    }
}
