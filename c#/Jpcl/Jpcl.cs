// Jpcl.cs
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

using System.Text;

namespace Jpcl;

public enum DuplicateKeys
{
    Error,
    First,
    Last,
}

public sealed record ParseOptions(
    DuplicateKeys DuplicateKeys = DuplicateKeys.Error,
    string? Filename = null
);

public sealed record StringifyOptions(
    int Indent = 2,
    int Width = 88,
    bool SortKeys = false,
    bool EnsureAscii = false
);

public sealed class JpDecodeException : FormatException
{
    public string RawMessage { get; }
    public string? Filename { get; }
    public int Offset { get; }
    public int Line { get; }
    public int Column { get; }

    internal JpDecodeException(
        string message,
        string? filename,
        int offset,
        int line,
        int column,
        string excerpt,
        string padding
    ) : base($"{filename ?? "<string>"}:{line}:{column}: {message}\n    {excerpt}\n    {padding}^")
    {
        RawMessage = message;
        Filename = filename;
        Offset = offset;
        Line = line;
        Column = column;
    }
}

public sealed class JpEncodeException(string message) : InvalidOperationException(message);

public static class Jpcl
{
    public static Dictionary<string, object?> Parse(string text, ParseOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        options ??= new();
        if (!Enum.IsDefined(options.DuplicateKeys))
            throw new ArgumentOutOfRangeException(nameof(options));

        return new Parser(text, options).Parse();
    }

    public static Dictionary<string, object?> Load(string path, ParseOptions? options = null) =>
        Parse(File.ReadAllText(path), (options ?? new()) with { Filename = path });

    public static string Stringify(
        IReadOnlyDictionary<string, object?> document,
        StringifyOptions? options = null
    )
    {
        ArgumentNullException.ThrowIfNull(document);
        return new Writer(options ?? new()).Document(document);
    }

    public static void Save(
        string path,
        IReadOnlyDictionary<string, object?> document,
        StringifyOptions? options = null
    ) => WriteText(path, Stringify(document, options));

    internal static void WriteText(string path, string text)
    {
        string destination = Path.GetFullPath(path);
        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, $".jpcl-{Guid.NewGuid():N}");
        try
        {
            File.WriteAllText(temporary, text, new UTF8Encoding(false, true));
            if (!OperatingSystem.IsWindows() && File.Exists(destination))
                File.SetUnixFileMode(temporary, File.GetUnixFileMode(destination));
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
