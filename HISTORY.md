# History

## 1.0.0-preview.2 (unreleased)

- ([#136](https://github.com/Sholtee/pug/issues/136)) Fixed `each` loops over `KeyValuePair<TKey, TValue>` sequences.
- ([#137](https://github.com/Sholtee/pug/issues/137)) Reject caller blocks outside mixin declarations during parsing.
- ([#138](https://github.com/Sholtee/pug/issues/138)) Ignore leading silent comments when inferring HTML mode from a static `html` root.
- ([#139](https://github.com/Sholtee/pug/issues/139)) Report errors in later `case` sections after a malformed inline `when` body.
- ([#140](https://github.com/Sholtee/pug/issues/140)) Preserve diagnostics in outer branches after a malformed inline `if`, `each`, or `case`.
- ([#141](https://github.com/Sholtee/pug/issues/141)) Avoid extra errors on `when` and `default` after silent comments in an unindented `case` body.
- ([#142](https://github.com/Sholtee/pug/issues/142)) Report `each` binding errors at the original declaration and avoid duplicate type diagnostics.
- ([#143](https://github.com/Sholtee/pug/issues/143)) Report invalid static attribute names during parsing.
- ([#144](https://github.com/Sholtee/pug/issues/144)) Preserve conditional and loop branches across silent comments.
- ([#145](https://github.com/Sholtee/pug/issues/145)) Keep trailing C# comments and continuation markers out of markup in multiline expressions.
- ([#146](https://github.com/Sholtee/pug/issues/146)) Report invalid static tag names during lexing.
- ([#147](https://github.com/Sholtee/pug/issues/147)) Ignore whitespace-only first lines in the template preamble.
- ([#148](https://github.com/Sholtee/pug/issues/148)) Allow `else` and `default` as tag prefixes and tabs as inline separators.
- ([#149](https://github.com/Sholtee/pug/issues/149)) Report missing bodies at the correct column.
- ([#150](https://github.com/Sholtee/pug/issues/150)) Report unresolved namespace imports at their original `using` directives.
- ([#154](https://github.com/Sholtee/pug/issues/154)) Reject indented bodies on `include` directives.
- ([#157](https://github.com/Sholtee/pug/issues/157)) Treat both `/` and `\` as directory separators in `include` and `extends` paths on all supported platforms.
- ([#192](https://github.com/Sholtee/pug/issues/192)) Optimize index scans and token copying in template composition.
- ([#196](https://github.com/Sholtee/pug/issues/196)) Infer the pugc output extension from the doctype and root element. Report all duplicate output paths and reject outputs that share a path with an input template.
- ([#198](https://github.com/Sholtee/pug/issues/198)) Add Windows file descriptions and copyright to Pug.NET binaries.
- ([#202](https://github.com/Sholtee/pug/issues/202)) Report all conflicting output paths in a single `pugc` run before writing any files.
- ([#204](https://github.com/Sholtee/pug/issues/204)) Allow the IPC host to reclaim generated assemblies when clients release compilations or disconnect.
- ([#206](https://github.com/Sholtee/pug/issues/206)) **Breaking change.** Replace `{...attrs}` with `@attributes=attrs` and `!{...trusted}` with `@attributes!=trusted`.
- ([#210](https://github.com/Sholtee/pug/issues/210)) Replace multiple `out` parameters in lexer helpers with named result types.

## 1.0.0-preview.1

- Initial release.
