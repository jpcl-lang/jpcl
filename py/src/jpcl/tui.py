# tui.py
# Copyright (c) 2026 Clove Twilight
# SPDX-License-Identifier: MIT

import sys
from collections.abc import Callable

_DASHBOARD = """
JPCL Dashboard

  1  Validate a .jp file
  2  Preview formatting
  3  Look up a value
  4  Convert JPCL to JSON
  5  Convert JSON to JPCL
  q  Quit
"""

_COMMANDS = {
    "1": "check",
    "2": "fmt",
    "3": "get",
    "4": "to-json",
    "5": "from-json",
}


def run_tui(run: Callable[[list[str]], int]) -> int:
    try:
        while True:
            print(_DASHBOARD)
            choice = input("Choose 1–5 or q, then press Enter: ").strip().lower()
            if choice == "q":
                return 0

            command = _COMMANDS.get(choice)
            if command is None:
                print("Choose a number from 1 to 5, or q.", file=sys.stderr)
                continue

            file = input("File path (Enter cancels): ")
            if not file:
                continue

            args = [command, "--", "./-" if file == "-" else file]
            if command == "get":
                path = input("Dotted key path (Enter cancels): ")
                if not path:
                    continue
                args.append(path)
            run(args)
    except EOFError:
        return 0
    except KeyboardInterrupt:
        print()
        return 130
