# Ideas parking lot

Ideas that wait for later, each with the phase of the earlier plan or the step of the [roadmap](docs/roadmap.md) where
it would fit.

| Idea | Phase |
|------|-------|
| A maximum line width enforced by `cartable fmt`, with rules for wrapping long conditions and calls (moved from P1: `cartable fmt` keeps the author's line breaks) | after step 4 |
| Raw strings for Windows paths (moved from P1: paths work with `/` or `\\`) | P8 |
| `cartable fmt` parses the text it writes again, to check that it reads as its source: about half the time of formatting a file that changes. Make the check cheaper if that time matters | any time |
| Lexing and parsing are bound by their allocations (the lexer copies the text of each number, for one): allocate less if they must be faster | any time |
| Brackets left open give one `unclosed-bracket` each, where one would do | any time |
| A run of characters that cannot start a token gives one `unexpected-character` for each, where one would do | any time |
| `cartable` prints a path as it is, control characters such as ESC included: show them as a diagnostic shows its source line | any time |
| The excerpt of a long line in a diagnostic is measured in UTF-16 code units, not in columns on screen, and may start or end inside a grapheme (a letter and its accent, an emoji sequence) | any time |
| `nesting-too-deep` names the depth limit even when a small stack ended the nesting sooner, as on a thread smaller than the main one | any time |
| `cartable fmt --check=maybe` reads `maybe` as a path that does not exist: say that `--check` takes no value | P4 |
| Test syntax for `cartable test`, beside RaceDoc examples | P4 |
| A warning for `x is not y` at the start of a statement, which declares `x` as `not y` but reads like a test | P2 |
| Catching specific Python exceptions (`err e: KeyError =>`) | P5 |
| Insertion-ordered `Map` (indexmap) as an option | P8 |
| JSON, regex, random numbers and HTTP: standard library or recommended crates | P8 |
| Channels (`Channel<T>`, `std.sync`) and long-lived tasks with `spawn` | P9 |
| Operator overloading for vector math (`a + b` on `Vec3`) | P10 |
| SIMD pipeline stages (`xs \|> simd_map(f)`) on top of P10's SIMD types | P10 |
| Breakpoints and variables in `.race` files: a debug adapter that maps them onto the generated Rust through the source maps | P6 |
| A default language for the output read by AI tools (MCP server, JSON diagnostics), separate from the user's | P7 |
| `@alias` tag for search aliases in the docs (rustdoc `#[doc(alias)]`) | P11 |
| Calling code in C, C++ and assembly from a project, as `use python` and `use rust` do: `use c`, `use cpp`, `use asm`, built by the `cc` crate, typed from headers with bindgen or cxx, unsafe in Rust ([design/interop.md](docs/design/interop.md#c-c-and-assembly-idea)) | after P10 (layer 3) |
| Pipelines distributed over several machines, as NeuraLang planned | after step 4 |
| List comprehensions `[x * 2 for x in xs if x > 0]`, if the outside users of step 4 ask for them | after step 4 |
| More languages for the messages, from what users ask; a right-to-left one would check the right alignment for real | after step 4 |
| Rare mistakes of syntax v1 that still give two or three errors where one would do: the rows of the section below | any time |

## Small defects left by syntax v1

What the reviews of syntax v1 found and left: in one table, so that it outlives the ledger of the work. Rows that say
"any time" can be done at once.

| What | Where | Phase |
|------|-------|-------|
| A comment at the end of a block moves out of it under `cartable fmt` | `Formatter`, `Layout` | any time |
| `value // why` in a multi-line `set` list puts the comma alone on the next line | `Formatter`, `set` | any time |
| A `\|\|>` inside a `lock` block may hang, with no warning | spec 13.3, 13.4 | P2 |
| An `atomic` integer wraps on overflow, where the spec says that overflow stops the program | spec 7.2 (overflow), 13.5, 17 rule 28 | P3 |
| Spec 7.9 lets a lambda change the variables around it, while 5.2 makes a function parameter an `impl Fn` (`impl FnMut` works) | spec 5.2 (`fn(A, B): R`), 7.9 | P2 |
| No test runs `PyError`, the `python` feature of `race-std`: CI runs the programs that call Python on Linux, and none raises a Python exception | `packages/race-std`, `.github/workflows` | any time |
| Lines that P2 refuses and may accept: `insert(db, db.next_id())`, `accounts[to].balance += accounts[from].withdraw(n)`, a property that lends a text while an argument changes the object | spec 6.3, 17 rule 36 | P2 |
| No rule yet for `show(name if ready else title, roll())`, `log += name` in a class with children, a function parameter inside a function that a `static init` calls, a stored argument that a later one changes, a static value that takes a lock; `xs[xs.length - 1] = 3` needs a block | spec 17 | P3 |
| Spec 17: rule 38 should say "is or holds a call"; rule 19 emits `unwrap_or_default` where the frozen Rust of 03, 24, 29 and 34 has `unwrap_or(0)`; `break` and `continue` after `else` in a generator | spec 17, `examples/` | P3 |
| A habit line (`let x = <broken>`) drops the errors inside it: a second real mistake could stay hidden | `ParseVariable` | any time |
| Lambda mistakes with two to four errors: a `\|>`, `+` or `else` line at the bracket's own indentation after a block, a forgotten comma after a lambda in a tuple or in the canonical one-line form, `lambda x:` with a block, a half-written `f(lambda x =>`, `return x,` unindented, a `lambda` inside the brackets of a pattern, `lambda a, b: a + b`, `lambda x: items \|> map(...)` at depth 0; the recovery of the parameters stops at a nested `=>` | `Layout`, `ParseLambdaParameters` | any time |
| Class mistakes with two errors or a vague message: `class Dog implements Pet extends Animal {`, `class Dog(name: text) : Animal(name)`, `public init:` with a block, `static init ! E`, a nested `!` in the result of an `init`, `public get: int` with a block, `fn f(x: sealed Foo)`, `public extend` alone, `public partial is 3`, `x is base.y` | `Parser.Declarations.cs` | any time |
| Messages that suggest the wrong thing: `set` without `get` suggests `private set` under an interface property; the suggested parent loses its type arguments (`Animal<T>`) and `class A(base)` suggests `Shape`; `extends` first uses fixed names; an "`err` arm" outside an arm | `Messages.resx` | any time |
| Habits of other languages with two errors: `throw new Foo { Code = 3 }`, `throw new Foo<int>(x)`, `raise X, "text"`, `raise X from build(lambda y =>` with a block, `except(e) as text` and `except * 2` after `try {...}`, `Circle c` with a block under it, `cloneof await y`; `if (x == null) throw new E(x)` on one line does not mention `fail` | `Parser.Statements.cs`, `Parser.Patterns.cs` | any time |
| Habits read by the final review: `case [a, b]:` and `case {"x": y}:` give four errors each; `case (a, b):` is told to remove the `:`; `Paid amount =>`, where `Paid` is a variant, is told to write `amount: Paid =>`; `public Dog(x: int)` with a block in an `extend` is told to remove the indentation | `Parser.Statements.cs`, `Parser.Declarations.cs` | any time |
| The test of places fails on a text with `?` after a word; a comment in the middle of a chain is still quoted | `tests/`, trace of `race-std` | any time |
| Tests that do not exist yet: a format case for typed or several lambda parameters, for a correct chain and `a not in xs`, and for a doc comment on an `init`; a parser test for `else return` in a lambda body, for a `=>` member as a whole `FieldDeclaration`, and for patterns outside a match arm | `tests/` | any time |
| Tidy: `isStatic` is computed three times in `Parser.Declarations.cs`; the grammar has long lines; spec 10.4 and 7.10 could say more plainly how an `init` is called | `Parser.Declarations.cs`, `grammar.ebnf`, spec | any time |
| Fallback messages that the `// expect:` lines of `tests/errors` freeze: `lambda (a, b) => a + b` gets "Expected a name, found `(`" (34); no error of 35 says that a lambda parameter has no default and no trailing comma; `get -> int` gets "Unexpected `->`", where a function is told to write `:` (46); in a class, `public override speak()` and `public var size` are told what a file holds, and `public init` without parentheses that a constructor is an `init` (49); `err Failure e =>` gets the generic "Expected `=>`" and `(h,) =>` the generic "Expected a pattern" (50) | `Parser.*.cs`, `tests/errors` | any time |
| `lambda` where a name goes gets "Expected a name, found `lambda`", often with more errors, not the `reserved-word` of spec 2.3: `fn f(lambda: int)`, `x.lambda(1)`, `lambda is 3`, `use std.lambda`, `public lambda: int`. `AtKeywordName` leaves `lambda` out, and no test checks that | `Parser.cs` | any time |
