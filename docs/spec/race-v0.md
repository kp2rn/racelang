# Race language specification, v0 (layer 1)

For people who write Race and for those who build its compiler: what Race v0 is, rule by rule. The
[getting started](../getting-started.md) guide comes first for a newcomer.

Status: frozen until five outside users have given feedback. Until that feedback, these features are deferred: the
parser still reads them, and the compiler will neither analyze them nor emit Rust for them.

- Class inheritance (10.8): `extends` on a class, `abstract`, `virtual`, `override`, `sealed`, `protected` and `base`.
- `static` and `partial` (10.8), `internal` (4.2), `record` (10.3), and in a type, `readonly`, `lazy`, `const`, `get`,
  `set` and properties computed from an `is` value (10.1).
- Extensions with `extend` (10.9), type aliases with `type` (4.4) and the `module` line (4.1).
- Generators, `yield`, `Iterator<T>` and `Iterable<T>` (6.8), lambda blocks (7.9), `xor` (7.3), and `else return`,
  `else break` and `else continue` (7.6).
- Type patterns and field patterns (section 9).
- The `parallel` block (13.1), `|*>` (8.3), `shared` and `lock` (13.4), and `atomic` (13.5).
- `copyof` and `original` (12.4), and regular expression literals (2.4, 15.7).
- The types `decimal`, `i8`, `i16`, `i32`, `i64`, `i128`, `u128`, `f32` and `f64` (5.1).
- In doc comments, everything beyond `///` text and one `@example` ([racedoc.md](racedoc.md)).

Scope: layer 1 (the compiler manages memory), structured concurrency and `use python`. `use rust`, async, attributes,
packages and layer 3 are out of scope (see [section 18](#18-out-of-scope-for-v0)).

- The formal grammar is in [grammar.ebnf](grammar.ebnf).
- Documentation comments are specified in [racedoc.md](racedoc.md).
- Design choices and what was rejected are in [docs/decisions/](../decisions/).
- The golden examples in [examples/](../../examples/) are normative. When this document and an example disagree,
  one of them is a bug: fix it, do not keep both.

Contents:

1. [Source files](#1-source-files)
2. [Lexical structure](#2-lexical-structure)
3. [Lines and indentation](#3-lines-and-indentation)
4. [Program structure](#4-program-structure)
5. [Types](#5-types)
6. [Declarations and statements](#6-declarations-and-statements)
7. [Expressions](#7-expressions)
8. [Pipelines](#8-pipelines)
9. [Patterns](#9-patterns)
10. [Types you define](#10-types-you-define)
11. [Errors](#11-errors)
12. [Values and memory](#12-values-and-memory)
13. [Concurrency](#13-concurrency)
14. [Python interop](#14-python-interop)
15. [Standard library v0](#15-standard-library-v0)
16. [Documentation comments](#16-documentation-comments)
17. [Lowering to Rust](#17-lowering-to-rust)
18. [Out of scope for v0](#18-out-of-scope-for-v0)
19. [Golden examples](#19-golden-examples)

## 1. Source files

- Encoding is UTF-8. Line endings are LF or CRLF (CRLF is read as LF). A carriage return without a line feed after it
  is an error anywhere, comments and text included (`unexpected-character`).
- The file extension is `.race`. A program's entry point is `fn main()` in `src/main.race`.
- In v0, every program is a single file. Multi-file modules are specified with name resolution in P2 (4.1).
- Blocks, expressions, types and patterns nest at most 128 levels deep, counted together; deeper gives the error
  `nesting-too-deep`. A block counts one level, and an expression, a type or a pattern one more than what holds it: a
  block, brackets, a text hole, a type with arguments, or an operator that nests on its right, such as `not`, a sign,
  `**` and `else`. So a constant holds 127 parentheses one inside another, and a statement in a function 126.

## 2. Lexical structure

### 2.1 Comments

| Form | Meaning |
|------|---------|
| `// text` | Comment to the end of the line. Not copied to the generated Rust. |
| `/// text` | Doc comment of the next item, field, variant or member. |
| `//! text` | Doc comment of the file's module. Only at the top of the file, after the optional `module` line. |

There are no block comments. A comment cannot hold a character that changes the direction of the text (U+202A to
U+202E, U+2066 to U+2069): it could show the code in another order than the one the compiler reads (Trojan Source).
Doc comments are Markdown with tags, checked by the compiler and compiled to rustdoc;
their examples become Rust doctests: see [racedoc.md](racedoc.md).

```race
/// Builds a "read holding registers" (function 0x03) request frame.
private fn encode(request: ReadRequest): u8[]
    frame.push((crc & 0xFF) as u8)              // Modbus sends the low byte first
```

### 2.2 Identifiers

`[A-Za-z_][A-Za-z0-9_]*`: ASCII only, for good. Any character is fine in text and comments.

| Kind | Convention | Example |
|------|------------|---------|
| variables, functions, fields, properties, parameters | `snake_case` | `unit_price`, `parse_line` |
| types you define, interfaces, enum variants, type aliases | `PascalCase` | `LineItem`, `Sensor`, `BadCrc` |
| constants | `SCREAMING_SNAKE_CASE` | `MAX_RETRIES` |
| modules | `PascalCase` segments in `module`, `snake_case` in `use` | `Shop.Inventory`, `std.fs` |

Variant names must start with an uppercase letter: in a pattern, an uppercase name is a variant and a lowercase name is
a new binding (section 9). The other conventions are checked as warnings. `_` alone is the discard name. Identifiers
that start with `__` are reserved for generated code.

### 2.3 Keywords

Reserved keywords, never usable as identifiers (58):

```text
abstract   and        as         assert     atomic     base       break      class
cloneof    const      continue   copyof     else       enum       extends    fail
false      fn         for        if         implements in         interface  internal
is         lambda     lazy       lock       match      module     mut        none
not        or         original   override   parallel   partial    pass       private
protected  public     readonly   record     return     sealed     self       shared
static     struct     true       try        type       use        virtual    while
xor        yield
```

The names of the built-in types (5.1) are reserved too (19): `int`, `float`, `decimal`, `bool`, `char`, `text`,
`never`, `i8`, `i16`, `i32`, `i64`, `i128`, `u8`, `u16`, `u32`, `u64`, `u128`, `f32`, `f64`.

Reserved for later phases, not usable as identifiers today: `async`, `await`, `spawn`, `unsafe`.

None of these words is a name: where one clearly stands for a name, as in `base is 3`, the error is `invalid-name`.

Contextual keywords keep their meaning only in one position and stay valid identifiers elsewhere:

- `python` right after `use`.
- `get` and `set` at the start of a line of the block under a field line (10.1).
- `extend` at the start of a member, after its modifiers, where a type follows (10.9).
- `init` at the start of a member, after its modifiers, when `(` follows, or alone on its line after `static` (10.4).
- `some`, `ok`, `err` and `range` at the start of a pattern (section 9).

Prelude names are always in scope and cannot be redefined: the library types of 5.2 (`Map`, `Set`, `Error`,
`IoError`, `PyError`, `PyObject`, `Iterator`), the interface `Iterable` (6.8) and the functions of 15.1.

### 2.4 Literals

| Literal | Examples | Notes |
|---------|----------|-------|
| Integer | `42`, `1_000_000`, `0xFF`, `0b1010`, `0o755` | `_` only between digits. No suffix: the type comes from context, default `int`. |
| Float | `3.14`, `0.5`, `1e-9`, `6.02e23`, `250_000.0` | Digits are required on both sides of `.`: `1.` and `.5` are invalid. Default `float`; `decimal` when the context needs it. |
| Bool | `true`, `false` | |
| None | `none` | The empty value of every optional type `T?`. |
| Char | `'a'`, `'\n'`, `'\''`, `'\u{20AC}'` | One Unicode scalar value. |
| Text | `"Hello, {name}!"` | Single line. Always interpolated. |
| Multi-line text | `"""` ... `"""` | See 2.5. |
| Regular expression | `/\d+/`, `/^error:/i`, `/[/,]\s*/` | Single line, read as written: no escapes to double, no holes. Flags `i`, `m`, `s`, `x`. See below and 15.7. |

Escapes: `\n`, `\r`, `\t`, `\0`, `\\`, `\"`, `\'`, `\u{XXXX}`. Literal braces are written `{{` and `}}`. A character
that changes the direction of the text (U+202A to U+202E, U+2066 to U+2069) is written as an escape, `\u{202E}`, never
as itself.

A regular expression literal starts with a `/` where a value is expected: after `is`, `=`, `(`, `[`,
`,`, an operator or a keyword such as `return`. After a value (a name, a literal, `)`, `]`) or after `copyof`,
`cloneof` and `original`, `/` divides, as in JavaScript (write `cloneof (/re/)`): `x / 2 / y` divides twice,
`split(/\s+/)` passes a pattern. `//` always starts a comment, so a pattern is never empty. Inside, `\/` is a `/`, and
a `/` inside a class, `[/]`, needs no escape. The letters right after the closing `/` are flags, each at most once: `i`
ignores case, `m` makes `^` and `$` match at each line, `s` lets `.` match a line break, `x` allows spaces and `#`
comments. There is no `g`: the method says how many matches (`find`, `find_all`). The pattern follows the syntax of
Rust's `regex` crate and is checked at compile time; it has no look-around and no back-reference, so a match always
runs in time linear in the text (no ReDoS).

Lists `[1, 2]`, maps `{"a": 1}` and tuples `(1, "a")` are expressions (section 7).

### 2.5 String interpolation

Every text literal is interpolated. A hole is `{expression}` or `{expression:spec}`.

- The expression can be any expression, including calls, pipelines and text literals: `"{names |> join(", ")}"`.
- The spec starts at the first `:` that is outside parentheses, brackets, braces and strings, so `{xs[1:3]}` is a
  slice, not a spec.
- The spec follows Rust's format spec: `[[fill]align][sign][#][0][width][.precision][type]`, with align `<` `^` `>`
  and type empty, `x`, `X`, `o`, `b`, `e` or `E`. Examples: `{price:.2}`, `{name:<12}`, `{byte:02X}`, `{n:>5}`.
- A value without a spec prints as described in 7.12.
- In single-line text, a hole ends on its line like the text itself: a missing `}` is reported there.

Multi-line text:

```race
report is """
    # Report for {site}

    Total: {total:.2}
    """
```

- The opening `"""` is followed by a line break, which is not part of the text.
- The closing `"""` stands alone on its line. Its indentation is removed from every content line; each non-blank line
  must start with at least that indentation.
- The line break before the closing `"""` is not part of the text. The value above is
  `"# Report for …\n\nTotal: …"`.
- Escapes and interpolation work as in single-line text.

### 2.6 Operators and punctuation

```text
+   -   *   /   %   **  ==  !=  <   <=  >   >=  &   |   ^   ~   <<  >>
=   +=  -=  *=  /=  %=  &=  |=  ^=  <<= >>=
|>  ||> |*> =>  !   ?   .   ,   :   (   )   [   ]   {   }   @
```

Logical operators are the words `and`, `or`, `not`. `@` is reserved for attributes (P10). `!` and `?` appear only in
types (`T ! E`, `T?`).

## 3. Lines and indentation

### 3.1 Logical lines

A statement ends at the end of its line. There is no `;` and only one statement per line.

### 3.2 Blocks

A block header is followed by an indented block. There is no `:` at the end of a header.

Block headers: `fn`, `struct`, `record`, `class`, `enum`, `interface`, `extend`, `init`, `static init`, `get`,
`set(value)`, `if`, `else`, `else if`, `while`, `for`, `parallel for`, `parallel`, `lock`, `match`, and a `match` arm
written without `=>`. Inside brackets, so is a line that ends with the `=>` of a lambda (3.4).

```race
private fn label(n: int): text
    if n < 0
        return "negative"
    return "positive"
```

A block cannot be empty: write `pass`.

### 3.3 Indentation algorithm

The lexer turns indentation into `INDENT` and `DEDENT` tokens with a stack of indentation widths, starting with `[0]`.
For each logical line that is not blank and not comment-only:

1. Count the leading spaces. A tab in indentation is an error.
2. Width greater than the top of the stack: push it and emit `INDENT`.
3. Width equal to the top: emit nothing.
4. Width smaller: pop and emit `DEDENT` until the top is equal. If no stack entry is equal, it is an error
   ("this line does not line up with any enclosing block").

Each logical line ends with `NEWLINE`. At the end of the file, the lexer emits `NEWLINE` if needed, then one `DEDENT`
per open level.

The parser reports an `INDENT` after a line that is not a block header ("unexpected indentation"), and a missing
`INDENT` after a header ("expected an indented block").

The lexer accepts any consistent width. The canonical width is 4 spaces, or the `indent_size` of the project, produced
by `cartable fmt` (P1).

Example token stream:

```text
private fn main()        PRIVATE FN IDENT ( ) NEWLINE
    x is 1               INDENT IDENT IS INT NEWLINE
    if x > 0             IF IDENT > INT NEWLINE
        print(x)         INDENT IDENT ( IDENT ) NEWLINE
                         DEDENT DEDENT EOF
```

### 3.4 Line joining

- Inside `( )`, `[ ]` and `{ }`, line breaks and indentation are ignored. Trailing commas are allowed.
- A line whose first token is `.`, `|>`, `||>` or `|*>` continues the previous line, for chains. It must be indented
  deeper than the line it continues.
- There is no `\` line continuation. Use parentheses.
- Inside brackets, a line that ends with the `=>` of a lambda is the header of a block (7.9),
  whose lines follow 3.3. They are deeper than the line of the `=>`. The
  block ends, with a `NEWLINE` and its `DEDENT`s, at the first line that is not, at a line that starts with a comma, or
  at the bracket that closes the one around the lambda. Joining then resumes: the line after the block starts with that
  closing bracket or with a comma. A comma never ends the last line of the block.

```race
restock is items.values
    |> filter(lambda item => item.quantity <= item.reorder_level)
    |> sorted_by(lambda item => item.sku)

neighbors is (
    grid[index(x - 1, y)] + grid[index(x + 1, y)]
    + grid[index(x, y - 1)] + grid[index(x, y + 1)]
)

totals is orders |> map(lambda order =>
    subtotal is order.lines |> map(lambda line => line.total) |> sum()
    return subtotal * (1.0 - order.discount)
)
```

```text
f(lambda x =>            IDENT ( LAMBDA IDENT => NEWLINE
    return x             INDENT RETURN IDENT NEWLINE
)                        DEDENT ) NEWLINE
```

### 3.5 Canonical form

`cartable fmt` (P1) produces exactly one layout, and the golden examples already follow it. A project changes only the
spaces of a level and the width of a line, in its `.editorconfig` ([cli.md](../cli.md#settings)):

- 4 spaces per level, no tabs, no trailing spaces, one final line break, never two blank lines in a row.
- Order at the top of a file: `module` line, `//!` module doc, `use` lines, then items. One blank line between these
  groups and between top-level items and members. No blank line between two `use` lines, two enum variants,
  two methods without a body (required or `abstract`) or two one-line `const` items, when neither has a doc comment.
  Between two fields (a field may be a computed property) the author's single blank line is kept. A property with
  accessors has one blank line around it, as a function has, and none between its accessors. Inside a function
  and a `match`, single blank lines are kept, except at the start of a block.
- Line breaks inside brackets and before a chain line (`.`, `|>`, `||>`, `|*>`) are the author's, and kept. A line
  inside a bracket is indented one level deeper than the line of the bracket, and its closing bracket goes back to
  that level; a chain line is indented one level deeper than its expression. Comments keep their line: a comment as
  deep as a block that ends below it stays in that block, one below the last element of a list and deeper than its
  closing bracket stays with the elements, and a comment at the end of a line keeps the spaces before it.
- A line is at most 128 columns wide on screen. A wider line is broken as its author could have broken it, at its
  outermost point first, then inside it while the line is still too wide. A point is a list in brackets, which then
  has one element per line, or a chain, a pipeline or a chain of two calls or more, which then has one step per line,
  before each pipe or each `.` of a call. Of points side by side, a list after which the rest of the line fits comes
  first, the one that holds the most, the last of equals; when there is none, the last one. A list of one element
  breaks only when its element then fits, or holds a point. Nothing breaks past the limit, nor inside a text. A chain
  does not break as the operand of an operator, a sign or `not` too, in parentheses or after `try` too: its steps
  would line up with those of the chain beside it, or its first line read as all that the operator applies to. Nor
  does it break in the header of a block or the value of a property with accessors, where its last step would stand
  where the block starts. A comment at the end of a line never makes its code break. What no rule breaks, such as a
  text, a comment or a condition without brackets, stays.
- A lambda's block is indented one level deeper than the line of its `=>`. When the block is the last
  element, the closing bracket starts the next line, at the indentation of the line that opened it; when another
  element follows, a comma starts the next line, at that of the `=>`. Alone,
  the lines of the block do not make the list around it one of several lines; a comment above its comma does.
- Modifiers in this order: visibility, `static`, `abstract`, `sealed`, `virtual`, `override`, `partial`, `readonly`,
  `lazy`, `shared`, `atomic`.
- One space around binary operators, pipes, `=`, `is` and `=>`; none inside brackets; `name: Type` with no
  space before `:`; no spaces around `.`, nor around `:` in slices.
- A multi-line bracketed list has one element per line and a trailing comma, which goes before a comment that ends the
  line of the last element.
- A multi-line text is kept as written, and so is a hole in it that spans lines, whose lines belong to the text; their
  line breaks are LF, as everywhere.

## 4. Program structure

A file contains, in this order: an optional `module` line, the module doc (`//!`), `use` lines, then items in any
order. Statements exist only inside functions.

| Item | Form |
|------|------|
| Module name | `module Shop.Inventory` |
| Import | `use std.fs`, `use std.time.{now, Instant}`, `use python pandas as pd` |
| Constant | `[visibility] const NAME[: Type] is expression` |
| Type alias | `[visibility] type Name[<T>] is Type` |
| Function | `[visibility] fn name[<T>](params) [: Type] [! ErrorType]` + block |
| Type | `[visibility] struct`, `record`, `class`, `enum` or `interface` + members (section 10) |
| Extension | `[visibility] extend Type` + members (10.9) |

### 4.1 Modules and imports

`module A.B` names the file's module. It is optional for a single-file program; in v0 it has no other effect. Multi-file
projects (P2) map `module Shop.Inventory` to `src/shop/inventory.race`.

`use` makes names from another module available. `.` is the only separator, and `:` keeps its single
meaning, "of type". The last segment is what is imported, a module, a type or a function; the compiler knows which.

| Form | Effect |
|------|--------|
| `use std.fs` | the module `fs`: `fs.read_text(path)` |
| `use std.collections.Map` | one name |
| `use std.collections.Map as M` | one name, renamed |
| `use std.time.{now, Instant}` | several names |
| `use std.time.{now as clock_now, Instant as Clock}` | several names, renamed |
| `use python pandas as pd` | a Python module (section 14) |
| `use python numpy.ndarray` | one name from a Python module |

There is no import of every name of a module. The `:` of earlier Race and the `::` of Rust give `invalid-import` once
per line and are read as the `.`.

- Importing a name that is already visible is an error ("`now` is already imported from `std.time`").
- Unused imports are warnings.

### 4.2 Visibility

An item or a member may state its visibility first. Without one, it is `private`, so that leaving the word out never
shares anything; writing `private` says the same.

| Keyword | On a module item | On a member of a type |
|---------|------------------|-----------------------|
| `public` | visible to every module, to other packages (P11) and to doc examples | visible wherever the type is |
| `internal` | visible inside the package only | visible inside the package only |
| `protected` | not allowed | visible inside the class and its subclasses only |
| `private` | visible inside this file only | visible inside the type only |

- Visibility is not written on enum variants (they share their enum's), interface members (they share their
  interface's), `static init`, parameters, locals and local constants.
- A member cannot be more visible than its type: a `public` method of an `internal` class is `internal`.
- `fn main()` is `private`.
- There is one visibility per declaration: neither `private protected` nor `protected internal`.

### 4.3 Functions

```text
private fn schedule(principal: float, annual_rate: float, years: int is 20): Payment[]
public fn take(name: text, quantity: int): Product ! StockError
private fn save(tasks: Task[]) ! IoError
private fn main()
```

- Parentheses are always written, even when a function has no parameters: `fn main()`, `fn reset()`. Calls use them
  too: `reset()`.
- Every parameter has a type. A parameter with a default value (`cost: float is 1.0`) can be left out by callers.
- `: T` declares the result, as it declares the type of a parameter, and `! E` the error type (section 11). Both are
  optional.
- `T[]` as a parameter type accepts any list of `T`: `sensors: Sensor[]` takes a list of objects of every class that
  implements `Sensor`.

### 4.4 Constants and type aliases

```race
public const DIM is 384
private const ALPHA is 0.24             // diffusion number: must stay below 0.25 for stability
private const G is 4.0 * math.PI * math.PI
public type Embedding is f32[DIM]
```

- A constant's value is computed at compile time: literals, operators, other constants and the constants of the
  standard library (`math.PI`, `int.MAX`). It never changes and is the same everywhere.
- A constant can also be declared inside a function or a type, where it is visible only there.
- A type alias is another name for a type, as in C#'s `using`. It does not create a new type: an `Embedding` is an
  `f32[384]`.
- Constants and type aliases are written with `is`, as variables (6.1), fields and default values are: `is` gives a
  name its value, `=` changes it (6.3), `:` names an argument (7.10).

### 4.5 The entry point

`fn main()`, or `fn main() ! ErrorType`, is the entry point. If `main` fails, standard error gets
`error: ` and the message, the trace, then each cause with its own trace (section 11), and the exit code is 1. A
`PyError` adds the Python traceback after its trace (section 14).

## 5. Types

### 5.1 Built-in types

Built-in types are lowercase keywords.

| Race | Meaning | Rust |
|------|---------|------|
| `int` | 64-bit signed integer, the default integer | `i64` |
| `i8`, `i16`, `i32`, `i64`, `i128` | sized signed integers | same |
| `u8`, `u16`, `u32`, `u64`, `u128` | sized unsigned integers | same |
| `float` | 64-bit IEEE 754, the default floating-point number | `f64` |
| `f32`, `f64` | sized floating-point numbers | same |
| `decimal` | exact base-10 number, 28 significant digits, for money | `rust_decimal::Decimal` |
| `bool` | `true` / `false` | `bool` |
| `char` | Unicode scalar value | `char` |
| `text` | UTF-8 text | `String`, `&str` |
| `never` | the type of an expression that never produces a value (`fail`, `panic`) | `!` |

### 5.2 Composite and library types

| Race | Meaning | Rust |
|------|---------|------|
| `T[]` | list, growable | `Vec<T>`, `&[T]`, `&mut [T]`, `&mut Vec<T>` |
| `T[N]` | fixed-size array, `N` a constant | `[T; N]` |
| `Map<K, V>` | hash map, unordered | `HashMap<K, V>` |
| `Set<T>` | hash set, unordered | `HashSet<T>` |
| `(A, B, ...)` | tuple, 2 elements or more | `(A, B, ...)` |
| `T?` | optional value | `Option<T>` |
| `T ! E` | value or error | `Result<T, Failure>` (17, rule 42) |
| `fn(A, B): R` | function value | `impl Fn(A, B) -> R` |
| `Error` | any error | `Failure` (owned), `&dyn ErrorClass` (lent) (17, rule 42), as for every error class |
| `IoError` | file or OS error | the same; it holds a `std::io::Error` |
| `PyError` | Python exception | the same; it holds a `PyErr` |
| `PyObject` | any Python object | `Bound<'py, PyAny>` |
| `Instant`, `Duration` | from `std.time` | `std::time::Instant`, `std::time::Duration` |
| `Iterator<T>` | a sequence computed on demand, read once (6.8) | the generator's struct (17, rule 29), `impl Iterator<Item = T>` (parameter), `Box<dyn Iterator<Item = T>>` (stored) |
| an interface used as a type | any object whose type implements it | `&dyn I` (parameter), `Box<dyn I>` (stored) |
| a parent class used as a type | any object of the class or of a subclass (12.2) | `&dyn CClass` (lent), `Box<dyn CClass>` (owned) (17, rule 37) |

There is no `List<T>` type: `T[]` is the list, as in C#. Suffixes combine from left to right: `int[][]` is a list of
lists, `(float, float, int)[]` a list of tuples, `text[]?` an optional list.

The "Rust" column shows what the emitter chooses from; sections 12 and 17 say how it picks.

### 5.3 Inference

- Locals take the type of their initializer. Parameters, return types, fields and properties are always written.
- Empty literals `[]` and `{}` and `none` need a type from context: an annotation, a parameter or a field.
- Integer literals take the type their context needs (`u16` for `value: u16 is 0xFFFF`), else `int`. Float literals
  are `float` unless the context needs `f32` or `decimal`.

### 5.4 Conversions

`as` says what something becomes. In a `use` line, it is the name an import takes:
`use python numpy as np` (4.1). In an expression, it is the type a value becomes: `value as Type`. A conversion with
`as` never fails; what can fail, such as reading a number from text, is a function that returns an optional.

There is no implicit conversion between numeric types, with one exception: an integer combined with a `decimal`
(`price * stock`) becomes a `decimal`, which is exact. `int + float` is an error that suggests `n as float + x`.

```race
ratio is done as float / total as float
low is (crc & 0xFF) as u8
offset is letter as int - 'a' as int
mut bytes is header as u8[]
print("{ratio as float:.2}")
```

| A value of type | `as` | Gives |
|-----------------|------|-------|
| a number | another numeric type | integer to integer keeps the low bits (`300 as u8` is `44`); float to integer rounds toward zero and saturates at the type's limits, `NaN` giving `0`; integer to float takes the nearest value |
| `char` | an integer type | its code point: `'a' as int` is `97` |
| `u8` | `char` | the character of that code point, 0 to 255 |
| `text` | `u8[]` | its bytes, in UTF-8 |
| `text` | `char[]` | its characters |
| any type | `text` | the value as `print` writes it (7.12) |
| any type | a type that declares `public static fn from(value: Other): Type` | what that function gives: `celsius as Fahrenheit` |

- An interface or a parent class is narrowed by a type pattern, not by `as`: `if sensor is probe: Thermocouple`
  (7.5, 9).
- Any other pair is an error (`invalid-cast`, P2). A conversion that can fail has its own function instead: an
  `int` may be no character, and text may hold no number.
- `as` binds tighter than arithmetic and looser than a sign, `**` and postfix (calls, members, indexes, pipes):
  `a * b as float` is `a * (b as float)`, `-x as u8` is `(-x) as u8`, and a pipe takes the cast in parentheses,
  `(s as u8[]) |> zip(t as u8[])`. After a named type, `<` starts its type arguments: write `(x as Item) < y`.
- The Python habit `float(n)` is an error that suggests `n as float`, and `int("4")`, which reads text,
  `int.parse("4")`.
- Parsing may fail, so it has its own function: `int.parse(s)`, `float.parse(s)`, `decimal.parse(s)` return `int?`,
  `float?`, `decimal?`.

### 5.5 Optionals `T?`

A `T?` holds a `T` or `none`. A `T` is accepted where a `T?` is expected: `x: int? is 5`, `return value`. Read an
optional with `match`, `is` (7.5) or `else` (7.6).

### 5.6 Results `T ! E`

`T ! E` holds a `T` or an error: an object of the class `E`, which extends `Error`, or of a subclass. It is written in
signatures: `fn load(path: text): Config ! IoError`, and `fn save(path: text) ! IoError` when there is no value.
Section 11 covers errors.

### 5.7 Generics

Functions, types and interfaces take type parameters with optional interface bounds: `fn largest<T: Ordered>(...)`,
`class RingBuffer<T>`.

Generic arguments appear only in type positions (annotations, signatures, fields), never in expressions. Write
`window: RingBuffer<float> is RingBuffer(5)`, not `RingBuffer<float>(5)`. This keeps `<` unambiguous.

### 5.8 Equality and ordering

Numbers, `char`, `text`, `bool`, tuples, lists and optionals of them, structs, records and enums support `==` and
`!=`. Numbers, `char`, `text`, `bool`, and tuples and lists of them support `<`, `<=`, `>`, `>=`. Classes and
functions have no `==`. A type used as a `Map` key or a `Set` element cannot contain a `float`.

## 6. Declarations and statements

### 6.1 Variables

```race
rate is 0.035                           // cannot change
mut balance: float is 250_000.0         // can change
(minutes, path) is route                // tuple destructuring
shared tags: text[] is []               // read by many tasks, written under a lock (13.4)
atomic count is 0                       // updated by many tasks without a lock (13.5)
```

`name is value` declares a variable and gives it its first value: "the rate is 0.035". A statement that starts with
a name or a tuple of names followed by `is` or `:`, or with `mut`, `shared` or `atomic`, declares a variable. Inside an
expression, `is` tests a pattern instead (7.5); an `is` test alone on a line would do nothing, so at the start of a
statement `is` always declares: `done is not ready` gives `done` the value `not ready`. `=` changes the value of a
`mut` variable (6.3).

- A variable without `mut` cannot be assigned again, and its value cannot be modified: no field assignment, no element
  assignment, no mutating method. A class object is the exception: its own methods and fields can still change it,
  because the name refers to the object, not to a copy of it (12.2).
- An initializer is always required. Assigning a name that is not declared (`total = 0`, the Python habit) is an error
  that suggests `total is 0`.
- A name cannot be declared while a variable with the same name is visible, even from an enclosing block (no
  shadowing). Two sibling blocks may each declare the same name.
- A variable lives until the end of the block that declares it. Unlike Python, a variable declared inside an `if` is
  not visible after it: declare it before with `mut`, or use a conditional expression or `match`. The `parallel`
  block is the exception (13.1).
- In an instance method or property, a local or parameter cannot have the name of a member of the type (10.4).

### 6.2 `const` inside a function

`const NAME is value` inside a function is a compile-time constant visible in that function only. It takes no
visibility keyword.

### 6.3 Assignment

```race
balance -= principal_part
items[name].stock -= quantity
(grid, buffer) = (buffer, grid)
```

- `=` assigns, `is` declares (6.1), and `as` renames an import (4.1) or converts a value (5.4).
- The target is a variable, a field or an index, possibly nested.
- The target must be reachable from a `mut` variable, a class object, a member inside a method, or a parameter the
  function may modify (12.3).
- Compound operators: `+=`, `-=`, `*=`, `/=`, `%=`, `&=`, `|=`, `^=`, `<<=`, `>>=`.
- A tuple of targets receives a tuple: `(a, b) = (b, a)`.
- The right side is evaluated first, then the indexes and the keys of the target, on lists and maps alike, as in
  Python: in `x[next()] = next()`, the second call runs first. A compound assignment computes its indexes and its
  keys first, then its right side, as in Python too: `x[next()] += next()`.
- An index or an argument is computed before the variable, the field or the element it is used on is read. A call or a
  property is computed first: in `rows()[advance()]`, `rows()` runs first. Two values of one line are computed from left
  to right.
- An index or an argument may call something that changes the object, but not the very thing the line reads.
  - Accepted: `tokens[advance()]`, when `advance` changes `position` and not `tokens`.
  - Accepted: `name_of(next_id())`. A method sees its object as it is when the method runs.
  - Accepted: `print("{name} rolls {roll()}")` and `expected == next_word()`, when the call changes neither `name` nor
    `expected`; `players.push(players.remove(0))`, since `push` changes the list too.
  - Refused (P2): `tokens[advance()]`, when `advance` may change `tokens`; `name.replace("a", rename())`, when `rename`
    may change `name`; `total += bump()`, when `bump` may change `total`.
  - Refused (P2): `put(title, rename(title))`, `print("{title} {rename(title)}")` and `pets[0].feed(sort(pets))`.
  - The error says to put the call on the line before.
- So an accepted line reads the same values as in Python, with two exceptions: a missing key of a map is inserted last,
  after the arguments or the right side; and an index of `insert` that is out of range stops the program, where Python
  adds at the nearest end.

### 6.4 `if`

```race
if p95 > 1000
    print("SLO breached")
else if p95 > 300
    print("SLO at risk")
else
    print("SLO met")
```

The condition must be a `bool`. There is no truthiness: `if items` is an error that suggests `if not items.is_empty`.

### 6.5 Loops

```race
while i * i <= limit
    i += 1

for item in invoice.items
    print(item.description)

for (index, line) in content.lines() |> enumerate()
    print("{index}: {line}")

for n in range(1, 101)
    total += n
```

- `for` iterates over a list, an array, a `Set`, a `Map` (as `(key, value)` tuples, in unspecified order), a
  `range`, a pipeline, an `Iterator`, or a value whose type implements `Iterable` (6.8).
- `range(stop)`, `range(start, stop)` and `range(start, stop, step)` count like Python: `start` included (default 0),
  `stop` excluded, `step` positive (default 1). `for i in range(xs.length)` visits every index of a list or an array.
- The loop variable is the element itself, not a copy: changing one of its fields, or calling a mutating method on
  it, changes the element. The collection must then be modifiable. Reassigning the loop variable is an error.
- `break` and `continue` act on the innermost loop. There are no labels in v0.
- `parallel for` runs the iterations on all cores (13.2).

### 6.6 `match`

```race
match parse_command(env.args())
    Add(title)
        tasks.push(Task(done: false, title: title))
        try save(tasks)
    Done(id) => complete(tasks, id)
    List => show(tasks)
    Help => print("usage: todo [list | add <title> | done <id>]")
```

- Each arm is a pattern (section 9), an optional guard `if condition`, then either `=> statement` on the same line or
  an indented block.
- The arms must cover every possible value (checked in P2). `_` matches anything.
- `match` is also an expression when it gives a value: in a variable, an assignment, a `return` and a property,
  every arm is `pattern => expression`.

```race
public vat_percent: int is match category
    Goods | Service => 20
    Shipping => 0
```

### 6.7 Other statements

| Statement | Meaning |
|-----------|---------|
| `return [value]` | Leaves the function. A function with a result type must return on every path. |
| `fail error` | Leaves the function with an error (section 11). |
| `assert condition[, message]` | Panics when the condition is false, in every build mode. |
| `pass` | Does nothing; fills an empty block. |
| `yield value` | Gives the next value of a generator (6.8). |
| `parallel`, `lock` | Concurrency blocks (section 13). |
| expression | Only a call, a `try` or a `fail` can stand alone. `x + 1` alone is an error. |

The result of a fallible call (`T ! E`) cannot be ignored: use `try`, `else`, `match`, or store it.

### 6.8 Generators and iteration

```race
private fn fibonacci(): Iterator<int>
    mut (a, b) is (0, 1)
    while true
        yield a
        (a, b) = (b, a + b)

private fn main()
    print(fibonacci() |> take(10))
```

- A function whose result type is `Iterator<T>` and whose body contains `yield` is a generator. Calling it runs
  nothing: it returns an `Iterator<T>`. Each time the code that reads it asks for a value, the body runs up to the
  next `yield value`, gives that value, and pauses there. Reaching the end of the body, or a `return` without a
  value, ends the sequence.
- An `Iterator<T>` is read once, by `for` or by a pipeline. Stages stop reading as soon as they have their result:
  `take(n)`, `find(f)`, `any(f)` and `all(f)` work on a sequence that never ends, while `sorted()`, `count()` or
  `sum()` on one never end either.
- A generator has no error type and cannot `fail`: to report a failure per value, yield `T ! E` values. `yield` cannot
  appear inside `parallel`, `parallel for` or `lock`.
- `Iterable<T>` is a prelude interface with one method, `fn iter(): Iterator<T>`, usually a generator. `for` and
  pipelines accept any value whose type implements it: `for command in history` reads `history.iter()`.

## 7. Expressions

### 7.1 Precedence

From lowest to highest:

| Level | Operators | Associativity |
|-------|-----------|---------------|
| 1 | `lambda x => e`, `fail e`, `try e` | right |
| 2 | `a if c else b` | right |
| 3 | `or` | left |
| 4 | `xor` | left |
| 5 | `and` | left |
| 6 | `not` | prefix |
| 7 | `==` `!=` `<` `<=` `>` `>=` `in` `not in` `is` `is not` | left, and a chain that goes one way is read as one (7.3): `0 <= x < 10`; `is` and `is not` never repeat |
| 8 | `else` (fallback) | right |
| 9 | `\|` | left |
| 10 | `^` | left |
| 11 | `&` | left |
| 12 | `<<` `>>` | left |
| 13 | `+` `-` | left |
| 14 | `*` `/` `%` | left |
| 15 | `as` (5.4) | left |
| 16 | `-` `~` `copyof` `cloneof` `original` (12.4) | prefix |
| 17 | `**` | right; `-x ** 2` is `-(x ** 2)` |
| 18 | call `f()`, index `x[i]`, slice `x[a:b]`, member `x.name`, pipes `\|>` `\|\|>` `\|*>` | postfix |

Consequences worth knowing:

- `crc & 1 != 0` is `(crc & 1) != 0`, as in Python.
- `xs |> sum() / n` is `(xs |> sum()) / n`: a pipe binds like a method call.
- `count else 0 == 0` is `(count else 0) == 0`, but `count else 0 + 1` is `count else (0 + 1)`: add parentheses.
- `cloneof xs |> map(f)` is `cloneof (xs |> map(f))`: the pipe is a postfix operator (level 18), so the word covers the
  whole pipeline. Write `(cloneof xs) |> map(f)` to duplicate only `xs`.
- `try a.b() else c` is `try (a.b() else c)`: `try` covers everything to its right.

### 7.2 Arithmetic

- Both operands have the same type, except `decimal` with an integer (5.4).
- `int / int` truncates toward zero; `%` takes the sign of the left operand (as in Rust and C#, unlike Python).
- Division by zero panics.
- Integer overflow panics in every build mode. Methods such as `wrapping_mul` exist for intentional wrapping.
- `**`: `int ** int` (exponent 0 or more) gives `int`; `float ** int` and `float ** float` give `float`.
- `+` also joins two `text` values or two lists.
- `[value] * n` creates a list of `n` copies of `value`; with a constant `n` and a `T[N]` context, a fixed array.

### 7.3 Comparison and logic

- Operands of a comparison have the same type. Text compares by code points.
- Comparisons chain when they go one way: `0 <= x < 10` is
  `0 <= x and x < 10`, and the middle operand is evaluated once. `<` and `<=` chain together, `>` and `>=` together, of
  any length; a chain stops at parentheses, so `(a < b) < c` compares a `bool`. `a < b > c`, `a == b == c`, and a
  comparison followed by `in` (`a < b in xs`) are errors that suggest the matching `and`.
- `and`, `or`, `not` take `bool` and short-circuit. `a xor b` takes two `bool` and is `true` when exactly one is; it
  evaluates both. `xor` binds between `or` and `and`, as `^` between `|` and `&`; on integers, write `^`.
- Logic is written in words, comparison and arithmetic in symbols. `&&`, `||` and `!` are errors that suggest the
  word; `not (a and b)` says what `nand` would.
- `x in c` is `true` when the list, array or `Set` contains `x`, the `Map` has the key `x`, or the `text` contains the
  substring or `char` `x`. `x not in c` is its negation.

### 7.4 Conditional expression

`a if condition else b` evaluates `condition`, then only the value it chooses. Both values have the same type.

```race
mark is "x" if task.done else " "
pixels[i] = 230 if inside else 90 if stripe else 40
logger is Logger.verbose() if (is_dev() and level > 2) or tracing else Logger.quiet()
```

- `else` is required: what is declared always has a value, so `size is 2 if big` is an error.
- It binds lowest of all operators but lambdas, `fail` and `try`, and to the right: `a if c else b if d else e`
  chooses among three values.
- The first `else` after the condition is the conditional's: a fallback in the condition takes parentheses,
  `a if (x else false) else b`. In the first value, the fallback binds tighter: `a else 0 if c else 1` is
  `(a else 0) if c else 1`.
- An `if` that starts a statement is the `if` statement (6.4); an `if` after a value is a conditional.

### 7.5 `is`

`value is pattern` is `true` when the pattern matches. When an `is` is the condition of an `if` or a `while`, alone or
joined to other conditions with `and`, the names it binds are available in the block. At the start of a statement,
`name is value` declares a variable instead (6.1).

```race
if int.parse(fields[2]) is some units and float.parse(fields[3]) is some price
    return Sale(fields[0], fields[1], units, price)

while next_node(distance, visited) is some node
    visited.insert(node)
```

A type pattern `name: Type` matches a value of that class or interface and binds it as that type:
`if animal is d: Dog`. A `:` that ends the line is the Python habit of a block header (`invalid-block`); in a map key, a
slice bound and a text hole, a `:` after a pattern is the bracket's own, and parentheses allow a type pattern there:
`{(x is d: Dog): 1}`.

`value is not pattern` takes a pattern that binds nothing.

### 7.6 `else` (fallback)

`a else b`: `a` is a `T?` or a `T ! E`. If `a` holds a value, the result is that value; otherwise `b` is evaluated
and is the result. `b` can be `fail error`, `panic(message)`, or `return`, `break` or `continue` to leave.

```race
port is int.parse(content) else 8080
host is pairs.get("host") else fail MissingKey(key: "host")
for road in graph.get(node) else []
    visit(road)
```

After `else`, `return` leaves the function with the value that follows it, if any, `break` leaves the loop and
`continue` goes to the next turn; the name on the left is declared only when `a` holds a value. In a lambda, `return`
leaves the lambda. These words are expressions only there: `a if c else return` is an error.

```race
config is load(path) else return
total is read() else return 0
line is next() else break
```

### 7.7 `try` and `fail`

`try expression` passes failures to the caller. Every fallible call inside `expression` that is not already handled
gets the check, so `try pd.read_csv(path)["price"].to_list()` checks the three Python calls.

- On a `T ! E1`, inside a function declared `! E2`: returns the error if there is one, else gives the `T`. It requires
  `E1` to be `E2` or a subclass of it, or `E2` to declare `public static fn from(error: E1): E2`, which converts the
  error (section 11). Every error class is a subclass of `Error`.
- On a `T?`, inside a function that returns an optional: returns `none` if there is no value.
- `try` on an expression that cannot fail is a warning.

`fail error` leaves the function with `error`, an object of its error type or of a subclass. It is a statement and an
expression of type `never`, so `x else fail error` works. `fail "text"`, in a function declared `! Error`, builds an
`Error` with that message.

Each `fail` and each `try` adds its place to the trace of the error (section 11). Race has no `throw` or `raise`, and no
`try` block: the error `invalid-error-handling` says what to write.

### 7.8 Slices

`xs[a:b]` is the part of a list, array or `text` from position `a` included to `b` excluded. Either bound can be left
out: `xs[2:]`, `xs[:n]`.

```race
last_two is xs[-2:]
start is content[:3]
```

- On a text, the bounds count characters (15.3), and the slice is a text.
- A bound written as a negative literal counts from the end, as such an index does (7.11): `xs[-2:]` is the last two
  elements, `xs[:-1]` all but the last one. A bound computed at run time never counts from the end: a negative one is
  out of range, where Python counts it from the end.
- A bound may be the length itself, which is the end: `xs[xs.length:]` is empty, and so is `xs[2:2]`.
- Any other bound that is out of range stops the program, as an index does, and so does a slice that ends before it
  starts (`xs[3:1]`). Python shortens such a slice without a word. The messages differ between a list and a text: 7.11
  shows them.

### 7.9 Lambdas and function values

```race
xs |> map(lambda x => x * 2)
pairs |> map(lambda a, b => a + b)
items |> sorted_by(lambda item: Item => item.sku)
```

- `lambda` starts every lambda. The parameters have no parentheses, each takes an optional `: Type`, and `=>` ends the
  list: in a lambda's parameters `:` starts a type. Inside a call, the body ends where the argument ends.
- The body is a single expression, on the line of the `=>`.
- Inside brackets, a `=>` that ends its line is followed by a block instead (3.4). `return` gives the lambda's value,
  and leaves the lambda only, not the function around it. A block in which no `return` runs gives no value, as a function
  without a result does; P2 checks it where a value is needed.

```race
totals is orders |> map(lambda order =>
    subtotal is order.lines |> map(lambda line => line.total) |> sum()
    return subtotal * (1.0 - order.discount)
)

(paid, unpaid) is split(orders, lambda order =>
    return order.paid
, lambda order =>
    return not order.paid
)
```

- A lambda can read and modify the variables around it.
- When the argument is a tuple and the lambda has as many parameters as the tuple has elements, the tuple is unpacked
  into the parameters.
- A function's name without parentheses is a function value: `content.lines() |> filter_map(parse)`.

### 7.10 Calls and construction

- Positional arguments come first, then named ones: `connect(host, port: 9000)`. Named arguments must follow the
  parameter names.
- Methods: `value.method(args)`. Static functions are called on the type: `int.parse(s)`.
- A struct, record or class is built by calling its name, with arguments by position (field order) then by name:
  `Point(1.0, 2.0)`, `LineItem("Servo", Category.Goods, unit_price_cents: 4_990)`. A type with an `init` is built
  with the arguments of the `init`: `RingBuffer(5)`. Fields with a default value can be left out. Outside the type,
  `private` fields cannot be given, so a type with a `private` field without default needs an `init` (10.4). Outside
  the package (in another package or a doc example), a type with non-public fields is built either as `Type()` when
  every field has a default, or through an `init`.
- An enum value is `Enum.Variant` or `Enum.Variant(fields...)`. Where the expected type is already the enum (an
  argument, a field, an annotated variable, an assignment, a `return`), the enum name can be left out:
  `return Done(id: id)`.
- Every optional and result is built implicitly: `return value` in a function returning `T?` or `T ! E` wraps it.

### 7.11 Members and indexing

- Fields and properties are read without parentheses: `invoice.number`, `xs.length`, `log.summary`. Methods are
  called with parentheses: `xs.push(x)`, `line.trim()`.
- Indexing: `list[i]`, `array[i]`, `map[key]`, `tuple[0]` (tuple indexes are integer literals, never negative).
- On a list or an array, an index written as a negative literal counts from the end, as in Python: `xs[-1]` is the last
  element and `xs[-2]` the one before it, to read and to change. A negative literal is `-` written right before an
  integer literal that is not zero: `-0` is `0`, and `-(1)`, `-ONE` or `0 - 1` are computed. An index computed at run
  time never counts from the end: with `i` at 0, `xs[i - 1]` is out of range, where Python reads the last element. A
  literal out of the range of a `T[N]` is an error (P2): "`count[26]` is out of range: `count` has 26 elements.".
- An index out of range stops the program: `index -7 is out of range: the length is 5`, and `xs[-1]` on an empty list
  gives `index -1 is out of range: the length is 0`. A slice of a text says the same, or `the slice ends before it
  starts`. Rust checks the rest, with its own words (17, rules 12 and 17): an index that the compiler proves is never
  negative, `index out of bounds: the len is 5 but the index is 7`; a slice of a list,
  `range start index 7 out of range for slice of length 5` or `slice index starts at 3 but ends at 1`; the position of
  `remove` or `insert`, `removal index (is 7) should be < len (is 5)`. There, a negative bound or position computed at
  run time shows as a very large number, and a negative literal too large for its list gives
  `attempt to subtract with overflow`.
- A text has no index: each read would walk it from its start (15.3). `content[i]` is an error (P2): "a text has no
  index: loop over `content as char[]`, or read `letters[i]` after `letters is content as char[]`.". Nor does it change
  by position: `content[0] = 'x'` is an error (P2): "a text does not change one character at a time: change
  `letters is content as char[]`, or build another text.".
- Reading `map[key]` panics when the key is missing; `map.get(key)` returns a `V?`. Assigning `map[key] = value`
  inserts or replaces. Updating through `map[key]` (compound assignment, field assignment, mutating method call) first
  inserts the default value of `V` when the key is missing, if `V` has one: `0`, `0.0`, `false`, `""`, empty
  collections, types whose fields all have defaults. Otherwise a missing key panics.

```race
counts[word] += 1                 // a new word starts at 0
graph[city].push(road)            // a new city starts with an empty list
```

### 7.12 Printing values

A value inserted in a text without a spec prints as follows:

| Value | Prints |
|-------|--------|
| integers, `decimal`, `bool`, `char`, `text` | as text: `42`, `19.90`, `true`, `x`, `Hello` |
| `float` | shortest exact form, always with a `.` or an exponent: `1.0`, `0.1`, `1e-12` |
| lists, arrays, `Set` | `[1, 2, 3]`, text quoted: `["a", "b"]` |
| `Map` | `{"key": 1}` |
| tuple | `(1, "a")` |
| optional | `Some(3)`, `None` |
| struct, record, class | `Point { x: 1.0, y: 2.0 }` |
| enum | `Shipped { tracking: "1Z99" }`, `Delivered` |
| error | its message, or the name of its class when it has none |

## 8. Pipelines

A pipe sends a value into a stage: `x |> stage(args)`. Pipelines replace chains of collection methods: they read
left to right, like LINQ and Unix pipes, and each stage is a small, named step.

```race
ranked is counts.items |> sorted_by(lambda entry => (-entry[1], entry[0]))
errors is requests |> count(lambda r => r.status >= 500)
total is sales |> sum(lambda sale => sale.revenue)
names is tasks |> filter(lambda t => t.needs.is_empty) |> map(lambda t => t.name)
```

### 8.1 Stages

Stages take a list, an array, a `Set`, a `Map`'s `items`/`keys`/`values`, a `range`, `text.lines()`, another
stage's result, an `Iterator` or an `Iterable` (6.8).

| Stage | Result |
|-------|--------|
| `map(f)`, `filter(f)`, `filter_map(f)`, `flat_map(f)` | `U[]`, `T[]`, `U[]` (`f` returns `U?`), `U[]` (`f` returns `U[]`) |
| `enumerate()`, `zip(other)` | `(int, T)[]`, `(T, U)[]` |
| `take(n)`, `skip(n)`, `reversed()` | `T[]` |
| `sorted()`, `sorted_by(key)` | sorted list; `key` may return a tuple for several criteria |
| `sum()`, `sum(f)` | `T`, or the sum of `f(x)` |
| `count()`, `count(f)` | `int`: all elements, or those where `f` is true |
| `min()`, `max()`, `min_by(key)`, `max_by(key)` | `T?` |
| `any(f)`, `all(f)`, `find(f)` | `bool`, `bool`, `T?` |
| `join(separator)` | `text` (stage input is a list of `text`) |

- Stage names live in their own namespace: a variable called `count` or `sum` does not hide the `count` stage.
- When no stage has the name, `x |> f(args)` calls the function `f(x, args)`: `readings |> smooth(5)`.
- A pipeline is lazy until its end: the stages run as one loop, and only the final result is stored (17, rule 13).

### 8.2 Parallel pipeline `||>`

`||>` runs a stage on all cores. The result keeps the order of the input, so `||>` changes the speed, never the
result, as long as the functions it calls do not depend on each other.

```race
lines is sensors ||> map(lambda sensor => status_line(sensor, limits))
mut losses is range(CHUNKS) ||> flat_map(lambda chunk => simulate(portfolio, chunk))
```

- After the first `||>`, every later stage of the same pipeline must also be `||>` (they run in the same parallel
  pass). `xs ||> map(f) |> sum()` is an error that suggests `||> sum()`.
- The lambda may read the variables around it, and write only `shared` and `atomic` variables (section 13).
- `||>` accepts `map`, `filter`, `filter_map`, `flat_map`, `sum`, `count`, `min`, `max`, `min_by`, `max_by`, `any`,
  `all`, `find` (which finds the first match in order) and `sorted`.

### 8.3 Fan-out `|*>`

`x |*> [f, g, ...]` calls each function with `x` at the same time and gives a tuple of their results, in order.

```race
(report, laggards) is machines |*> [
    lambda list => render("Lyon plant", 47, list),
    below_world_class,
]
```

## 9. Patterns

| Pattern | Matches |
|---------|---------|
| `_` | anything |
| `42`, `'a'`, `"add"`, `true` | that literal |
| `range(200, 300)` | an integer or `char` from 200 included to 300 excluded |
| `name` (lowercase) | anything, and binds it to `name` |
| `c: Circle`, `d: Dog` | a value of that class, of a subclass or of that interface, bound to the name as that type |
| `Circle(r)`, `Delivered` | that variant; fields bind by position, in declaration order |
| `Order(status: Paid, total: t)` | a type built from its fields; each field matched by name, only those listed |
| `some x`, `none` | an optional with a value, an empty optional |
| `ok`, `ok v`, `err e` | a result's value (named or not), a result's error |
| `(a, 0, _)` | a tuple, element by element |
| `p \| q` | `p` or `q`; both must bind the same names |

- Variants are written without their enum name: the type of the matched value says which enum.
- Patterns nest: `(some status, some millis)`, `some (minutes, path)`, `err e: OutOfStock`, `some d: Dog`,
  `(d: Dog, 0)`.
- A type pattern and a typed element are read where a pattern is tested, a `match` arm or an `is`; a
  variable or a `for` declares names, so `for x: int in xs` is an error. A type is a value type, with no `!`, and a
  guard or `|` follows it: `c: Circle if c.r > 0 =>`.
- Inside `Type(...)`, `name: pattern` is a field matched by name: `Order(status: Paid, total: t)` holds two field
  patterns, and a typed element is written by name, `Box(item: d: Dog)`. Whether the names and their order fit the
  type is for the checker of P2.
- `ok` stands alone when the value is not used. `err` always names the error, `err e` or `err e: OutOfStock`; `err`
  alone, `err _` and `err: Type` are `invalid-pattern`. Where a pattern is tested, `ok` and `err` are never names:
  `err err` and `some err` give `invalid-pattern`, and `ok ok` is `ok` holding a bare `ok`. As the name of a variable
  or of a `for` loop they still declare a name.
- A guard follows the pattern in a `match` arm: `(Created, Pay(amount)) if amount == total_cents => ...`.

## 10. Types you define

| Kind | Use it for | Inheritance | Copying | Rust |
|------|-----------|-------------|---------|------|
| `struct` | plain data: fields that may change | none | a value: assignment copies | `struct`, derives `Clone, PartialEq` |
| `record` | data that never changes after creation | none | a value; every field is `readonly` | `struct`, derives `Clone, PartialEq` |
| `class` | an object with an identity and a lifecycle | one parent class; open unless `sealed` | one owner; `cloneof` duplicates | `struct`, derives `Clone` when possible |
| `static class` | static members only, never built | none | — | a module |
| `enum` | one of several variants, each with its own fields | none | a value | `enum` |
| `interface` | members that several types provide | extends other interfaces | — | `trait` |

Classes and interfaces inherit (10.8). The other types share behavior with interfaces and default methods, and share
data by composition. `extend` adds members to a type that exists (10.9).

### 10.1 Members

```race
private class Crc16
    private static lazy table: u16[256] is build_table()

    public value: u16 is 0xFFFF

    public fn update(data: u8[])
        for byte in data
            value = (value >> 8) ^ table[((value ^ byte as u16) & 0xFF) as int]
```

Members come in any order.

| Member | Form | Meaning |
|--------|------|---------|
| field | `public name: T [is default]` | stored in each value; the default is evaluated once, when the value is built |
| `readonly` field | `private readonly capacity: int` | set when the value is built, never changed after |
| property | `public total: int is expression` | computed on each read, read without parentheses |
| property with accessors | `public fahrenheit: float`, then `get` and `set(value)` blocks | computed by statements, and written (below) |
| `private set` | `public count: int is 0`, then `private set` | read wherever the field is visible, written only inside the type |
| `lazy` property | `public lazy index: Map<text, int> is build()` | computed on the first read, then stored |
| method | `public fn push(item: T)` | called on a value: `buffer.push(x)` |
| `virtual` method or property | `public virtual fn speak(): text` | a subclass may override it (10.8) |
| `abstract` method | `public abstract fn area(): float` | no body: each subclass overrides it (10.8) |
| `override` method or property | `public override fn speak(): text` | replaces the parent's `virtual` or `abstract` member (10.8) |
| constructor | `public init(capacity: int)` | builds a value: `RingBuffer(5)` (10.4) |
| `static init` | `static init` | runs once, before the first use of the type (10.4) |
| static function | `public static fn parse(text: text): Money ! ParseError` | called on the type: `Money.parse(s)` |
| static `lazy` property | `private static lazy table: u16[256] is build_table()` | computed once for the whole program, on first use |
| static `readonly` field | `public static readonly limits: float[] is load_limits()` | one for the whole program, set by its initializer or in `static init` |
| static `atomic` or `shared` field | `public static atomic requests: int is 0` | one for the whole program, which changes (section 13) |
| constant | `public const MAX is 10` | `RingBuffer.MAX` |
| `shared`, `atomic` fields | see section 13 | written by many tasks at the same time |

A member takes its value with `is`, as a variable does, and the parser reads one shape for a field and a property
alike. The initializer decides which it is: when it reads an instance member (a field, a property, a
method or `self`), the member is a computed property, evaluated at each read and never assigned; otherwise it is a
stored field with a default, evaluated once when the value is built. An `override` property is never a field: it is
evaluated at each read, also when its initializer reads no member. `lazy` computes once, on the first read, then keeps
the value. The value of a `lazy` or static member cannot need itself (P2 reports it).
A property's value is an expression or a `match` expression. A property cannot have parameters: use
a method. `=>` is left to lambdas and `match` arms; `total: int => e` gives `invalid-declaration`.

Every task can reach a static field, so one that changes is `static atomic` (an integer or a `bool`) or `static shared`
(any type, changed under `lock`); their cost is visible where they are declared (13.4, 13.5). `static readonly` never
changes after its first value, nor does what it holds, an object of a class included; it is read without a lock. A
static field without one of these words is as `static readonly`, and changing it is an error (17, rule 2).

A computation that needs statements, or a property that is written, has accessors: an indented block under the field
line.

```race
public class Thermostat
    private celsius: float is 20.0

    public fahrenheit: float
        get
            return celsius * 1.8 + 32.0
        set(value)
            celsius = (value - 32.0) / 1.8

    public count: int is 0
        private set
```

- `get` has a block that returns the value. `set(value)` has a block, and its author names the value, with no type.
  A property with a `set` block also has a `get` block: `invalid-member`. `get` and `set` come in either order.
- A bare `set` line has no block: `private set` makes a field readable wherever it is visible and written only
  inside the type. `get` always has a block, in an interface too: `name: text` alone already reads.
- `get` and `set` are accessors only in that block. Elsewhere they are names: `map.get(key)`, `set is Set()`, a
  field, a method, a parameter or a named argument called `get` or `set`.
- Left to P2: an `is` value together with a `get` block, two `get` or two `set`, modifiers other than a visibility on
  an accessor, a `get` block with a bare `private set`, `lazy` with accessors.

### 10.2 `struct`

A struct is plain data. A struct in a variable without `mut` cannot change; in a `mut` variable it can.

```race
private struct LineItem
    public description: text
    public category: Category
    public unit_price_cents: int
    public quantity: int is 1

    public total_cents: int is unit_price_cents * quantity
```

### 10.3 `record`

A record is a struct whose fields are all `readonly`. `record.with(field: value, ...)` gives a modified copy.

```race
private record Vec3
    public x: float
    public y: float
    public z: float

    public fn add(other: Vec3): Vec3
        return Vec3(x + other.x, y + other.y, z + other.z)

    public length: float is (x * x + y * y + z * z).sqrt()
```

### 10.4 `class`

A class object has one owner at a time (12.2). Its methods change it in place.

```race
private class Pid
    public kp: float
    private integral: float is 0.0

    public fn update(setpoint: float, measured: float, dt: float): float
        error is setpoint - measured
        integral += error * dt
        return kp * error + integral
```

An `init` builds the value. Like every member, it may state its visibility; it may fail (`! E`, as a function
does) and has no result type: `Type(...)` calls it, and a type without one is built from its fields. In a subclass,
`base.init(...)` is its first statement. A `readonly` field is assigned only in an `init`, with `self.name = value`. In
an `init` only, a parameter may take a field's name: the bare name is the parameter and `self.name` the field.
`static init` runs once, before the first use of the type, takes no visibility and no parentheses. It cannot use its
class or a subclass in any way, even through another function or another class: the use would wait for it to end (P2
reports it). Only its own static members that are not `lazy`, by their bare name, are allowed. A static function that is
not a constructor stays `static fn`: there is no `static fn new`. `init` is a name everywhere else: a field, a variable,
a parameter or `base.init(name)`.

```race
private class RingBuffer<T>
    public items: T[] is []
    private readonly capacity: int
    private next: int is 0

    public init(capacity: int)
        self.capacity = capacity

private fn main()
    window: RingBuffer<float> is RingBuffer(5)
```

Inside a type, members are reached by their bare name: `integral += error * dt`, `value()`. `self` is the current
value as a whole, to pass it on or compare it. In an instance method or property, a local or parameter cannot have a
member's name, so a bare name is never ambiguous. Static functions have no `self` and no bare member access.

### 10.5 `enum`

```race
private enum State
    Created
    Paid(amount_cents: int)
    Cancelled(reason: text)

    public is_open: bool is match self
        Created | Paid(_) => true
        Cancelled(_) => false
```

Variants have no fields or named fields. Members follow the variants.

### 10.6 `interface`

```race
private interface Tagged
    tag: text

private interface Sensor extends Tagged
    fn value(): float

    fn in_range(low: float, high: float): bool
        reading is value()
        return reading >= low and reading <= high

private class Thermocouple implements Sensor
    public tag: text
    public millivolts: float

    public fn value(): float
        return millivolts * 24.4
```

- An interface lists properties (`name: Type`, no value), method signatures (no body) and default methods (with a
  body). Its members have no visibility keyword: they are as visible as the interface.
- A property of an interface is read only, unless a bare `set` line under it makes it writable; a `get` block under it
  is a default (it has its block, as everywhere). A type provides it with a field or a property of that name and type.
- `interface Pet extends Named, Fed`: a type that implements `Pet` also implements `Named` and `Fed`.
- `implements I1, I2` declares that a struct, record, class or enum implements the interfaces. It must provide every
  property, and every method without a default, with the interface's visibility or more.
- An interface used as a type (`Sensor[]`, `sensor: Sensor`) accepts any object whose type implements it. An
  interface used as a bound (`<T: Sensor>`) restricts a type parameter.

### 10.7 Built-in behavior

Every struct, record, class and enum can be printed (7.12). Structs, records and enums can be compared with `==`
and copied. Classes can be duplicated with `cloneof` (12.4) when all their fields can be (not `shared` or `atomic`).
These are generated, not written.

### 10.8 Inheritance

```race
public abstract class Animal
    public name: text
    protected energy: int is 10

    public abstract fn legs(): int

    public virtual fn speak(): text
        return "..."

    public fn describe(): text
        return "{name} says {speak()}"

public sealed class Dog extends Animal implements Pet
    public override fn legs(): int
        return 4

    public override fn speak(): text
        return "Woof, {base.speak()}"
```

- A class `extends` one class; `extends` comes before `implements`. The members of the parent are members of the
  subclass, and `private` ones stay visible inside the parent only.
- Where an object of a class is expected, an object of a subclass is accepted: `pets: Animal[] is [rex, tom]` (12.2).
- A class is open unless it is `sealed`; another package extends it once packages exist (P11). An `abstract` class is
  never built.
- A subclass with an `init` is built by it. One with neither an `init` nor a field of its own is built like its parent,
  through as many levels as that holds for: `class ConfigError extends Error` with `pass` gives
  `ConfigError("bad file")`. One with fields of its own and no `init` is built from its fields, after those it inherits
  when no class above has an `init`: `Cat(name: "Tom", lives: 9)`. When one does, the nearest is called without
  arguments, as `Error`, whose constructor is `init(message: text is "", source: Error? is none)`. If it needs an
  argument, P2 refuses the subclass and says to write an `init`: one way of building would otherwise hide inside
  another.
- A subclass is never more visible than its parent.
- The `init` of a class that can have subclasses reaches no `virtual` or `abstract` member and does not pass `self` on:
  the subclass is not built yet. An error cannot be duplicated with `cloneof`, since its cause may not allow it.
- `override` is required to replace a member of the parent, and only a `virtual` or `abstract` one can be replaced. A
  class that is not `abstract` overrides every `abstract` member it gets. `sealed override` stops further overriding.
- `base` is the parent's view of the current value, always followed by a member: `base.speak()` calls the parent's
  version.
- A `static class` has only static members and constants, and is never built. A `partial class` is written in several
  files of one package; every part says `partial`, with the same kind and visibility.
- The habits `class Dog(Animal)` and `class Dog : Animal` give the error `inheritance`.

The parser reads any modifiers on any declaration; P2 accepts these:

| Modifier | On | Never with |
|----------|----|------------|
| `static` | a class; a member of any type | on a class, `abstract`, `sealed`, `extends` and `implements`; on a member, `abstract`, `virtual`, `override` |
| `abstract` | a class; a method of an `abstract` class | `sealed`, `static`, `virtual`, `override`, `private` |
| `sealed` | a class; a method or a property, before `override` | `abstract`, `static`, `virtual` |
| `virtual` | a method or a property of a class that is neither `sealed` nor `static` | `static`, `abstract`, `override`, `private` |
| `override` | a method or a property of a class with a parent | `static`, `abstract`, `virtual`, `private` |
| `protected` | a member of a class that is not `static` | another visibility |
| `partial` | a class | — |

### 10.9 Extensions

```race
public extend text
    public fn word_count(): int
        return split_whitespace().length
```

- `extend Type` adds members to a type that exists, built-in or not: `"to be or not".word_count()`. The type is a value
  type, such as `int[]` or `Map<text, int>`.
- Inside, the members of the type are reached by their bare name and `self` is the value. An extension stores no
  field, and may list interfaces: `extend int[] implements Summed`.
- Its members are visible where its module is imported. The extension and each member may state their visibility.
- `extend` is a name elsewhere: `xs.extend(ys)`, `public extend: int`, `extend is 3`.

## 11. Errors

Race has no exceptions. A function that can fail says so in its signature, and every call site handles the failure.

```race
private abstract class ConfigError extends Error
    pass

private sealed class MissingKey extends ConfigError
    public readonly key: text
    public override message: text is "missing key: {key}"

private sealed class BadNumber extends ConfigError
    public readonly key: text
    public readonly value: text
    public override message: text is "{key} is not a number: {value}"

private fn load(content: text): ServerConfig ! ConfigError
    pairs is try parse_pairs(content)                                   // pass the failure on
    host is pairs.get("host") else fail MissingKey("host")              // turn a none into an error
    return ServerConfig(host: host)

private fn main()
    match load(SAMPLE)
        ok config => print("Loaded: {config}")
        err e: BadNumber => print("Invalid number for {e.key}: {e.value}")
        err e => print("Error: {e.message}")
```

| Tool | Use |
|------|-----|
| `: T ! E` | declares the error type `E`, a class that extends `Error` |
| `fail error` | fails with `error`; also an expression, so `x else fail error` works |
| `fail "message"` | allowed when the function's error type is `Error` |
| `try call()` | passes the failure to the caller (7.7) |
| `call() else fallback` | replaces a failure with a value (7.6) |
| `match` with `ok` or `ok v`, `err e: Class` and `err e` | handles each case; `err` always names the error |
| `Error` | the parent of every error; good for `main` and scripts |
| `panic(message)` | stops the program: for bugs, not for expected failures |

Ignoring the result of a fallible call is a compile error.

An error is an object of a class that extends `Error`, a class of the library with three members:

- `message: text`, a `virtual` property: what the error prints as. It is the text given to the constructor, or the name
  of the class without one. A class overrides it to say what happened from its own fields, as above.
- `source: Error?`, the cause of the error.
- `trace: text[]`, the places that the error left, the first one first: `"load (main.race:20)"`.

The constructor of `Error` is `init(message: text is "", source: Error? is none)`, and the one of each child follows
10.8: `class ConfigError extends Error` with `pass` gives `ConfigError("bad file")`. The cause is given by hand,
`ConfigError("bad file", source: e)` or `base.init(message, source: e)` in an `init`, or by the conversion with `from`
that a `try` makes: the cause is then the error that was converted, unless `from` gives a cause of its own.

```race
public class ConfigError extends Error
    public static fn from(error: IoError): ConfigError
        return ConfigError("cannot read the configuration: {error.message}")
```

- `err e: BadNumber` matches an error of that class or of a subclass. A `match` on a result covers every error, so it
  ends with `err e`, or with `err e: E` for the declared error `E`.
- A `fail` starts the trace and each `try` that passes the error on adds to it. It costs nothing when no error happens.
- An error that reaches the end of `main` prints its message and its trace, then each cause with its own, and the exit
  code is 1:

```text
error: cannot read the configuration: No such file or directory (os error 2)
  at load (main.race:8)
  at main (main.race:12)
caused by: No such file or directory (os error 2)
```

An enum used as an error type is an error (P2): "`ConfigError` is an enum, and an error is a class: write
`class ConfigError extends Error`, and a subclass for each variant.".

## 12. Values and memory

Race layer 1 has value semantics, and the compiler chooses how memory is managed. No `&`, `mut` reference, lifetime
or `Arc` is ever written.

### 12.1 Values

- Assigning a struct, record, enum, list or map, passing it, or storing it behaves like a copy: changing one copy never
  changes another. `mut corrupted is frame` gives an independent list.
- Two exceptions, both visible in the editor:
  - A function that modifies a parameter's fields or elements, or calls a mutating method on it, modifies the
    caller's value (like a Python object). The caller must pass something it may modify. Reassigning a parameter is an
    error: copy it into a `mut` variable.
  - A `for` loop variable is the element itself (6.5).

### 12.2 Class objects

A class object has exactly one owner: a variable, a field, or a collection element.

- `b is a`, passing `a` to a parameter that stores it, or returning it, moves the object. Using `a` afterwards is an
  error (`use-after-move`) that suggests `cloneof a`.
- Passing `a` to a parameter that only uses it lends the object for the duration of the call; `a` stays usable.
- A class object can be changed through any name that owns or borrows it, even a variable without `mut`: the name
  refers to the object.
- An object used through its own class costs nothing more, except one indirect call for a generic method or a generator
  that reaches a `virtual` member. Stored through a parent class, as in `pets: Animal[] is [rex, tom]`, it is boxed.
  Each member reached through a parent class, a field as well as a method, is one indirect call. All are reported costs
  (12.3).

### 12.3 What the compiler emits

- The compiler implements a copy as a Rust move when the original is not used afterwards, and as a borrow (`&`,
  `&mut`) when nothing is changed through it. Only when neither works does it make a real copy (`clone`). In one line
  that changes what it is still using, it makes no copy: that is an error (17, rule 36).
- No hidden cost: every real copy, every `Box` the compiler adds, every indirect call through a parent class, every walk
  of a text (17, rule 47) and every read of a static value that is computed at its first use (17, rule 2) is reported
  by `cartable check --costs` and shown greyed out in the editor (P2, P6).
- There is no null, no garbage collector and no dangling reference.

How parameters are passed (the first matching row wins):

| The function... | Rust parameter |
|-----------------|----------------|
| modifies it (fields, elements) | `&mut T`, `&mut [T]` |
| changes its length or calls a mutating method | `&mut Vec<T>`, `&mut T` |
| stores or returns it | `T` (moved, or copied when the caller uses it afterwards) |
| receives a small value (12.4) | `T`, by value |
| only reads it | `&T`, `&str`, `&[T]`, `&HashMap<K, V>`, `&dyn I` |

The same rules decide how a method receives `self`: `&mut self`, `self` for small values, else `&self`. A method that
only writes `shared` or `atomic` fields receives `&self`. A `virtual`, `abstract` or interface method has one signature
for all its versions (17, rule 35).

### 12.4 Saying what happens: `copyof`, `cloneof`, `original`

Without a word, the compiler chooses (12.3). Three prefix words say what must happen;
they go before any value: an assignment, an argument, a named argument, a
`return`, a field's value, a list or map element, the body of a lambda, the collection of a `for`, a text hole.

| Written | Meaning | Rust | Cost |
|---------|---------|------|------|
| nothing | the compiler chooses | move, `&`, `&mut`, a copy or `clone` | a copy that allocates is reported |
| `copyof x` | a bitwise copy of a small value | `Copy` | free; on another type, an error that suggests `cloneof` |
| `cloneof x` | a full duplicate, of any type that allows it | `.clone()` | may allocate, reported |
| `original x` | `x` itself, never a copy | a move or `&mut` | none |

```race
b is a
c is copyof point
mut d is original grid
fill(original grid)
keep(cloneof items)
```

- A small value is what Rust copies without allocating: numbers, `bool`, `char`, and tuples, fixed arrays, structs,
  records and enums made only of those. A class is never a small value: `copyof` on a class object is an error, as is
  `copyof` on a `text` or a list; both suggest `cloneof` (checked in P2).
- `original x`: while the new name is in use, `x` cannot be used (Rust's borrowing rule, said in Race terms). After
  the last use of the new name, `x` is usable again, with the changes made through it. When `x` is never used again,
  the object is moved.
- A parameter's declaration stays inferred from the function's body (12.3): the words are written by the caller, never
  in a signature.
- The words are prefix operators of level 16 (7.1): `cloneof a + b` is `(cloneof a) + b`. A word may stand before a
  name, a literal, a text, `(`, `[`, `{`, `~`, a built-in type, `self`, `base`, another of the three words, or `async`,
  `await`, `spawn` and `unsafe`. Before `-` it is a name (`original - 1` subtracts from a name, so it is the error
  `invalid-name`): write `copyof (-x)`. Before a regular expression it is a name too, since `/` divides after it:
  write `cloneof (/re/)`. Before `try`, `fail`, `lambda`, `match` or `not` it is one `unexpected-token`, as a sign
  is: parenthesize the larger expression.
- A word that stands where a name goes, as in `original is 3`, or where no value follows, as in `print(original)`, is
  the error `invalid-name`.
- `.copy()` does not exist: `cloneof` takes its role.

## 13. Concurrency

Race v0 has structured concurrency only: every task started by a block or a pipeline ends before the block or the
pipeline ends. So tasks can read the variables around them without copies or reference counting, and a program cannot
leak a running task. Async I/O and long-lived tasks (`spawn`) come in P9.

### 13.1 `parallel` block

Each statement of a `parallel` block runs at the same time as the others. The block ends when they all have.

```race
parallel
    by_region is revenue_by_region(sales)
    total is sales |> sum(lambda sale => sale.revenue)

print("TOTAL {total:.2}")
```

- The statements must be independent: a statement cannot read a name defined by another statement of the block, and
  two statements cannot write the same variable unless it is `shared` or `atomic`.
- Names defined in the block stay visible after it.

### 13.2 `parallel for`

`parallel for x in xs` runs the iterations on all cores, in no particular order. The body may read the variables
around it and write only `shared` and `atomic` variables or fields.

### 13.3 Parallel pipelines

`||>` and `|*>` are described in 8.2 and 8.3.

### 13.4 `shared` and `lock`

A `shared` variable or field can be read by many tasks at the same time and written by one task at a time.

```race
private class AlarmLog
    private shared tags: text[] is []

    public fn scan(sensors: Sensor[], limits: Map<text, (float, float)>)
        parallel for sensor in sensors
            (low, high) is limits[sensor.unit()]
            if not sensor.in_range(low, high)
                lock tags
                    tags.push(sensor.tag())

    public summary: text is "{tags.length} alarm(s): {tags |> sorted() |> join(", ")}"
```

- Reading a `shared` value takes a read lock for the duration of the statement. Many readers run together.
- Writing it is allowed only inside `lock name`, which waits until no other task reads or writes it.
- `lock a, b` locks several values, always in the order of their declaration, whatever order they are written in:
  two tasks can never wait for each other forever (deadlock).
- A `static shared` field follows the same rules, for the whole program. `lock` takes a bare name, so only its own type
  changes it; another one reads it as `Units.cache`, when it is visible.
- Calling a function that may block (a lock, a Python call, a static value that takes a lock when it is computed)
  while holding a lock is a warning.

### 13.5 `atomic`

An `atomic` variable or field holds an integer of at most 64 bits or a `bool` that many tasks update without a lock:
`checked += 1`, `total -= n`, reads, and `=` are each one indivisible operation. Use `shared` and `lock` when several
values must change together. A `static atomic` field does the same for the whole program: `Units.requests += 1`.

### 13.6 What the compiler checks

A task may read any variable around it. It may write only `shared` (under `lock`) and `atomic` values. Everything a
task touches must be safe to send between threads: Python objects are not, so a `parallel` block, `parallel for`,
`||>` or `|*>` cannot use them in v0.

## 14. Python interop

```race
use python pandas as pd

private fn main() ! PyError
    prices: float[] is try pd.read_csv("trades.csv")["price"].to_list()
```

- `use python package[.module] [as alias]` imports a Python module; `use python numpy.ndarray` imports one name.
  Packages are installed and locked by `cartable add python <package>` (P5).
- Values coming from Python are `PyObject`s. Their static type comes from the package's stubs (`.pyi`, or inspection,
  P5), for example `pd.DataFrame`; `PyObject` when unknown.
- Attributes, methods, indexing and calls use Race syntax. Named arguments become keyword arguments:
  `plt.savefig("chart.png", dpi: 150)`.
- Race to Python: numbers, `bool`, `text`, lists, maps, tuples and `none` convert automatically when passed to Python.
- Python to Race: by annotation (`xs: float[] is ...`) or a conversion (`obj as float`). A value of the wrong type
  fails with a Python `TypeError`.
- Every Python call can raise, so it is fallible: its error type is `PyError`, a class that extends `Error`. Use `try`
  (or `else`, `match`) on it, in a function declared `! PyError` or `! Error`. One `try` covers a whole expression.
- If a `PyError` reaches the end of `main`, its message and its trace are printed as for any error, then the Python
  traceback, and the exit code is 1. The trace holds the `.race` lines: those of `try`, or of the `use python` that
  failed.
- The interpreter is CPython 3.15 free-threaded, managed by `cartable` (P5).

Typed NumPy arrays (`ndarray<T, N>`, read without copying) are specified with P5. This sketch shows where they fit; it
is not a golden example yet:

```race
module Search.Embedder

use python sentence_transformers.SentenceTransformer
use python numpy.ndarray

public const DIM is 384

public type Embedding is f32[DIM]
public type Matrix is ndarray<f32, 2>       // 2 dimensions: one row per sentence

public class Embedder
    private model: PyObject

    public static fn load(name: text): Embedder ! PyError
        return Embedder(model: try SentenceTransformer(name))

    public fn embed(sentences: text[]): Embedding[] ! PyError
        matrix: Matrix is try model.encode(sentences, normalize_embeddings: true)
        return try matrix.tolist()          // fails if a row does not have DIM values
```

## 15. Standard library v0

Only what is listed here exists in v0. Names follow Rust's standard library, without its jargon (`iter`, `collect`,
`unwrap`, `as_str`), so that Rust documentation and later `use rust` crates feel the same.

### 15.1 Prelude

| Name | Meaning |
|------|---------|
| `print(value)`, `eprint(value)` | write `value` (7.12) and a line break to standard output or standard error |
| `input(prompt)` | write `prompt`, read one line from standard input: `text?` (`none` at end of input) |
| `max(a, b)`, `min(a, b)` | larger or smaller of two values of the same type |
| `range(...)` | integers, as in 6.5 |
| `panic(message)` | stops the program with `message` |
| `int.parse(s)`, `float.parse(s)`, `decimal.parse(s)` | `int?`, `float?`, `decimal?` |
| `int.MIN`, `int.MAX`, `float.INFINITY` | constants, also on every sized type (`u16.MAX`) |
| `Set()` | empty set, typed by context |
| `Error(message, source)` | an error, and the parent of every error class; both arguments have a default. Its members are `message`, `source` and `trace` (section 11) |
| `IoError`, `PyError` | the errors of files and the system, and of Python (section 14): they extend `Error`, and only the library builds them |

### 15.2 Numbers

| Member | Types | Result |
|--------|-------|--------|
| `abs()` | signed integers, floats, `decimal` | same type |
| `clamp(low, high)` | all | same type |
| `sqrt()`, `ln()`, `exp()`, `sin()`, `cos()`, `tan()` | floats | same type |
| `round()`, `floor()`, `ceil()` | floats, `decimal` | same type |
| `wrapping_add(n)`, `wrapping_mul(n)` | integers | same type, wraps on overflow |

### 15.3 `text` and `char`

| Member | Result | Notes |
|--------|--------|-------|
| `length` | `int` | property; number of characters |
| `byte_length` | `int` | property; number of bytes, in UTF-8 |
| `is_empty` | `bool` | property |
| `char_at(i)` | `char?` | the character at position `i`, or `none` out of range; a negative literal counts from the end, as an index does (7.11) |
| `lines()` | `text[]` | |
| `split(separator)` | `text[]` | separator is a `text` or a `char` |
| `split_whitespace()` | `text[]` | |
| `split_once(separator)` | `(text, text)?` | |
| `trim()`, `trim_end_matches(t)` | `text` | |
| `trim_matches(predicate)` | `text` | `predicate: fn(char): bool` |
| `starts_with(t)`, `ends_with(t)`, `contains(t)` | `bool` | |
| `replace(from, to)`, `to_lowercase()`, `to_uppercase()`, `repeat(n)` | `text` | |
| `c.is_alphabetic()`, `c.is_numeric()`, `c.is_whitespace()` | `bool` | on a `char` |

A text counts in characters, the Unicode scalar values that Python counts: `content[a:b]` is a text, and
`"été".length` is 3. An accent that is a character of its own, as Unicode allows, counts one more. A text has no index
(7.11): its characters are read in a loop, one at a time with `char_at(i)`, or from `content as char[]`. A position
given to `char_at` at run time counts from the start: a negative one gives `none`, as a position past the end does.
Only a negative literal counts from the end: `content.char_at(-1)` is the last character.

```race
first is content.char_at(0)
last is content.char_at(-1)
mut spaces is 0
for c in content as char[]
    if c == ' '
        spaces += 1
letters is content as char[]
```

- The characters and the bytes of a text are also conversions: `s as char[]`, `s as u8[]` (5.4).
- A text is stored in UTF-8, where a character takes 1 to 4 bytes. So `length`, `char_at(i)` and a slice walk it from
  its start, and a negative literal, in `char_at` or as a bound, from its end: `content.char_at(0)` and
  `content.char_at(-1)` read one character. `is_empty` and `byte_length` walk nothing. An index would hide such a walk,
  so a text has none.
- The loop above walks the text once. A walk that a loop repeats, such as `char_at(i)` at each turn, is a reported
  cost, which suggests `content as char[]`: its elements are read directly (17, rule 47).
- No other member of a text, and no stage of section 8, gives or takes a position in it. `lines()`, `split(...)` and the
  stages give texts, characters or counts.

### 15.4 Lists and arrays

Lists (`T[]`) and arrays (`T[N]`) share the reading members. Collection operations are pipeline stages (8.1).

| Member | Result |
|--------|--------|
| `length`, `is_empty` | properties: `int`, `bool` |
| `last` | property: `T?` |
| `xs[i]`, `xs[a:b]` | 7.11 and 7.8: a negative literal counts from the end |
| `push(x)`, `insert(i, x)`, `extend(list)`, `clear()` | modifies the list (lists only); `i` is a bound of a slice: the length adds at the end, a negative literal, `-1`, before the last |
| `pop()` | removes and returns the last element: `T?` (lists only) |
| `remove(i)` | removes and returns the element `xs[i]` (lists only) |
| `sort()`, `sort_by(key)` | sorts in place |

### 15.5 Map and Set

| Member | Result |
|--------|--------|
| `length`, `is_empty` | properties |
| `Map.get(key)` | `V?` |
| `Map.items`, `Map.keys`, `Map.values` | properties: `(K, V)[]`, `K[]`, `V[]`, in unspecified order, ready for a pipeline |
| `Map.remove(key)` | `V?` |
| `Set.insert(x)`, `Set.remove(x)` | `bool` (whether the set changed) |

Membership uses `in` (7.3); indexing and updates use `map[key]` (7.11).

### 15.6 Modules

| Module | Members |
|--------|---------|
| `std.fs` | `read_text(path): text ! IoError`, `write_text(path, content) ! IoError`, `read_bytes(path): u8[] ! IoError`, `write_bytes(path, bytes) ! IoError`, `exists(path): bool` |
| `std.env` | `args(): text[]` (without the program name), `get(name): text?` |
| `std.time` | `now(): Instant`, `Instant.elapsed(): Duration`, `Duration.millis: int`, `Duration.seconds: float`, `sleep(seconds: float)` |
| `std.math` | `PI`, `E`, `TAU` |
| `std.collections` | `Map`, `Set` (also in the prelude) |

There is no JSON, regex, random numbers or HTTP in v0: they come from crates with `use rust` (P8), or from Python.

### 15.7 Regular expressions

A regular expression literal (2.4) is a `Regex`, compiled once for the whole program.

| Member | Result |
|--------|--------|
| `matches(text)` | `bool`: whether the pattern matches somewhere in `text` (anchor it with `^` and `$` for the whole text) |
| `find(text)` | `text?`: the first match |
| `find_all(text)` | `text[]`: every match, without overlap |
| `captures(text)` | `Captures?`: the groups of the first match; `parts[0]` is the whole match, `parts[1]` the first group, `parts["year"]` the group `(?<year>...)`; a group that took no part gives `""` |
| `replace(text, with)` | `text`: every match replaced; `$1` and `${year}` in `with` insert a group |
| `split(text)` | `text[]`: the parts between the matches |

None of them gives a position in the text. The number of a group is not a position either: it is never negative.

## 16. Documentation comments

`///` and `//!` comments are RaceDoc: Markdown with tags (`@param`, `@returns`, `@fails`, `@example`...) and links
to symbols, checked by the compiler. They compile to rustdoc comments, and their examples compile to Rust doctests,
so `cargo doc` renders them and `cargo test` runs them. The full specification is [racedoc.md](racedoc.md).

## 17. Lowering to Rust

The emitter (P3) turns a file into one Rust crate: `Cargo.toml`, `src/main.rs` and, for a library, `src/lib.rs`,
edition 2024, formatted with rustfmt. The expected crates of the golden examples, written by hand, are the reference
for these rules: an emitted crate replaces one only after a person reviews the difference.

1. Each generated file starts with `// Generated by cartable from main.race. Do not edit.`, and each Rust file written
   by hand in `expected/` with `// Written by hand: the Rust that Cartable must emit for main.race.`; then the module
   doc as `//!` lines (racedoc.md, section 7), then the needed `use` lines, one path per line, sorted. `//` comments
   are not copied, except inside doc examples: source maps link the two files. Doc comments are compiled to rustdoc on
   their item. Blank lines between statements are kept. The `module` line emits nothing in a single-file program.
2. Items keep their source order. A type is followed by its `impl` block; by its written `impl fmt::Debug` (4) or, for
   an error, its `impl fmt::Display` (41); by its trait (33), the `impl dyn` block and the `impl Clone for Box<dyn ...>`
   of that trait; by one `impl` per trait, those of its parents with the topmost first, its own, then its interfaces,
   inherited ones first; and, for an error, by `race_std::error_class!` (41). A `partial` class is one struct and one
   `impl` block per part. A static member becomes a module `static TYPE_MEMBER` placed before its type. `static lazy` is
   a `LazyLock<T>`; `static readonly` is a `T` when Rust can compute it at compile time, else a `LazyLock<T>`;
   `static atomic` is an `AtomicI64` (or the matching size) or an `AtomicBool`; `static shared` is a `RwLock<T>` (15),
   inside a `LazyLock` when its first value cannot be computed at compile time. A static field without a word is as
   `static readonly`. When it changes, P2 refuses it, as Rust does: "`Units.requests` is static, so every task can
   change it: write `static atomic requests`.", or, for a type that cannot be `atomic`, "`Units.cache` is static, so
   every task can change it: write `static shared cache`, and change it under `lock cache`.". Each read of a `LazyLock`
   tests that it is computed: a reported cost, where a `T` costs nothing. With a `static init`, the static members that
   are not `static lazy` are instead the fields of a struct `TypeStatics`, placed before its type with
   `static TYPE: LazyLock<TypeStatics>`, and read as `TYPE.member`. Each `init` and static function of the type starts
   with `LazyLock::force(&TYPE);`, and such a type that is built from its fields gets a `new` with all of them, which
   starts in the same way. A child does the same, with the statics of its nearest parent that has a `static init`; its
   own static members, if any, are in a `TypeStatics` too, whose closure forces the parent's first, as the `LazyLock` of
   a `static lazy` member does. A `static class` is a module: `Units.to_km(x)` is `units::to_km(x)`. Its items are
   `pub`, also in a program, its statics have no prefix (`static CALLS`), and its `use` lines come first in it, with
   `use super::Name;` for what it uses of the file. A program hangs when a value waits for itself, so P2 refuses:
   - A `static init` that uses its class or a child, in any way. To use a class is to build an object, to call a static
     function, or to read or change a static member; a `const` does not count. P2 looks through functions, every version
     of a `virtual` or interface method, initializers, and the `static init` of other classes. One use is allowed: its
     own static members, except the `static lazy` ones, by their bare name in its own body. The initializers of the
     fields of `TypeStatics` are part of that body. The errors: "`static init` of `Registry` builds a `Registry`, which
     waits for it to end: write `public static readonly instance: Registry is Registry(3)` without a `static init`, or
     `static lazy` beside one."; "`static init` of `Registry` reads `Registry.limit` in `compute`, which waits for it to
     end: pass `limit` to `compute`, or make `table` a `static lazy` member."; "`static init` of `Registry` calls
     `Registry.build`, which waits for it to end: make it a function outside the class.".
   - A function value that P2 cannot follow, in a `static init` or in a function that it calls: "`static init` of `Crc`
     calls `maker`, which Race cannot follow: call a function by its name, or a lambda.".
   - A static member whose value needs itself, or a `lazy` property whose value needs itself on the same object:
     "`Registry.instance` needs its own value, in the `init` of `Registry`.".
   - A `||>` or a `parallel for` that such a value runs, when tasks use the value. A thread that waits for the `||>` may
     start one of these tasks, which waits for the value: "the value of `table` runs `||>`, and tasks use `table`, so
     they may wait for each other: use `|>`.".
3. Program or library. A file without `public` items is a program: everything goes to `src/main.rs` and no `pub` is
   emitted. A file with `public` items is a library, because Rust runs doctests only on libraries and a doctest sees
   only `pub` items: everything goes to `src/lib.rs`, `public` is `pub`, `internal` is `pub(crate)`, `private` emits
   nothing, and `protected` is `pub(crate)`, and the field `base` (33) is `#[doc(hidden)] pub` when the class and its
   parent are `public`. Its `fn main()`, if any, becomes `#[doc(hidden)] pub fn __race_main()` in `src/lib.rs`, and
   `src/main.rs` only calls it (and prints the error of a fallible `main`, as in rule 7).
4. Structs, records and enums derive `Debug`, `Clone` when every field can be duplicated, `PartialEq` when every field
   has `==` (5.8), plus `Copy` when every field is `Copy`, plus `Eq, Hash` when the type is a `Map` key or a `Set`
   element. Classes derive `Debug`, plus `Clone` when every field can be duplicated. A field cannot be when it is
   `shared` or `atomic`, a function, an error, an object of a class with a trait but without `clone_animal` (37), or a
   type that holds one of these. A class without a parent or a child is that and nothing more, also when it is `public`.
   A class with a parent has a written `impl fmt::Debug` instead, with the inherited fields first (`&self.base.name`),
   so that it prints as one object (7.12); an error class derives nothing (41). A field that is a function is a
   `Box<dyn Fn(A) -> R>`, and its type has a written `Debug` that shows it as `fn`. Generic parameters get the bounds
   the body needs (`T: Clone`). An interface, or the trait of a class, gets the supertraits `Send + Sync` when a
   parallel construct uses it, and when an error or a static member holds such an object. A `public` type with
   non-public fields that all have defaults also derives `Default` when each default is its type's default value (`{}`,
   `0`, `""`...), else gets an `impl Default` with the written values; `Type()` outside the package is
   `Type::default()`.
5. A variant with fields becomes a struct-like variant; positional patterns become `Variant { field: binding }` and
   `Variant { .. }` for `_`. A variant written without its enum name gets it back (`Category::Goods`).
6. An error is a class that extends `Error`: rules 41 to 46.
7. A fallible `main` becomes `fn __race_main() -> Result<(), E>`, called by a `fn main()` that gives the error to
   `race_std::report` and exits with code 1. `report` prints to standard error `error: ` and the message, an
   indented line `at place` for each place of the trace, then each cause after `caused by: `, with its own trace.
8. A function that calls Python, directly or not, takes a `py: Python<'_>` parameter, and its result is that of rule 42.
   A Python call is a `PyResult`, and `try` on it is `.at(place)?` after each call of the expression; an import is
   `py.import("numpy").at("use numpy (main.race:4)")?`, with the place of the `use` line. `main` becomes
   `fn __race_main(py: Python<'_>) -> Result<(), Failure>`, called inside `Python::attach` by a `fn main()` that gives
   the error to `race_std::report`, which adds the Python traceback (45), and exits with code 1 on failure. Module
   functions are `call_method0`, `call_method1` or `call_method` (with `into_py_dict` for named arguments), submodules
   and attributes are `getattr`, indexing is `get_item`, and conversions to Race types are `extract()`.
9. A variable is `let`, a `mut` variable is `let mut`, and so is a variable whose class object is changed later. A
   variable initialized by a number literal gets an explicit type: `let mut total: f64 = 0.0;`. A range of integer
   literals whose variable is used and whose type nothing else fixes starts with `_i64`: `0_i64..1_201`.
10. Members reached by their bare name become `self.name`, an inherited field `self.base.name` (one `base` per level,
    33); properties become methods without parameters, and reading one is a call (`invoice.subtotal_cents()`). A `set`
    block is `fn set_name(&mut self, value: T)`: `x.name = v` is `x.set_name(v)`, `x.name += v` is
    `x.set_name(x.name() + v)`, or a block where the order shows or `x` holds a call (36). Construction becomes a struct
    literal with every field, defaults filled in, or a call of `new` for a type with an `init` (32) or a `static init`
    (2). A subclass (10.8) that is built like its parent is a literal around it:
    `PetError { base: Error::new(message, source) }`, or `Dog::new(name, breed).map(|base| Stray { base })` when the
    `init` can fail. One built from its fields is a literal with the parent in `base`: a literal of its fields, or its
    `new` with the defaults.
11. A final `return value` becomes the tail expression `value`. Other returns stay `return`. `fail e` is
    `return Err(...)` with the error and its place (43). `return try e` is `e.at(place)`, and `return x else fail e` is
    `x.map_err(|_| e)`, or `x.ok_or_else(|| e)` for an optional, both without `?` (the `match` of 19 when `e` holds a
    `try`). On an optional, `return try x` is `x`.
12. Indexes. An index is proven when the compiler sees that it is never negative. A proven `xs[i]` is `xs[i as usize]`,
    or `xs[i]` where `i` is already a `usize` (below). Any other index goes through `race-std`:
    - `*race_std::item(&xs, i)` reads, `race_std::item(&xs, i)` lends, and `race_std::item_mut` changes:
      `*race_std::item_mut(&mut xs, i) = v`, `race_std::item_mut(&mut tasks, i).done = true`.
    - Its one test is the one of Rust, `i as usize` against the length, and its machine code is that of
      `xs[i as usize]` but for the call that stops the program, with the message of Race:
      `index -7 is out of range: the length is 5`. On a 64-bit target, a negative `i` is a `usize` larger than any
      length, so it is out of range with no test of its sign. A proven index out of range stops with Rust's message
      (7.11).
    - Only a negative literal counts from the end: `-` right before an integer literal that is not zero (7.11). `-0`
      is `0`, and anything else, such as `-ONE`, is computed. `xs[-k]` is `xs[race_std::from_end(xs.len(), k)]`, whose
      one test stops the program on a list shorter than `k`: `index -1 is out of range: the length is 0`.
    - An index that reads the list it changes, or what holds the list, makes a block (36). `xs[xs.length - 2] = 3` is
      `{ let __arg0: i64 = xs.len() as i64 - 2; *race_std::item_mut(&mut xs, __arg0) = 3; }`, and `xs[-1] = 3` is
      `{ let __arg0: usize = race_std::from_end(xs.len(), 1); xs[__arg0] = 3; }`.
    - The position of `remove` is an index, in plain Rust: `xs.remove(i as usize)`, and `xs.remove(-1)` is
      `xs.remove(xs.len() - 1)`. That of `insert` is a bound (17). Rust checks both, with its own words (7.11).
    - Only these integers are proven. Anything else goes through `race-std`:
      - A literal, a `const`, or an operation on these, whose value is not negative: `WIDTH - 1`.
      - The variable of a `for` over a `range` that starts at a proven value, without a step or with a positive literal
        as its step. In a `for` over `xs |> enumerate()`, the number.
      - A `u8`, a `u16` or a `u32` that becomes an `int`.
      - The `length` of a list, an array, a text, a `Map` or a `Set`. What the stage `count()` gives.
      - `a + b`, `a * b`, `a / b` and `a >> b`, when both are proven. `a % b`, when `a` is. `a & b`, when one is. An
        overflow stops the program (28), so none of them turns negative.
      - A local variable, or a `private` field, when every value it is ever given is proven, in a lambda too, and
        nothing lends it to be changed. The proof supposes what it proves: `next = (next + 1) % capacity` keeps `next`
        proven.
      - `i`, after `assert i >= k`, or after an `if` that leaves, is not an `else if`, and whose test is `i < k`, or an
        `or` where `i < k` is one of the sides. `k` is a literal that is not negative. `i` is a local variable or a
        parameter that never changes, or the `length` of a list, an array or a text that is one. The use is in the same
        block as that line, or in a block inside it.
      - `i - n`, where `n` is a literal, and the line above shows that `i` is at least `n`, or `i` is the variable of a
        `for` over a `range` that starts at a literal of at least `n`, without a step or with a positive literal as its
        step.
      - `n - 1 - i`, where `i` is the variable of a `for` over `range(n)` or `range(0, n)`, and `n` is a local variable
        or a parameter that never changes, or the `length` of a list, an array or a text. That one is a local variable,
        a parameter or a field of `self`, and the loop does not change it in any way, also through a call or a lambda. A
        generator lends or owns it as long as it lives, so nothing else changes it between two `yield`.
      - A call of a `private` function that is not `virtual`, that cannot fail, and whose body is one `return e`. `e`
        has only parameters, `const`s, literals and the operators of the lines above, and it is proven with the
        arguments of this call in place of the parameters (the default of one that is left out). The Rust keeps the
        call: `current[index(x - 1, y) as usize]`.
      - A variable or a field of these lines is neither `shared` nor `atomic`, and a property is not a field.
    - The variable of a `for` over a `range` is a `usize`, without casts, when:
      - the `range` ends at the `length` of a list or an array, and starts at a literal, or at such a variable
        plus a literal;
      - the variable is used only in indexes of lists and arrays, as `i`, as `i + k` with `k` a literal, or as the
        proven `n - 1 - i` where `n` is a `length`, and in the start of such a `range`. A local variable that never
        changes may hold such an index, when it is itself used only as an index of a list or an array, as it is, and
        it is a `usize` too.
        These literals are not negative.
    - Any other variable of such a `for` is an `i64`. In `for i in range(xs.length)` with `xs[max(i - 1, 0)]`, `i - 1`
      may be negative. In `range(1, xs.length - 1)`, so may the end.
    - The number of an `enumerate()` is a `usize` only as `i` or `i + k`, with `k` a literal that is not negative, in an
      index or a bound of a list or an array. Printing keeps it as it is, as `i` or `i + k`. Everywhere else it is
      `i as i64`. What `count()` gives, and a local variable that never changes and holds it, follow this line:
      `bids.insert(position, order)`. `as float` makes both an `f64` at once: `errors as f64`.
    - `.length` becomes `len()`, or `chars().count()` on a text (47). It is cast `as i64` where an `int` is required, as
      in `sorted.len() as i64 - 1`. It is not cast where every part is proven, as in `frame[frame.len() - 2]`. A cast
      before `<` or `<<` is parenthesized.
13. A pipeline becomes a single iterator chain with one `collect()`, or none when the result is consumed directly
    (`sum`, `count`, `max_by`, `join`, `for`). `sorted`, `sorted_by` on a bound value become
    `let mut name = ...; name.sort...();`. Floats are compared with `total_cmp`; `max()` on floats is
    `max_by(|a, b| a.total_cmp(b))`. A pipe to a function that is not a stage is a call.
14. `||>` becomes a rayon chain: `par_iter()` (or `into_par_iter()` on a range), `flat_map_iter` for `flat_map`, and
    `collect()` into a `Vec`, which keeps the order. `parallel for` is `par_iter().for_each(...)`. A `parallel` block
    and `|*>` become `std::thread::scope` with one `spawn` per statement or function, joined in order. The crate then
    depends on `rayon`.
15. A `shared` value is a `std::sync::RwLock<T>`: a read is `.read().unwrap()`, `lock x` is
    `let mut x = self.x.write().unwrap();` for the block. `lock a, b` takes the locks in declaration order. An `atomic`
    integer is `AtomicI64` (or the matching size), a `bool` an `AtomicBool`; `x += n` is
    `fetch_add(n, Ordering::SeqCst)`, `x = v` is `store(v, Ordering::SeqCst)`, a read is `load(Ordering::SeqCst)`. A
    static one is the same on its `static` (2). In a class `Units`, `lock cache` is
    `let mut cache = UNITS_CACHE.write().unwrap();`; in a `static class`, it is `CACHE.write()`, and with a
    `static init`, `UNITS.cache.write()`. A `lazy` property is a `OnceLock` field.
16. A `for` over a named list consumes it (`for x in xs`) when the list is not used afterwards, and borrows it
    (`for x in &xs`) otherwise. Borrowed elements of a small type bind with a `&` pattern (`for &byte in data`). When
    the body modifies the elements, the loop is `for x in xs.iter_mut()`.
17. `range(a, b)` is `a..b`, `range(n)` is `0..n`, `range(a, b, s)` is `(a..b).step_by(s as usize)`. A `range`
    pattern is `a..b`. A slice `xs[a:b]` of a list or an array is `&xs[a..b]`, where a bound that is an `i64` is cast
    `as usize`, and Rust checks it, with its own words (7.11): `xs[i:]` is `&xs[i as usize..]`. A bound written as a
    negative literal (12) is computed from the length: `xs[-2:]` is `&xs[xs.len() - 2..]`. A slice of a text is in 47.
18. Map: reading `m[k]` is `m[&k]`; `m[k] = v` is `m.insert(k, v)`, or a block with `v` first where the order shows
    (36): `m[next()] = next()` is `{ let __arg0: i64 = next(); m.insert(next(), __arg0); }`. An update is
    `*m.entry(k).or_default() op= v`, `m.entry(k).or_default().method(...)`, or `m.get_mut(&k).unwrap()` when `V` has
    no default.
19. `int.parse(s)` is `s.parse::<i64>()`, followed by `.ok()` only when an `Option` is really needed; patterns `some v`
    on it become `Ok(v)`. `x is some v` becomes `if let` or `while let`; `and`-joined conditions become let chains.
    `try e` is `.at(place)?` on each fallible call of `e` (43), and `?` alone on an optional. `a else b` depends on `b`:
    - A value: `unwrap_or(b)`, `unwrap_or_default()` when `b` is the type's default value, `map_or` when the types need
      adapting. When `b` calls something: `unwrap_or_else(|| b)`, or `|_| b` on a result, and `map_or_else`.
    - A value that holds a `try`, a `fail`, a `return`, a `break` or a `continue`, which cannot leave a closure:
      `match a { Some(x) => x, None => b }`, or `Ok(x)` and `Err(_)` on a result.
    - `return`, `break` or `continue`: the same `match`, or, for a declaration, `let Some(x) = a else { return };`, with
      `Ok(x)` on a result, and with `a` in parentheses when it ends with `}`.
    - `fail e`: `let Some(x) = a else { return Err(e) };` or `.ok_or_else(|| e)?` for an optional, `.map_err(|_| e)?`
      for a result, where `e` carries its place (43). When `e` holds a `try`, the `let` or the `match` above.
20. `for x in optional_list else []` is `for x in optional_list.into_iter().flatten()`.
21. `a if c else b` is `if c { a } else { b }`; a conditional in the `else` value becomes `else if`. `a xor b` is
    `a ^ b` on `bool`.
22. `a ** b` is `pow`, `powi` or `powf`. `max(a, b)` is `a.max(b)`. `x as T` between numbers, from a `char` to an
    integer and from a `u8` to a `char` is Rust's `as`; `x as text` is `x.to_string()`, `s as u8[]` is `s.as_bytes()`
    (or `s.bytes()` where it is walked), `s as char[]` is `s.chars().collect::<Vec<char>>()` (or `s.chars()` where it is
    walked); a conversion that a type declares with `from` is `T::from(x)` (`impl From`), except to an error (44). A
    value is narrowed to a class by a pattern (38), not by `as`.
    `t[0]` on a tuple is `t.0`. `a + b` on lists is `[&a[..], &b[..]].concat()`.
23. A list literal is `vec![...]`, or an array when it is written directly after `for ... in` or passed directly to a
    slice parameter. `[v] * n` is `vec![v; n]`, or `[v; N]` for a `T[N]`. A map literal is `HashMap::from([...])`, an
    empty one `HashMap::new()`.
24. `decimal` is `rust_decimal::Decimal`; a literal is `dec!(49.90)`; an integer operand is wrapped in
    `Decimal::from(n)`. The crate then depends on `rust_decimal` and `rust_decimal_macros`.
25. `print` becomes `println!`, `eprint` `eprintln!`. Identifiers are inlined (`{total}`), other expressions are
    positional (`{}`). Values print with `{}` for integers, `decimal`, `bool`, `char`, `text` and errors (which print
    their message), and `{:?}` otherwise, unless a spec is given. The holes of a text are arguments that are lent (36).
26. Text literals stay `&'static str` until a `String` is needed, then use `.to_string()`. `text` constants are
    `&str`.
27. Race identifiers that are Rust keywords are emitted as raw identifiers (`r#match`).
28. Integer overflow checks stay on in release builds: `cartable build` sets the cargo profile (P4).
29. A generator (6.8) returns a struct that implements `Iterator`, named after the function in PascalCase
    (`Fibonacci`) or, for a method, after its type and itself (`HistoryIter`), and placed after the function or the
    type's `impl` blocks. Its fields are the parameters (for a method, `self`, named after its type in snake_case),
    the locals used in a later state than the one that sets them, and `state: u8`; the function builds it with
    each local at its type's default value. `next` is a `loop` over `match self.state`. State 0 starts the body; a
    new state starts at the head of each loop that contains a `yield` and after each `yield`, numbered in source
    order. A `yield v` stores the state after it and returns `Some(v)`, cloning a value read from a field or a
    list and copying a slice with `.to_vec()`. The head of a loop goes to the state after the loop when its
    condition is false, with the comparison inverted (`<` becomes `>=`); `while true` has no test. A state that
    ends without a `yield` stores the next state. A `for` over a `range` or a list that contains a `yield` keeps
    its counter in a field: set before the loop, tested at its head, increased at the end of its body. The
    end of its `range` is a field too when it is a call, so that it is read once. Other locals stay `let` in their
    state. The state after the end of the body has no arm: `_ => return None`.
30. A type that implements `Iterable<T>` gets `impl IntoIterator for &Type`, which calls `iter()`: `for x in value`
    is `for x in &value`, and a pipeline on the value starts with `value.iter()`.
31. A regular expression literal is a `static` `LazyLock<Regex>` of the `regex` crate, compiled on first use: named
    after its constant (`const DATE is /.../` gives `static DATE`), or `REGEX_1`, `REGEX_2`... in source order. Its
    pattern is a raw string, its flags an inline group: `/hello/i` is `Regex::new(r"(?i)hello").unwrap()`, which
    cannot fail since the compiler checked the pattern. `matches` is `is_match`, `find_all` is `find_iter`,
    `replace` is `replace_all`; `parts[i]` is `parts.get(i).map_or("", |group| group.as_str())`. The crate then
    depends on `regex`.
32. An `init` is `fn new(...)`, with its parameters, and gives its type: `RingBuffer(5)` is `RingBuffer::new(5)`. Its
    assignments to fields become one struct literal, with every field in declaration order and the defaults filled in; a
    parameter with the field's name gives the short form (`capacity`), and `base.init(name)` the field
    `base: Animal::new(name)`. Statements before the last assignment stay before the literal. A field assigned in a
    branch, more than once, or where the order shows (36), as `self.start = n` before `n += 5`, is first a `let` named
    after it, or `self_name` when a parameter has its name. Statements after the last assignment work on the built
    value, `let mut puppy = Puppy { ... };`. An `init` with `! E` gives
    `Result<Type, Failure>`. `readonly` and `private set` emit nothing: Race checks them. The `init` of a class that has
    children reaches no `virtual` or `abstract` member and does not pass `self` on as a whole (P2 reports it).
33. Inheritance. The struct of a class holds a first field `base` with its parent's struct, then its own fields: an
    object of any class is one struct, without a box. Every class has its struct, also an `abstract` one and one without
    a field. A class with a child has a trait too, `AnimalClass`, `public` when the class is; a class without one has
    none. All the classes of a hierarchy are in one package: extending a class from another package comes with packages
    (P11). A generated type name that the package already uses ends with `_`. A call is written with its full path,
    `AnimalClass::greet(&rex)`, wherever the object has two methods of that name: in two traits, or in a trait and in
    its struct.
34. The trait of a class extends the trait of its parent (`fmt::Debug` without one, `race_std::ErrorClass` for an error)
    and the interfaces that the class implements.
    - `fn animal(&self) -> &Animal` and `fn animal_mut(&mut self) -> &mut Animal` lead to the fields, and
      `as_animal(&self) -> &dyn AnimalClass` and `as_animal_mut` give `self` as a whole. Each class writes them.
    - An `abstract` member is a required method, and a `virtual` one a default method. When a child calls
      `base.speak()`, the body is in a second method, `animal_speak`, and that call is `self.animal_speak()`.
    - A method that reaches a `virtual` or `abstract` member, directly or through other methods of `self`, or that
      passes `self` on as a whole, is a default method too. With a type parameter, it is in `impl dyn AnimalClass + '_`,
      and an object of its own class calls it as `rex.as_animal().convert(f)`. A generator (29) among them holds
      `self.as_animal()`. The other methods stay in `impl Animal`.
    - Each class that can be built has one `impl` of each of its traits, where an `override` is a method. When the class
      has children, the body of the override is in `dog_speak`, a method of its own trait: the class, and each child
      that does not override it again, call `self.dog_speak()`.
    - Only the members that the package uses, its doc examples included, are emitted, and no empty trait that nothing
      names.
    - A generic class has a generic trait, `ShelfClass<T>`, and `T` is `'static` where an object is boxed. When a class
      of the hierarchy holds a Python object, its struct and the traits take its lifetime, and so do the boxes:
      `PyModel<'py>`, `trait ModelClass<'py>`, `Box<dyn ModelClass<'py> + 'py>`.
35. Signatures. A `virtual` or `abstract` method and all its overrides have one Rust signature, and so do a method of an
    interface and all its versions. `self` and each parameter take what the strongest body needs (12.3): `&mut` when one
    changes it, the value when one stores it, else lent. A function parameter is `&dyn Fn(A) -> R`, an `Iterator<T>`
    result is `Box<dyn Iterator<Item = T> + '_>`, and such a method has no type parameter of its own, since a Rust trait
    object allows none (P2).
36. Lines that use what they change. Rust refuses a line that reads a value after lending it to be changed. Through a
    trait, changing one field lends the whole object. Without a trait, an argument, or the list of an element, is lent
    before the arguments after it are read. Such a line becomes a block, in place. So does a line that changes the
    object it is on, when an argument, the right side or an index changes that object too.
    `pet.feed(tire(pet), pet.energy)` is
    `{ let __arg0: i64 = tire(pet); let __arg1: i64 = pet.animal().energy; pet.animal_mut().feed(__arg0, __arg1); }`,
    without the last `;` where its value is used. So are, without a trait, `train(rex, rex.energy)`,
    `dogs[0].eat(dogs[1].energy)`, `xs[xs.length - 1] = 3` and `tokens.push(advance())`. Without a trait, a method
    called on a variable or a field needs no block for arguments that only read it: `rex.feed(rex.energy)`,
    `xs.push(xs.length)`.
    - The order is that of Race, the written order, as in Python: the calls and the indexes that lead to the object,
      then the arguments. An index that leads to what a call changes is checked in its place, before the arguments:
      `_ = &pets[__arg0 as usize];`. A missing key of a map is inserted by the call itself, after the arguments. For an
      assignment, the right side comes first, then the indexes, on lists and maps alike, as in Python:
      `items[next] = item * scale()` is `{ let __arg0: i64 = item * self.scale();` then
      `let __arg1: i64 = self.ring().next;` then `self.ring_mut().items[__arg1 as usize] = __arg0; }`. For a compound
      assignment, the indexes come first, then the right side, as in Python: `xs[pos] += advance()` is
      `{ let __arg0: i64 = self.pos; _ = &self.xs[__arg0 as usize]; let __arg1: i64 = self.advance();` then
      `self.xs[__arg0 as usize] += __arg1; }`.
    - An index or an argument may change the object, but not the very thing that the line reads. A place is a variable,
      a field or an element. It is read after its indexes are computed, and what a method is called on is read after the
      arguments are computed. When one of them may change the object, the line is a block too, even where Rust would
      take the plain line: `tokens[advance()]` is
      `{ let __arg0: i64 = self.advance(); *race_std::item(&self.tokens, __arg0) }`, and `name_of(next_id())` is
      `{ let __arg0: i64 = self.next_id(); self.name_of(__arg0) }`. Otherwise the line stays plain:
      `current[index(x - 1, y)]`. A call or a property is not a place: it is computed first, as in Python.
      - The block holds the place and the field or the method that is read on it: `m[next_key()]`, `xs[start():stop()]`,
        `tokens[advance()].text`, `tokens[advance()].name()`. `next_key() in m` is such a block too.
      - Each index and each argument has a name, in the written order. An index out of range stops the program at its
        own place: an index that other calls follow is checked before them. `grid[row()][column()]` is
        `{ let __arg0: i64 = self.row(); _ = race_std::item(&self.grid, __arg0); let __arg1: i64 = self.column();` then
        `*race_std::item(race_std::item(&self.grid, __arg0), __arg1) }`. A proven index (12) is checked by
        `_ = &self.grid[__arg0 as usize];`.
      - A value that is kept ends with `.clone()` when Rust cannot copy it. One that is lent to a variable or a `for` is
        lent from the list, not from the block: `for n in grid[advance()]` goes over
        `{ let __arg0: i64 = self.advance(); race_std::item(&self.grid, __arg0) }`, or `&self.grid[__arg0 as usize]`
        when the index is proven.
      - A `shared` place has such a block also when the index only reads it, since a plain line would take the lock
        twice.
      - The block is in parentheses when it starts a line of Rust and an operator or an `as` follows it.
    - Where Rust has another order and it shows, the line is a block too: an assignment to a map (18) or through a `set`
      (10); a compound assignment to an element that is an integer, a float or a `bool`; named arguments that are not in
      the order of the parameters; the default of a field, which comes after the arguments. The order shows when one
      part may change something or fail, and another may do so too, may stop the program, or uses what the first one
      changes.
    - Each name has the type of its parameter or of what is assigned (`__arg0: Vec<Box<dyn AnimalClass>>`), except an
      `Iterator` or a function value, whose type Rust finds.
    - A place that is lent, as an argument, as a hole of a text or as a side of an operator, is read at the end, when no
      later call of the line may change it, nor what holds it, nor anything that it reads. The block is around that
      call, text or operator. The other values have names, in the written order, and so have the indexes of the place,
      which are checked in their place.
      - `print("{name} rolls {roll()}")` is
        `{ let __arg0: i64 = self.roll(); println!("{} rolls {}", self.name, __arg0); }`.
      - `expected == next_word()` is `{ let __arg0: String = self.next_word(); self.expected == __arg0 }`.
      - `show(words[advance()], advance())` is
        `{ let __arg0: i64 = self.advance(); _ = race_std::item(&self.words, __arg0); let __arg1: i64 = self.advance();`
        then `show(race_std::item(&self.words, __arg0), __arg1) }`.
      - What the library lends from a place is read at the end too: `name.trim()`, `xs[1:]`. The value of a call has a
        name, and is lent from it: `read_name().trim()` is `let __arg0: String = read_name();`, then `__arg0.trim()` at
        the end.
    - What the call changes, a lambda, and a function given by its name have no name: they are written in the call.
      `train(pet, pet.energy)` is `{ let __arg0: i64 = pet.animal().energy; train(pet.as_mut(), __arg0); }`. The calls
      and the indexes inside what the call changes have names.
    - A line cannot change the very thing that it reads, in a block or not (P2), since Python may read the old value.
      "May change" is what P2 finds in the bodies (12.3). "`advance` changes `tokens`, which this line reads: put the
      call on the line before.":
      - An index or a bound that may change the list, the array, the map or the text that it indexes, also by assigning
        it or what holds it: `tokens[replace_all()]`, `xs[shrink(xs)]`. A field of an object in the list may change.
      - An argument that may change the number, `bool`, `char`, text, tuple, list, array, map or set on which the method
        is called: `name.replace("a", rename())`, `xs.count(push_one())`. `next_key() in m` is such a call. But an
        argument may change a list, a map or a set in place when the method changes it too (`push`, `insert`, `extend`,
        `remove`): `players.push(players.remove(0))`. It may not assign it: `nodes.push(reset())` is refused when
        `reset` assigns `nodes`. The method then finds the changed list, as in Python: `xs.insert(2, xs.remove(0))`
        inserts at 2 in the shorter list. An index that is now out of range stops the program, where Python's `insert`
        would add at the end. A lambda that changes the list is refused, since it runs while the method does.
      - An argument that may assign the variable or the field that holds the object of the call: `pet.feed(swap_pet())`.
        It may change the object itself, a class object or a struct: `pet.feed(tire(pet))`,
        `point.scaled(move_point())`. A small struct needs the block too, since Rust would copy it first. A record never
        changes, so it can only be assigned.
      - An argument that changes the list or the map that holds what the call is on: `pets[0].feed(sort(pets))`. It may
        change another element: `pets[0].feed(tire(pets[1]))`.
      - The right side of a compound assignment that may change the target, or the list or the map that holds it, or
        that may assign the object that holds it: `total += bump()`.
    - A function value changes only what it captured and what it is given. One that the function received, as a
      parameter or a field, did not capture the variables of this function, or what was lent to it. So `out.push(f(x))`,
      `total += f(x)`, `xs[f(i)]` and `cache[key] = load(key)` are accepted, and `xs[f(xs)]` is refused. P2 sees what a
      lambda written in this function captures. A function that a call gives may hold what that call was given, lambdas
      included: after `g is remover(xs)`, `xs[g()]` is refused. P2 cannot follow one thing: a received function that
      changes a `shared` or `atomic` value. So `tags[f()]` is refused when `tags` is `shared`.
    - A line cannot change a value that it has already read and still uses (P2): "`rename` changes `title` while this
      line uses it: give `rename(title)` a name on the line before (the call then runs first), or pass
      `cloneof title`.". The `cloneof` is proposed only when the line does not change that value itself. What is
      refused:
      - An argument that changes what an earlier one is lent from: `put(title, rename(title))`. A list, an array, a map,
        a set or a struct counts as lent even where Race copies it, since Python would share it: `keep(xs, grow(xs))`.
        An element of a list, a map or a tuple counts as an argument: `[xs, grow(xs)]`, `(xs, grow(xs))`.
      - A hole of a text that changes an earlier one. Rust does not refuse them all:
        `println!("{title} {}", rename(&mut title))` reads `title` last.
      - The right side of an operator that changes what the left side is lent from: `name == rename()`, or `xs + more()`
        on lists. But `+` on texts copies the left text first, so `name + rename()` is accepted:
        `self.name.clone() + &self.rename()`.
    - Nothing else is rewritten. What Rust still refuses is an error (P2). In a class with children: a `for` over a
      field, when the object changes in its body: "`lines` is in use by this `for` when `total` changes. `Order` has
      subclasses, so its object counts as one piece here: loop over positions with `range(lines.length)`, or over
      `cloneof lines` if you only read."; a value that is lent from a field and is still in use when the object changes:
      "`name` is part of `pet`, which changes while `name` is in use: copy it first with `cloneof`.". In a class without
      children, the fields are apart. What is refused is a change of the same field, a loop that changes its elements
      and calls a method of `self`, and a method that changes `self` while a field is in use: by a `for`, by a variable
      that is lent from it, or by an argument of that same method. The advice is the same: "`items` is in use by this
      `for` when `add` changes `self`: loop over positions with `range(items.length)`, or over `cloneof items` if you
      only read.".
37. Use. An object used through its own class is its struct, and its members are called directly: `rex.speak()`,
    `rex.base.feed(5)`. A variable without a written type, and given objects of one class only, is such a struct. A
    class with a trait, written as a type, is `&dyn AnimalClass` or `&mut dyn AnimalClass` for an object that is lent,
    and `Box<dyn AnimalClass>` for one that is owned: a variable, a field, an element, a result, a parameter that is
    stored (12.3). `rex` is lent as `&rex` and stored as `Box::new(rex)`; a box of a child becomes a box of its parent
    without a copy. A field is `pet.animal().name`, a method of the struct is `pet.animal_mut().feed(1)`: each is one
    indirect call, a reported cost. A list of children becomes a list of their parent by being rebuilt, a reported cost:
    `dogs.into_iter().map(|dog| dog as Box<dyn AnimalClass>).collect()`. `cloneof pet` is `pet.clone_animal()`, for a
    lent object as for a box: each class writes it as `Box::new(self.clone())`. It is emitted when the package
    duplicates an `Animal` through its class, or a type that holds one, with `cloneof` or a copy of the compiler;
    `impl Clone for Box<dyn AnimalClass>` comes with it, so that a list and a class that hold one have `Clone`. A class
    of the hierarchy that cannot be duplicated is then an error (P2). `original rex` is `&mut rex`, or `rex` itself when
    it is not used again, boxed where it is stored through its parent.
38. Type patterns. `x is d: Dog` is `x.as_dog()`, a method of the trait of `x`: its class, its parent or its interface.
    It gives `None`, and `Dog` and its children override it with `Some(self)`. It is there only for the classes and the
    interfaces that some pattern names. Its type is `Option<&dyn DogClass>` for a class with a trait, `Option<&Cat>` for
    another class, `Option<&dyn Pet>` for an interface. An object that is changed takes `as_dog_mut`. One that is moved
    is first tested: `if x.as_dog().is_some()`, then `x.into_dog().unwrap()`, from
    `fn into_dog(self: Box<Self>) -> Option<Box<dyn DogClass>>`; `*x.into_cat().unwrap()` is the object itself. An `x`
    that is or holds a call runs in its place, once each time that the test is evaluated. In a condition, also in a
    `while` or after an `and`, it stays where it is: `while let Some(d) = take(pets).as_dog()`, with `as_dog_mut` when
    `d` is changed, or `into_dog` when `d` is moved. A `match` gives it a name first, in a block in its place:
    `{ let __arg0: Box<dyn Pet> = take(pets); ... }`. For an element, such as `tokens[advance()]`, only the index has
    a name (36). A `match` on type patterns is a chain of `if let`, with guards in
    let chains. A pattern names a generic class where the type of `x` gives its arguments: from a `Shelf<int>` to a
    `NamedShelf<int>`. Elsewhere it is an error (P2): "a `Labeled` does not know the `T` of its `Shelf<T>`: give
    `Labeled` a member for what you need, or a class that extends `Shelf<int>`". An error has patterns of its own (45).
39. Interfaces. A property is `fn name(&self) -> T`, with `set` also `fn set_name(&mut self, value: T)`. A small value
    is given by value. Another is lent (`&str`, `&[T]`, `&T`) when every type that provides it stores it; otherwise it
    is an owned value, and a type that stores it gives a copy, a reported cost. A `virtual` property follows the same
    rule. `interface Pet extends Named` is `trait Pet: Named`. Each class that can be built implements every interface
    of its own and of its parents: a member is a call of the class's own, `AnimalClass::greet(self)`, a method of the
    struct, or the field.
40. `extend text` is a trait `TextExtension` and its `impl` for `str`; a list is `[i64]`, or `Vec<i64>` when a member
    changes its length. A member is called by its full path, `TextExtension::find(s, 'b')`, since Rust has methods of
    its own on these types. `extend int[] implements Summed` is `impl Summed for [i64]`, and for `Vec<i64>` an `impl`
    that calls it, through which a list is used as a `Summed`. The type or the interface is of the package, as Rust
    requires (P2). On a value without inheritance, `copyof x` is `x`, `cloneof x` is `x.clone()` (`.to_string()` or
    `.to_vec()` on a lent text or list), and `original x` is `&mut x`, or `x` when it is not used again.
41. Error classes. `race-std` is the Rust side of the Race library: a small crate on which a crate with errors, with
    an index that is not proven (12) or with a slice of a text (47) depends, and no other. It is in
    `packages/race-std/`, and the golden examples depend on it by path:
    `race-std = { path = "../../../packages/race-std" }`, with `features = ["python"]` for a program that calls Python.
    A program and its packages share one version of it, and a Race library that Rust code uses needs it on crates.io.
    An error class is a struct (33) whose innermost `base` is `race_std::Error`, the class `Error`, built by
    `Error::new(message, source)` (11). `message` is the `impl fmt::Display` of the class, also an `abstract` one:
    `write!` for a text, `f.write_str` of a method of the struct for any other override, the parent's `Display` when the
    parent overrides it, and `f.write_str(self.message_or("PetError"))` when no class does: without a message, an error
    prints the name of its class. A message that reaches a `virtual` member is a method `stock_error_message` of the
    trait. `e.message` is `e.to_string()`, `{e}` in a text, and `base.message` is `self.base`.
    `race_std::error_class!(BadNumber);` writes the rest, with the traits and the interfaces of the class when it has
    some: `error_class!(OutOfStock: dyn StockErrorClass);`, and
    `error_class!(impl [T: fmt::Debug + Send + Sync + 'static] Bad<T>);` for a generic one. An error prints as its
    message inside a list too. It crosses tasks, so every part of it is `Send + Sync`: a `PyObject` or an `Iterator` in
    one is an error (P2).
42. The type of an error. `T ! E` is `Result<T, race_std::Failure>` for every `E`: one box, two words wide, for an error
    of any class. Written as a type, every error class, `Error` included, is `Failure` for an error that is owned and
    `&dyn ErrorClass` for one that is lent. An error that was just built is its struct: it is lent as `&bad`, owned as
    `Failure::from(bad)`, and a `Failure` is lent as `&*e`. Nothing converts a child into its parent. Race knows `E`,
    and Rust does not: a Rust user of a Race library reads the `# Errors` of its documentation and tests
    `failure.is::<OutOfStock>()`, or, on a `Box<dyn std::error::Error>`,
    `error.downcast_ref::<Failure>().is_some_and(|failure| failure.is::<OutOfStock>())`; the documentation of `Failure`
    says so. A result of `std` or of Python that is neither passed on by `try` nor replaced by `else` is followed by
    `.map_err(Failure::from)`.
43. `fail`, `try` and the trace. A place is a constant text, the function and the line where `try` or `fail` is written:
    `"take (shop.race:14)"`, `"Order.apply (orders/order.race:31)"`. The file is its path from the source folder of its
    package. The function is `Order.apply` for a method, a property or a static function, `Dog.init` for a constructor,
    `text.word_count` for an extension, without type arguments; in a lambda, it is the function around it. `.at(place)`
    adds it to the trace of the error; on a success it does nothing. `fail X(...)` is
    `return Err(Failure::from(X::new(...)).at(place))`, `fail "message"` builds an `Error`, and `fail e` on an error
    that was caught is `return Err(e.at(place))`. `try` is `.at(place)?`. `e.trace` is `e.trace()`, a `&[&'static str]`;
    `e.source` is `e.caused_by()`, an `Option<&dyn ErrorClass>`; both on an error just built too.
44. `public static fn from(error: ParseError): ConfigError` is `fn from_parse_error(error: &dyn ErrorClass) -> Failure`,
    in the `impl` of `ConfigError`, named after the type of its parameter, with its module when two types share a name:
    `from_json_parse_error`. `try` on a result whose error is a `ParseError`, in a function declared `! ConfigError`, is
    `.convert(ConfigError::from_parse_error).at(place)?`, and `e as ConfigError` is `e.convert(...)`: the new error
    starts its own trace and keeps the first one as its `source`, unless `from` gave it another. Code gives a cause by
    hand as an `Option<Failure>`: `ConfigError("bad file", source: e)` is
    `ConfigError { base: Error::new("bad file".to_string(), Some(e)) }`. A `from` that stores the error that it converts
    is an error (P2): "`source` is set for you: leave it out.". `x else fail X(...)` drops the error that it replaces.
45. Patterns of results. `ok` is `Ok(_)`, `err e` is `Err(e)`, and `err e: BadNumber` is
    `Err(e) if e.is::<BadNumber>()`, at any level and in any package: each error answers for its class and its parents.
    The last arm of a complete `match` is `Err(e)`, also when it is `err e: E` with the declared error. `e` stays what
    it was, so it can be read, lent or failed again. A field is `e.get::<BadNumber>().key`, changed with `get_mut`, and
    an inherited one names the class that declares it: `e.get::<StockError>().sku`. A `virtual` member is
    `e.view::<dyn StockErrorClass>().code()`, or `view_mut` for one that changes the error. An interface is tested with
    `e.is::<dyn Retry>()`, and an error kept as one is `e.into_view::<dyn Retry>()`. An arm that moves something out of
    `e` opens it there: `pets.push(e.by)` is `pets.push(e.open::<Bitten>().by)`, with a `let e = e.open::<Bitten>();`
    before it when more is read after; from then on, `e` has only the fields that `Bitten` declares or inherits
    (`e.base.sku`), and using it as a whole is `use-after-move`. `error is c: ConfigError` on a lent error is the same
    `is`, and `c` is `error`. `IoError` and `PyError` are classes of `race-std` (`PyError` with its feature `python`)
    that hold the `std::io::Error` and the `PyErr`. `report` prints the Python traceback after the trace of a `PyError`.
46. Doctests. `@fails OutOfStock` names an error class, and its line in `# Errors` links to it. `fails(OutOfStock)`
    gives a hidden closure `(|| -> Result<(), race_std::Failure> { ... })()` and
    `assert!(result.is_err_and(|error| error.is::<OutOfStock>()));`. A `try` in an example is `?` alone, and the last
    hidden line stays `Ok::<(), Box<dyn std::error::Error>>(())`.
47. Texts count in characters. `s.length` is `s.chars().count()` and `s.byte_length` is `s.len()`. A text has no index
    (7.11). `s.char_at(i)` is `s.chars().nth(i as usize)`, `None` for a negative `i` too; with a negative literal it
    walks from the end: `s.char_at(-2)` is `s.chars().nth_back(1)`. `s[a:b]` is `race_std::slice(&s, a..b)`, with `a..`
    or `..b` where a bound is left out: it lends a `&str`, without a copy. Its bounds count from the start, and one out
    of range stops the program, a negative one included: `index -3 is out of range: the length is 5`. A slice with a
    bound written as a negative literal (12) is `race_std::slice_end`, whose bounds are `race_std::Place::Start(a)` or
    `Place::End(k)` for `-k`: the compiler says which, so no sign is tested, and such a bound walks back from the end,
    only as far as it counts. `s[1:-1]` is `race_std::slice_end(&s, Place::Start(1)..Place::End(1))`, and `s[-2:]` is
    `race_std::slice_end(&s, Place::End(2)..)`.
    - Once. Where a loop reads `s.length`, a local is set before it: `let __length0 = s.chars().count() as i64;`. This
      is for a text `s` that is a local variable or a parameter, declared before the loop, and that the loop neither
      changes, nor assigns, nor moves, nor lends to be changed; never for a field, a property, a static or a `shared`
      value.
    - No loop becomes quadratic in silence. Everything else keeps its plain form, and P2 reports each walk as a cost.
      For a walk that a loop repeats: "`content.char_at(j)` walks `content` at each turn of this loop: write
      `letters is content as char[]` before the loop, and read `letters[j]`.". Where the loop changes the text:
      "`content.char_at(j)` walks `content` at each turn of this loop, which changes it: work on a `char[]` instead.".

A case of each of rules 2 to 4, 7, 8, 10 to 12, 15 to 19, 22, 25, 29 and 32 to 47 was compiled and run, not every
combination of them. Not proven at all: the errors marked P2, and a package of several files (P2); the proofs of rule 12
and the detection of the loops of rule 47, on more than the golden examples (P3); a generated name that takes `_`, the
place of an extension, and two `from` whose types share a name (P3); a Python object as the type argument of a class
with children (P5); an error of a Rust crate other than `std` (P8); `race-std` on crates.io, its name and its versions
(P11).

Rules 41 to 45 at work, on the errors of example 07:

```race
private abstract class ConfigError extends Error
    pass

private sealed class MissingKey extends ConfigError
    public readonly key: text
    public override message: text is "missing key: {key}"

private sealed class BadNumber extends ConfigError
    public readonly key: text
    public readonly value: text
    public override message: text is "{key} is not a number: {value}"

private sealed class BadLine extends ConfigError
    public readonly number: int
    public readonly line: text
    public override message: text is "line {number} has no value: {line}"

private fn int_setting(pairs: Map<text, text>, key: text): int ! ConfigError
    if key not in pairs
        fail MissingKey(key)
    return int.parse(pairs[key]) else fail BadNumber(key, pairs[key])

private fn load(content: text): int ! ConfigError
    pairs is try parse_pairs(content)
    return try int_setting(pairs, "workers")

private fn main() ! Error
    match load("workers = many")
        ok workers => print("{workers} workers")
        err e: BadNumber => print("Invalid number for {e.key}: \"{e.value}\"")
        err e => print("Other error: {e.message}")
    print(try load("port = 9000"))
```

```rust
struct ConfigError {
    base: Error,
}

impl fmt::Display for ConfigError {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        f.write_str(self.message_or("ConfigError"))
    }
}

race_std::error_class!(ConfigError);

struct BadNumber {
    base: ConfigError,
    key: String,
    value: String,
}

impl fmt::Display for BadNumber {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        write!(f, "{} is not a number: {}", self.key, self.value)
    }
}

race_std::error_class!(BadNumber);

fn int_setting(pairs: &HashMap<String, String>, key: &str) -> Result<i64, Failure> {
    if !pairs.contains_key(key) {
        return Err(Failure::from(MissingKey {
            base: ConfigError {
                base: Error::new(String::new(), None),
            },
            key: key.to_string(),
        })
        .at("int_setting (main.race:20)"));
    }
    pairs[key].parse::<i64>().map_err(|_| {
        Failure::from(BadNumber {
            base: ConfigError {
                base: Error::new(String::new(), None),
            },
            key: key.to_string(),
            value: pairs[key].clone(),
        })
        .at("int_setting (main.race:21)")
    })
}

fn load(content: &str) -> Result<i64, Failure> {
    let pairs = parse_pairs(content).at("load (main.race:24)")?;
    int_setting(&pairs, "workers").at("load (main.race:25)")
}

fn main() {
    if let Err(err) = __race_main() {
        race_std::report(&err);
        std::process::exit(1);
    }
}

fn __race_main() -> Result<(), Failure> {
    match load("workers = many") {
        Ok(workers) => println!("{workers} workers"),
        Err(e) if e.is::<BadNumber>() => println!(
            "Invalid number for {}: \"{}\"",
            e.get::<BadNumber>().key,
            e.get::<BadNumber>().value
        ),
        Err(e) => println!("Other error: {e}"),
    }
    println!("{}", load("port = 9000").at("main (main.race:32)")?);
    Ok(())
}
```

`MissingKey` and `BadLine` have the shape of `BadNumber`. The program prints:

```text
Invalid number for workers: "many"
error: missing key: workers
  at int_setting (main.race:20)
  at load (main.race:25)
  at main (main.race:32)
```

## 18. Out of scope for v0

Planned in a later phase, with its spec written then:

- `cartable test`, which runs `cargo test` and so the doc examples, and a test syntax (P4); typed NumPy arrays and
  catching Python exceptions (P5).
- `use rust` (P8); async, `spawn`, channels, `use proto` (P9); layer 3: explicit lifetimes, `unsafe`, SIMD types,
  attributes `@inline` (P10); packages and `cartable doc` (P11).

Other ideas wait in [IDEAS.md](../../IDEAS.md), each with the phase where it would fit.

## 19. Golden examples

Each example lives in `examples/NN-name/`:

| File | Content |
|------|---------|
| `main.race` | the Race program, in canonical form (3.5) |
| `expected/Cargo.toml`, `expected/src/main.rs` (and `src/lib.rs` for a library, rule 3 of section 17) | the crate the emitter must produce |
| `expected/stdout.txt` | what that crate's program prints, run beside the other files of the example |
| other files | input data, read from the example folder at run time |

`examples/Cargo.toml` groups the expected crates and `race-std` (17, rule 41) in one cargo workspace. The test project
`tests/Cartable.Examples.Tests` checks that every `main.race` parses without errors, gives back its exact text and is in
canonical form, that its doc comments read, that the places of its traces are those of its `try`, `fail` and
`use python`, that every expected crate passes `cargo check` without warnings and its doctests with
`cargo test --doc`, and that each expected program, built and run, prints its `expected/stdout.txt`; the programs that
call Python run only with `CARTABLE_PYTHON_EXAMPLES=1`, which CI sets on Linux
([tests/README.md](../../tests/README.md)). CI also runs `cargo fmt --check` on the crates. P3 adds the comparison of
the emitted crate with `expected/`.
