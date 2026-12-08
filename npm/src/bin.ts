#!/usr/bin/env node
// bin.ts
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

import { main } from "./cli.js";
import { runTui } from "./tui.js";

const args = process.argv.slice(2);
if (args[0] !== "tui") {
  process.exitCode = main(args);
} else if (args.length === 1) {
  process.exitCode = await runTui(main);
} else if (args.length === 2 && (args[1] === "-h" || args[1] === "--help")) {
  process.stdout.write("usage: jpcl tui\n");
} else {
  process.stderr.write("usage: jpcl tui\n");
  process.exitCode = 2;
}
