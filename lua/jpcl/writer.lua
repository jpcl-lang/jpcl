-- writer.lua
-- Copyright (c) 2026 Clove Twilight
-- SPDX-License-Identifier: MIT

local writer = {}
local object_tag, array_tag = {}, {}
local object_order = setmetatable({}, { __mode = "k" })

writer.null = setmetatable({}, { __tostring = function() return "null" end })

function writer.object(values)
    return setmetatable(values or {}, object_tag)
end

function writer.array(values)
    return setmetatable(values or {}, array_tag)
end

function writer.is_object(value)
    return getmetatable(value) == object_tag
end

function writer.set(object, key, value)
    local order = object_order[object]
    if not order then
        order = {}
        object_order[object] = order
    end
    if object[key] == nil then order[#order + 1] = key end
    object[key] = value
end

local escapes = {
    [0] = "\\0", [8] = "\\b", [9] = "\\t", [10] = "\\n", [12] = "\\f",
    [13] = "\\r", [34] = '\\"', [92] = "\\\\",
}

local function quote(text, ascii)
    local parts = { '"' }
    for _, code in utf8.codes(text) do
        local escape = escapes[code]
        if escape then
            parts[#parts + 1] = escape
        elseif code < 32 or code == 127 or (ascii and code > 126) then
            if code <= 0xffff then
                parts[#parts + 1] = ("\\u%04x"):format(code)
            else
                local offset = code - 0x10000
                parts[#parts + 1] = ("\\u%04x\\u%04x"):format(0xd800 + offset // 1024, 0xdc00 + offset % 1024)
            end
        else
            parts[#parts + 1] = utf8.char(code)
        end
    end
    parts[#parts + 1] = '"'
    return table.concat(parts)
end

local function number_text(value)
    if value ~= value then return "nan" end
    if value == math.huge then return "inf" end
    if value == -math.huge then return "-inf" end
    if math.type(value) == "integer" then return tostring(value) end
    if math.abs(value) < 1e16 and value % 1 == 0 then
        return ("%.0f"):format(value == 0 and 0 or value)
    end

    -- Find the first decimal representation that reads back as the same float.
    for precision = 0, 16 do
        local scientific = ("%." .. precision .. "e"):format(value)
        if tonumber(scientific) == value then
            local exponent = tonumber(scientific:match("e([+-]%d+)$"))
            if exponent < -4 or exponent >= 16 then return scientific end
            local decimals = math.max(0, precision - exponent)
            return ("%." .. decimals .. "f"):format(value)
        end
    end
    return ("%.17g"):format(value)
end

local function is_array(value)
    if getmetatable(value) == array_tag then return true end
    if writer.is_object(value) then return false end
    return rawget(value, 1) ~= nil
end

local function keys_in_order(value, sort_keys)
    local keys, added = {}, {}
    if not sort_keys then
        for _, key in ipairs(object_order[value] or {}) do
            if value[key] ~= nil then
                keys[#keys + 1] = key
                added[key] = true
            end
        end
    end
    local remaining = {}
    for key in pairs(value) do
        if type(key) ~= "string" then error("object keys must be strings", 0) end
        if not added[key] then remaining[#remaining + 1] = key end
    end
    table.sort(remaining)
    for _, key in ipairs(remaining) do keys[#keys + 1] = key end
    return keys
end

function writer.dumps(root, options)
    options = options or {}
    local indent, width = options.indent or 2, options.width or 88
    assert(math.tointeger(indent) and indent >= 0, "indent must be a non-negative integer")
    assert(math.tointeger(width) and width > 0, "width must be a positive integer")
    if type(root) ~= "table" or root == writer.null or is_array(root) then
        error("document root must be an object", 2)
    end
    local active = { [root] = true }
    local function pad(level) return string.rep(" ", level * indent) end
    local function key_text(key)
        if key:match("^[A-Za-z0-9_][A-Za-z0-9_-]*$") then return key end
        return quote(key, options.ensure_ascii)
    end

    local render
    local function entries(object, level, depth)
        local lines = {}
        for _, key in ipairs(keys_in_order(object, options.sort_keys)) do
            local prefix, value = pad(level) .. key_text(key) .. ":", object[key]
            if value ~= writer.null then
                prefix = prefix .. " " .. render(value, level, utf8.len(prefix) + 1, depth)
            end
            lines[#lines + 1] = prefix
        end
        return lines
    end

    render = function(value, level, column, depth)
        if value == writer.null then return "null" end
        local kind = type(value)
        if kind == "string" then return quote(value, options.ensure_ascii) end
        if kind == "boolean" then return tostring(value) end
        if kind == "number" then return number_text(value) end
        if kind ~= "table" then error("cannot write a " .. kind .. " value", 0) end
        if active[value] then error("cannot write a cyclic table", 0) end
        if depth >= 200 then error("nesting deeper than 200 levels", 0) end
        active[value] = true

        local result
        if is_array(value) then
            local parts, count = {}, #value
            for index in pairs(value) do
                if math.type(index) ~= "integer" or index < 1 or index > count then
                    error("arrays must contain only consecutive integer keys", 0)
                end
            end
            local multiline = false
            for index = 1, count do
                if value[index] == nil then error("arrays cannot contain holes", 0) end
                parts[index] = render(value[index], level + 1, (level + 1) * indent, depth + 1)
                multiline = multiline or parts[index]:find("\n", 1, true) ~= nil
            end
            local inline = "[" .. table.concat(parts, ", ") .. "]"
            if count == 0 or (not multiline and column + utf8.len(inline) <= width) then
                result = inline
            else
                local prefix = pad(level + 1)
                result = "[\n" .. prefix .. table.concat(parts, ",\n" .. prefix) .. "\n" .. pad(level) .. "]"
            end
        else
            local lines = entries(value, level + 1, depth + 1)
            result = #lines == 0 and "{}" or "{\n" .. table.concat(lines, ",\n") .. "\n" .. pad(level) .. "}"
        end
        active[value] = nil
        return result
    end

    local preamble, sections = {}, {}
    for _, key in ipairs(keys_in_order(root, options.sort_keys)) do
        local value = root[key]
        if type(value) == "table" and value ~= writer.null and not is_array(value) then
            if active[value] then error("cannot write a cyclic table", 0) end
            active[value] = true
            local lines = entries(value, 0, 0)
            local header = "[" .. key_text(key) .. "]"
            sections[#sections + 1] = #lines == 0 and header or header .. "\n" .. table.concat(lines, "\n")
            active[value] = nil
        else
            local prefix = key_text(key) .. ":"
            if value ~= writer.null then
                prefix = prefix .. " " .. render(value, 0, utf8.len(prefix) + 1, 0)
            end
            preamble[#preamble + 1] = prefix
        end
    end
    if #preamble > 0 then table.insert(sections, 1, table.concat(preamble, "\n")) end
    return #sections == 0 and "" or table.concat(sections, "\n\n") .. "\n"
end

return writer
