-- lexer.lua
-- Copyright (c) 2026 Clove Twilight
-- SPDX-License-Identifier: MIT

local Lexer = {}
Lexer.__index = Lexer

local escapes = {
    ['"'] = '"', ["'"] = "'", ["\\"] = "\\", ["/"] = "/", ["0"] = "\0",
    a = "\a", b = "\b", e = "\27", f = "\f", n = "\n", r = "\r", t = "\t", v = "\v",
}
local escape_width = { x = 2, u = 4, U = 8 }
local stops = { key = ":,{}[]\"'\r\n", section = ".]\r\n", value = ",}]\r\n" }
local punctuation = { key = ":,{}[]", section = ".]", value = ",{}[]" }

local function is_space(code)
    return code == 32 or (code >= 9 and code <= 13) or code == 0x85
        or code == 0xa0 or code == 0x1680 or (code >= 0x2000 and code <= 0x200a)
        or code == 0x2028 or code == 0x2029 or code == 0x202f or code == 0x205f or code == 0x3000
end

local function trim_space(text)
    local first, last
    for pos, code in utf8.codes(text) do
        if not is_space(code) then
            first = first or pos
            last = pos
        end
    end
    if not first then return "" end
    local ending = utf8.offset(text, 2, last)
    return text:sub(first, ending - 1)
end

function Lexer.new(source, filename)
    while source:sub(1, 3) == "\239\187\191" do
        source = source:sub(4)
    end
    return setmetatable({ source = source, filename = filename or "<string>", pos = 1 }, Lexer)
end

function Lexer:fail(message, pos)
    local source = self.source
    local line, start = 1, 1
    while true do
        local newline = source:find("[\r\n]", start)
        if not newline or newline >= pos then break end
        line = line + 1
        start = newline + (source:sub(newline, newline + 1) == "\r\n" and 2 or 1)
    end
    local ending = source:find("[\r\n]", start) or (#source + 1)
    local prefix = source:sub(start, pos - 1)
    local column = (utf8.len(prefix) or #prefix) + 1
    local padding = prefix:gsub(utf8.charpattern, function(char)
        return char == "\t" and "\t" or " "
    end)
    error(("%s:%d:%d: %s\n    %s\n    %s^"):format(
        self.filename, line, column, message, source:sub(start, ending - 1), padding
    ), 0)
end

function Lexer:quoted(quote, start)
    local source = self.source
    local parts, pos = {}, start + 1
    while pos <= #source do
        local special = source:find("[\\\r\n" .. quote .. "]", pos) or (#source + 1)
        parts[#parts + 1] = source:sub(pos, special - 1)
        local char = source:sub(special, special)
        if char == quote then
            self.pos = special + 1
            return table.concat(parts)
        end
        if char ~= "\\" then break end
        local marker = source:sub(special + 1, special + 1)
        pos = special + 2
        local width = escape_width[marker]
        if escapes[marker] then
            parts[#parts + 1] = escapes[marker]
        elseif width then
            local digits = source:sub(pos, pos + width - 1)
            if #digits ~= width or not digits:match("^%x+$") then
                self:fail(("'\\%s' escape needs %d hex digits"):format(marker, width), special)
            end
            local code = tonumber(digits, 16)
            pos = pos + width
            if marker == "u" and code >= 0xd800 and code <= 0xdbff then
                local low = source:match("^\\u(%x%x%x%x)", pos)
                low = low and tonumber(low, 16)
                if low and low >= 0xdc00 and low <= 0xdfff then
                    code = 0x10000 + (code - 0xd800) * 0x400 + low - 0xdc00
                    pos = pos + 6
                end
            end
            if code > 0x10ffff or (code >= 0xd800 and code <= 0xdfff) then
                self:fail("invalid Unicode escape", special)
            end
            parts[#parts + 1] = utf8.char(code)
        elseif marker == "\r" or marker == "\n" then
            if marker == "\r" and source:sub(pos, pos) == "\n" then pos = pos + 1 end
            local _, last = source:find("^[ \t\f\v]*", pos)
            pos = last + 1
        else
            self:fail(marker == "" and "unterminated escape sequence"
                or ("invalid escape sequence '\\%s'"):format(marker), special)
        end
    end
    self:fail("unterminated string literal", start)
end

function Lexer:next(mode)
    local source = self.source
    local _, last_space = source:find("^[ \t\f\v]*", self.pos)
    local pos = last_space + 1
    while true do
        local marker = source:sub(pos, pos + 1)
        if marker == "~~" then
            pos = source:find("[\r\n]", pos + 2) or (#source + 1)
            break
        end
        if marker ~= "~*" then break end
        local closing = source:find("*~", pos + 2, true)
        if not closing then self:fail("unterminated block comment: missing '*~'", pos) end
        local newline = source:find("[\r\n]", pos + 2)
        local start = pos
        _, last_space = source:find("^[ \t\f\v]*", closing + 2)
        pos = last_space + 1
        if newline and newline < closing then
            self.pos = pos
            return "newline", nil, start
        end
    end

    local char = source:sub(pos, pos)
    if char == "" then
        self.pos = pos
        return "eof", nil, pos
    end
    if char == "\r" or char == "\n" then
        self.pos = pos + (source:sub(pos, pos + 1) == "\r\n" and 2 or 1)
        return "newline", nil, pos
    end
    if char == '"' or char == "'" then
        return "string", self:quoted(char, pos), pos
    end
    if punctuation[mode]:find(char, 1, true) then
        self.pos = pos + 1
        return char, nil, pos
    end

    -- A dot ends a header segment, but can be part of a key or a value.
    local ending = pos + 1
    while ending <= #source do
        local marker = source:sub(ending, ending + 1)
        if stops[mode]:find(source:sub(ending, ending), 1, true)
            or marker == "~~" or marker == "~*" then
            break
        end
        ending = ending + 1
    end
    self.pos = ending
    return "bare", trim_space(source:sub(pos, ending - 1)), pos
end

return Lexer
