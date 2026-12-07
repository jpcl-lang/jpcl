#!/usr/bin/env node
// bin.ts
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

import { main } from "./cli.js";

process.exitCode = main();
