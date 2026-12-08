// tui.ts
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

import { createInterface } from "node:readline/promises";

const dashboard = `
JPCL Dashboard

  1  Validate a .jp file
  2  Preview formatting
  3  Look up a value
  4  Convert JPCL to JSON
  5  Convert JSON to JPCL
  q  Quit
`;

const commands = [
  "check",
  "fmt",
  "get",
  "to-json",
  "from-json",
];

export async function runTui(run: (args: string[]) => number): Promise<number> {
  const input = createInterface({ input: process.stdin, crlfDelay: Infinity });
  const lines = input[Symbol.asyncIterator]();
  async function read(prompt: string): Promise<string | undefined> {
    process.stdout.write(prompt);
    return (await lines.next()).value as string | undefined;
  }

  try {
    while (true) {
      process.stdout.write(dashboard + "\n");
      const choice = (await read("Choose 1–5 or q, then press Enter: "))?.trim().toLowerCase();
      if (choice === undefined || choice === "q") return 0;

      const command = /^[1-5]$/.test(choice) ? commands[Number(choice) - 1] : undefined;
      if (!command) {
        process.stderr.write("Choose a number from 1 to 5, or q.\n");
        continue;
      }

      const file = await read("File path (Enter cancels): ");
      if (file === undefined) return 0;
      if (file === "") continue;

      const args = [command, "--", file === "-" ? "./-" : file];
      if (command === "get") {
        const path = await read("Dotted key path (Enter cancels): ");
        if (path === undefined) return 0;
        if (path === "") continue;
        args.push(path);
      }
      run(args);
    }
  } finally {
    input.close();
  }
}
