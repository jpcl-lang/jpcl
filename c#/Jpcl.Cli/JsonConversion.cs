// JsonConversion.cs
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Numerics;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Jpcl;

internal static class JsonConversion
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static Dictionary<string, object?> Parse(string text)
    {
        using var document = JsonDocument.Parse(
            text.TrimStart('\uFEFF'),
            new JsonDocumentOptions { MaxDepth = Parser.MaxDepth + 2 }
        );
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new JsonException("the top level of a .jp document must be an object");

        try
        {
            return ReadObject(document.RootElement);
        }
        catch (InvalidOperationException error)
        {
            throw new JsonException("invalid Unicode in JSON input", error);
        }
    }

    private static object? Read(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => ReadObject(element),
        JsonValueKind.Array => element.EnumerateArray().Select(Read).ToList(),
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => ReadNumber(element),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null,
    };

    private static Dictionary<string, object?> ReadObject(JsonElement element)
    {
        Dictionary<string, object?> result = new(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
            result[property.Name] = Read(property.Value);
        return result;
    }

    private static object ReadNumber(JsonElement element)
    {
        if (BigInteger.TryParse(
            element.GetRawText(),
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out BigInteger integer))
        {
            return Numbers.Narrow(integer);
        }
        return element.GetDouble();
    }

    public static string Render(object? value, int indent, int level = 0) => value switch
    {
        Dictionary<string, object?> mapping => Container(
            "{",
            "}",
            mapping.Select(pair => Serialize(pair.Key) + ": " + Render(pair.Value, indent, level + 1)),
            indent,
            level
        ),
        List<object?> items => Container(
            "[",
            "]",
            items.Select(item => Render(item, indent, level + 1)),
            indent,
            level
        ),
        BigInteger integer => integer.ToString(CultureInfo.InvariantCulture),
        double floating when double.IsNaN(floating) => "NaN",
        double floating when double.IsPositiveInfinity(floating) => "Infinity",
        double floating when double.IsNegativeInfinity(floating) => "-Infinity",
        double floating => Numbers.FormatFloat(floating),
        _ => Serialize(value),
    };

    private static string Serialize(object? value) => JsonSerializer.Serialize(value, JsonOptions);

    private static string Container(string open, string close, IEnumerable<string> values, int indent, int level)
    {
        string[] parts = values.ToArray();
        if (parts.Length == 0)
            return open + close;
        string inner = "\n" + new string(' ', checked(indent * (level + 1)));
        string outer = "\n" + new string(' ', checked(indent * level));
        return open + inner + string.Join("," + inner, parts) + outer + close;
    }
}
