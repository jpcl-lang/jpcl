-- tui.lua
-- Copyright (c) 2026 Clove Twilight
-- SPDX-License-Identifier: MIT

local jpcl = require("jpcl")

local dashboard = [[

JPCL Dashboard

  1  Validate a .jp file
  2  Preview formatting
  3  Look up a value
  q  Quit

]]

local function read(prompt)
    io.write(prompt)
    io.flush()
    return io.read("*l")
end

local function show_result(choice, file, key)
    local document = jpcl.load(file)
    if choice == "1" then
        print("ok  " .. file)
    elseif choice == "2" then
        io.write(jpcl.dumps(document))
    else
        if key:match("^%.") or key:match("%.$") or key:find("..", 1, true) then
            error("no such path: " .. key, 0)
        end

        local value = document
        for segment in key:gmatch("[^.]+") do
            if type(value) ~= "table" then
                error("no such path: " .. key, 0)
            end
            value = rawget(value, segment)
            if value == nil then
                error("no such path: " .. key, 0)
            end
        end
        io.write(jpcl.dumps({ value = value }))
    end
end

local function run()
    while true do
        io.write(dashboard)
        local choice = read("Choose 1–3 or q, then press Enter: ")
        if choice == nil then return 0 end
        choice = choice:match("^%s*(.-)%s*$"):lower()

        if choice == "q" then return 0 end
        if choice == "1" or choice == "2" or choice == "3" then
            local file = read("File path (Enter cancels): ")
            if file == nil then return 0 end
            if file ~= "" then
                local key
                if choice == "3" then
                    key = read("Dotted key path (Enter cancels): ")
                    if key == nil then return 0 end
                end
                if key ~= "" then
                    local ok, message = pcall(show_result, choice, file, key)
                    if not ok then io.stderr:write(tostring(message), "\n") end
                end
            end
        else
            io.stderr:write("Choose a number from 1 to 3, or q.\n")
        end
    end
end

return run
