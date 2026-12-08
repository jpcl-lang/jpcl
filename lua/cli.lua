-- cli.lua
-- Copyright (c) 2026 Clove Twilight
-- SPDX-License-Identifier: MIT

local script_directory = arg[0]:match("^(.*[/\\])") or "./"
package.path = script_directory .. "?.lua;" .. script_directory .. "?/init.lua;" .. package.path

local usage = "usage: lua cli.lua tui"
if #arg == 1 and arg[1] == "tui" then
    os.exit(require("jpcl.tui")())
elseif #arg == 1 and arg[1] == "--version" then
    print("jpcl " .. require("jpcl").version)
elseif (#arg == 1 and (arg[1] == "-h" or arg[1] == "--help"))
    or (#arg == 2 and arg[1] == "tui" and (arg[2] == "-h" or arg[2] == "--help")) then
    print(usage)
else
    io.stderr:write(usage, "\n")
    os.exit(2)
end
