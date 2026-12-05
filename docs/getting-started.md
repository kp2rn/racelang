# Getting started

For people who try Race for the first time: what `cartable` does today, how to install it and use it on a first file. No
Race program runs yet: the compiler reads Race, explains its errors and formats it, and the [roadmap](roadmap.md) says
what comes next.

## Install

There is no release yet: `cartable` runs from the sources, with the .NET SDK of [global.json](../global.json). Clone the
repository and check that `cartable` starts:

```sh
git clone https://github.com/kp2rn/racelang
dotnet run --project racelang/apps/Cartable.Cli -- --version
```

Where this page writes `cartable`, write `dotnet run --project racelang/apps/Cartable.Cli --`, with the path of your
clone.

## A first file

Make a new, empty folder outside the clone, and run the commands of this page in it. Save this there as `hello.race`,
indented by two spaces as a quick draft would be:

```text
fn main()
  names is ["Ada","Linus"]
  for name in names
      print("Hello, {name}!")
```

A program starts at `main`. `is` gives a name its value, a block is
the indented lines under its header, and every text in quotes can hold `{expressions}`. The
[specification](spec/race-v0.md) describes the whole language, and the [golden examples](../examples/) show it in
whole programs.

## Format

Each file has one canonical form ([spec 3.5](spec/race-v0.md#35-canonical-form)). `cartable fmt --check` says which
files are not in it, and changes nothing:

```text
$ cartable fmt --check .
  not formatted  hello.race
error: 1 file not formatted (0.11s)
Run cartable fmt to format it.
```

`cartable fmt` rewrites them in place:

```text
$ cartable fmt .
  formatted      hello.race
ok: 1 file formatted (0.11s)
```

```race
fn main()
    names is ["Ada", "Linus"]
    for name in names
        print("Hello, {name}!")
```

A folder is searched with its subfolders. The exit code says what happened: `0` when everything is fine, `1` when a
file has errors or, with `--check`, is not formatted ([cli.md](cli.md#exit-codes)).

## Errors

A file with errors is left unchanged, and each error says what is wrong and how to fix it. Write a total the way
another language would:

```text
fn main()
    mut total: float = 0.0
    print(total)
```

```text
$ cartable fmt .
error[invalid-declaration]: Race declares a name with `is`, not `=`
 --> total.race:2:22  3015
  |
2 |     mut total: float = 0.0
  |                      ^
  = help: write `mut total: float is 0.0`
  = note: `=` changes the value of a name declared with `mut`

error: 1 file with errors left unchanged, 1 already formatted (0.15s)
Run cartable explain invalid-declaration to learn why.
```

`invalid-declaration` is the name of the error, and `3015` its code. `cartable explain` takes either and shows why the
rule exists, with a wrong and a right example; [diagnostics.md](diagnostics.md) lists every error.

```sh
cartable explain invalid-declaration
```

## In French

`cartable` writes its messages in the language of the system when it speaks it, English or French, and in English
otherwise. `--lang` or the variable `CARTABLE_LANG` chooses ([cli.md](cli.md#language)):

```sh
cartable --lang fr fmt .
```

## Next

- [cli.md](cli.md): every command, option and exit code.
- [spec/race-v0.md](spec/race-v0.md): the language.
- [roadmap.md](roadmap.md): what comes next, and when Race programs will run.
- [Issues](https://github.com/kp2rn/racelang/issues): where to ask a question or report a problem.
