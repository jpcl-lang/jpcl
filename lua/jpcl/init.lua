-- init.lua
-- Copyright (c) 2026 Clove Twilight
-- SPDX-License-Identifier: MIT

local Lexer = require("jpcl.lexer")
local writer = require("jpcl.writer")

local jpcl = {
    version = "2.3.0",
    null = writer.null,
    array = writer.array,
    object = writer.object,
}
local keywords = {
    ["true"] = true, ["false"] = false, ["nil"] = jpcl.null, none = jpcl.null, null = jpcl.null,
    inf = math.huge, infinity = math.huge, ["+inf"] = math.huge, ["+infinity"] = math.huge,
    ["-inf"] = -math.huge, ["-infinity"] = -math.huge,
    nan = 0/0, ["+nan"] = 0/0, ["-nan"] = 0/0,
}

local function bare_value(text)
    local keyword = keywords[text:lower()]
    if keyword ~= nil then return keyword end

    local sign, radix, digits = text:match("^([+-]?)0([xXoObB])(.+)$")
    if radix then
        local base = ({ x = 16, o = 8, b = 2 })[radix:lower()]
        local valid = ({ [16] = "^%x+$", [8] = "^[0-7]+$", [2] = "^[01]+$" })[base]
        local body = digits:gsub("^_", "")
        local clean = body:gsub("_", "")
        if body:match("^_") or body:match("_$") or body:find("__", 1, true)
            or not clean:match(valid) then
            return text
        end
        local value, limit = 0, sign == "-" and math.mininteger or -math.maxinteger
        for char in clean:gmatch(".") do
            local digit = tonumber(char, base)
            if math.type(value) == "integer" then
                local threshold = (limit + digit) // base
                if value < threshold or (value == threshold and (limit + digit) % base ~= 0) then
                    value = value + 0.0
                end
            end
            value = value * base - digit
        end
        return sign == "-" and value or -value
    end

    if text:find("[^0-9eE+._-]") then return text end
    local clean = text
    while true do
        local count
        clean, count = clean:gsub("(%d)_(%d)", "%1%2")
        if count == 0 then break end
    end
    return tonumber(clean) or text
end

function jpcl.loads(source, options)
    options = options or {}
    local duplicates = options.duplicate_keys or "error"
    if duplicates ~= "error" and duplicates ~= "first" and duplicates ~= "last" then
        error('duplicate_keys must be "error", "first" or "last"', 2)
    end
    local bad_byte = select(2, utf8.len(source))
    local lexer = Lexer.new(source, options.filename)
    if bad_byte then lexer:fail("invalid UTF-8", bad_byte - (#source - #lexer.source)) end
    local kind, text, pos
    local function next_token(mode, skip_lines)
        repeat
            kind, text, pos = lexer:next(mode)
        until kind ~= "newline" or not skip_lines
    end

    local function fail(message, at)
        lexer:fail(message, at or pos)
    end

    local function separator(closing, mode, already_read)
        if not already_read then next_token(mode) end
        if kind == "," or kind == "newline" then
            next_token(mode, true)
        elseif kind ~= "eof" and kind ~= closing then
            if not closing and kind == "[" then fail("expected a line break before a section header") end
            fail("expected ',' or a line break after value")
        end
    end

    local value
    local function entry(target, depth)
        if kind ~= "string" and (kind ~= "bare" or text == "") then fail("expected a key") end
        local key, key_pos = text, pos
        next_token("key")
        if kind ~= ":" then fail(("expected ':' after key %q"):format(key)) end
        next_token("value")
        local item, empty = value(depth)
        if target[key] == nil or duplicates == "last" then
            writer.set(target, key, item)
        elseif duplicates == "error" then
            fail(("duplicate key %q"):format(key), key_pos)
        end
        return empty
    end

    value = function(depth)
        if kind == "string" then return text end
        if kind == "bare" then return text == "" and jpcl.null or bare_value(text) end
        if kind == "," or kind == "newline" or kind == "eof" or kind == "}" or kind == "]" then
            return jpcl.null, true
        end
        local start = pos
        if depth >= 200 then fail("nesting deeper than 200 levels", start) end
        local object = kind == "{"
        local closing, mode = "]", "value"
        local result = jpcl.array()
        if object then
            closing, mode = "}", "key"
            result = jpcl.object()
        end
        next_token(mode, true)
        while kind ~= closing do
            if kind == "eof" then
                fail(("unterminated %s: missing '%s'"):format(object and "object" or "array", closing), start)
            end
            if kind == "," then
                next_token(mode, true)
            else
                local empty
                if object then
                    empty = entry(result, depth + 1)
                else
                    if kind == "}" then fail("unterminated array: found '}' before ']'", start) end
                    result[#result + 1] = value(depth + 1)
                end
                separator(closing, mode, empty)
            end
        end
        return result
    end

    local root = jpcl.object()
    local sections = {}
    local function section()
        local start, path, id = pos, {}, {}
        repeat
            next_token("section")
            if kind == "newline" or kind == "eof" then fail("unterminated section header", start) end
            if kind == "]" and #path == 0 then fail("section header cannot be empty", start) end
            if kind ~= "string" and (kind ~= "bare" or text == "") then
                fail("section header segment cannot be empty")
            end
            path[#path + 1] = text
            id[#id + 1] = #text .. ":" .. text
            next_token("section")
        until kind ~= "."
        if kind == "newline" or kind == "eof" then fail("unterminated section header", start) end
        if kind ~= "]" then fail("expected '.' or ']' in section header") end
        next_token("key")
        if kind ~= "newline" and kind ~= "eof" then fail("unexpected text after section header") end

        local identity, name = table.concat(id), table.concat(path, ".")
        if sections[identity] and duplicates == "error" then
            fail(("section '[%s]' is defined twice"):format(name), start)
        end
        sections[identity] = true
        local node = root
        for index, segment in ipairs(path) do
            if node[segment] == nil then writer.set(node, segment, jpcl.object()) end
            if not writer.is_object(node[segment]) then
                fail(("cannot open section '[%s]': '%s' is already a non-section value"):format(
                    name, table.concat(path, ".", 1, index)
                ), start)
            end
            node = node[segment]
        end
        return node
    end

    local current = root
    next_token("key", true)
    while kind ~= "eof" do
        if kind == "[" then
            current = section()
            next_token("key", true)
        else
            local empty = entry(current, 0)
            separator(nil, "key", empty)
        end
    end
    return root
end

jpcl.parse = jpcl.loads
jpcl.dumps = writer.dumps
jpcl.stringify = writer.dumps

local function with_file(path, mode, use)
    local file, open_error = io.open(path, mode)
    if not file then error(open_error, 3) end
    local ok, result, operation_error = pcall(use, file)
    local closed, close_error = file:close()
    if not ok then error(result, 0) end
    if result == nil then error(operation_error, 3) end
    if not closed then error(close_error, 3) end
    return result
end

function jpcl.load(path, options)
    local source = with_file(path, "rb", function(file) return file:read("*a") end)
    local settings = { filename = path, duplicate_keys = options and options.duplicate_keys }
    return jpcl.loads(source, settings)
end

function jpcl.dump(value, path, options)
    local text = jpcl.dumps(value, options)
    with_file(path, "wb", function(file) return file:write(text) end)
end

return jpcl
