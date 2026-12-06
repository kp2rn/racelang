# Diagnostics

<!-- Written by tests/Cartable.Syntax.Tests/Diagnostics/DiagnosticReferenceTests.cs from DiagnosticCatalog and Resources/Explanations.resx: change those, then run `just update-expected`. -->

Every error and warning of Cartable is an entry of this page: a rule of Race, with a name such as `invalid-declaration`,
which the output shows, `error[invalid-declaration]`, and a code such as `3014`: the digit of its category, then a
number. `cartable explain` takes either and shows the explanation in your language; links to this page use the name. A
category without entries keeps its digit for the work that will fill it.

| Category | Name | Entries |
|---|---|---|
| `1` | The command line | 2 |
| `2` | Files and projects | 3 |
| `3` | Syntax | 25 |
| `4` | RaceDoc | 0 |
| `5` | Names, scopes, modules and visibility | 0 |
| `6` | Types and inference | 0 |
| `7` | Semantics and control flow | 0 |
| `8` | Ownership and copies | 0 |
| `9` | Concurrency | 0 |
| `A` | Style, conventions and formatting | 3 |
| `B` | Rust: generation, rustc and cargo, the embedded toolchain, running programs | 0 |
| `C` | Interop with Python, Rust, Lua and other languages | 0 |
| `F` | Bugs in cartable | 1 |

## 1 The command line

### `invalid-command-line`

Code: `1001`. Severity: error.

The command line does not fit what cartable accepts: a command or an option it does not have, a language it does not
speak, a diagnostic it does not know, or an option without its value. The message says which; `cartable --help` lists
the commands, and `cartable <command> --help` the options and arguments of one.

Wrong:

```sh
cartable build
```

Right:

```sh
cartable fmt
```

### `invalid-path`

Code: `1002`. Severity: error.

A path on the command line names no file and no folder, or a file whose name does not end with `.race`. A relative path
starts from the current folder. cartable refuses a file of another language rather than read it as Race, and maybe
rewrite it.

Wrong:

```sh
cartable fmt srcs
```

Right:

```sh
cartable fmt src
```

## 2 Files and projects

### `file-access`

Code: `2001`. Severity: error.

cartable could not read or write a file: it may lack the permission, or another program may be using the file. The file
is left as it was; the message gives the reason the system gave.

### `file-not-utf8`

Code: `2002`. Severity: error.

Every Race source is UTF-8 text. This file has bytes that are not UTF-8, so cartable leaves it alone rather than replace
them. Save the file as UTF-8 in your editor.

### `invalid-editorconfig`

Code: `2003`. Severity: error.

`cartable fmt` reads the `.editorconfig` files of each `.race` file, as editors do, and a Race file has one form:
indented with spaces, its lines ended by `lf`, `utf-8` text, with a line break at its end and no spaces at the end of a
line. So `indent_style`, `end_of_line`, `charset`, `insert_final_newline` and `trim_trailing_whitespace` may only be
`space`, `lf`, `utf-8`, `true` and `true`: another value would have the editor and `cartable fmt` undo each other.
`indent_size` takes 1 to 16 spaces; `max_line_length`, `cartable_max_parameters` and `cartable_max_nesting` take a whole
number from 1 or `off`, and no other key starts with `cartable_`. Every line is a `[section]`, a `key = value` pair or a
comment. While an `.editorconfig` breaks these rules, the `.race` files it governs are left unchanged. A project whose
other files differ gives Race a `[*.race]` section at the end of the file.

## 3 Syntax

### `invalid-name`

Code: `3001`. Severity: error.

A name uses only ASCII letters, digits and `_`, and starts with a letter or `_`: everyone can type it, two different
names never look alike, and the Rust or Python code that receives it accepts it as it is; any letter is fine in text and
comments. A word of the language is not a name: a keyword such as `class` or `self`, a built-in type such as `int` or
`text`, or a word reserved for later versions of Race, `async`, `await`, `spawn` and `unsafe`, so that a program written
today still works with them. `python`, `init`, `get`, `set`, `extend`, `some`, `ok`, `err` and `range` are keywords only
in their own place, such as `python` right after `use`, and names everywhere else.

Wrong:

```race
café is 1
```

Right:

```race
cafe is 1
```

### `invalid-number`

Code: `3002`. Severity: error.

A number is written with the digits of its base, with `_` only between two digits to group them: `1_000_000`, `0xFF`,
`0b1010`, `0o755`. A floating-point number has digits on both sides of its point, so that `1.` never reads like the
start of a method call: `1.0`. A number has no type suffix: its type comes from the context, or from a conversion such
as `10 as u8`.

Wrong:

```race
limit is 1__000
```

Right:

```race
limit is 1_000
```

### `invalid-text`

Code: `3003`. Severity: error.

Text is written between double quotes and ends on its line, and every text is interpolated: a hole, `{total}`, inserts
the value of one expression, `{price:.2}` formats it, as in Rust, and the hole ends with its `}`. A brace that belongs
to the text is doubled, `{{` and `}}`; the escapes are `\n`, `\r`, `\t`, `\0`, `\\`, `\"`, `\'` and `\u{20AC}`. A
character is one letter between single quotes: `'a'`. Text over several lines starts on the line after its `"""` and
ends with `"""` alone on a line, whose indentation is removed from every line.

Wrong:

```race
greeting is "Hello
```

Right:

```race
greeting is "Hello"
```

### `invalid-regex`

Code: `3004`. Severity: error.

A regular expression literal starts and ends with `/` on one line: `/\d+/`. Inside, `\/` is a `/`, and a `/` inside a
class, `[/]`, needs no escape. The letters after it change how it matches: `i` ignores case, `m` makes `^` and `$` match
at each line, `s` lets `.` match a line break and `x` allows spaces and comments, each once. There is no `g`: `find`
gives the first match and `find_all` every one.

Wrong:

```race
digits is /\d+/g
```

Right:

```race
digits is /\d+/
```

### `unexpected-character`

Code: `3005`. Severity: error.

This character starts no name, number, operator or text. Race has no `;`, no `\` to continue a line, and its comments
start with `//`. A carriage return (U+000D) is refused anywhere, in a comment or a text too, unless a line feed follows
it: a carriage return alone may show in an editor as the end of a line, which Race does not see.

Wrong:

```race
total is 1;
```

Right:

```race
total is 1
```

### `text-direction`

Code: `3006`. Severity: error.

Some Unicode characters change the direction of the text around them (U+202A to U+202E, U+2066 to U+2069). In a comment
or a literal, they can make an editor show code in another order than the one the compiler reads (Trojan Source). Remove
them; text that needs one writes it as an escape, such as `\u{202E}`.

Right:

```race
mark is "\u{202E}"
```

### `invalid-indentation`

Code: `3007`. Severity: error.

Race reads blocks from indentation, in spaces only. A line that ends a block goes back to the indentation of a block
around it, never between two levels, and a line that starts with `.`, `|>`, `||>` or `|*>` continues the line above,
indented deeper than it. As soon as the file can be read, `cartable fmt` corrects the indentation, to 4 spaces per level
or the `indent_size` of its `.editorconfig`.

Wrong:

```race
if ready
    start()
  stop()
```

Right:

```race
if ready
    start()
stop()
```

### `invalid-block`

Code: `3008`. Severity: error.

A block is the lines indented under its header, deeper than it: an `if`, a `for`, a `fn`, a `match`, or a line inside
brackets that ends with the `=>` of a lambda. The header needs no `:` at its end and no braces, the block starts on the
next line, never after the header on its line, and an empty block holds `pass`. A line is indented deeper than the one
above it only to start a block.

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

### `unclosed-bracket`

Code: `3009`. Severity: error.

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

### `missing-comma`

Code: `3010`. Severity: error.

Two elements of a list, of arguments or of parameters follow each other without the `,` between them.

Wrong:

```race
print(a b)
```

Right:

```race
print(a, b)
```

### `unexpected-token`

Code: `3011`. Severity: error.

The code here fits no form Race knows: the message names what was expected and what was found. Most mistakes have an
error of their own that says how to fix them; this one often follows from a word missing just before, on this line or
the one above.

Wrong:

```race
total is 1 2
```

Right:

```race
total is 1 + 2
```

### `nesting-too-deep`

Code: `3012`. Severity: error.

Blocks, expressions, types and patterns nest at most 128 levels deep, counted together. A block counts one level, and an
expression, a type or a pattern one more than what holds it: a block, brackets, a text hole, a type with arguments, or
an operator that nests on its right, as `not`, a sign, `**` and `else`. So a constant holds 127 parentheses one inside
another, and a statement in a function 126. Deeper, Cartable skips the construct and reports the first one: no program
needs that much, and it would overflow the stack of the compiler. Give a part of it a name, with a variable, a function
or a type alias.

### `code-outside-function`

Code: `3013`. Severity: error.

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

### `invalid-declaration`

Code: `3014`. Severity: error.

Race declares a name with `is`: `total is 0`, `mut count: int is 0` for a name whose value changes, `const LIMIT is 10`,
a field `total: int is price * quantity`, a default `port: int is 80`. Neither `let` nor `var` comes before a variable:
`mut`, `shared` or `atomic` may, to say how its value changes. A type follows the name, after `:`. `=` only changes the
value of a name declared with `mut`, so that a declaration and an assignment never look alike.

Wrong:

```race
total: float = 0.0
```

Right:

```race
total: float is 0.0
```

### `invalid-function`

Code: `3015`. Severity: error.

A function is declared with `fn`, its parameters in parentheses, even when it has none, each with its type after its
name, then its result type after `:`: `fn total(items: Item[]): int`. A method reaches its object through `self`, which
it does not declare, and a constructor is an `init`.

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

### `invalid-lambda`

Code: `3016`. Severity: error.

A lambda starts with `lambda`, then its parameters, each a name with an optional type, then `=>` and its value: `lambda
x => x * 2`, `lambda a, b => a + b`, `lambda item: Item => item.sku`. The parameters have no parentheses, no default and
no trailing comma. Inside brackets, a lambda whose `=>` ends its line takes a block, and the comma after the block
starts the next line.

Wrong:

```race
xs |> map(x => x * 2)
```

Right:

```race
xs |> map(lambda x => x * 2)
```

### `invalid-call`

Code: `3017`. Severity: error.

A call names its function and its arguments in parentheses: `connect(host, port: 9000)`, a named argument with `:`, as a
field is. A type is built by calling it, `Dog("Rex")`, and a value is converted with `as`, `n as float`, never by
calling a built-in type; reading a number from text can fail, so it has its own function, `int.parse(text)`.

Wrong:

```race
connect(port=9000)
```

Right:

```race
connect(port: 9000)
```

### `invalid-operator`

Code: `3018`. Severity: error.

Race writes logic in words, `and`, `or`, `not`, and comparison and arithmetic in symbols. It compares with `==` and
`!=`, and `=` only changes a variable, in a statement of its own. Comparisons chain in one direction only, `0 <= x <
10`, read as `0 <= x and x < 10`; a chain that turns, `low < x > high`, is written with `and`.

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

### `invalid-if`

Code: `3019`. Severity: error.

An `if` starts a statement with its block; `else if` and `else` continue it, lined up with it, and there is no `elif`.
`a if condition else b` is a value, so it always has its `else`, to have a value in every case.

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

### `invalid-pattern`

Code: `3020`. Severity: error.

A `match` arm is a pattern, then `=>` and what to do on the same line, or a block below it. A pattern is a value such as
`0` or `"GET"`, a name, `_`, a variant such as `Done(id)`, `some v`, `ok`, `err e`, or a type test `name: Type`, the
name first. `err` always names its error, since a `match` handles every error. There is no `case`.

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

### `invalid-error-handling`

Code: `3021`. Severity: error.

Race has no exceptions. A function that can fail says so in its signature, `fn find(sku: text): Product ! NotFound`, and
leaves with an error through `fail`. The caller handles the result: `match` with `ok` and `err e =>`, `else` to replace
a failure with a value, or `try` before an expression to pass it on. There is no `throw`, `raise` or `try` block.

Wrong:

```race
throw NotFound(sku)
```

Right:

```race
fail NotFound(sku)
```

### `invalid-import`

Code: `3022`. Severity: error.

Race imports with `use` and `.` only: `use std.fs`, `use std.time.{now, Instant}`, `use python pandas as pd` for a
Python package. The last segment is what is imported, a module, a type or a function, and no import takes every name of
a module.

Wrong:

```race
import pandas as pd
```

Right:

```race
use python pandas as pd
```

### `invalid-inheritance`

Code: `3023`. Severity: error.

A class gets the members of one parent class with `extends`, and an interface those of other interfaces; `extends` comes
before `implements`: `class Dog extends Animal implements Pet`. A struct, a record or an enum has no parent: it shares
behavior through interfaces, with `implements`.

Wrong:

```race
class Circle(Shape)
    pass
```

Right:

```race
class Circle extends Shape
    pass
```

### `invalid-member`

Code: `3024`. Severity: error.

A member of a type is a field, `name: Type`, with its value after `is` if any; a method, `fn`; or a constructor,
`init(parameters)` with its block, which has no result, or `static init`, which has no parentheses. A property computed
at each read has a `get` block under its field line, and a `set(value)` block when it can be written; a field that only
restricts who writes it takes a bare `private set`. None of them stands at the top of a file.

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

### `invalid-loop`

Code: `3025`. Severity: error.

A loop goes through values: `for item in items`, `for (key, value) in prices`, and `while` repeats while its condition
holds. Its header takes no parentheses around it and no `:`, and Race counts with `range`: `for i in range(0, 10)` goes
from 0 included to 10 excluded. There is no loop of three parts, `foreach` or `of`.

Wrong:

```race
for (int i = 0; i < 3; i++)
    print(i)
```

Right:

```race
for i in range(0, 3)
    print(i)
```

## A Style, conventions and formatting

### `line-too-long`

Code: `A001`. Severity: warning.

A line is at most `max_line_length` columns wide on screen: 128, unless the `.editorconfig` of the file sets another
number or `off`. `cartable fmt` breaks a wider line at its lists in brackets, one element per line, and at its chains,
one step per line; what no rule breaks, such as a long text, a comment or a condition without brackets, stays, with this
warning. Put the expression in parentheses and break it where it reads well, as `cartable fmt` keeps the line breaks
written inside brackets, or give a part of it a name, with a variable or a function; split a long text in two texts
joined by `+`, and a long comment over two lines. Like every warning of style, it makes only `cartable fmt --check`
fail.

### `too-many-parameters`

Code: `A002`. Severity: warning.

A function or an `init` takes at most `cartable_max_parameters` parameters: 7, unless the `.editorconfig` of the file
sets another number or `off`. A call with many arguments is easy to get wrong, as two of the same type can swap unseen,
and a function that needs that many often does several things. Group the parameters that go together in a `record`, or
split the function. Like every warning of style, it makes only `cartable fmt --check` fail.

### `too-many-nested-blocks`

Code: `A003`. Severity: warning.

A block is at most `cartable_max_nesting` levels deep inside its function: 5, unless the `.editorconfig` of the file
sets another number or `off`. The block of an `if`, an `else`, a `for`, a `while`, a `parallel`, a `lock`, a lambda or
an arm of a `match`, and the arms of a `match`, count one level each; the body of the function counts none. Each level
is one more condition to keep in mind to read a line. Move the inner blocks into a function, or leave early with
`return` or `continue`, so that the rest of the block loses a level. Like every warning of style, it makes only
`cartable fmt --check` fail.

## F Bugs in cartable

### `internal-error`

Code: `F001`. Severity: error.

cartable stopped on an exception: it is a bug in cartable, never in your code. Please report it at
<https://github.com/kp2rn/racelang/issues> with the command and the message.
