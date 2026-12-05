# Diagnostics

An error is told in Race terms, on a `.race` line, whatever found it: Cartable itself today, rustc and Python later. One
model (a slug, a message, a place and maybe a second one) and one renderer serve every source, since output passed on
unchanged would show Rust jargon in the wrong file.

A diagnostic says what is wrong on its first line. Under its marked source, `help` says what to write, with the user's
own code when Cartable can compute it, and `note` says why, each only when it adds to the first line; a second place,
such as where a bracket left open had to close, carries a short label. A message that comes back in a file with the
same values is shown once, with a note that lists its other lines: the model keeps every place, for an editor, and only
the renderer folds them. A line gives at most one error, its first: what a later column or a later phase finds on it
nearly always follows from that one, and a second mistake shows once the first is fixed.

Every diagnostic of the compiler and of the command line is an entry of one catalog, `DiagnosticCatalog`. An entry is a
rule of Race that one paragraph explains; a habit of another language is a message of the rule it breaks, never an
entry of its own, so that `def` and `function` lead to the same explanation. Its slug names what is wrong in Race's
terms, never the fix nor another language: `invalid-<construct>` for a construct written in a form Race refuses, such as
`invalid-declaration`, and the problem itself otherwise, such as `unclosed-bracket`. Its code, such as `3014`, is the
digit of its category, its family, then a number given in order within it. The output shows
`error[invalid-declaration]`, and `cartable explain` and the [reference](../diagnostics.md) take either. A slug is never
translated. From the first release on, a slug and a code are never renamed nor given to another diagnostic, even
once Cartable stops reporting it: the entry then stays in the catalog, marked as retired. Until that release, an entry
no longer reported leaves the catalog.

The severity, error or warning, belongs to the entry and shows in its label, never in its code. An error makes a command
fail; the warnings of the style family, what the formatter finds and cannot fix, fail only `cartable fmt --check`
([cli.md](../cli.md#exit-codes)).

**Rejected.** A label under every mark, as rustc writes: it repeated the first line and doubled the texts to
translate. Dropping repeated messages in the parser: an editor needs every place. A number in the brackets,
`error[RACE0605001]`: a number says nothing to a reader, a name does. The slug alone: close slugs are hard to tell
apart and to sort. An entry per habit, such as `python-def`: it cannot hold the same habit in another language, and
twenty entries repeated one idea. Slugs that state the fix, such as `declare-with-is`: they read well for habits only.
A subcategory in the code: the code changed whenever the filing did. Entries listed before anything reports them: the
specification names them until they are built. A catalog in XML: a C# catalog is checked by the compiler.

Replaces: 0032, 0042.
