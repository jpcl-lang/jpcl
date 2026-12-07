// Writer.cs
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;

namespace Jpcl;

internal sealed class Writer(StringifyOptions options)
{
    private static readonly Regex BareKey = new(@"\A[A-Za-z0-9_][A-Za-z0-9_-]*\z");
    private static readonly Comparer<string> KeyOrder = Comparer<string>.Create(CompareKeys);
    private readonly HashSet<object> active = new(ReferenceEqualityComparer.Instance);

    public string Document(IReadOnlyDictionary<string, object?> document)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(options.Indent);
        ArgumentOutOfRangeException.ThrowIfNegative(options.Width);

        List<string> preamble = [];
        List<string> blocks = [];
        return Guard(document, 0, () =>
        {
            foreach (var (key, value) in Entries(document))
            {
                if (value is IReadOnlyDictionary<string, object?> section)
                {
                    string header = $"[{Key(key)}]";
                    string[] entries = Guard(section, 0, () => EntryLines(section, 0, 0));
                    blocks.Add(entries.Length == 0 ? header : header + "\n" + string.Join("\n", entries));
                }
                else
                    preamble.Add(Entry(key, value, 0, 0));
            }

            if (preamble.Count > 0)
                blocks.Insert(0, string.Join("\n", preamble));
            return blocks.Count == 0 ? "" : string.Join("\n\n", blocks) + "\n";
        });
    }

    private IEnumerable<KeyValuePair<string, object?>> Entries(IReadOnlyDictionary<string, object?> mapping) =>
        options.SortKeys ? mapping.OrderBy(pair => pair.Key, KeyOrder) : mapping;

    private static int CompareKeys(string? left, string? right)
    {
        var leftRunes = left.AsSpan().EnumerateRunes();
        var rightRunes = right.AsSpan().EnumerateRunes();
        while (leftRunes.MoveNext())
        {
            if (!rightRunes.MoveNext())
                return 1;

            int difference = leftRunes.Current.Value.CompareTo(rightRunes.Current.Value);
            if (difference != 0)
                return difference;
        }
        return rightRunes.MoveNext() ? -1 : 0;
    }

    private string[] EntryLines(IReadOnlyDictionary<string, object?> mapping, int level, int depth) =>
        Entries(mapping).Select(pair => Entry(pair.Key, pair.Value, level, depth)).ToArray();

    private string Entry(string key, object? value, int level, int depth)
    {
        string prefix = $"{Pad(level)}{Key(key)}:";
        if (value is null)
            return prefix;

        string rendered = Render(value, level, Columns(prefix) + 1, depth);
        return $"{prefix} {rendered}";
    }

    private string Render(object? value, int level, int column, int depth) => value switch
    {
        null => "null",
        bool boolean => boolean ? "true" : "false",
        string literal => Quote(literal),
        double floating => Numbers.FormatFloat(floating),
        float floating => Numbers.FormatFloat(floating),
        sbyte or byte or short or ushort or int or uint or long or ulong or Int128 or UInt128 or BigInteger
            => ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture),
        IReadOnlyDictionary<string, object?> mapping => Object(mapping, level, depth + 1),
        IList items when items is not byte[] => Array(items, level, column, depth + 1),
        _ => throw new JpEncodeException($"value of type '{value.GetType().Name}' is not serialisable to .jp"),
    };

    private string Object(IReadOnlyDictionary<string, object?> mapping, int level, int depth) =>
        Guard(mapping, depth, () =>
        {
            string[] entries = EntryLines(mapping, level + 1, depth);
            return entries.Length == 0 ? "{}" : "{\n" + string.Join(",\n", entries) + "\n" + Pad(level) + "}";
        });

    private string Array(IList items, int level, int column, int depth) =>
        Guard(items, depth, () =>
        {
            if (items.Count == 0)
                return "[]";
            string[] parts = items.Cast<object?>().Select(item => Render(item, level + 1, column, depth)).ToArray();
            string inline = "[" + string.Join(", ", parts) + "]";
            if (!inline.Contains('\n') && column + Columns(inline) <= options.Width)
                return inline;

            string pad = Pad(level + 1);
            return "[\n" + string.Join(",\n", parts.Select(part => pad + part)) + "\n" + Pad(level) + "]";
        });

    private TResult Guard<TResult>(object container, int depth, Func<TResult> render)
    {
        if (depth > Parser.MaxDepth)
            throw new JpEncodeException($"nesting deeper than {Parser.MaxDepth} levels");
        if (!active.Add(container))
            throw new JpEncodeException("circular reference detected");

        try
        {
            return render();
        }
        finally
        {
            active.Remove(container);
        }
    }

    private string Key(string key) => BareKey.IsMatch(key) ? key : Quote(key);
    private string Pad(int level) => new(' ', checked(options.Indent * level));
    private static int Columns(string value) => value.EnumerateRunes().Count();

    private string Quote(string value)
    {
        StringBuilder result = new("\"");
        for (int index = 0; index < value.Length;)
        {
            if (!Rune.TryGetRuneAt(value, index, out Rune rune))
                throw new JpEncodeException("string contains an unpaired Unicode surrogate");

            string? escape = rune.Value switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\b' => "\\b",
                '\f' => "\\f",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                _ => null,
            };
            if (escape is not null)
                result.Append(escape);
            else if (rune.Value < 0x20 || rune.Value == 0x7F || (options.EnsureAscii && rune.Value > 0x7E))
            {
                foreach (char unit in value.AsSpan(index, rune.Utf16SequenceLength))
                    result.Append("\\u").Append(((int)unit).ToString("x4", CultureInfo.InvariantCulture));
            }
            else
                result.Append(value.AsSpan(index, rune.Utf16SequenceLength));

            index += rune.Utf16SequenceLength;
        }
        return result.Append('"').ToString();
    }
}
