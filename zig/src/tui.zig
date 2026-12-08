// tui.zig
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

const std = @import("std");
const Io = std.Io;

const dashboard =
    \\
    \\JPCL Dashboard
    \\
    \\  1  Validate a .jp file
    \\  2  Preview formatting
    \\  3  Look up a value
    \\  4  Convert JPCL to JSON
    \\  5  Convert JSON to JPCL
    \\  q  Quit
    \\
    \\
;

fn read(
    allocator: std.mem.Allocator,
    input: *Io.Reader,
    output: *Io.Writer,
    prompt: []const u8,
) !?[]const u8 {
    try output.writeAll(prompt);
    try output.flush();

    var line: std.ArrayList(u8) = .empty;
    while (true) {
        const byte = input.takeByte() catch |err| switch (err) {
            error.EndOfStream => if (line.items.len == 0) return null else break,
            else => return err,
        };
        if (byte == '\n') break;
        try line.append(allocator, byte);
    }
    return std.mem.trimEnd(u8, line.items, "\r");
}

pub fn run(cli: anytype, args: []const []const u8) !u8 {
    if (args.len == 1 and (std.mem.eql(u8, args[0], "-h") or
        std.mem.eql(u8, args[0], "--help")))
    {
        try cli.stdout.writeAll("usage: jpcl tui\n");
        return 0;
    }
    if (args.len != 0) {
        try cli.stderr.writeAll("usage: jpcl tui\n");
        return 2;
    }

    var input_buffer: [4096]u8 = undefined;
    var input = Io.File.stdin().readerStreaming(cli.io, &input_buffer);

    while (true) {
        var arena = std.heap.ArenaAllocator.init(std.heap.page_allocator);
        defer arena.deinit();
        const allocator = arena.allocator();

        try cli.stdout.writeAll(dashboard);
        const choice = try read(
            allocator,
            &input.interface,
            cli.stdout,
            "Choose 1–5 or q, then press Enter: ",
        ) orelse return 0;
        const selection = std.mem.trim(u8, choice, " \t");
        const command: []const u8 = switch (if (selection.len == 1) selection[0] else 0) {
            'q', 'Q' => return 0,
            '1' => "check",
            '2' => "fmt",
            '3' => "get",
            '4' => "to-json",
            '5' => "from-json",
            else => {
                try cli.stderr.writeAll("Choose a number from 1 to 5, or q.\n");
                try cli.stderr.flush();
                continue;
            },
        };

        const file = try read(
            allocator,
            &input.interface,
            cli.stdout,
            "File path (Enter cancels): ",
        ) orelse return 0;
        if (file.len == 0) continue;

        const path = if (std.mem.eql(u8, file, "-")) "./-" else file;
        var command_args = [_][]const u8{ command, "--", path, "" };
        const arg_count: usize = if (std.mem.eql(u8, command, "get")) count: {
            const key = try read(
                allocator,
                &input.interface,
                cli.stdout,
                "Dotted key path (Enter cancels): ",
            ) orelse return 0;
            if (key.len == 0) continue;
            command_args[3] = key;
            break :count 4;
        } else 3;

        var operation = cli.*;
        operation.gpa = allocator;
        _ = try operation.run(command_args[0..arg_count]);
        try cli.stderr.flush();
    }
}
