# Includes

`include` inserts another Pug template or a file's raw text into the current
template during compilation:

```pug
main
  include Partials/Article
```

Relative paths resolve against the physical path of the source containing the
include. Both `/` and `\` work as directory separators on all platforms.
If the file name has no extension, Pug.NET appends `.pug`, so
`include Partials/Article` opens `Partials/Article.pug`. Explicit extensions are
preserved. These rules also apply to `extends` and filtered includes, in both
runtime compilation and source generation.

An entry passed through `Compile` or `CompileText` needs a `SourceDocument` with a
physical path before it can use relative includes.

All sources are resolved through `CompilationOptions.SourceFactory`. With
source generation, they must also be declared as additional compiler inputs.
See [runtime compilation](compilation.md#template-source-loading) and
[source-generated templates](source-generation.md#declare-template-inputs).

Includes may be nested. Pug.NET detects circular file references and reports the
reference chain as a source diagnostic.

Included Pug templates must not declare a doctype, including through an inherited
layout. Put the declaration in the entry template or its root layout instead.
Pug.NET reports the error at the included declaration. See [doctypes](doctype.md).

## Raw includes

An ordinary include with an extension other than `.pug` inserts the file's text
directly into the output:

```pug
head
  style
    include styles.css
body
  include fragment.html
  script
    include script.js
```

Raw content is not HTML-escaped or interpreted as Pug. Whitespace and line endings
are preserved. 
Included files still use the source factory and must be declared as additional compiler
inputs when using source generation.

The `.pug` extension check is case-sensitive: `include Partial.PUG` includes raw
text. 

Entry templates and `extends` targets are parsed as Pug regardless of their extension.

## Filtered includes

Apply a registered filter to an external file with `include:filter`:

```pug
article
  include:markdown(breaks=true) article.md
```

The external file is supplied to the filter as literal, unescaped text; its own
Pug interpolation is not evaluated. See [filters](filters.md#filtered-includes).
Omitting the extension still selects a `.pug` file, but its content remains
literal when passed to the filter.
