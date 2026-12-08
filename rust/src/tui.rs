// tui.rs
// Copyright (c) 2026 Clove Twilight
// SPDX-License-Identifier: MIT

use std::io::{self, BufRead, Write};

use crate::Cli;

const DASHBOARD: &str = "
JPCL Dashboard

  1  Validate a .jp file
  2  Preview formatting
  3  Look up a value
  4  Convert JPCL to JSON
  5  Convert JSON to JPCL
  q  Quit
";

fn read(
    input: &mut impl BufRead,
    output: &mut dyn Write,
    prompt: &str,
) -> io::Result<Option<String>> {
    write!(output, "{prompt}")?;
    output.flush()?;
    let mut line = String::new();
    if input.read_line(&mut line)? == 0 {
        return Ok(None);
    }
    if line.ends_with('\n') {
        line.pop();
        if line.ends_with('\r') {
            line.pop();
        }
    }
    Ok(Some(line))
}

pub(crate) fn run(cli: &mut Cli<'_>, args: &[String]) -> io::Result<u8> {
    match args {
        [] => {}
        [help] if help == "-h" || help == "--help" => {
            writeln!(cli.stdout, "usage: jpcl tui")?;
            return Ok(0);
        }
        _ => {
            writeln!(cli.stderr, "usage: jpcl tui")?;
            return Ok(2);
        }
    }

    let mut input = io::stdin().lock();
    loop {
        writeln!(cli.stdout, "{DASHBOARD}")?;
        let Some(choice) = read(
            &mut input,
            cli.stdout,
            "Choose 1–5 or q, then press Enter: ",
        )?
        else {
            return Ok(0);
        };
        let command = match choice.trim() {
            "q" | "Q" => return Ok(0),
            "1" => "check",
            "2" => "fmt",
            "3" => "get",
            "4" => "to-json",
            "5" => "from-json",
            _ => {
                writeln!(cli.stderr, "Choose a number from 1 to 5, or q.")?;
                continue;
            }
        };

        let Some(mut file) = read(&mut input, cli.stdout, "File path (Enter cancels): ")? else {
            return Ok(0);
        };
        if file.is_empty() {
            continue;
        }
        if file == "-" {
            file = "./-".into();
        }

        let mut command_args = vec![command.into(), "--".into(), file];
        if command == "get" {
            let Some(path) = read(&mut input, cli.stdout, "Dotted key path (Enter cancels): ")?
            else {
                return Ok(0);
            };
            if path.is_empty() {
                continue;
            }
            command_args.push(path);
        }
        cli.run(&command_args)?;
    }
}
