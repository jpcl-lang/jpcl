// LexerTest.java
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

package gay.doughmination.jpcl;

import static org.junit.jupiter.api.Assertions.assertEquals;

import java.math.BigInteger;

import org.junit.jupiter.api.Test;

class LexerTest {
    @Test
    void bareTokens() {
        assertEquals(Value.Null.INSTANCE, Lexer.interpretBare("   "));
        assertEquals(Value.of(true), Lexer.interpretBare("True"));
        assertEquals(Value.Null.INSTANCE, Lexer.interpretBare("None"));
        assertEquals(Value.of(1000), Lexer.interpretBare("1_000"));
        assertEquals(Value.of(-255), Lexer.interpretBare("-0xff"));
        assertEquals(Value.of(493), Lexer.interpretBare("0o755"));
        assertEquals(Value.of(5), Lexer.interpretBare("0b_101"));
        assertEquals(Value.of(0.5), Lexer.interpretBare(".5"));
        assertEquals(Value.of(5.0), Lexer.interpretBare("5."));
        assertEquals(Value.of(1e-7), Lexer.interpretBare("1e-7"));
        assertEquals(Value.of(Double.NaN), Lexer.interpretBare("-NaN"));
        assertEquals(Value.of(Double.NEGATIVE_INFINITY), Lexer.interpretBare("-Infinity"));
        assertEquals(Value.of("12abc"), Lexer.interpretBare("12abc"));
        assertEquals(Value.of("1__0"), Lexer.interpretBare("1__0"));
        assertEquals(Value.of("0x"), Lexer.interpretBare("0x"));
        assertEquals(Value.of("0xf_"), Lexer.interpretBare("0xf_"));
        assertEquals(Value.of("#8496AD"), Lexer.interpretBare("#8496AD"));
        assertEquals(Value.of(111111111111111111L), Lexer.interpretBare("111111111111111111"));
    }

    @Test
    void integersBeyond128Bits() {
        BigInteger largest = BigInteger.ONE.shiftLeft(127).subtract(BigInteger.ONE);
        assertEquals(Value.of(largest), Lexer.interpretBare(largest.toString()));
        assertEquals(Value.of(largest.negate().subtract(BigInteger.ONE)), Lexer.interpretBare("-" + largest.add(BigInteger.ONE)));

        String tooBig = largest.add(BigInteger.ONE).toString();
        assertEquals(Value.of(Double.parseDouble(tooBig)), Lexer.interpretBare(tooBig));

        String radixTooBig = "0x" + "f".repeat(33);
        assertEquals(Value.of(radixTooBig), Lexer.interpretBare(radixTooBig));
    }

    @Test
    void trimMatchesPython() {
        assertEquals("x y", Lexer.trimSpace("　 \tx y \u0085\n"));
        assertEquals("é", Lexer.trimSpace("é"));
        assertEquals("", Lexer.trimSpace("   "));
    }

    @Test
    void reprMatchesPython() {
        assertEquals("'prefix'", Lexer.repr("prefix"));
        assertEquals("\"it's\"", Lexer.repr("it's"));
        assertEquals("'a\\tb\\x01'", Lexer.repr("a\tb\u0001"));
    }
}
