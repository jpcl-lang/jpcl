// Parser.cs

using System.Text.Json;

namespace Jpcl;

internal sealed class Parser(string text, ParseOptions options)
{
    internal const int MaxDepth = 200;

    private readonly Scanner scanner = new(text, options.Filename);
    private readonly HashSet<string> sections = new(StringComparer.Ordinal);

    public Dictionary<string, object?> Parse()
    {
        Dictionary<string, object?> root = new(StringComparer.Ordinal);
        var current = root;
        while (true)
        {
            scanner.Skip(newlines: true);
            if (scanner.End)
                return root;
            if (scanner.Peek == '[')
                current = Section(root);
            else
                Entry(current, null, 0);
        }
    }

    private Dictionary<string, object?> Section(Dictionary<string, object?> root)
    {
        int start = scanner.Position++;
        List<string> path = [];
        while (true)
        {
            scanner.Skip(newlines: false);
            if (scanner.AtLineEnd)
                throw scanner.Error("unterminated section header", start);
            if (scanner.Peek == ']' && path.Count == 0)
                throw scanner.Error("section header cannot be empty", start);
            if (scanner.Peek is '"' or '\'')
                path.Add(scanner.Quoted());
            else
            {
                string segment = scanner.Until(".]\r\n").Trim();
                if (segment.Length == 0)
                    throw scanner.Error("section header segment cannot be empty");
                path.Add(segment);
            }

            scanner.Skip(newlines: false);
            if (scanner.Take(']'))
                break;
            if (scanner.Take('.'))
                continue;
            if (scanner.AtLineEnd)
                throw scanner.Error("unterminated section header", start);
            throw scanner.Error($"expected '.' or ']' in section header, found {scanner.Describe()}");
        }

        scanner.Skip(newlines: false);
        if (!scanner.AtLineEnd)
            throw scanner.Error($"unexpected {scanner.Describe()} after section header");

        if (!sections.Add(JsonSerializer.Serialize(path)) && options.DuplicateKeys == DuplicateKeys.Error)
            throw scanner.Error($"section '[{string.Join(".", path)}]' is defined twice", start);

        var current = root;
        for (int index = 0; index < path.Count; index++)
        {
            string segment = path[index];
            if (!current.TryGetValue(segment, out object? existing))
            {
                existing = new Dictionary<string, object?>(StringComparer.Ordinal);
                current.Add(segment, existing);
            }

            if (existing is not Dictionary<string, object?> child)
                throw scanner.Error(
                    $"cannot open section '[{string.Join(".", path)}]': "
                        + $"'{string.Join(".", path.Take(index + 1))}' is already a non-section value",
                    start
                );
            current = child;
        }

        return current;
    }

    private void Entry(Dictionary<string, object?> target, char? closing, int depth)
    {
        int start = scanner.Position;
        string key = ReadKey(":,{}[]\"'\r\n");
        scanner.Skip(newlines: false);
        if (!scanner.Take(':'))
            throw scanner.Error($"expected ':' after key {Scanner.Repr(key)}, found {scanner.Describe()}");

        scanner.Skip(newlines: false);
        object? value = scanner.AtLineEnd || scanner.Peek == ',' ? null : Value(depth);
        if (!target.TryAdd(key, value))
        {
            if (options.DuplicateKeys == DuplicateKeys.Error)
                throw scanner.Error($"duplicate key {Scanner.Repr(key)}", start);
            if (options.DuplicateKeys == DuplicateKeys.Last)
                target[key] = value;
        }

        Separator(closing);
    }

    private string ReadKey(string delimiters)
    {
        if (scanner.Peek is '"' or '\'')
            return scanner.Quoted();
        if (scanner.Peek is '}' or ']')
            throw scanner.Error($"unexpected {scanner.Describe()}");
        int start = scanner.Position;
        string key = scanner.Until(delimiters).Trim();
        return key.Length > 0 ? key : throw scanner.Error($"expected a key, found {scanner.Describe()}", start);
    }

    private object? Value(int depth)
    {
        if (scanner.Peek is '{' or '[')
            return Container(depth + 1);
        if (scanner.Peek is '"' or '\'')
            return scanner.Quoted();
        return Numbers.Interpret(scanner.Until(",}]\r\n").Trim());
    }

    private object Container(int depth)
    {
        int start = scanner.Position;
        if (depth > MaxDepth)
            throw scanner.Error($"nesting deeper than {MaxDepth} levels");

        bool isObject = scanner.Take('{');
        if (!isObject)
            scanner.Position++;

        char closing = isObject ? '}' : ']';
        Dictionary<string, object?>? mapping = isObject ? new(StringComparer.Ordinal) : null;
        List<object?>? items = isObject ? null : [];
        while (true)
        {
            scanner.Skip(newlines: true);
            if (scanner.Take(closing))
                return isObject ? (object)mapping! : items!;
            if (scanner.End)
                throw scanner.Error($"unterminated {(isObject ? "object" : "array")}: missing '{closing}'", start);
            if (!isObject && scanner.Peek == '}')
                throw scanner.Error("unterminated array: found '}' before ']'", start);
            if (scanner.Take(','))
                continue;

            if (mapping is not null)
                Entry(mapping, closing, depth);
            else
            {
                items!.Add(Value(depth));
                Separator(closing);
            }
        }
    }

    private void Separator(char? closing)
    {
        scanner.Skip(newlines: false);
        if (scanner.AtLineEnd || scanner.Peek == closing || scanner.Take(','))
            return;
        if (closing is null && scanner.Peek == '[')
            throw scanner.Error("expected a line break before a section header");
        string expected = closing is null ? "',' or a line break" : $"',', a line break or '{closing}'";
        throw scanner.Error($"expected {expected} after value, found {scanner.Describe()}");
    }
}
