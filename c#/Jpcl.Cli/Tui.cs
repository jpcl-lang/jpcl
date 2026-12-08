// Tui.cs
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

namespace Jpcl;

internal static class Tui
{
    private const string Dashboard = """

        JPCL Dashboard

          1  Validate a .jp file
          2  Preview formatting
          3  Look up a value
          4  Convert JPCL to JSON
          5  Convert JSON to JPCL
          q  Quit

        """;

    public static int Run(string[] args, Func<string[], int> runCommand)
    {
        if (args is [_, "-h" or "--help"])
        {
            Console.WriteLine("usage: jpcl tui");
            return 0;
        }
        if (args.Length != 1)
        {
            Console.Error.WriteLine("usage: jpcl tui");
            return 2;
        }

        while (true)
        {
            Console.WriteLine(Dashboard);
            string? choice = Read("Choose 1–5 or q, then press Enter: ")?.Trim();
            if (choice is null or "q" or "Q")
                return 0;

            string? command = choice switch
            {
                "1" => "check",
                "2" => "fmt",
                "3" => "get",
                "4" => "to-json",
                "5" => "from-json",
                _ => null,
            };
            if (command is null)
            {
                Console.Error.WriteLine("Choose a number from 1 to 5, or q.");
                continue;
            }

            string? file = Read("File path (Enter cancels): ");
            if (file is null)
                return 0;
            if (file.Length == 0)
                continue;

            file = file == "-" ? "./-" : file;
            if (command == "get")
            {
                string? path = Read("Dotted key path (Enter cancels): ");
                if (path is null)
                    return 0;
                if (path.Length == 0)
                    continue;
                runCommand([command, "--", file, path]);
            }
            else
            {
                runCommand([command, "--", file]);
            }
        }
    }

    private static string? Read(string prompt)
    {
        Console.Write(prompt);
        return Console.ReadLine();
    }
}
