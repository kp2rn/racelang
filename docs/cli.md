# The cartable command

For people who run `cartable`: its commands, its options, the language of its messages and its exit codes. The `cartable
--help` of each command shows the same, in your language.

## Commands

| Command | What it does |
|---------|--------------|
| `cartable fmt [--check] [<paths>...]` | Formats `.race` files in their canonical layout (spec 3.5), in place, with the [settings](#settings) of their `.editorconfig`. Folders are searched recursively for `.race` files, in any case, skipping those whose name starts with a dot and links to folders; the default path is the current folder. A file with errors, or one that is not UTF-8, is left unchanged and reported. A symbolic link is formatted through, and a file keeps its permissions. With `--check`, nothing changes and the command fails if a file is not in canonical form or has a warning. |
| `cartable explain <diagnostic>` | Explains a diagnostic: what happened, why, and how to fix it, with an example. Takes its name, `invalid-declaration`, or its code, `3014`, in any case. [diagnostics.md](diagnostics.md) lists them all. |

`cartable run` is planned ([roadmap](roadmap.md)).

## Options

| Option | Meaning |
|--------|---------|
| `-h`, `--help` | Shows the usage, the commands, the options and the exit codes. |
| `--version` | Shows the version of `cartable`, the configuration and the commit it was built from: `cartable 0.1.0-alpha.1 (release, 1a2b3c4)`. |
| `--lang <en\|fr>` | The language of the messages; it works with every command. It takes a BCP 47 tag, which falls back to its language: `fr-CA` gives French. |

## Settings

`cartable fmt` takes its settings from the `.editorconfig` files of each `.race` file, as every editor that follows
[EditorConfig](https://editorconfig.org) does: the file of its folder and of each folder above it, up to one with
`root = true`, a closer file and a later section winning. Keys and values are read in any case, `unset` gives a key
its default back, and the keys that are not below belong to other tools, but for those that start with `cartable_`.

| Key | Default | What it sets |
|-----|---------|--------------|
| `indent_size` | `4` | The spaces of a level of indentation, from 1 to 16. |
| `max_line_length` | `128` | The widest line, in columns on screen, or `off`. A wider line is broken at its lists and chains ([spec 3.5](spec/race-v0.md#35-canonical-form)); what no rule breaks, such as a long text or comment, stays. |
| `cartable_max_parameters` | `7` | The most parameters of a function or an `init`, or `off`. |
| `cartable_max_nesting` | `5` | The most levels of indentation inside a function, or `off`: the block of an `if`, `else`, `for`, `while`, `parallel`, `lock`, lambda or `match` arm is one level, and so are the arms of a `match`. |

What goes over a limit is a warning, shown at its place as an error is: `line-too-long` for a line that no rule
breaks, `too-many-parameters` at the name of the function, and `too-many-nested-blocks` at the first block too deep.
`cartable fmt` shows the warnings of each file that it writes or finds formatted, and they do not make it fail.
`cartable fmt --check` fails on them; it shows none for a file to format, as their places would be in the text that
`cartable fmt` writes. The summary line counts the warnings apart from the files.

A Race file is indented with spaces, ends its lines with LF, is UTF-8, and ends with one line break and no spaces at
the end of a line. `indent_style`, `end_of_line`, `charset`, `insert_final_newline` and `trim_trailing_whitespace`
may only say so: `space`, `lf`, `utf-8`, `true` and `true`, as another value would have the editor and `cartable fmt`
undo each other. For such a value, or one that a key of the table does not take, `cartable fmt` leaves the `.race`
files that it governs unchanged, shows the error `invalid-editorconfig` at the value, with what to write, and fails;
so it does for a key that starts with `cartable_` and that it does not read, a typo most likely, and for a line of an
`.editorconfig` that is no section, pair or comment. An `.editorconfig` that cannot be read leaves its files unchanged
too, with the `file-access` or `file-not-utf8` that a source would give. A project whose other files differ gives
Race a section of its own at the end of the file, as a later section wins:

```ini
[*.race]
end_of_line = lf
max_line_length = 100
```

## Messages

Every error or warning has a name and a code: `error[invalid-declaration]: message`, where the message says what is
wrong. One in a source goes on with its place and its code, muted, ` --> main.race:3:18  3014`, its line with the place
marked, then, when they add to the message, a line `= help:` that says what to write and a line `= note:` that says why.
A second place, such as where a bracket left open had to close, is marked with `-` and a label. A line of a source gives
at most one error, its first; a second mistake on it shows once the first is fixed. The same message with the same
values comes back in a file once, with a note that lists its other lines. An error of the command line ends with its
code. Names and codes are the same in every language; [diagnostics.md](diagnostics.md) explains each one, and
`cartable fmt` names the `cartable explain` of the first error that teaches a rule, not `unexpected-token`, or else of
the first warning. A long line shows only the part around the place, and `cartable fmt` shows the first 20 errors or
warnings of a file, then how many are left. In a terminal, the output has colors; in a file, a pipe or CI it is plain
text, never wrapped. `NO_COLOR` turns colors off in a terminal too.

## Language

The language of the messages is, in order:

1. `--lang`, which refuses a language Cartable does not speak;
2. the environment variable `CARTABLE_LANG`, such as `CARTABLE_LANG=fr`, ignored when Cartable does not speak it;
3. the language of the system: on Linux and macOS, `LC_ALL`, then `LC_MESSAGES`, then `LANG`; on Windows, the display
   language;
4. English.

Numbers follow the formats of the language asked for, with its region: `fr-CA` writes French with Canadian formats.

## Exit codes

Each diagnostic belongs to a family, the first character of its code, and has a severity, which its label shows:
`error[...]` or `warning[...]`. An error makes the command fail, with the code of its family below; a warning makes
only `cartable fmt --check` fail, with `1`. The warnings of today are those of the family `A`, style: what the
formatter finds and cannot fix ([settings](#settings)). The families of the analysis, which comes later, keep their
characters: `4` doc comments, `5` names, `6` types, `7` control flow, `8` ownership, `9` concurrency, `B` Rust and `C`
interop.

| Code | Meaning |
|------|---------|
| `0` | Success: no error. |
| `1` | A problem was found: an error in a file, a file that could not be read or written, an `.editorconfig` that cannot apply, or, with `--check`, a file to format or a warning. |
| `2` | The command line is wrong, an error of the family `1`: an unknown command or option, a path that does not exist, an unknown code for `cartable explain`. |
| `101` | A bug in `cartable`, an error of the family `F`: please report it at <https://github.com/kp2rn/racelang/issues>. `cartable fmt` reports it on the file, which it leaves unchanged, and formats the next ones. |

The codes are defined once, in `apps/Cartable.Cli/ExitCode.cs`, and kept within 0 to 255, so that every
shell receives them whole. `cartable` does not use the codes of `sysexits.h` (64 to 78): cargo and rustc, which Race
users meet too, use 0, 1 and 101.
