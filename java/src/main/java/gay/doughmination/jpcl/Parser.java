// Parser.java
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

package gay.doughmination.jpcl;

import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Set;

/** Recursive-descent parser for {@code .jp}; {@code [} opens a section only at the top level. */
final class Parser {
    private final Lexer lexer;
    private final DuplicateKeys duplicateKeys;
    private int depth;

    // Section paths opened by an explicit header, to catch `[a]` twice
    private final Set<List<String>> defined = new HashSet<>();

    private record Entry(
        String key,
        Value value,
        int keyPos
    ) {
    }

    private Parser(String text, ParseOptions options) {
        this.lexer = new Lexer(text);
        this.duplicateKeys = options.duplicateKeys();
    }

    static JPObject parse(String text, ParseOptions options) throws JPDecodeException {
        return new Parser(text, options).document();
    }

    private JPObject document() throws JPDecodeException {
        JPObject root = new JPObject();
        // The open section, as an object inside the root
        JPObject current = root;

        while (true) {
            lexer.skipIgnorable();
            if (lexer.eof()) {
                return root;
            }
            if (lexer.peek() == '[') {
                current = header(root);
                continue;
            }
            Entry entry = entry();
            store(current, entry);
            separator(Lexer.EOF);
        }
    }

    // Sections

    /** Parse {@code [a.b.c]}, open its section, and return it. */
    private JPObject header(JPObject root) throws JPDecodeException {
        int start = lexer.pos;
        lexer.pos++;

        List<String> path = new ArrayList<>();
        boolean pendingDot = false;
        while (true) {
            lexer.skipInline();
            if (lexer.atLineEnd()) {
                throw lexer.errorAt(start, "unterminated section header");
            }
            int unit = lexer.peek();
            if (unit == ']') {
                if (path.isEmpty()) {
                    throw lexer.errorAt(start, "section header cannot be empty");
                }
                if (pendingDot) {
                    throw lexer.errorHere("section header segment cannot be empty");
                }
                lexer.pos++;
                break;
            }
            if (unit == '"' || unit == '\'') {
                path.add(lexer.scanString());
            } else {
                String segment = Lexer.trimSpace(lexer.scanUntil(Lexer.Terminators.HEADER));
                if (segment.isEmpty()) {
                    throw lexer.errorHere("section header segment cannot be empty");
                }
                path.add(segment);
            }

            lexer.skipInline();
            int next = lexer.peek();
            if (next == '.') {
                lexer.pos++;
                pendingDot = true;
                continue;
            }
            if (next == ']') {
                lexer.pos++;
                break;
            }
            if (lexer.atLineEnd()) {
                throw lexer.errorAt(start, "unterminated section header");
            }
            String found = lexer.describeHere();
            throw lexer.errorHere("expected '.' or ']' in section header, found " + found);
        }

        lexer.skipInline();
        if (!lexer.atLineEnd()) {
            String found = lexer.describeHere();
            throw lexer.errorHere("unexpected " + found + " after section header");
        }
        return openSection(root, path, start);
    }

    /** Create or reuse the nested object addressed by {@code path}. */
    private JPObject openSection(
        JPObject root,
        List<String> path,
        int start
    ) throws JPDecodeException {
        boolean fresh = defined.add(List.copyOf(path));
        String joined = String.join(".", path);
        if (!fresh && duplicateKeys == DuplicateKeys.ERROR) {
            throw lexer.errorAt(start, "section '[" + joined + "]' is defined twice");
        }

        JPObject node = root;
        for (int index = 0; index < path.size(); index++) {
            String part = path.get(index);
            if (!node.containsKey(part)) {
                node.put(part, new JPObject());
            }
            if (!(node.get(part).orElseThrow() instanceof JPObject child)) {
                String blocked = String.join(".", path.subList(0, index + 1));
                throw lexer.errorAt(
                    start,
                    "cannot open section '[" + joined + "]': '" + blocked + "' is already a non-section value"
                );
            }
            node = child;
        }
        return node;
    }

    // Entries

    private Entry entry() throws JPDecodeException {
        lexer.skipInline();
        int keyPos = lexer.pos;
        String key = key();

        lexer.skipInline();
        if (lexer.peek() != ':') {
            String found = lexer.describeHere();
            throw lexer.errorHere("expected ':' after key " + Lexer.repr(key) + ", found " + found);
        }
        lexer.pos++;
        return new Entry(key, optionalValue(), keyPos);
    }

    private String key() throws JPDecodeException {
        int unit = lexer.peek();
        if (unit == Lexer.EOF) {
            throw lexer.errorHere("expected a key, found end of file");
        }
        if (unit == '"' || unit == '\'') {
            return lexer.scanString();
        }
        if (unit == '}' || unit == ']') {
            throw lexer.errorHere("unexpected " + lexer.describeHere());
        }
        int start = lexer.pos;
        String key = Lexer.trimSpace(lexer.scanUntil(Lexer.Terminators.KEY));
        if (key.isEmpty()) {
            throw lexer.errorAt(start, "expected a key, found " + lexer.describeHere());
        }
        return key;
    }

    /** The value after a {@code :}, or null when it is empty. */
    private Value optionalValue() throws JPDecodeException {
        lexer.skipInline();
        if (lexer.peek() == ',' || lexer.atLineEnd()) {
            return Value.Null.INSTANCE;
        }
        return value();
    }

    private Value value() throws JPDecodeException {
        return switch (lexer.peek()) {
            case '{' -> object();
            case '[' -> array();
            case '"', '\'' -> new Value.Text(lexer.scanString());
            default -> Lexer.interpretBare(lexer.scanUntil(Lexer.Terminators.VALUE));
        };
    }

    // Containers

    private void enter(int start) throws JPDecodeException {
        depth++;
        if (depth > Jpcl.MAX_DEPTH) {
            throw lexer.errorAt(start, "nesting deeper than " + Jpcl.MAX_DEPTH + " levels");
        }
    }

    private JPObject object() throws JPDecodeException {
        int start = lexer.pos;
        enter(start);
        lexer.pos++;
        JPObject result = new JPObject();

        while (true) {
            lexer.skipIgnorable();
            int unit = lexer.peek();
            if (unit == Lexer.EOF) {
                throw lexer.errorAt(start, "unterminated object: missing '}'");
            }
            if (unit == '}') {
                lexer.pos++;
                depth--;
                return result;
            }
            // Tolerate stray or repeated separators
            if (unit == ',') {
                lexer.pos++;
                continue;
            }
            Entry entry = entry();
            store(result, entry);
            separator('}');
        }
    }

    private Value.Array array() throws JPDecodeException {
        int start = lexer.pos;
        enter(start);
        lexer.pos++;
        List<Value> items = new ArrayList<>();

        while (true) {
            lexer.skipIgnorable();
            int unit = lexer.peek();
            if (unit == Lexer.EOF) {
                throw lexer.errorAt(start, "unterminated array: missing ']'");
            }
            if (unit == ']') {
                lexer.pos++;
                depth--;
                return new Value.Array(items);
            }
            if (unit == ',') {
                lexer.pos++;
                continue;
            }
            if (unit == '}') {
                throw lexer.errorAt(start, "unterminated array: found '}' before ']'");
            }
            items.add(value());
            separator(']');
        }
    }

    // Separators and storage

    /** Require a {@code ,}, a line break, or the closing bracket (EOF for none) after a value. */
    private void separator(int closing) throws JPDecodeException {
        lexer.skipInline();
        if (lexer.atLineEnd()) {
            return;
        }
        int unit = lexer.peek();
        if (unit == ',') {
            lexer.pos++;
            return;
        }
        String found = lexer.describeHere();
        if (closing != Lexer.EOF) {
            if (unit == closing) {
                return;
            }
            throw lexer.errorHere(
                "expected ',', a line break or '" + (char) closing + "' after value, found " + found
            );
        }
        // A section header always starts its own line, so the previous entry never ended
        if (unit == '[') {
            throw lexer.errorHere("expected a line break before a section header");
        }
        throw lexer.errorHere("expected ',' or a line break after value, found " + found);
    }

    /** Insert an entry, applying the duplicate-key policy. */
    private void store(JPObject target, Entry entry) throws JPDecodeException {
        if (target.containsKey(entry.key())) {
            switch (duplicateKeys) {
                case ERROR -> throw lexer.errorAt(entry.keyPos(), "duplicate key " + Lexer.repr(entry.key()));
                case FIRST -> {
                    return;
                }
                case LAST -> {
                }
            }
        }
        target.put(entry.key(), entry.value());
    }
}
