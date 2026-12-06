# Third-party notices

The `cartable` binary is built with Native AOT: it holds the .NET runtime and these libraries, compiled into one file.
Each comes with its license below; RaceLang itself is under the MIT or the Apache 2.0 license (`LICENSE-MIT`,
`LICENSE-APACHE`). On Linux, `cartable` uses the ICU library of the system, which it does not ship.

| Component | License | Source |
|-----------|---------|--------|
| .NET runtime and libraries | MIT | <https://github.com/dotnet/runtime> |
| System.CommandLine | MIT | <https://github.com/dotnet/command-line-api> |
| Spectre.Console, Spectre.Console.Ansi | MIT | <https://github.com/spectreconsole/spectre.console> |
| MessageFormat | MIT | <https://github.com/jeffijoe/messageformat.net> |
| Unicode CLDR plural rules, inside MessageFormat | Unicode License V3 | <https://cldr.unicode.org> |

Their versions are those of `global.json` and `Directory.Packages.props`, which every release builds with.

The .NET runtime includes parts of other projects, listed with their licenses in
<https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT>.

The binary holds nothing of `benchmarks/programs/`, which keeps programs of other projects and their ports, each
under the license that its folder holds:

- five programs of pyperformance, under its MIT license (`benchmarks/programs/pyperformance/COPYING`). richards keeps
  the line "Java version: Copyright (C) 1995 Sun Microsystems, Inc." of the Java program it was translated from, a
  line with no license text of its own; pyperformance distributes the program under its MIT license, and the ports
  keep the line;
- nbody, which pyperformance took from the Computer Language Benchmarks Game, also under the revised BSD license
  (`benchmarks/programs/nbody/LICENSE-BENCHMARKS-GAME`);
- k-nucleotide and fasta, from the Computer Language Benchmarks Game, under the revised BSD license
  (`benchmarks/programs/benchmarksgame/LICENSE`).

## MIT License

Copyright (c) .NET Foundation and Contributors (the .NET runtime and libraries, System.CommandLine)

Copyright (c) 2020 Patrik Svensson, Phil Scott, Nils Andresen (Spectre.Console)

Copyright (c) 2014 Jeff Hansen (MessageFormat)

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
documentation files (the "Software"), to deal in the Software without restriction, including without limitation the
rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit
persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the
Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE
WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

## Unicode License V3

COPYRIGHT AND PERMISSION NOTICE

Copyright © 1991-2026 Unicode, Inc.

NOTICE TO USER: Carefully read the following legal agreement. BY DOWNLOADING, INSTALLING, COPYING OR OTHERWISE USING
DATA FILES, AND/OR SOFTWARE, YOU UNEQUIVOCALLY ACCEPT, AND AGREE TO BE BOUND BY, ALL OF THE TERMS AND CONDITIONS OF THIS
AGREEMENT. IF YOU DO NOT AGREE, DO NOT DOWNLOAD, INSTALL, COPY, DISTRIBUTE OR USE THE DATA FILES OR SOFTWARE.

Permission is hereby granted, free of charge, to any person obtaining a copy of data files and any associated
documentation (the "Data Files") or software and any associated documentation (the "Software") to deal in the Data
Files or Software without restriction, including without limitation the rights to use, copy, modify, merge, publish,
distribute, and/or sell copies of the Data Files or Software, and to permit persons to whom the Data Files or Software
are furnished to do so, provided that either (a) this copyright and permission notice appear with all copies of the
Data Files or Software, or (b) this copyright and permission notice appear in associated Documentation.

THE DATA FILES AND SOFTWARE ARE PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT
LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT OF THIRD PARTY RIGHTS.

IN NO EVENT SHALL THE COPYRIGHT HOLDER OR HOLDERS INCLUDED IN THIS NOTICE BE LIABLE FOR ANY CLAIM, OR ANY SPECIAL
INDIRECT OR CONSEQUENTIAL DAMAGES, OR ANY DAMAGES WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF OR IN CONNECTION WITH THE USE OR PERFORMANCE OF
THE DATA FILES OR SOFTWARE.

Except as contained in this notice, the name of a copyright holder shall not be used in advertising or otherwise to
promote the sale, use or other dealings in these Data Files or Software without prior written authorization of the
copyright holder.
