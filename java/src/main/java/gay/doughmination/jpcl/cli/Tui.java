// Tui.java
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

package gay.doughmination.jpcl.cli;

import java.io.BufferedReader;
import java.io.IOException;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.List;

final class Tui {
    private static final String DASHBOARD = """

        JPCL Dashboard

          1  Validate a .jp file
          2  Preview formatting
          3  Look up a value
          4  Convert JPCL to JSON
          5  Convert JSON to JPCL
          q  Quit

        """;

    static int run(Main cli, String[] args, OutputStream out) throws IOException {
        if (args.length == 2 && List.of("-h", "--help").contains(args[1])) {
            out.write("usage: jpcl tui\n".getBytes(StandardCharsets.UTF_8));
            return 0;
        }
        if (args.length != 1) {
            System.err.println("usage: jpcl tui");
            return 2;
        }

        var input = new BufferedReader(new InputStreamReader(System.in, StandardCharsets.UTF_8));
        while (true) {
            out.write(DASHBOARD.getBytes(StandardCharsets.UTF_8));
            String choice = read(input, out, "Choose 1–5 or q, then press Enter: ");
            if (choice == null || choice.strip().equalsIgnoreCase("q")) return 0;

            String command = switch (choice.strip()) {
                case "1" -> "check";
                case "2" -> "fmt";
                case "3" -> "get";
                case "4" -> "to-json";
                case "5" -> "from-json";
                default -> null;
            };
            if (command == null) {
                System.err.println("Choose a number from 1 to 5, or q.");
                continue;
            }

            String file = read(input, out, "File path (Enter cancels): ");
            if (file == null) return 0;
            if (file.isEmpty()) continue;

            var commandArgs = new ArrayList<>(List.of(command, "--", file.equals("-") ? "./-" : file));
            if (command.equals("get")) {
                String path = read(input, out, "Dotted key path (Enter cancels): ");
                if (path == null) return 0;
                if (path.isEmpty()) continue;
                commandArgs.add(path);
            }
            cli.run(commandArgs);
        }
    }

    private static String read(BufferedReader input, OutputStream out, String prompt) throws IOException {
        out.write(prompt.getBytes(StandardCharsets.UTF_8));
        out.flush();
        return input.readLine();
    }
}
