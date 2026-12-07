// Parser.cs
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace Jpcl;

internal sealed class Parser(string text, ParseOptions options)
{
    internal const int MaxDepth = 200;

    private readonly Lexer lexer = new(text, options.Filename);
    private readonly HashSet<string> sections = new(StringComparer.Ordinal);

    public Dictionary<string, object?> Parse()
    {
        Dictionary<string, object?> root = new(StringComparer.Ordinal);
        var current = root;
        while (true)
        {
            lexer.Skip(newlines: true);
            if (lexer.End)
                return root;
            if (lexer.Peek == '[')
                current = Section(root);
            else
                Entry(current, null, 0);
        }
    }

    private Dictionary<string, object?> Section(Dictionary<string, object?> root)
    {
        int start = lexer.Position++;
        List<string> path = [];
        while (true)
        {
            lexer.Skip(newlines: false);
            if (lexer.AtLineEnd)
                throw lexer.Error("unterminated section header", start);
            if (lexer.Peek == ']' && path.Count == 0)
                throw lexer.Error("section header cannot be empty", start);
            if (lexer.Peek is '"' or '\'')
                path.Add(lexer.Quoted());
            else
            {
                string segment = lexer.Until(".]\r\n").Trim();
                if (segment.Length == 0)
                    throw lexer.Error("section header segment cannot be empty");
                path.Add(segment);
            }

            lexer.Skip(newlines: false);
            if (lexer.Take(']'))
                break;
            if (lexer.Take('.'))
                continue;
            if (lexer.AtLineEnd)
                throw lexer.Error("unterminated section header", start);
            throw lexer.Error($"expected '.' or ']' in section header, found {lexer.Describe()}");
        }

        lexer.Skip(newlines: false);
        if (!lexer.AtLineEnd)
            throw lexer.Error($"unexpected {lexer.Describe()} after section header");

        if (!sections.Add(JsonSerializer.Serialize(path)) && options.DuplicateKeys == DuplicateKeys.Error)
            throw lexer.Error($"section '[{string.Join(".", path)}]' is defined twice", start);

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
                throw lexer.Error(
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
        int start = lexer.Position;
        string key = ReadKey(":,{}[]\"'\r\n");
        lexer.Skip(newlines: false);
        if (!lexer.Take(':'))
            throw lexer.Error($"expected ':' after key {Lexer.Repr(key)}, found {lexer.Describe()}");

        lexer.Skip(newlines: false);
        object? value = lexer.AtLineEnd || lexer.Peek == ',' ? null : Value(depth);
        if (!target.TryAdd(key, value))
        {
            if (options.DuplicateKeys == DuplicateKeys.Error)
                throw lexer.Error($"duplicate key {Lexer.Repr(key)}", start);
            if (options.DuplicateKeys == DuplicateKeys.Last)
                target[key] = value;
        }

        Separator(closing);
    }

    private string ReadKey(string delimiters)
    {
        if (lexer.Peek is '"' or '\'')
            return lexer.Quoted();
        if (lexer.Peek is '}' or ']')
            throw lexer.Error($"unexpected {lexer.Describe()}");
        int start = lexer.Position;
        string key = lexer.Until(delimiters).Trim();
        return key.Length > 0 ? key : throw lexer.Error($"expected a key, found {lexer.Describe()}", start);
    }

    private object? Value(int depth)
    {
        if (lexer.Peek is '{' or '[')
            return Container(depth + 1);
        if (lexer.Peek is '"' or '\'')
            return lexer.Quoted();
        return Numbers.Interpret(lexer.Until(",}]\r\n").Trim());
    }

    private object Container(int depth)
    {
        int start = lexer.Position;
        if (depth > MaxDepth)
            throw lexer.Error($"nesting deeper than {MaxDepth} levels");

        bool isObject = lexer.Take('{');
        if (!isObject)
            lexer.Position++;

        char closing = isObject ? '}' : ']';
        Dictionary<string, object?>? mapping = isObject ? new(StringComparer.Ordinal) : null;
        List<object?>? items = isObject ? null : [];
        while (true)
        {
            lexer.Skip(newlines: true);
            if (lexer.Take(closing))
                return isObject ? (object)mapping! : items!;
            if (lexer.End)
                throw lexer.Error($"unterminated {(isObject ? "object" : "array")}: missing '{closing}'", start);
            if (!isObject && lexer.Peek == '}')
                throw lexer.Error("unterminated array: found '}' before ']'", start);
            if (lexer.Take(','))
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
        lexer.Skip(newlines: false);
        if (lexer.AtLineEnd || lexer.Peek == closing || lexer.Take(','))
            return;
        if (closing is null && lexer.Peek == '[')
            throw lexer.Error("expected a line break before a section header");
        string expected = closing is null ? "',' or a line break" : $"',', a line break or '{closing}'";
        throw lexer.Error($"expected {expected} after value, found {lexer.Describe()}");
    }
}
