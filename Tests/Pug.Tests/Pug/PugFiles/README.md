# Pug compilation fixtures

The fixtures in this directory are adapted from the
[official Pug test cases](https://github.com/pugjs/pug/tree/c323ed3e630b931bc04790efb509d34ac5927040/packages/pug/test/cases).

Each runnable case has a `.pug` input and a matching output snapshot. A `.html`
snapshot expects compact output, while a `.pretty` snapshot contains the expected
indented output and enables `RenderingOptions.PrettyPrint`. Cases that need model data also
have a sibling `.json` file, which is deserialized into the public, strongly typed
`PugTestData` contract. JSON property matching is case-insensitive. Cases without
JSON continue to use the model-free compiler API.
The test fixture discovers HTML snapshots recursively, except beneath the complete
`Auxiliary` subtree. Supporting mixins, includes, layouts, and other non-runnable
templates live there and share the entry case's compiled model contract.

The fixtures preserve the upstream behavior while translating JavaScript
expressions and data into the C# expressions and JSON models used by this project.

PugJS `yield`, rest arguments, interpolated mixin names, and implicit mixin
`attributes`/`&attributes` forwarding are not adapted because this implementation
does not support those semantics.

Only line endings and the output snapshot's final newline are ignored during
comparison.
