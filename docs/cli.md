# The cartable command

For people who run `cartable`: its commands, its options, the language of its messages and its exit codes. The `cartable
--help` of each command shows the same, in your language.

## Commands

| Command | What it does |
|---------|--------------|
| `cartable fmt [--check] [<paths>...]` | Formats `.race` files in their canonical layout (spec 3.5), in place. Folders are searched recursively for `.race` files, in any case, skipping those whose name starts with a dot and links to folders; the default path is the current folder. A file with errors, or one that is not UTF-8, is left unchanged and reported. A symbolic link is formatted through, and a file keeps its permissions. With `--check`, nothing changes and the command fails if a file is not in canonical form. |
| `cartable explain <diagnostic>` | Explains a diagnostic: what happened, why, and how to fix it, with an example. Takes its name, `invalid-declaration`, or its code, `3014`, in any case. [diagnostics.md](diagnostics.md) lists them all. |

`cartable run` is planned ([roadmap](roadmap.md)).

## Options

| Option | Meaning |
|--------|---------|
| `-h`, `--help` | Shows the usage, the commands, the options and the exit codes. |
| `--version` | Shows the version of `cartable`, the configuration and the commit it was built from: `cartable 0.1.0-alpha.1 (release, 1a2b3c4)`. |
| `--lang <en\|fr>` | The language of the messages; it works with every command. It takes a BCP 47 tag, which falls back to its language: `fr-CA` gives French. |

## Messages

Every error has a name and a code: `error[invalid-declaration]: message`, where the message says what is wrong. An
error in a source goes on with its place and its code, muted, ` --> main.race:3:18  3014`, its line with the place
marked, then, when they add to the message, a line `= help:` that says what to write and a line `= note:` that says
why. A second place, such as where a bracket left open had to close, is marked with `-` and a label. A line of a source
gives at most one error, its first; a second mistake on it shows once the first is fixed. The same message
with the same values comes back in a file once, with a note that lists its other lines. An error of the command line
ends with its code. Names and codes are the same in every language; [diagnostics.md](diagnostics.md) explains each
one, and after errors `cartable fmt` names the `cartable explain` of the first. A long line shows only the part around
the error, and `cartable fmt` shows the first 20 errors of a file, then how many are left. In a terminal, the output
has colors; in a file, a pipe or CI it is plain text, never wrapped. `NO_COLOR` turns colors off in a terminal too.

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
`error[...]` or `warning[...]`. An error makes the command fail. The family `A` holds the warnings of the formatter,
what it finds and cannot fix: `cartable fmt` shows them and succeeds when it did all it could, and
`cartable fmt --check` fails on them, as it does on a file to format. The families of the analysis, which comes later,
keep their characters: `4` doc comments, `5` names, `6` types, `7` control flow, `8` ownership, `9` concurrency, `B`
Rust and `C` interop.

| Code | Meaning | Families |
|------|---------|----------|
| `0` | Success, warnings of the formatter included. | none, or `A` without `--check` |
| `1` | A problem was found: an error in a file, a file that could not be read or written, or, with `--check`, a file to format or a warning of the formatter. | `2` to `C` |
| `2` | The command line is wrong: an unknown command or option, a path that does not exist, an unknown code for `cartable explain`. | `1` |
| `101` | A bug in `cartable`: please report it at <https://github.com/kp2rn/racelang/issues>. `cartable fmt` reports it on the file, which it leaves unchanged, and formats the next ones. | `F` |

The codes are defined once, in `apps/Cartable.Cli/ExitCode.cs`, and kept within 0 to 255, so that every
shell receives them whole. `cartable` does not use the codes of `sysexits.h` (64 to 78): cargo and rustc, which Race
users meet too, use 0, 1 and 101.
