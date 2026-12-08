// tui.go
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

package main

import (
	"bufio"
	"fmt"
	"io"
	"strings"
)

func cmdTUI(args []string, stdout, stderr io.Writer, stdin io.Reader) int {
	const usage = "usage: jpcl tui"
	if len(args) == 1 && (args[0] == "-h" || args[0] == "--help") {
		fmt.Fprintln(stdout, usage)
		return 0
	}
	if len(args) != 0 {
		fmt.Fprintln(stderr, usage)
		return 2
	}

	reader := bufio.NewScanner(stdin)
	read := func(prompt string) (string, bool) {
		fmt.Fprint(stdout, prompt)
		if !reader.Scan() {
			return "", false
		}
		return reader.Text(), true
	}

	for {
		fmt.Fprint(stdout, "\nJPCL Dashboard\n\n"+
			"  1  Validate a .jp file\n"+
			"  2  Preview formatting\n"+
			"  3  Look up a value\n"+
			"  4  Convert JPCL to JSON\n"+
			"  5  Convert JSON to JPCL\n"+
			"  q  Quit\n\n")
		choice, ok := read("Choose 1–5 or q, then press Enter: ")
		if !ok || strings.EqualFold(strings.TrimSpace(choice), "q") {
			break
		}

		selection := strings.TrimSpace(choice)
		var execute func([]string, io.Writer, io.Writer, io.Reader) int
		switch selection {
		case "1":
			execute = cmdCheck
		case "2":
			execute = cmdFmt
		case "3":
			execute = cmdGet
		case "4":
			execute = cmdToJSON
		case "5":
			execute = cmdFromJSON
		default:
			fmt.Fprintln(stderr, "Choose a number from 1 to 5, or q.")
			continue
		}

		file, ok := read("File path (Enter cancels): ")
		if !ok {
			break
		}
		if file == "" {
			continue
		}
		if file == "-" {
			file = "./-"
		}

		commandArgs := []string{"--", file}
		if selection == "3" {
			path, ok := read("Dotted key path (Enter cancels): ")
			if !ok {
				break
			}
			if path == "" {
				continue
			}
			commandArgs = append(commandArgs, path)
		}
		execute(commandArgs, stdout, stderr, strings.NewReader(""))
	}

	if err := reader.Err(); err != nil {
		fmt.Fprintln(stderr, err)
		return 1
	}
	return 0
}
