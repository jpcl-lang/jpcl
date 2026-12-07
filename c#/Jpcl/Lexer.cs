// Lexer.cs
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Text;

namespace Jpcl;

internal sealed class Lexer(string source, string? filename)
{
    private readonly string text = source.TrimStart('\uFEFF');

    public int Position { get; set; }
    public bool End => Position >= text.Length;
    public char? Peek => End ? null : text[Position];
    public bool AtLineEnd => End || IsNewline(Peek) || CommentBreaksLine();

    private static bool IsNewline(char? character) => character is '\r' or '\n';
    private static bool IsInlineSpace(char? character) => character is ' ' or '\t' or '\f' or '\v';
    private bool Starts(string token) => text.AsSpan(Position).StartsWith(token, StringComparison.Ordinal);

    public bool Take(char character)
    {
        if (Peek != character)
            return false;
        Position++;
        return true;
    }

    public void Skip(bool newlines)
    {
        while (!End)
        {
            if (IsInlineSpace(Peek) || (newlines && IsNewline(Peek)))
                Position++;
            else if (Starts("~~"))
            {
                while (!End && !IsNewline(Peek))
                    Position++;
            }
            else if (Starts("~*"))
            {
                int close = BlockEnd();
                if (!newlines && ContainsNewline(close))
                    return;
                Position = close;
            }
            else
                return;
        }
    }

    private int BlockEnd()
    {
        int close = text.IndexOf("*~", Position + 2, StringComparison.Ordinal);
        return close < 0 ? throw Error("unterminated block comment: missing '*~'") : close + 2;
    }

    private bool ContainsNewline(int end) => text.AsSpan(Position, end - Position).IndexOfAny('\r', '\n') >= 0;

    private bool CommentBreaksLine() => Starts("~~") || (Starts("~*") && ContainsNewline(BlockEnd()));

    public string Until(string delimiters)
    {
        int start = Position;
        while (Peek is char character && !delimiters.Contains(character) && !Starts("~~") && !Starts("~*"))
            Position++;
        return text[start..Position];
    }

    public string Quoted()
    {
        int start = Position;
        char quote = text[Position++];
        StringBuilder result = new();
        while (!End && !IsNewline(Peek))
        {
            if (Take(quote))
                return result.ToString();
            if (Take('\\'))
                Escape(result, Position - 1);
            else
                result.Append(text[Position++]);
        }
        throw Error(End ? "unterminated string literal" : @"unterminated string literal (use \n for a line break)", start);
    }

    private void Escape(StringBuilder result, int start)
    {
        if (End)
            throw Error("unterminated escape sequence", start);

        char marker = text[Position++];
        switch (marker)
        {
            case '\r':
                Take('\n');
                goto case '\n';
            case '\n':
                while (IsInlineSpace(Peek))
                    Position++;
                return;
            case 'x':
                result.Append((char)Hex(2, start));
                return;
            case 'u':
            case 'U':
                uint code = Hex(marker == 'u' ? 4 : 8, start);
                string escape = text[start..Position];
                if (marker == 'u' && code is >= 0xD800 and <= 0xDBFF && Starts("\\u"))
                {
                    Position += 2;
                    uint low = Hex(4, start);
                    if (low is < 0xDC00 or > 0xDFFF)
                        throw Error($"'{escape}' is an unpaired surrogate", start);
                    code = 0x10000 + ((code - 0xD800) << 10) + low - 0xDC00;
                }
                if (code > 0x10FFFF)
                    throw Error($"'{escape}' is outside the Unicode range", start);
                if (code is >= 0xD800 and <= 0xDFFF)
                    throw Error($"'{escape}' is an unpaired surrogate", start);
                result.Append(char.ConvertFromUtf32((int)code));
                return;
            default:
                result.Append(marker switch
                {
                    '"' or '\'' or '\\' or '/' => marker,
                    '0' => '\0',
                    'a' => '\a',
                    'b' => '\b',
                    'e' => '\u001B',
                    'f' => '\f',
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    'v' => '\v',
                    _ => throw Error($"invalid escape sequence '\\{marker}'", start),
                });
                return;
        }
    }

    private uint Hex(int width, int start)
    {
        if (text.Length - Position < width || !uint.TryParse(
            text.AsSpan(Position, width),
            NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture,
            out uint code))
        {
            throw Error($"'{text[start..(start + 2)]}' escape needs {width} hex digits", start);
        }

        Position += width;
        return code;
    }

    public string Describe() => Peek switch
    {
        null => "end of file",
        '\r' or '\n' => "end of line",
        char character => Repr(character.ToString()),
    };

    public static string Repr(string value)
    {
        char quote = value.Contains('\'') && !value.Contains('"') ? '"' : '\'';
        StringBuilder result = new();
        result.Append(quote);
        foreach (char character in value)
        {
            if (character == quote || character == '\\')
                result.Append('\\').Append(character);
            else
                result.Append(character switch
                {
                    '\n' => "\\n",
                    '\r' => "\\r",
                    '\t' => "\\t",
                    < ' ' or '\u007F' => $"\\x{(int)character:x2}",
                    _ => character.ToString(),
                });
        }
        return result.Append(quote).ToString();
    }

    public JpDecodeException Error(string message, int? offset = null)
    {
        int position = offset ?? Position;
        int line = 1;
        int column = 1;
        for (int index = 0; index < position; index++)
        {
            char character = text[index];
            if (IsNewline(character))
            {
                if (character == '\r' || index == 0 || text[index - 1] != '\r')
                    line++;
                column = 1;
            }
            else if (!char.IsLowSurrogate(character) || index == 0 || !char.IsHighSurrogate(text[index - 1]))
                column++;
        }
        int lineStart = position;
        while (lineStart > 0 && !IsNewline(text[lineStart - 1]))
            lineStart--;

        int lineEnd = position;
        while (lineEnd < text.Length && !IsNewline(text[lineEnd]))
            lineEnd++;

        StringBuilder padding = new();
        foreach (Rune rune in text[lineStart..position].EnumerateRunes())
            padding.Append(rune.Value == '\t' ? '\t' : ' ');

        return new(message, filename, position, line, column, text[lineStart..lineEnd], padding.ToString());
    }
}
