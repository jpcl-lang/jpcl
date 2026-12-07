-- test.lua
-- Copyright (c) 2026 Clove Twilight
-- SPDX-License-Identifier: MIT

local jpcl = require("jpcl")

local config = jpcl.loads([=[
version: 2
empty: ~* This ends
the entry. *~
["quoted.name".limits]
enabled: false
items: [,1_000, 0o755, -0b_101, null, "a\uD83D\uDE00",]
settings: { first: , next: true, last: }
url: https://example.org
]=])

assert(config.version == 2)
assert(config.empty == jpcl.null)
local limits = config["quoted.name"].limits
assert(limits.enabled == false and limits.url == "https://example.org")
assert(limits.items[1] == 1000 and limits.items[2] == 493 and limits.items[3] == -5)
assert(limits.items[4] == jpcl.null and limits.items[5] == "a" .. utf8.char(0x1f600))
assert(limits.settings.first == jpcl.null and limits.settings.next and limits.settings.last == jpcl.null)

local text = jpcl.dumps(config, { ensure_ascii = true, width = 20 })
assert(text:find("\\ud83d\\ude00", 1, true))
assert(jpcl.dumps(jpcl.loads(text), { ensure_ascii = true, width = 20 }) == text)
local sample = jpcl.load("../go/data/servers.example.jp")
assert(jpcl.dumps(jpcl.loads(jpcl.dumps(sample))) == jpcl.dumps(sample))

assert(jpcl.loads("n: 1\nn: 2", { duplicate_keys = "first" }).n == 1)
assert(jpcl.loads("n: 1\nn: 2", { duplicate_keys = "last" }).n == 2)
local ok, err = pcall(jpcl.loads, "[a]\nx: 1\nx: 2", { filename = "example.jp" })
assert(not ok and err:find("example.jp:3:1: duplicate key", 1, true))
assert(not pcall(jpcl.loads, "x: [1"))
assert(not pcall(jpcl.loads, "x: { y: 1 ]"))
assert(not pcall(jpcl.loads, "[a]\n[a]\n"))
assert(not pcall(jpcl.loads, "x: " .. string.rep("[", 201) .. string.rep("]", 201)))
local space = utf8.char(0x2009)
assert(jpcl.loads(space .. "name" .. space .. ": " .. space .. "value" .. space).name == "value")

local numbers = jpcl.loads("x: -0x8000000000000000\ny: 0x7fffffffffffffff\nz: 0x8000000000000000")
if math.maxinteger == 0x7fffffffffffffff then
    assert(numbers.x == math.mininteger and numbers.y == math.maxinteger)
    assert(math.type(numbers.z) == "float" and numbers.z > numbers.y)
end

local path = os.tmpname()
jpcl.dump({ tags = jpcl.array(), values = jpcl.object(), count = 1 }, path)
local saved = jpcl.load(path)
os.remove(path)
assert(saved.count == 1 and jpcl.dumps(saved) == "count: 1\ntags: []\n\n[values]\n")
print("Lua port checks passed")
