<!-- README.md
Copyright (c) 2026 Clove Twilight
SPDX-License-Identifier: MIT
-->

# JPCL for .NET

JPCL reads and writes `.jp` configuration files, with TOML-style section
headers and JSON-style arrays and objects. Both packages target .NET 8.

## Library

```sh
dotnet add package Jpcl
```

```csharp
using Jp = Jpcl.Jpcl;

var config = Jp.Load("servers.jp");
config["version"] = 2L;
Jp.Save("servers.jp", config);
```

Use `Jp.Parse` and `Jp.Stringify` to work with text in memory.

## Command line

```sh
dotnet tool install --global Jpcl.Cli
jpcl check servers.jp
jpcl fmt -w servers.jp
jpcl to-json servers.jp
```

See the [JPCL documentation](https://jpcl.is-a.wiki) for the format and API.
