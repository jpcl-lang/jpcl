// Program.cs
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace Jpcl;

internal static class Program
{
    private const string Usage = """
        usage: jpcl <command> [options]
          check [-q|--quiet] files...
          fmt [-w|--write] [--indent N] [--width N] [--sort-keys] files...
          get [-r|--raw] file path
          to-json [-o|--output FILE] [--indent N] file
          from-json [-o|--output FILE] [--indent N] [--width N] [--sort-keys] file
          tui         open the interactive dashboard
        Use '-' for stdin. 'format' is an alias for 'fmt'.
        """;

    public static int Main(string[] args)
    {
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        return args is ["tui", ..] ? Tui.Run(args, RunCommand) : RunCommand(args);
    }

    private static int RunCommand(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            Console.WriteLine(Usage);
            return 0;
        }
        if (args[0] == "--version")
        {
            Console.WriteLine($"jpcl {Assembly.GetExecutingAssembly().GetName().Version!.ToString(3)}");
            return 0;
        }

        string command = args[0] == "format" ? "fmt" : args[0];
        if (command is not ("check" or "fmt" or "get" or "to-json" or "from-json"))
            return UsageError($"unknown command '{command}'");

        try
        {
            Arguments options = Arguments.Parse(command, args);
            if (options.Help)
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (!options.ValidCount(command))
                return UsageError($"wrong number of arguments for '{command}'");

            return command switch
            {
                "check" or "fmt" => ProcessFiles(command, options),
                "get" => Get(options),
                "to-json" => Output(JsonConversion.Render(Read(options.Files[0]), options.Indent) + "\n", options),
                "from-json" => Output(Jpcl.Stringify(
                    JsonConversion.Parse(ReadText(options.Files[0])),
                    options.Format
                ), options),
                _ => throw new InvalidOperationException(),
            };
        }
        catch (ArgumentException error)
        {
            return UsageError(error.Message);
        }
        catch (Exception error) when (IsDocumentError(error))
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static int UsageError(string message)
    {
        Console.Error.WriteLine(message);
        Console.Error.WriteLine(Usage);
        return 2;
    }

    private static bool IsDocumentError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JpDecodeException
            or JpEncodeException or JsonException or OverflowException;

    private static string ReadText(string path) => path == "-" ? Console.In.ReadToEnd() : File.ReadAllText(path);

    private static Dictionary<string, object?> Read(string path) =>
        Jpcl.Parse(ReadText(path), new ParseOptions(Filename: path == "-" ? "<stdin>" : path));

    private static int ProcessFiles(string command, Arguments options)
    {
        int exitCode = 0;
        foreach (string path in options.Files)
        {
            try
            {
                string input = ReadText(path);
                var document = Jpcl.Parse(input, new ParseOptions(Filename: path == "-" ? "<stdin>" : path));
                if (command == "check")
                {
                    if (!options.Quiet)
                        Console.WriteLine($"ok  {path}");
                    continue;
                }

                string formatted = Jpcl.Stringify(document, options.Format);
                if (!options.Write || path == "-")
                    Console.Write(formatted);
                else if (input != formatted)
                {
                    Jpcl.WriteText(path, formatted);
                    Console.Error.WriteLine($"reformatted {path}");
                }
            }
            catch (Exception error) when (IsDocumentError(error))
            {
                Console.Error.WriteLine(error.Message);
                exitCode = 1;
            }
        }
        return exitCode;
    }

    private static int Get(Arguments options)
    {
        object? value = Read(options.Files[0]);
        string path = options.Files[1];
        foreach (string segment in path.Split('.'))
        {
            if (value is Dictionary<string, object?> mapping && mapping.TryGetValue(segment, out value))
                continue;
            Console.Error.WriteLine($"no such path: {path}");
            return 1;
        }
        Console.WriteLine(options.Raw && value is string text ? text : JsonConversion.Render(value, 2));
        return 0;
    }

    private static int Output(string text, Arguments options)
    {
        if (options.Output is null or "-")
            Console.Write(text);
        else
            Jpcl.WriteText(options.Output, text);
        return 0;
    }

    private sealed class Arguments
    {
        public List<string> Files { get; } = [];
        public bool Help { get; private set; }
        public bool Quiet { get; private set; }
        public bool Write { get; private set; }
        public bool Raw { get; private set; }
        public int Indent { get; private set; } = 2;
        public int Width { get; private set; } = 88;
        public bool SortKeys { get; private set; }
        public string? Output { get; private set; }
        public StringifyOptions Format => new(Indent, Width, SortKeys);

        public bool ValidCount(string command) => command switch
        {
            "check" or "fmt" => Files.Count > 0,
            "get" => Files.Count == 2,
            _ => Files.Count == 1,
        };

        public static Arguments Parse(string command, string[] args)
        {
            Arguments options = new();
            bool positionalOnly = false;
            bool canFormat = command is "fmt" or "from-json";
            for (int index = 1; index < args.Length; index++)
            {
                string argument = args[index];
                if (positionalOnly || argument == "-" || !argument.StartsWith('-'))
                {
                    options.Files.Add(argument);
                    continue;
                }
                if (argument == "--")
                {
                    positionalOnly = true;
                    continue;
                }

                string[] parts = argument.Split('=', 2);
                string flag = parts[0];
                switch (flag)
                {
                    case "-h" or "--help" when parts.Length == 1:
                        options.Help = true;
                        return options;
                    case "-q" or "--quiet" when command == "check" && parts.Length == 1:
                        options.Quiet = true;
                        break;
                    case "-w" or "--write" when command == "fmt" && parts.Length == 1:
                        options.Write = true;
                        break;
                    case "-r" or "--raw" when command == "get" && parts.Length == 1:
                        options.Raw = true;
                        break;
                    case "--sort-keys" when canFormat && parts.Length == 1:
                        options.SortKeys = true;
                        break;
                    case "--width" when canFormat:
                        options.Width = NonNegative(ReadOption(args, ref index, parts), flag);
                        break;
                    case "--indent" when canFormat || command == "to-json":
                        options.Indent = NonNegative(ReadOption(args, ref index, parts), flag);
                        break;
                    case "-o" or "--output" when command is "to-json" or "from-json":
                        options.Output = ReadOption(args, ref index, parts);
                        break;
                    default:
                        throw new ArgumentException($"unknown option '{argument}' for '{command}'");
                }
            }
            return options;
        }

        private static string ReadOption(string[] args, ref int index, string[] parts)
        {
            if (parts.Length == 2)
                return parts[1];
            if (++index < args.Length)
                return args[index];
            throw new ArgumentException($"missing value for '{parts[0]}'");
        }

        private static int NonNegative(string value, string flag)
        {
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number))
                return number;
            throw new ArgumentException($"'{flag}' requires a non-negative integer");
        }
    }
}
