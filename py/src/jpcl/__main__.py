# __main__.py
# Copyright (c) 2026 Clove Twilight
# SPDX-License-Identifier: MIT

"""Allow ``python -m jpcl`` to run the command line interface."""

from __future__ import annotations

from .cli import main

if __name__ == "__main__":
    raise SystemExit(main())
