# Ideas parking lot

Ideas that wait for later, each with the phase of the earlier plan or the step of the [roadmap](docs/roadmap.md) where
it would fit.

| Idea | Phase |
|------|-------|
| Raw strings for Windows paths (moved from P1: paths work with `/` or `\\`) | P8 |
| `cartable fmt` parses the text it writes again, to check that it reads as its source: about half the time of formatting a file that changes. Make the check cheaper if that time matters | any time |
| Lexing and parsing are bound by their allocations (the lexer copies the text of each number, for one): allocate less if they must be faster | any time |
| A glob of `.editorconfig` that is more than a name or an end of name becomes a regular expression at run time, which brings the regex engines of .NET into `cartable`: about 0.6 MB of its 5.7 MB. A matcher of globs of its own would not | any time |
| A glob of `.editorconfig` matches the path as typed, in its case, as in the C core of EditorConfig: on Windows and macOS, `cartable fmt --check SRC` reads the folder `src` but not a section `[src/a.race]` for its files. Match folders in the case of the system | any time |
| The search of `cartable fmt` skips in silence a folder that the user may not open (`IgnoreInaccessible`), where naming a file inside it gives an error: say which folders it could not read | any time |
| A link named `.editorconfig` that points to itself gives `file-access`, where a link that leads nowhere is no file: decide whether it is none too | any time |
| On Unix, a FIFO named `.editorconfig` or `*.race` makes `cartable fmt` wait for ever on its read: read only regular files | any time |
| The test of names of `.editorconfig` in another case assumes that every macOS volume ignores case, as APFS does by default: ask the volume | any time |
| Two odd cases of lists side by side: example 11 at a width of 80 breaks the pattern where `Cancelled(` would read better, and at 50, `x is [first, second, third] + [fourth, fifth, sixth] + [seventh, eighth, ninth]` breaks the middle list | any time |
| The values of a diagnostic are texts, so its words cannot agree with a number: a limit of 1 reads "au-delà des 1 que permet `cartable_max_nesting`" in French, and a width of 1000 shows no separator of thousands. Give a message its numbers as numbers | any time |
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
| Two rules weigh on a first hour in Race and no message can soften them: `text` is a keyword, so the parameter `text` that every other language allows is refused, and every lambda takes the word `lambda`, so `x => x * 2` is refused. The owner rules on them | spec 2.3, 7.9 |
| Rare mistakes of syntax v1 that still give two or three errors where one would do: the rows of the section below | any time |

## Small defects left by syntax v1

What the reviews of syntax v1 found and left: in one table, so that it outlives the ledger of the work. Rows that say
"any time" can be done at once.

| What | Where | Phase |
|------|-------|-------|
| A `\|\|>` inside a `lock` block may hang, with no warning | spec 13.3, 13.4 | P2 |
| An `atomic` integer wraps on overflow, where the spec says that overflow stops the program | spec 7.2 (overflow), 13.5, 17 rule 28 | P3 |
| Spec 7.9 lets a lambda change the variables around it, while 5.2 makes a function parameter an `impl Fn` (`impl FnMut` works) | spec 5.2 (`fn(A, B): R`), 7.9 | P2 |
| No test runs `PyError`, the `python` feature of `race-std`: CI runs the programs that call Python on Linux, and none raises a Python exception | `packages/race-std`, `.github/workflows` | any time |
| Lines that P2 refuses and may accept: `insert(db, db.next_id())`, `accounts[to].balance += accounts[from].withdraw(n)`, a property that lends a text while an argument changes the object | spec 6.3, 17 rule 36 | P2 |
| No rule yet for `show(name if ready else title, roll())`, `log += name` in a class with children, a function parameter inside a function that a `static init` calls, a stored argument that a later one changes, a static value that takes a lock; `xs[xs.length - 1] = 3` needs a block | spec 17 | P3 |
| Spec 17: rule 38 should say "is or holds a call"; rule 19 emits `unwrap_or_default` where the frozen Rust of 03, 24, 29 and 34 has `unwrap_or(0)`; `break` and `continue` after `else` in a generator | spec 17, `examples/` | P3 |
| A habit line (`let x = <broken>`) drops the errors inside it: a second real mistake could stay hidden | `ParseVariable` | any time |
| Habits of a first hour that still get a generic error: the conditional `a ? b : c`, a postfix `?`, `i++`, a list comprehension, `switch`, `&x` and `&self`, `/* */`, the macros `println!` and `vec!`, `Vec::new()`, `parse::<T>()` and `if let`. And `docs/spec/racedoc.md` still names the diagnostics of RaceDoc in their old form | `Parser.Expressions.cs`, `Parser.Statements.cs`, `Lexer.Punctuation.cs`, `racedoc.md` | any time |
| Lambda mistakes with two errors or a vague message: a forgotten comma after a one-line lambda in a tuple, `lambda x:` with a block, `return x,` unindented; `lambda a, b: a + b` is told that `=>` is missing before `+`; the recovery of the parameters stops at a nested `=>` | `Layout`, `ParseLambdaParameters` | any time |
| Class mistakes with two errors or a vague message: `class Dog implements Pet extends Animal {`, `public init:` with a block, `static init ! E`, a nested `!` in the result of an `init`, `public get: int` with a block, `fn f(x: sealed Foo)`, `public extend` alone, `public partial is 3`, `x is base.y` | `Parser.Declarations.cs` | any time |
| Habits of other languages with two errors: `raise X from build(lambda y =>` with a block, `except(e) as text` and `except * 2` after `try {...}`, `Circle c` with a block under it; `if (x == null) throw new E(x)` on one line does not mention `fail` | `Parser.Statements.cs`, `Parser.Patterns.cs` | any time |
| Habits read by the final review: `case [a, b]:` and `case {"x": y}:` give two errors each; `case (a, b):` is told to remove the `:`; `Paid amount =>`, where `Paid` is a variant, is told to write `amount: Paid =>`; `public Dog(x: int)` with a block in an `extend` is told to remove the indentation | `Parser.Statements.cs`, `Parser.Declarations.cs` | any time |
| The test of places fails on a text with `?` after a word; a comment in the middle of a chain is still quoted | `tests/`, trace of `race-std` | any time |
| Tests that do not exist yet: a parser test for `else return` in a lambda body, for a `=>` member as a whole `FieldDeclaration`, and for patterns outside a match arm | `tests/` | any time |
| Tidy: `isStatic` is computed three times in `Parser.Declarations.cs`; the grammar has long lines; spec 10.4 and 7.10 could say more plainly how an `init` is called | `Parser.Declarations.cs`, `grammar.ebnf`, spec | any time |
| Fallback messages that the `// expect:` lines of `tests/errors` freeze: `public init` without parentheses is told that a constructor is an `init` (49), and `(h,) =>` gets the generic "expected a pattern" (50) | `Parser.*.cs`, `tests/errors` | any time |
