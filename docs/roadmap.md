# Roadmap

No Race program runs yet. The plan goes in four steps, each with a stop criterion written before it starts. Step 1
cleans up the repository. Steps 2 to 4 answer three questions: is the speed-up real, can the compiler manage memory
alone, and do people outside the project use Race. Steps 3 and 4 end when their length runs out; no date is set.

## Step 2. The number: done

No work on the compiler.

- A `benchmarks/` folder and a `just bench` command.
- Five workloads: the pandas demo, and four from outside where objects, text and dictionaries dominate, such as
  `richards`, `raytrace`, `go` and `nbody` from pyperformance.
- For each: the original Python; the best version that stays in Python (NumPy, Polars, Numba, PyPy); idiomatic Rust
  written by hand; and the Rust that the specification asks for.
- Measured in the dev container, on a named machine: the loop, the whole program, the build time and the memory.

Done when the README holds the table, reproducible by one command, losing rows included.

**K1.** If the best version that stays in Python is within three times of hand-written Rust on four workloads of five,
Python developers who want speed have no reason to switch: change the first audience, or stop. If the Rust that the
specification asks for is over 1.5 times slower than idiomatic Rust on two workloads, fix its section 17 before
writing an emitter.

Done: the [README](../README.md#what-has-been-measured) holds the tables, and `just bench` measures them again. Both
tests compare with the same baseline, the fastest Rust by hand that was found for the same algorithm. Against it, the
best version that stays in Python is within three times on three programs of five, not four; the Rust that the
specification asks for is over 1.5 times slower on two, so section 17 is corrected before an emitter is written. With
raytrace written by hand behind `Box<dyn>`, the first count would reach four: the README gives the counts under each
baseline.

## Step 3. The slice: 4 to 8 weeks

The smallest compiler that runs a `.race` file: `cartable run file.race`. Its C# code may be thrown away.

- The subset: functions, numbers, `bool`, `text`, lists, maps, `struct`, `enum` with `match`, `if`, `for`, `while`,
  optional values, `! E` with `try` and `fail`, text with inserted values, `print`, and reading a file.
- Memory follows three local rules: a last use moves, a parameter only read is borrowed, and a parameter changed is
  borrowed mutably; anything else is copied and counted. When rustc refuses, its message shows on the `.race` line,
  and the case is written down.
- Both ways to pass a parameter are measured: inferred from the body, and written in the signature.
- Tests compare what a program prints, not the bytes of its Rust.
- Thirty outside programs, from pyperformance, the Benchmarks Game and Rosetta Code, are ported line by line.

Done when at least ten golden examples run from their `.race` file and print their `stdout.txt`; at least 21 of the
30 outside programs give the right result without a change of algorithm, each refusal written down; the median time
is within 1.5 times of hand-written Rust, and at least 20 times better than Python on programs that compute; and at
least 24 of the 30 have no copy in a hot loop.

**K2.** If, at the end of step 3, fewer than 15 of the 30 programs compile without being restructured, or the median
time is over three times that of hand-written Rust, the memory model does not hold as designed. The ways out:
reference counting by default, promising the speed of Go; mode words written in the signature; or stop.

## Step 4. Outside users: about 3 months

- `use python`: Race embeds the Python that the user already has, with an untyped Python object and explicit
  conversions; no module that Python imports is built. That is less than spec section 14: no types from stubs, no
  CPython managed by `cartable`. The accepted risk: a program loads the interpreter and its libraries; step 2 measures
  that cost.
- A page that states the bet, shows the table of step 2, and asks for slow Python programs.

Done when five outside Python developers each bring a slow program of their own; at least three finish a port in less
than a day with the documents alone; the ports run at least ten times faster end to end than before, tries with NumPy
or Numba included; two weeks later, at least two still use Race or ask for more; and one outside bug report or
contribution has been handled.

**K3.** If fewer than three finish, or if the common answer is "I would use Numba, Polars or PyO3": stop building, and
publish the measurements and what was learned.

## After step 4

The public launch comes after step 4. Everything else, from a language server to `use rust` and the deferred
features, is planned from what those five people ask for.

Other pages name the phases P0 to P13 of an earlier plan: P0 and P1 are done, and a feature placed in a later phase
waits until after step 4.
