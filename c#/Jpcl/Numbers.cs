// Numbers.cs
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace Jpcl;

internal static class Numbers
{
    private static readonly Regex DecimalInteger = new(@"\A[+-]?[0-9]+(?:_[0-9]+)*\z");
    private static readonly Regex RadixInteger = new(@"\A[+-]?0(?:[xX](?:_?[0-9a-fA-F])+|[oO](?:_?[0-7])+|[bB](?:_?[01])+)\z");
    private static readonly Regex Float = new(@"\A[+-]?(?:[0-9]+(?:_[0-9]+)*(?:\.(?:[0-9]+(?:_[0-9]+)*)?)?|\.[0-9]+(?:_[0-9]+)*)(?:[eE][+-]?[0-9]+(?:_[0-9]+)*)?\z");

    public static object? Interpret(string token) => token.ToLowerInvariant() switch
    {
        "" or "null" or "none" or "nil" => null,
        "true" => true,
        "false" => false,
        "nan" or "+nan" or "-nan" => double.NaN,
        "inf" or "+inf" or "infinity" or "+infinity" => double.PositiveInfinity,
        "-inf" or "-infinity" => double.NegativeInfinity,
        _ => ParseNumber(token),
    };

    private static object ParseNumber(string token)
    {
        if (DecimalInteger.IsMatch(token))
            return Narrow(BigInteger.Parse(token.Replace("_", ""), CultureInfo.InvariantCulture));
        if (RadixInteger.IsMatch(token))
            return ReadRadix(token);
        if (Float.IsMatch(token))
            return double.Parse(token.Replace("_", ""), CultureInfo.InvariantCulture);
        return token;
    }

    private static object ReadRadix(string token)
    {
        int prefix = token[0] is '+' or '-' ? 1 : 0;
        int radix = char.ToLowerInvariant(token[prefix + 1]) switch
        {
            'x' => 16,
            'o' => 8,
            _ => 2,
        };

        BigInteger result = BigInteger.Zero;
        foreach (char digit in token.AsSpan(prefix + 2))
        {
            if (digit != '_')
            {
                int number = digit <= '9' ? digit - '0' : char.ToLowerInvariant(digit) - 'a' + 10;
                result = result * radix + number;
            }
        }
        return Narrow(token[0] == '-' ? -result : result);
    }

    public static object Narrow(BigInteger value)
    {
        if (value >= long.MinValue && value <= long.MaxValue)
            return (long)value;
        return value;
    }

    public static string FormatFloat(double value)
    {
        if (double.IsNaN(value))
            return "nan";
        if (double.IsPositiveInfinity(value))
            return "inf";
        if (double.IsNegativeInfinity(value))
            return "-inf";
        if (Math.Truncate(value) == value && Math.Abs(value) < 1e16)
            return ((long)value).ToString(CultureInfo.InvariantCulture);

        string shortest = value.ToString("R", CultureInfo.InvariantCulture).ToLowerInvariant();
        if (shortest.Contains('e') || Math.Abs(value) < 1e16)
            return shortest;
        return $"{shortest[0..(value < 0 ? 2 : 1)]}{Fraction(shortest)}e+{shortest.Length - (value < 0 ? 2 : 1)}";
    }

    private static string Fraction(string whole)
    {
        string digits = whole.TrimStart('-')[1..].TrimEnd('0');
        return digits.Length == 0 ? "" : "." + digits;
    }
}
