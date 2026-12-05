# Blocks and comments

Indentation makes the blocks, as in Python. A header does not end with `:`, a statement ends with its line, and there is
no `;` and no `\` to continue a line. Inside brackets, lines join freely, except in the block of a lambda ([functions
and lambdas](functions-and-lambdas.md)). Indentation is spaces only: `cartable fmt` writes 4 per level, unless the
project sets another number.

A project sets, in its `.editorconfig`, the file that editors already read, two things of the layout, the spaces of a
level and the widest line, 128 columns unless it says otherwise, and two limits of its functions, their parameters and
their levels of indentation: the editor and the formatter then agree. What a Race file is, spaces, LF, UTF-8, one
final line break, no setting changes: an `.editorconfig` that says otherwise is an error, never ignored, or the two
would undo each other's work. Every other rule of the layout is the same for every project, as `cartable fmt` is the
formatter and the checker of Race, with no other to choose.

A comment starts with `//`. `///` documents what follows it and `//!` the module, one to one with Rust's doc comments.
There are no block comments.

Python developers come first, and they read blocks without braces; developers of Rust, C# and TypeScript write `//`.

**Rejected.** Braces: not Python-like. A `:` after a header: the indentation of the next line already says it. Tabs, and
block comments: a second way to do the same thing. `#` comments: they read well, but `##` doc comments have no form for
a module. Settings of `cartable fmt` on its command line or in a file of its own: a second place for what the editor
reads. A setting for each rule of the layout, as Prettier and rustfmt offer: as many layouts as projects.

Replaces: 0002, 0004, 0017.
