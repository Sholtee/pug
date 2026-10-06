# Includes

`include` inserts another PUG template into the current template during
compilation:

```pug
main
  include Partials/Article.pug
```

Relative paths resolve against the physical path of the source containing the
include. Paths are used as authored; PUG does not append a `.pug` extension.
An entry passed through `Compile` or `CompileText` therefore needs a
`SourceDocument` with a physical path before it can use relative includes.

All sources are resolved through `CompilationOptions.SourceFactory`. With
source generation, they must also be declared as additional compiler inputs.
See [runtime compilation](compilation.md#template-source-loading) and
[source-generated templates](source-generation.md#declare-template-inputs).

Includes may be nested. PUG detects circular file references and reports the
reference chain as a source diagnostic.

## Filtered includes

Apply a registered filter to an external file with `include:filter`:

```pug
article
  include:markdown(breaks=true) article.md
```

The external file is supplied to the filter as literal, unescaped text; its own
PUG interpolation is not evaluated. See [filters](filters.md#filtered-includes).
