# Diagnostics

<!-- Written by tests/Cartable.Syntax.Tests/Diagnostics/DiagnosticReferenceTests.cs from DiagnosticCatalog and Resources/Explanations.resx: change those, then run `just update-expected`. -->

Every error and warning of Cartable has a name that never changes, such as `declare-with-is`, which the output shows,
`error[declare-with-is]`, and a code of four hexadecimal digits that files it, such as `4501`: category, subcategory and
number. `cartable explain` takes either and shows the explanation in your language; links to this page use the name. A
planned entry belongs to a later phase: Cartable does not report it yet. A category without entries keeps its digit for
its phase.

| Category | Name | Phase | Entries |
|---|---|---|---|
| `1` | The command line | P1 | 7 |
| `2` | Files and projects | P1 | 2 |
| `3` | Lexical structure and layout | P1 | 25 |
| `4` | Syntax | P1 | 41 |
| `5` | RaceDoc | P2 | 17 |
| `6` | Names, scopes, modules and visibility | P2 | 0 |
| `7` | Types and inference | P2 | 1 |
| `8` | Semantics and control flow | P2 | 0 |
| `9` | Ownership and copies | P2 | 1 |
| `A` | Concurrency | P2 | 0 |
| `B` | Style, conventions and formatting | P2 | 0 |
| `C` | Rust: generation, rustc and cargo, the embedded toolchain, running programs | P3 | 0 |
| `D` | Interop with Python, Rust, Lua and other languages | P5 | 0 |
| `F` | Bugs in cartable | P1 | 1 |

## 1 The command line

### 11 Commands, options and arguments

#### `unknown-command`

Code: `1101`. Severity: error. Status: implemented (P1).

The first word after cartable names a command, and cartable has no command by that name. `cartable --help` lists the
commands; the others arrive in later phases (P4).

Wrong:

```sh
cartable build
```

Right:

```sh
cartable fmt
```

#### `unknown-option`

Code: `1102`. Severity: error. Status: implemented (P1).

An argument that starts with `-` is an option, and this command has none by that name. `cartable <command> --help` lists
the options of a command.

Wrong:

```sh
cartable fmt --fix
```

Right:

```sh
cartable fmt --check
```

#### `unknown-language`

Code: `1103`. Severity: error. Status: implemented (P1).

`--lang` chooses the language of the messages among those Cartable speaks: `en` and `fr`. Without it, cartable speaks
the language of the system, or English.

Wrong:

```sh
cartable --lang de --help
```

Right:

```sh
cartable --lang fr --help
```

#### `invalid-command-line`

Code: `1104`. Severity: error. Status: implemented (P1).

The command line does not fit what the command accepts: an option without its value, or too many arguments. The message
says what is missing; `cartable <command> --help` shows the form.

Wrong:

```sh
cartable --lang
```

Right:

```sh
cartable --lang fr --help
```

#### `unknown-diagnostic`

Code: `1105`. Severity: error. Status: implemented (P1).

`cartable explain` takes the name of a diagnostic, such as `declare-with-is`, or its code, such as `4501`.
docs/diagnostics.md lists them all.

Wrong:

```sh
cartable explain 0000
```

Right:

```sh
cartable explain declare-with-is
```

### 12 Paths

#### `no-such-path`

Code: `1201`. Severity: error. Status: implemented (P1).

A path on the command line names no file and no folder. A relative path starts from the current folder.

Wrong:

```sh
cartable fmt srcs
```

Right:

```sh
cartable fmt src
```

#### `not-race-file`

Code: `1202`. Severity: error. Status: implemented (P1).

A file named on the command line would be read, and maybe rewritten, as Race, but it does not end with `.race`. cartable
refuses it rather than change a file of another language.

Wrong:

```sh
cartable fmt notes.txt
```

Right:

```sh
cartable fmt main.race
```

## 2 Files and projects

### 21 Reading and writing

#### `file-access`

Code: `2101`. Severity: error. Status: implemented (P1).

cartable could not read or write a file: it may lack the permission, or another program may hold the file. The file is
left as it was; the message gives the reason of the system.

#### `file-not-utf8`

Code: `2102`. Severity: error. Status: implemented (P1).

Every Race source is UTF-8 text. This file has bytes that are not UTF-8, so cartable leaves it alone rather than replace
them. Save the file as UTF-8 in your editor.

## 3 Lexical structure and layout

### 31 Names

#### `non-ascii-name`

Code: `3101`. Severity: error. Status: implemented (P1).

A name in Race uses only ASCII letters, digits and `_`: everyone can type it, two different names never look alike, and
the Rust and Python it reaches accept it as it is. Any letter is fine inside text and comments.

Wrong:

```race
café is 1
```

Right:

```race
cafe is 1
```

### 32 Numbers

#### `invalid-number`

Code: `3201`. Severity: error. Status: implemented (P1).

A number has digits of its base, with `_` only between two digits to group them: `1_000_000`, `0xFF`, `0b1010`, `0o755`.

Wrong:

```race
limit is 1__000
```

Right:

```race
limit is 1_000
```

#### `float-without-fraction`

Code: `3202`. Severity: error. Status: implemented (P1).

A floating-point number has digits on both sides of its point, so that `1.` never reads like the start of a method call.
Write `1.0`.

Wrong:

```race
rate is 1.
```

Right:

```race
rate is 1.0
```

#### `number-suffix`

Code: `3203`. Severity: error. Status: implemented (P1).

A number has no type suffix: its type comes from the context, or from a conversion such as `10 as u8`.

Wrong:

```race
size is 10u8
```

Right:

```race
size is 10 as u8
```

### 33 Characters and text

#### `unterminated-char`

Code: `3301`. Severity: error. Status: implemented (P1).

A character literal is one character between single quotes: `'a'`. The closing quote is missing on its line.

Wrong:

```race
letter is 'a
```

Right:

```race
letter is 'a'
```

#### `invalid-char`

Code: `3302`. Severity: error. Status: implemented (P1).

A character literal holds exactly one character. For several characters, or none, write text between double quotes.

Wrong:

```race
word is 'ab'
```

Right:

```race
word is "ab"
```

#### `invalid-escape`

Code: `3303`. Severity: error. Status: implemented (P1).

A backslash in text starts an escape: `\n`, `\r`, `\t`, `\0`, `\\`, `\"`, `\'` or `\u{20AC}`. To write a backslash
itself, double it.

Wrong:

```race
path is "\q"
```

Right:

```race
path is "\\q"
```

#### `unterminated-text`

Code: `3304`. Severity: error. Status: implemented (P1).

Text ends with its closing quote on its own line. For text over several lines, use `"""`.

Wrong:

```race
print("Hello)
```

Right:

```race
print("Hello")
```

#### `multiline-text-opening`

Code: `3305`. Severity: error. Status: implemented (P1).

Multi-line text starts on the line after its opening `"""`: nothing may follow `"""` on its line.

Wrong:

```race
report is """Total
    """
```

Right:

```race
report is """
    Total
    """
```

#### `multiline-text-closing`

Code: `3306`. Severity: error. Status: implemented (P1).

The closing `"""` stands alone on its line, because its indentation is removed from every line of the text.

Wrong:

```race
report is """
    Total"""
```

Right:

```race
report is """
    Total
    """
```

#### `multiline-text-indentation`

Code: `3307`. Severity: error. Status: implemented (P1).

The indentation of the closing `"""` is removed from every line of the text, so no line may be indented less than it.

Wrong:

```race
report is """
  Total
    """
```

Right:

```race
report is """
    Total
    """
```

#### `lone-brace`

Code: `3308`. Severity: error. Status: implemented (P1).

In text, `{` opens a hole and `}` closes it. A brace that belongs to the text is doubled: `{{` and `}}`.

Wrong:

```race
print("a } b")
```

Right:

```race
print("a }} b")
```

#### `unclosed-hole`

Code: `3309`. Severity: error. Status: implemented (P1).

A hole of text, `{expression}`, ends with `}` on the same line. A brace that belongs to the text is doubled: `{{`.

Wrong:

```race
print("Total: {total")
```

Right:

```race
print("Total: {total}")
```

#### `invalid-format-spec`

Code: `330A`. Severity: error. Status: implemented (P1).

A format after the `:` of a hole follows Rust: `[[fill]align][sign][#][0][width][.precision][type]`. The type comes from
the value, so Python's `f`, `d` and `s` are not needed.

Wrong:

```race
print("{price:.2f}")
```

Right:

```race
print("{price:.2}")
```

#### `unterminated-regex`

Code: `330B`. Severity: error. Status: implemented (P1).

A regular expression literal starts and ends with `/` on one line: `/\d+/`. Inside it, `\/` is a `/` and a `/` inside a
class `[/]` needs no escape.

Wrong:

```race
digits is /\d+
```

Right:

```race
digits is /\d+/
```

#### `invalid-regex-flag`

Code: `330C`. Severity: error. Status: implemented (P1).

The letters after the closing `/` change how a regular expression matches: `i` ignores case, `m` makes `^` and `$` match
at each line, `s` lets `.` match a line break and `x` allows spaces and comments. JavaScript's `g` has no meaning in
Race: `find` gives the first match and `find_all` every one.

Wrong:

```race
digits is /\d+/g
```

Right:

```race
digits is /\d+/
```

#### `invalid-regex`

Code: `330D`. Severity: error. Status: planned (P2).

The pattern of a regular expression literal is checked when the program is compiled, with the syntax of Rust's `regex`
crate. It has no look-around and no back-reference, so matching always runs in time linear in the text, and a pattern
cannot hang a program (no ReDoS).

### 34 Characters that start nothing

#### `unexpected-character`

Code: `3401`. Severity: error. Status: implemented (P1).

This character starts no name, number, operator or text. Race has no `;`, no `\` to continue a line, and its comments
start with `//`. A carriage return (U+000D) is refused anywhere, in a comment or a text too, unless a line feed follows
it: alone, an editor may show it as the end of a line, which Race does not see.

Wrong:

```race
total is 1;
```

Right:

```race
total is 1
```

#### `text-direction`

Code: `3402`. Severity: error. Status: implemented (P1).

Some Unicode characters change the direction of the text around them (U+202A to U+202E, U+2066 to U+2069). In a comment
or a literal, they can make an editor show code in another order than the one the compiler reads (Trojan Source). Remove
them; text that needs one writes its escape, such as `\u{202E}`.

Right:

```race
mark is "\u{202E}"
```

### 35 Indentation

#### `tab-indentation`

Code: `3501`. Severity: error. Status: implemented (P1).

Race indents with spaces only, 4 per level, so that every editor shows the same blocks. Replace the tabs of the
indentation with spaces; `cartable fmt` keeps them right afterwards.

#### `misaligned-dedent`

Code: `3502`. Severity: error. Status: implemented (P1).

A line that ends a block goes back to the indentation of a block around it. This one stops between two levels.

Wrong:

```race
if ready
    go()
  stop()
```

Right:

```race
if ready
    go()
stop()
```

#### `unexpected-indentation`

Code: `3503`. Severity: error. Status: implemented (P1).

A line is indented deeper only to start the block of the line above, such as an `if` or a `fn`. Here the line above
starts no block.

Wrong:

```race
total is 1
    print(total)
```

Right:

```race
total is 1
print(total)
```

#### `expected-block`

Code: `3504`. Severity: error. Status: implemented (P1).

A line such as `if`, `for` or `fn`, or a line that ends with the `=>` of a lambda inside brackets, is followed by its
block, indented one level deeper. An empty block holds `pass`.

Wrong:

```race
if ready
go()
```

Right:

```race
if ready
    go()
```

### 36 Line joining

#### `continuation-indentation`

Code: `3601`. Severity: error. Status: implemented (P1).

A line that starts with `.`, `|>`, `||>` or `|*>` continues the line above, and is indented deeper than it so that the
reader sees it belongs there.

Wrong:

```race
names is people
|> map(lambda p => p.name)
```

Right:

```race
names is people
    |> map(lambda p => p.name)
```

#### `unclosed-bracket`

Code: `3602`. Severity: error. Status: implemented (P1).

A `(`, `[` or `{` is closed before the next statement starts. Cartable closes it there to read on, and points at the
bracket that was left open.

Wrong:

```race
print(max(1, 2)
```

Right:

```race
print(max(1, 2))
```

## 4 Syntax

### 41 Tokens and separators

#### `expected-token`

Code: `4101`. Severity: error. Status: implemented (P1).

The grammar needs a precise word or symbol here, which the message names. Add it, or check the line above.

Wrong:

```race
for x
    pass
```

Right:

```race
for x in xs
    pass
```

#### `unexpected-token`

Code: `4102`. Severity: error. Status: implemented (P1).

The statement is complete, and something else follows it on the line. Race has one statement per line.

Wrong:

```race
total is 1 2
```

Right:

```race
total is 1 + 2
```

#### `missing-comma`

Code: `4103`. Severity: error. Status: implemented (P1).

Two elements of a list, of arguments or of parameters follow each other without the `,` between them.

Wrong:

```race
print(a b)
```

Right:

```race
print(a, b)
```

### 42 Expressions

#### `expected-expression`

Code: `4201`. Severity: error. Status: implemented (P1).

A value is needed here: a literal, a name, a call, an operation. The message says what was found instead.

Wrong:

```race
total is 1 +
```

Right:

```race
total is 1 + 2
```

#### `conditional-without-else`

Code: `4202`. Severity: error. Status: implemented (P1).

A conditional value reads `a if condition else b`: what is declared always has a value, so the value for when the
condition is false is required. An `if` that starts a line is a statement, with a block of its own.

Wrong:

```race
size is 2 if big
```

Right:

```race
size is 2 if big else 1
```

#### `chained-comparison`

Code: `4203`. Severity: error. Status: removed in 0.1.0-alpha.1 (P1).

No longer reported: `0 <= x < 10` is a chain, read as `0 <= x and x < 10`, with `x` evaluated once. A chain that goes
both ways is `comparison-chain-direction`.

#### `comma-in-lambda-block`

Code: `4204`. Severity: error. Status: implemented (P1).

A statement never ends with a `,`, so the comma that follows a lambda's block starts the line after it, under the block.
Cartable ends the block at the misplaced comma to read on.

Wrong:

```race
steps is [
    lambda x =>
        return x,
    lambda y => y,
]
```

Right:

```race
steps is [
    lambda x =>
        return x
    ,
    lambda y => y,
]
```

#### `comparison-chain-direction`

Code: `4205`. Severity: error. Status: implemented (P1).

A chain of comparisons goes one way: `<` with `<=`, or `>` with `>=`, as in `0 <= x < 10`. `low < x > high`, `a == b ==
c` and `a < b in xs` have no such reading, and Race does not guess one. Join the comparisons with `and`: `low < x and
high < x`.

Wrong:

```race
if low < x > high
    pass
```

Right:

```race
if low < x and x > high
    pass
```

#### `nesting-too-deep`

Code: `4206`. Severity: error. Status: implemented (P1).

Blocks, expressions, types and patterns nest at most 128 levels deep, counted together. A block counts one level, and an
expression, a type or a pattern one more than what holds it: a block, brackets, a text hole, a type with arguments, or
an operator that nests on its right, as `not`, a sign, `**` and `else`. So a constant holds 127 parentheses one inside
another, and a statement in a function 126. Deeper, Cartable skips the construct and reports the first one: no program
needs that much, and it would overflow the stack of the compiler. Give a part of it a name, with a variable, a function
or a type alias.

### 43 Declarations and types

#### `expected-declaration`

Code: `4301`. Severity: error. Status: implemented (P1).

A file holds `module` and `use` lines, then declarations: functions, types, constants. Statements belong inside a
function.

Wrong:

```race
1 + 2
```

Right:

```race
const THREE is 1 + 2
```

#### `code-outside-function`

Code: `4303`. Severity: error. Status: implemented (P1).

Statements run inside a function. A program starts with `fn main()`, which holds the statements to run.

Wrong:

```race
print(1)
```

Right:

```race
fn main()
    print(1)
```

#### `expected-type`

Code: `4304`. Severity: error. Status: implemented (P1).

A type is needed here, after a `:` or in a signature: `int`, `text`, `Product`, `int[]`, `text?`.

Wrong:

```race
private fn square(x: ): int
    return x * x
```

Right:

```race
private fn square(x: int): int
    return x * x
```

#### `reserved-word`

Code: `4305`. Severity: error. Status: implemented (P1).

A word of the language cannot be a name: a keyword such as `class` or `override`, or a word kept for later versions of
Race, `async`, `await`, `spawn` or `unsafe`, so that a program written today keeps working then. Choose another name.

Wrong:

```race
spawn is 1
```

Right:

```race
spawned is 1
```

#### `function-parentheses`

Code: `4306`. Severity: error. Status: implemented (P1).

A function always lists its parameters in parentheses, even when it has none: `fn main()`. Without them, `fn tag: text`
in an interface would read as a property `tag: text`.

Wrong:

```race
private fn main
    pass
```

Right:

```race
private fn main()
    pass
```

#### `import-colon`

Code: `4307`. Severity: error. Status: implemented (P1).

Race imports with `.` and no other separator: `use std.fs` imports the module `fs`, used as `fs.read_text(path)`, and
`use std.time.{now, Instant}` imports several names. The last segment is what is imported, a module, a type or a
function. `:` keeps one meaning in Race, "of type", and no import takes every name of a module.

Wrong:

```race
use std:fs
```

Right:

```race
use std.fs
```

#### `property-arrow`

Code: `4308`. Severity: error. Status: implemented (P1).

A member takes its value with `is`, as a variable does: `total: int is price * quantity`. The same line is a stored
field when the value reads no member of the type, and a computed property, evaluated at each read, when it does. `=>` is
left to lambdas and `match` arms.

Wrong:

```race
public total: int => price * quantity
```

Right:

```race
public total: int is price * quantity
```

#### `set-without-get`

Code: `4309`. Severity: error. Status: implemented (P1).

A property with a `set` block also has a `get` block, since a value that is written and never read gives nothing back:
`public fahrenheit: float`, then `get` with the computation and `set(value)` with the assignment. A field that only
restricts who writes it takes a bare `private set` and no block. `get` and `set` are read under a field line only;
everywhere else they are ordinary names.

Wrong:

```race
public class C
    public x: int
        set(value)
            pass
```

Right:

```race
public class C
    public x: int
        get
            return 1
        set(value)
            pass
```

### 44 Statements and patterns

#### `expected-pattern`

Code: `4401`. Severity: error. Status: implemented (P1).

A pattern is needed here: a value, a name, `_`, a variant such as `Done(id)`, or `some v`.

Wrong:

```race
match code
    => print(code)
```

Right:

```race
match code
    _ => print(code)
```

#### `expected-arrow`

Code: `4402`. Severity: error. Status: implemented (P1).

A `match` arm is a pattern, then `=>` and what to do on the same line, or a block below it.

Wrong:

```race
match code
    404 print("lost")
```

Right:

```race
match code
    404 => print("lost")
```

#### `else-without-if`

Code: `4403`. Severity: error. Status: implemented (P1).

An `else` continues the `if` just above it, at the same indentation. Line it up with its `if`, or remove it.

Wrong:

```race
print(0)
else
    print(1)
```

Right:

```race
if ready
    print(0)
else
    print(1)
```

#### `error-needs-name`

Code: `4404`. Severity: error. Status: implemented (P1).

The error of a `T ! E` always has a name, as the value of `ok` or `some` can: `err e => print(e.message)`. `err` alone
and `err _` would drop it, and a `match` must handle every error. Name it, and give its class after a `:` to match one
class: `err e: OutOfStock =>`. `ok =>` alone is fine when the value is not used.

Wrong:

```race
match take()
    ok => pass
    err => pass
```

Right:

```race
match take()
    ok => pass
    err e => pass
```

### 45 Habits of other languages

#### `declare-with-is`

Code: `4501`. Severity: error. Status: implemented (P1).

Race declares a name with `is` and changes the value of a `mut` name with `=`, so a declaration and a change never look
alike.

Wrong:

```race
total: float = 0.0
```

Right:

```race
total: float is 0.0
```

#### `let-and-var`

Code: `4502`. Severity: error. Status: implemented (P1).

Race declares a name without a keyword: `total is 0`, or `mut total is 0` for a name whose value changes.

Wrong:

```race
let total = 0
```

Right:

```race
total is 0
```

#### `python-def`

Code: `4503`. Severity: error. Status: implemented (P1).

Race declares a function with `fn` and the type of each parameter, without a `:` at the end of the line.

Wrong:

```race
def greet(name):
    pass
```

Right:

```race
fn greet(name: text)
    pass
```

#### `python-import`

Code: `4504`. Severity: error. Status: implemented (P1).

Race imports with `use`: `use python pandas as pd` for a Python package, `use std.math` for the standard library.

Wrong:

```race
import pandas as pd
```

Right:

```race
use python pandas as pd
```

#### `python-lambda`

Code: `4505`. Severity: error. Status: implemented (P1).

A function value is written `lambda x => expression`, and `lambda a, b => a + b` for several parameters. The value
follows `=>`, not `:`, and a typed parameter is `lambda item: Item => item.sku`.

Wrong:

```race
xs |> map(lambda x: x * 2)
```

Right:

```race
xs |> map(lambda x => x * 2)
```

#### `f-string`

Code: `4506`. Severity: error. Status: implemented (P1).

Every text is interpolated in Race: `"Total: {total}"` needs no `f` before its quote.

Wrong:

```race
print(f"Total: {total}")
```

Right:

```race
print("Total: {total}")
```

#### `elif`

Code: `4507`. Severity: error. Status: implemented (P1).

Race writes `else if`, not `elif`.

Wrong:

```race
if x < 0
    print(1)
elif x > 0
    print(2)
```

Right:

```race
if x < 0
    print(1)
else if x > 0
    print(2)
```

#### `use-and`

Code: `4508`. Severity: error. Status: implemented (P1).

Race writes the logical operators as words: `and`, not `&&`.

Wrong:

```race
if a && b
    pass
```

Right:

```race
if a and b
    pass
```

#### `use-or`

Code: `4509`. Severity: error. Status: implemented (P1).

Race writes the logical operators as words: `or`, not `||`.

Wrong:

```race
if a || b
    pass
```

Right:

```race
if a or b
    pass
```

#### `use-not`

Code: `450A`. Severity: error. Status: implemented (P1).

Race writes the logical operators as words: `not x`, not `!x`.

Wrong:

```race
if !done
    pass
```

Right:

```race
if not done
    pass
```

#### `named-argument-equals`

Code: `450B`. Severity: error. Status: implemented (P1).

A named argument is written with `:`, `port: 9000`, as a field is; `=` only changes a variable.

Wrong:

```race
connect(port=9000)
```

Right:

```race
connect(port: 9000)
```

#### `header-colon`

Code: `450C`. Severity: error. Status: implemented (P1).

A block starts with its indentation: the first line of an `if`, a `for` or a `fn` needs no `:` at its end.

Wrong:

```race
for n in range(3):
    print(n)
```

Right:

```race
for n in range(3)
    print(n)
```

#### `braces-block`

Code: `450D`. Severity: error. Status: implemented (P1).

Race marks blocks by indentation, not braces: remove `{` and `}`, and indent the lines of the block by 4 spaces.

Wrong:

```race
if ready {
    go()
}
```

Right:

```race
if ready
    go()
```

#### `equals-in-condition`

Code: `450E`. Severity: error. Status: implemented (P1).

`=` changes the value of a variable, in a statement of its own. To compare two values, write `==`.

Wrong:

```race
if x = 1
    pass
```

Right:

```race
if x == 1
    pass
```

#### `inheritance`

Code: `450F`. Severity: error. Status: implemented (P1).

A class gets the members of one parent class with `extends`, and an interface those of other interfaces. A struct, a
record or an enum has no parent: it shares behavior through interfaces, `implements`.

Wrong:

```race
private class Circle(Shape)
    pass
```

Right:

```race
private class Circle extends Shape
    pass
```

#### `convert-with-as`

Code: `4510`. Severity: error. Status: implemented (P1).

Race writes a conversion `value as Type`: `n as float`, `byte as u16`, `price as text`. Between numbers it never fails:
an integer keeps its low bits and a float is cut toward zero. Reading a number from text can fail, so it has its own
function: `int.parse(text)`.

Wrong:

```race
ratio is float(done) / 2.0
```

Right:

```race
ratio is done as float / 2.0
```

#### `result-arrow`

Code: `4511`. Severity: error. Status: implemented (P1).

A function's result type follows a `:`, as the type of a variable, a field or a parameter does: `fn total(): int`. The
`->` of Rust has no meaning in Race, and a function type is written the same way: `fn(int): bool`.

Wrong:

```race
private fn total() -> int
    return 3
```

Right:

```race
private fn total(): int
    return 3
```

#### `lambda-keyword`

Code: `4512`. Severity: error. Status: implemented (P1).

Every lambda starts with `lambda`, so that a `(` is never a guess: `lambda x => x * 2`, `lambda a, b => a + b`. The
parameters have no parentheses, each takes an optional type, `lambda item: Item => item.sku`, and `=>` ends the list and
starts the value.

Wrong:

```race
xs |> map(x => x * 2)
```

Right:

```race
xs |> map(lambda x => x * 2)
```

#### `throw`

Code: `4513`. Severity: error. Status: implemented (P1).

Race has no exceptions: a function says in its signature that it can fail, `fn find(sku: text): Product ! NotFound`, and
leaves with an error through `fail`, also after `else`: `products.get(sku) else fail NotFound(sku)`. An error is an
object of a class that extends `Error`. The cause is an argument, `fail ConfigError("bad file", source: e)`, and `fail
e` fails again with an error that was caught.

Wrong:

```race
throw NotFound(sku)
```

Right:

```race
fail NotFound(sku)
```

#### `try-catch`

Code: `4514`. Severity: error. Status: implemented (P1).

Race has no exceptions, so no block that catches them: a call that can fail gives a result. `match` handles each case,
`err e: NotFound =>` one class of errors and `err e =>` the others; `find(sku) else none` replaces a failure with a
value; `try find(sku)`, before one expression, passes it to the caller. What `finally` does goes after the `match`.

Wrong:

```race
try:
    take(sku)
except NotFound as e:
    print(e)
```

Right:

```race
match take(sku)
    ok => pass
    err e: NotFound => print(e)
    err e => fail e
```

## 5 RaceDoc

### 51 Where doc comments go

#### `missing-doc`

Code: `5101`. Severity: warning. Status: planned (P2).

A `public` item or member has no doc comment (racedoc.md, section 6). An `override` needs none: it keeps the comment of
the member it replaces.

#### `misplaced-doc`

Code: `5102`. Severity: error. Status: planned (P2).

A doc comment documents nothing, or `@example setup` is outside the module comment.

#### `empty-summary`

Code: `5103`. Severity: warning. Status: planned (P2).

A doc comment starts with a tag, without its summary sentence.

### 52 Tags

#### `missing-param-doc`

Code: `5201`. Severity: error. Status: planned (P2).

A documented function or variant does not document every parameter or field.

#### `unknown-param`

Code: `5202`. Severity: error. Status: planned (P2).

`@param` names a parameter or a field that does not exist.

#### `duplicate-tag`

Code: `5203`. Severity: error. Status: planned (P2).

The same `@param` or `@fails` appears twice, or `@returns` twice.

#### `tag-order`

Code: `5204`. Severity: warning. Status: planned (P2).

The tags are out of the order of racedoc.md, section 2, or `@param` out of the order of the signature.

#### `returns-without-result`

Code: `5205`. Severity: error. Status: planned (P2).

`@returns` documents a function that has no result.

#### `unknown-fails`

Code: `5206`. Severity: error. Status: planned (P2).

`@fails` names a class that is neither the error type of the function nor a subclass of it.

#### `missing-fails-doc`

Code: `5207`. Severity: warning. Status: planned (P2).

A documented `public` function can fail with an error class that has no `@fails`, nor any of its parents.

#### `deprecated-use`

Code: `5208`. Severity: warning. Status: planned (P2).

Code uses an item marked `@deprecated`.

### 53 Links

#### `broken-doc-link`

Code: `5301`. Severity: error. Status: planned (P2).

A link of a doc comment names a symbol that does not exist.

### 54 Examples

#### `example-without-code`

Code: `5401`. Severity: error. Status: planned (P2).

`@example` is not followed by a code fence, or an `output` fence has no example.

#### `example-uses-non-public`

Code: `5402`. Severity: error. Status: planned (P2).

An example uses an `internal` or `private` item, which a doctest cannot see.

#### `example-without-library`

Code: `5403`. Severity: error. Status: planned (P2).

An example is in a file that has no `public` item, so it cannot become a doctest.

#### `unknown-example-option`

Code: `5404`. Severity: error. Status: planned (P2).

An option of `@example` is not one of racedoc.md, section 4.2, or names a diagnostic that does not exist.

#### `bad-without-good`

Code: `5405`. Severity: warning. Status: planned (P2).

A `bad` example is not followed by a `good` one.

## 7 Types and inference

### 71 Conversions

#### `invalid-cast`

Code: `7101`. Severity: error. Status: planned (P2).

`as` converts between numbers, from a character to an integer and from a `u8` to a character, from text to its bytes
(`u8[]`) or its characters (`char[]`), from any value to `text`, and to a type that declares `from` for the type of the
value. To tell whether a value of an interface is a class, use a type pattern: `if animal is d: Dog`. Any other pair has
no conversion, since `as` never fails: `"42" as int` would read a number from text, which can fail; write
`int.parse("42")`.

## 9 Ownership and copies

### 91 Moves

#### `use-after-move`

Code: `9101`. Severity: error. Status: planned (P2).

A class object is used after it moved to another owner (spec 12.2); take a `cloneof` of the object before it moves to
keep a copy.

## F Bugs in cartable

### F1 Internal errors

#### `internal-error`

Code: `F101`. Severity: error. Status: implemented (P1).

cartable stopped on an exception: it is a bug in cartable, never in your code. Please report it at
<https://github.com/kp2rn/racelang/issues> with the command and the message.
