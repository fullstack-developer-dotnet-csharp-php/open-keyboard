using System.Text;

namespace OpenTamilKeyboardWindows;

public readonly record struct EngineResult(int DeleteCount, string InsertText, string CurrentBuffer);

public sealed class OpenKeyboardEngine
{
    private sealed class TrieNode
    {
        public Dictionary<char, TrieNode> Children { get; } = [];
        public string? MappedValue { get; set; }
    }

    private readonly record struct HistoryEntry(string Buffer, string Output);

    private readonly TrieNode _rootDefault = new();
    private readonly Dictionary<string, TrieNode> _layerRoots = new(StringComparer.Ordinal);
    private readonly StringBuilder _buffer = new();
    private string _lastOutput = "";
    private readonly LinkedList<HistoryEntry> _history = new();
    private readonly object _lock = new();

    public ParsedKeymap ParsedKeymap { get; }

    public OpenKeyboardEngine(ParsedKeymap parsedKeymap)
    {
        ParsedKeymap = parsedKeymap;
        BuildTries();
    }

    private void BuildTries()
    {
        foreach (var (keySeq, target) in ParsedKeymap.Mappings)
            InsertIntoTrie(_rootDefault, keySeq, target);

        foreach (var (layerName, map) in ParsedKeymap.LayerMappings)
        {
            var root = new TrieNode();
            _layerRoots[layerName] = root;
            foreach (var (keySeq, target) in map)
                InsertIntoTrie(root, keySeq, target);
        }
    }

    private static void InsertIntoTrie(TrieNode root, string keySeq, string target)
    {
        var curr = root;
        foreach (var ch in keySeq)
        {
            if (!curr.Children.TryGetValue(ch, out var next))
            {
                next = new TrieNode();
                curr.Children[ch] = next;
            }
            curr = next;
        }
        curr.MappedValue = target;
    }

    private void PushHistory(string buf, string output)
    {
        if (output.Length == 0) return;
        if (_history.Count >= 16)
            _history.RemoveFirst();
        _history.AddLast(new HistoryEntry(buf, output));
    }

    private bool RestorePreviousIfMapped()
    {
        if (_history.Last is { Value: var prev } && prev.Buffer.Length > 0)
        {
            _history.RemoveLast();
            _buffer.Clear();
            _buffer.Append(prev.Buffer);
            _lastOutput = prev.Output;
            return true;
        }
        return false;
    }

    private TrieNode GetRootForLayer(string layer)
    {
        if (_layerRoots.TryGetValue(layer, out var root))
            return root;
        return _rootDefault;
    }

    public EngineResult HandleKeyPress(char ch, string layer = "Base")
    {
        lock (_lock)
        {
            if (layer.Equals("CapsEnglish", StringComparison.OrdinalIgnoreCase) && !_layerRoots.ContainsKey("CapsEnglish"))
            {
                Reset();
                return new EngineResult(0, char.ToUpperInvariant(ch).ToString(), "");
            }
            if (layer.Equals("SmallEnglish", StringComparison.OrdinalIgnoreCase) && !_layerRoots.ContainsKey("SmallEnglish"))
            {
                Reset();
                return new EngineResult(0, char.ToLowerInvariant(ch).ToString(), "");
            }

            var root = GetRootForLayer(layer);
            var candidate = _buffer.ToString() + ch;
            if (HasPrefix(root, candidate))
            {
                _buffer.Append(ch);
                var match = GetExactMatch(root, _buffer.ToString());
                if (match is not null)
                {
                    var deleteCount = _lastOutput.Length;
                    _lastOutput = match;
                    return new EngineResult(deleteCount, match, _buffer.ToString());
                }
                return new EngineResult(0, "", _buffer.ToString());
            }

            var oldBuffer = _buffer.ToString();
            var oldOutput = _lastOutput;
            if (oldBuffer.Length > 0 && oldOutput.Length > 0)
                PushHistory(oldBuffer, oldOutput);

            _buffer.Clear();
            _lastOutput = "";

            var charStr = ch.ToString();
            if (HasPrefix(root, charStr))
            {
                _buffer.Append(ch);
                var match = GetExactMatch(root, charStr);
                if (match is not null)
                {
                    _lastOutput = match;
                    return new EngineResult(0, match, _buffer.ToString());
                }
                return new EngineResult(0, "", _buffer.ToString());
            }

            var fallback = layer.Equals("CapsEnglish", StringComparison.OrdinalIgnoreCase)
                ? char.ToUpperInvariant(ch).ToString()
                : layer.Equals("SmallEnglish", StringComparison.OrdinalIgnoreCase)
                    ? char.ToLowerInvariant(ch).ToString()
                    : charStr;

            if (char.IsWhiteSpace(ch))
                _history.Clear();
            else
                PushHistory("", fallback);

            return new EngineResult(0, fallback, "");
        }
    }

    public EngineResult HandleThirdKey(char ch)
    {
        lock (_lock)
        {
            var third = GetLongPressChar(ch);
            if (third is null)
                return HandleKeyPress(char.ToUpperInvariant(ch), "CapsEnglish");

            // Push current composition so Backspace works smoothly
            var seq = FindKeySequenceForOutput(third);
            if (seq is not null)
            {
                SetBufferAndOutput(seq, third, pushPrevious: true);
            }
            else
            {
                if (_buffer.Length > 0 && _lastOutput.Length > 0)
                    PushHistory(_buffer.ToString(), _lastOutput);
                _buffer.Clear();
                _lastOutput = "";
                PushHistory("", third);
            }
            return new EngineResult(0, third, _buffer.ToString());
        }
    }

    public bool BackspaceAsUndo { get; set; } = true;

    public EngineResult? TryHandleCommitKey(char commitChar, string layer = "Base")
    {
        lock (_lock)
        {
            if (_buffer.Length == 0) return null;
            var root = GetRootForLayer(layer);
            var candidate = _buffer.ToString() + commitChar;
            var match = GetExactMatch(root, candidate);
            if (match is null)
            {
                Reset();
                return null;
            }
            var deleteCount = _lastOutput.Length;
            Reset();
            return new EngineResult(deleteCount, match, "");
        }
    }

    public EngineResult HandleBackspace(string layer = "Base")
    {
        lock (_lock)
        {
            if (!BackspaceAsUndo ||
                layer.Equals("CapsEnglish", StringComparison.OrdinalIgnoreCase) ||
                layer.Equals("SmallEnglish", StringComparison.OrdinalIgnoreCase))
            {
                Reset();
                return new EngineResult(1, "", "");
            }

            var root = GetRootForLayer(layer);
            if (_buffer.Length > 0)
            {
                var deleteCount = _lastOutput.Length;
                _buffer.Length -= 1;
                if (_buffer.Length > 0)
                {
                    var match = GetExactMatch(root, _buffer.ToString());
                    if (match is null && deleteCount > 0)
                    {
                        _buffer.Clear();
                        _lastOutput = "";
                        RestorePreviousIfMapped();
                        return new EngineResult(deleteCount, "", _buffer.ToString());
                    }
                    _lastOutput = match ?? "";
                    return new EngineResult(deleteCount, _lastOutput, _buffer.ToString());
                }

                _lastOutput = "";
                var restored = RestorePreviousIfMapped();
                var effectiveDelete = deleteCount > 0 ? deleteCount : (restored ? 0 : 1);
                return new EngineResult(effectiveDelete, "", _buffer.ToString());
            }

            if (_history.Last is { Value: var prev })
            {
                _history.RemoveLast();
                var deleteCount = Math.Max(prev.Output.Length, 1);
                if (prev.Buffer.Length == 0)
                {
                    RestorePreviousIfMapped();
                }
                else
                {
                    _buffer.Clear();
                    _buffer.Append(prev.Buffer);
                    _lastOutput = prev.Output;
                }
                return new EngineResult(deleteCount, "", _buffer.ToString());
            }

            return new EngineResult(1, "", "");
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _buffer.Clear();
            _lastOutput = "";
            _history.Clear();
        }
    }

    public void SetBufferAndOutput(string keySeq, string output, bool pushPrevious = false)
    {
        lock (_lock)
        {
            if (pushPrevious)
            {
                if (_buffer.Length > 0 && _lastOutput.Length > 0)
                    PushHistory(_buffer.ToString(), _lastOutput);
            }
            else
            {
                _history.Clear();
            }
            _buffer.Clear();
            _buffer.Append(keySeq);
            _lastOutput = output;
        }
    }

    public string? FindKeySequenceForOutput(string output, string layer = "Base")
    {
        var map = _layerRoots.ContainsKey(layer) ? ParsedKeymap.LayerMappings[layer] : ParsedKeymap.Mappings;
        var best = map.Where(kv => kv.Value == output).OrderBy(kv => kv.Key.Length).Select(kv => kv.Key).FirstOrDefault();
        if (best is not null) return best;
        return ParsedKeymap.Mappings.Where(kv => kv.Value == output).OrderBy(kv => kv.Key.Length).Select(kv => kv.Key).FirstOrDefault();
    }

    public string? GetLongPressChar(char key)
    {
        if (ParsedKeymap.LongPressMappings.TryGetValue(key.ToString(), out var direct))
            return direct;
        return ParsedKeymap.LongPressMappings.TryGetValue(char.ToLowerInvariant(key).ToString(), out var lower)
            ? lower
            : null;
    }

    private static bool HasPrefix(TrieNode root, string prefix)
    {
        var curr = root;
        foreach (var ch in prefix)
        {
            if (!curr.Children.TryGetValue(ch, out var next))
                return false;
            curr = next;
        }
        return true;
    }

    private static string? GetExactMatch(TrieNode root, string seq)
    {
        var curr = root;
        foreach (var ch in seq)
        {
            if (!curr.Children.TryGetValue(ch, out var next))
                return null;
            curr = next;
        }
        return curr.MappedValue;
    }
}
