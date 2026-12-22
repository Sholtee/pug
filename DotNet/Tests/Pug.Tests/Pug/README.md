# Pug.NET rendering tests

[`PugTests`](PugTests.cs) compiles templates, renders them asynchronously and checks the output or diagnostics. It covers both Pug.NET features and [cases adapted from PugJS](#pugjs-compatibility-tests).

Run the fixture from the repository root with the [unit test runner](../../../../README.md#tests).

```powershell
./Scripts/Run-Tests.ps1 -Platform DotNet -Framework net10.0 -Filter 'FullyQualifiedName~Pug.Tests.PugTests'
```

## File-based tests

`GetCases` discovers tests by looking for expected output files under [`PugFiles/`](PugFiles/). Pair each `.pug` entry with a file of the same base name. Use `.html` for compact output and `.pretty` for pretty printing. Supply both to check both modes, as in [`Inheritance/Whitespace.pug`](PugFiles/Inheritance/Whitespace.pug).

| Location under `PugFiles/` | Test | Model |
| --- | --- | --- |
| Outside `Dynamic/` and `Auxiliary/` | `CompileFile_ShouldRenderExpectedHtml` | A matching `.json` file supplies [`PugTestData`](PugTestData.cs). Otherwise the test uses `EmptyModel`. |
| [`Dynamic/`](PugFiles/Dynamic/) | [`CompileFile_ShouldRenderExpectedDynamicHtml`](PugTests.Dynamic.cs) | A matching `.json` file is required. The test renders a `JsonModel` under the `fr-FR` culture. |

Keep layouts, partials and other support files in [`Auxiliary/`](PugFiles/Auxiliary/). Snapshot discovery skips this directory, so an included HTML file does not create a test. Keep templates used only by the diagnostic tests in [`Auxiliary/Invalid/`](PugFiles/Auxiliary/Invalid/). [Source generator compilation tests](../SourceGeneration/PugSourceGeneratorTests.Compilation.cs) skip that directory when loading dependencies.

Both rendering tests register the [fixture filters](PugTests.Filters.cs) with case-insensitive names. They normalize line endings on both sides and trim trailing newlines only from the expected file. Other whitespace matters.

The fixture also covers Pug.NET features beyond the upstream inventory. [Async templates](PugFiles/Async/) check rendering order across `await` expressions. [`PugTests.Dynamic.cs`](PugTests.Dynamic.cs) checks renderer reuse with different JSON models, attribute spreads, styles, object iteration and missing members.

## PugJS compatibility tests

The inventory tracks the [PugJS test suite](https://github.com/pugjs/pug/tree/c323ed3e630b931bc04790efb509d34ac5927040/packages/pug/test) at revision `c323ed3e630b931bc04790efb509d34ac5927040`. It covers 115 rendering inputs under `cases/`, one ES2015 input, inline API assertions, invalid inputs, examples and supporting suites. Paths beginning with `PugFiles/` are relative to this directory.

The tests translate JavaScript expressions and data to C# and .NET models. Derive expected results from the upstream assertions and the [documented compatibility differences](../../../../Docs/pugjs-migration.md#3-review-compatibility-differences). Reuse an existing fixture when it already checks the behavior. The statuses describe behavioral coverage. Even a migrated case can produce different output bytes.

- **migrated** means a local test checks the equivalent behavior.
- **partial** identifies an adaptation, a difference in output or an omitted assertion.
- **excluded** means the specific mechanism has no supported equivalent. A cited local test may illustrate the difference.

### Core rendering cases

| Upstream | Status | Local fixtures | Adaptation or exclusion |
| --- | --- | --- | --- |
| `cases/basic.pug` | migrated | `PugFiles/Basic.pug` | Existing exact template and rendered markup. |
| `cases/blanks.pug` | migrated | `PugFiles/BlankLines.pug` | Existing blank lines between list items. |
| `cases/block-code.pug` | partial | `PugFiles/Code/MultilineBlock.pug` | Multiline C# array, chained method expression with internal blank line, code inside each. Empty bare `-` is intentionally rejected; JS methods translated to .NET equivalents. |
| `cases/block-expansion.pug` | migrated | `PugFiles/BlockExpansion.pug` | Existing nested links and trailing sibling. |
| `cases/block-expansion.shorthands.pug` | migrated | `PugFiles/BlockExpansionShorthands.pug` | Existing nested class and ID shorthand expansions. |
| `cases/blockquote.pug` | migrated | `PugFiles/Blockquote.pug` | Entity remains literal within nested blockquote plus figcaption. |
| `cases/case-blocks.pug` | migrated | `PugFiles/Case/Case.pug` | Existing numeric and string indented case branches, fallthrough and default; equivalent numeric match retained. |
| `cases/case.pug` | partial | `PugFiles/Case/ExpandedCases.pug`; `PugFiles/Case/Case.pug` | Expanded numeric branches, empty branch fallthrough and string literal containing colon retained. JavaScript object-expression case label has no constant C# case equivalent; unmatched object-label branch excluded. |
| `cases/code.conditionals.pug` | partial | `PugFiles/Conditionals/Conditionals.pug`; `PugFiles/Conditionals/EmptyBranches.pug`; `PugFiles/Conditionals/UnlessElse.pug` | Multi-child branch, unless/else, nested conditionals, else-if chain. Empty branches use silent-comment bodies because Pug.NET requires an indented body. JS string truthiness becomes explicit Boolean length checks. Raw unbuffered statements owning Pug blocks are intentionally unsupported. |
| `cases/code.escape.pug` | migrated | `PugFiles/Code/TrustedOutput.pug`; `PugFiles/Escaping/Escaping.pug` | Existing same string rendered through escaped and trusted expressions, including angle brackets and ampersand. |
| `cases/code.iteration.pug` | partial | `PugFiles/Iteration/ForAlias.pug`, `PugFiles/Iteration/NestedLoops.pug`, `PugFiles/Iteration/EvaluatedSequence.pug`, `PugFiles/Iteration/Iteration.pug` | Covers `for` and `each`, indices, an escaped C# identifier and nested loops. The rendered counter checks that the sequence expression runs once. JavaScript `forEach` callbacks cannot enclose Pug statements. |
| `cases/code.pug` | partial | `PugFiles/Code/FalseyValues.pug`; `PugFiles/Code/BufferedValues.pug` | Null, empty string, zero and false for buffered values and attributes; .NET Boolean text is `False`. JavaScript undefined has no C# value and is excluded. |
| `cases/comments-in-case.pug` | migrated | `PugFiles/Case/SilentComment.pug` | Silent comment between case selector and first branch. |
| `cases/comments.pug` | migrated | `PugFiles/Comments.pug`; `PugFiles/RenderedComments.pug` | Inline comments, pipeless comment blocks containing lines that resemble Pug syntax, conditional-looking comment, trailing sibling and literal inline double slash. The expected output reflects how Pug.NET preserves whitespace. |
| `cases/comments.source.pug` | migrated | `PugFiles/SilentComments.pug` | Empty rendered result for multiline silent comments containing slashes, keywords and parentheses. |
| `cases/doctype.custom.pug` | migrated | `PugFiles/DoctypeCustom.pug` | Existing verbatim custom doctype. |
| `cases/doctype.default.pug` | migrated | `PugFiles/DoctypeDefault.pug` | Existing bare doctype and full document. |
| `cases/doctype.keyword.pug` | migrated | `PugFiles/DoctypeKeyword.pug` | Existing HTML shortcut. |
| `cases/each.else.pug` | migrated | `PugFiles/Iteration/Iteration.pug`; `PugFiles/Iteration/NonemptyElse.pug`; `PugFiles/Iteration/DictionaryElse.pug` | Empty/nonempty sequence else branches and populated/empty/single-entry dictionaries. JS property bags and Object.create(null) adapted to ordered .NET dictionaries; no JavaScript prototype semantics are claimed. |
| `cases/escape-chars.pug` | migrated | `PugFiles/Escaping/ScriptBackslash.pug` | Literal regex backslash preserved in script pipeless text. |
| `cases/escape-test.pug` | migrated | `PugFiles/Escaping/TextareaEntities.pug` | Escaped textarea expression with quotes, markup and already encoded entities. Pug.NET leaves quotation marks literal in text and escapes ampersands. |
| `cases/html.pug` | partial | `PugFiles/InlineHtml.pug` | Literal inline HTML and block expansion retained via piped trusted text. Unprefixed HTML/comment lines and interpolation in those lines are intentionally unsupported. |
| `cases/html5.pug` | migrated | `PugFiles/Html5BooleanAttributes.pug` | HTML document mode with valueless, true and false checked attributes. |
| `cases/inline-tag.pug` | partial | `PugFiles/Interpolation/InlineTagContexts.pug` | Inline/pipeless/piped tag interpolation, bracket inside C# string, escaped opening marker and adjacent valid tag retained. Buffered `#[strong= expression]` syntax becomes `#[strong #{expression}]`; statement interpolation and rendered-expression bodies inside tag interpolation are intentionally unsupported. |
| `cases/intepolated-elements.pug` | migrated | `PugFiles/Interpolation/InlineElements.pug` | All three text positions, empty link, shorthand plus explicit class and href. |
| `cases/interpolated-mixin.pug` | excluded | — | Mixin calls inside tag interpolation are explicitly unsupported; no equivalent inline-mixin test is claimed. |
| `cases/interpolation.escape.pug` | migrated | `PugFiles/Interpolation/EscapedMarkers.pug` | Escaped expression marker and expression containing braces. Pug.NET concatenates piped lines. |
| `cases/namespaces.pug` | partial | `PugFiles/Namespaces.pug` | Qualified element and attribute names retained as fb:user and fb:foo. Original fb:user:role has two colons and is not a valid qualified XML name, required by .NET. |
| `cases/nesting.pug` | migrated | `PugFiles/Nesting.pug` | Existing nested lists and sibling after nested content. |
| `cases/pipeless-comments.pug` | partial | `PugFiles/PipelessCommentIndentation.pug` | Irregular space indentation in rendered comment body retained. Original mixed spaces/tab indentation is intentionally rejected by the lexer and normalized to spaces; that mixed-indentation behavior is excluded. |
| `cases/pipeless-filters.pug` | partial | `PugFiles/Filters/PipelessIndentation.pug` | Pipeless filter irregular indentation and blank line retained through registered uppercase filter. External markdown-it integration/output is not available and is excluded. |
| `cases/pipeless-tag.pug` | partial | `PugFiles/PipelessTagIndentation.pug` | Irregular pipeless indentation and value interpolation retained. Piped statement inside tag interpolation (`#[\| ...]`) is unsupported and translated to text interpolation. |
| `cases/pre.pug` | migrated | `PugFiles/Preformatted.pug` | Direct preformatted block and nested code block. Pug.NET preserves the source whitespace. |
| `cases/quotes.pug` | migrated | `PugFiles/Quotes.pug` | Literal single and double quotes. |
| `cases/regression.1794.pug` | migrated | `PugFiles/Composition/IncludedMixin.pug` | Layout override includes a partial defining/calling a parameterless mixin; unused empty implicit attribute bag omitted. Auxiliary dependencies retained. |
| `cases/regression.784.pug` | migrated | `PugFiles/Interpolation/RegexExpression.pug` | Chained URL replacement and anchored regex in interpolation translated to .NET Regex.Replace. |
| `cases/script.whitespace.pug` | migrated | `PugFiles/ScriptWhitespace.pug` | Blank lines with different spaces preserved verbatim inside script. |
| `cases/scripts.non-js.pug` | migrated | `PugFiles/ScriptTemplates.pug` | Parsed template subtree and explicit pipeless script, preserving literal template delimiters. |
| `cases/scripts.pug` | migrated | `PugFiles/ScriptContents.pug` | Pipeless, trusted expression, inline script, empty script and trailing sibling. |
| `cases/self-closing-html.pug` | migrated | `PugFiles/ExplicitHtmlVoid.pug` | Explicit slash overrides terse HTML void closing. |
| `cases/single-period.pug` | migrated | `PugFiles/SinglePeriod.pug` | Literal period as inline text. |
| `cases/source.pug` | migrated | `PugFiles/AudioSources.pug` | Audio Boolean attributes and source void children. Pug.NET infers terse mode from the root HTML element. |
| `cases/styles.pug` | migrated | `PugFiles/Attributes/Styles.pug` | Literal CSS, direct style string/dictionary, trusted spreads, mixin forwarding and computed dictionary value. Typed explicit dictionary parameter replaces PugJS implicit mixin attributes; all nine style output scenarios retained. |
| `cases/tag.interpolation.pug` | partial | `PugFiles/Interpolation/DynamicTags.pug`; `PugFiles/Mixins/TagSelection.pug` | Dynamic names, attributes, ternary selection and caller content under conditional link/span retained. Decorated mixin calls and implicit attributes translated to typed named parameters; those PugJS syntaxes remain unsupported. |
| `cases/tags.self-closing.pug` | migrated | `PugFiles/SelfClosingTags.pug` | Static/dynamic elements, attributes, attached slash versus literal spaced slash, trailing whitespace after void tags and multiline dynamic expression. Explicit continuation markers required. |
| `cases/template.pug` | migrated | `PugFiles/LiteralTemplates.pug` | Parsed subtree versus literal pipeless text under script, preserving double-brace template placeholders. |
| `cases/text-block.pug` | partial | `PugFiles/TextBlocks.pug` | Label text and child inputs retained by moving text into piped child. PugJS inline text followed by an indented body is intentionally unsupported. |
| `cases/text.pug` | partial | `PugFiles/Text.pug`; `PugFiles/TextWhitespace.pug`; `PugFiles/PipelessText.pug` | Empty tags, empty pipeless body, repeated blank lines, piped text spaces, preformatted nesting and literal period retained. Standalone bare-period pipeless blocks are unsupported. Pug.NET does not add newlines to piped text. |
| `cases/utf8bom.pug` | migrated | `PugFiles/Utf8Bom.pug` | Input is physically UTF-8 BOM encoded and renders without BOM. |
| `cases/vars.pug` | migrated | `PugFiles/Attributes/NumericClassValues.pug` | Local variables feeding numeric enumerable class and ID. |
| `cases/while.pug` | migrated | `PugFiles/Iteration/While.pug` | State mutation occurs before each rendered item, yielding 2 through 10. |
| `cases/xml.pug` | migrated | `PugFiles/XmlDocument.pug` | XML declaration, explicit category close and link treated as a normal XML element. |

### Composition, mixins and filters

| Upstream | Status | Local fixtures | Adaptation or exclusion |
| --- | --- | --- | --- |
| `cases/blocks-in-blocks.pug` | migrated | `PugFiles/Inheritance/BlocksInBlocks.pug` | Replacing an outer inherited block removes its nested default block. |
| `cases/blocks-in-if.pug` | partial | `PugFiles/Inheritance/BlocksInIf.pug` | An empty child extends a layout with the same block name in both branches. The fixture sets `ajax` to `true`. A standalone named block requires inheritance (`PUG021`), and the conditional doctype is omitted because it falls outside the preamble. |
| `cases/filter-in-include.pug` | partial | `PugFiles/Filters/FilterInInclude.pug` | Preserves an included Pug template with a filter inside a style tag. Uses uppercase on the original LESS source; third-party LESS compilation excluded. |
| `cases/filters-empty.pug` | migrated | `PugFiles/Filters/EmptyWithinIteration.pug` | Typed user iteration preserves age=2 and empty CDATA filter inside a namespaced tag. |
| `cases/filters.coffeescript.pug` | partial | `PugFiles/Filters/PluginOptions.pug` | Preserves two filter calls in script, original source text, and minify=true option. Arguments filter makes options observable; CoffeeScript transformation excluded. |
| `cases/filters.custom.pug` | migrated | `PugFiles/Filters/Custom.pug` | Multiline/blank-line content, BEGIN/END output, and opt=val/num=2 assertions retained. The expected output includes the indentation and newlines that Pug.NET preserves in pipeless text. Upstream filter comparisons ignore all whitespace. |
| `cases/filters.include.custom.pug` | migrated | `PugFiles/FilteredIncludes/Custom.pug` | Self filtered-include passes literal Pug source, checks opt/num, and retains BEGIN/END output. |
| `cases/filters.include.pug` | partial | `PugFiles/FilteredIncludes/PluginOptions.pug` | Original Markdown/CoffeeScript include sources retained; literal source and both minify true/false arguments asserted. Markdown and CoffeeScript transformation excluded. |
| `cases/filters.inline.pug` | excluded | `PugFiles/Filters/TagInterpolation.pug` | A filter cannot appear inside `#[...]` (`PUG001`). The local fixture covers the reverse direction, a tag interpolated inside a filter body. |
| `cases/filters.less.pug` | partial | `PugFiles/Filters/FilterInInclude.pug`; `PugFiles/Filters/NestedElement.pug` | Generic style/filter nesting exercised with original LESS source through include. LESS compiler output excluded. |
| `cases/filters.markdown.pug` | excluded | `PugFiles/Filters/NestedElement.pug`; `PugFiles/FilteredIncludes/PluginOptions.pug` | Distinct assertion is third-party Markdown transformation/alias resolution; generic nested filter and Markdown literal file inputs covered separately. |
| `cases/filters.nested.pug` | excluded | — | Chained filter syntax and UglifyJS/CoffeeScript plugin transformations are unsupported; separate sequential filters are not equivalent. |
| `cases/filters.stylus.pug` | excluded | `PugFiles/Filters/NestedElement.pug` | Distinct assertion is third-party Stylus transformation; generic nested filter registration covered separately. |
| `cases/include-extends-from-root.pug` | partial | `PugFiles/Inheritance/RootExtends.pug` | Nested include/extends/include chain preserved; PugJS basedir-relative leading slash paths translated to portable relative paths. |
| `cases/include-extends-of-common-template.pug` | migrated | `PugFiles/Inheritance/CommonEmptyBlock.pug` | Two included templates independently override one shared empty-block layout. |
| `cases/include-extends-relative.pug` | migrated | `PugFiles/Inheritance/RelativeExtends.pug` | Included extending template and its extensionless relative extends/include dependencies retained. |
| `cases/include-only-text-body.pug` | excluded | — | Include-body yield placeholder unsupported; text-only include-body result cannot be preserved without replacing the tested mechanism. |
| `cases/include-only-text.pug` | excluded | — | Passing caller content to an include and consuming yield unsupported. |
| `cases/include-with-text-head.pug` | migrated | `PugFiles/Includes/ScriptText.pug` | The standalone head uses a C# attribute string. Pug.NET preserves the indentation and newline in the pipeless JavaScript text. |
| `cases/include-with-text.pug` | excluded | — | Implicit insertion of caller content at included template's last tag unsupported. |
| `cases/include.script.pug` | migrated | `PugFiles/Includes/ScriptTemplate.pug` | Including a Pug file inside a script template preserves nested tags and literal double-curly placeholders. |
| `cases/include.yield.nested.pug` | excluded | — | Include caller-body yield insertion through multiple nested wrappers unsupported. |
| `cases/includes-with-ext-js.pug` | migrated | `PugFiles/Includes/RawScript.pug` | Raw JavaScript include preserves literal backslash-n strings and trailing file newline. |
| `cases/includes.pug` | migrated | `PugFiles/Includes/RawIncludes.pug` | The template calls an included mixin, includes raw HTML without escaping it and passes JavaScript through the `verbatim` filter. |
| `cases/inheritance.alert-dialog.pug` | migrated | `PugFiles/Inheritance/AlertDialog.pug` | Dialog extends window and overrides a nested content block. The window layout places shorthand before its attribute list. |
| `cases/inheritance.defaults.pug` | partial | `PugFiles/Inheritance/Defaults.pug` | Original default block content retained in a base layout with an empty extending entry. Standalone named blocks without inheritance are unsupported (PUG021). |
| `cases/inheritance.extend.include.pug` | partial | `PugFiles/Inheritance/Extends.pug`, `PugFiles/Inheritance/AlertDialog.pug` | The fixtures use `extends` for head and content overrides. Included partials need their own inheritance for named blocks (`PUG021`). Their blocks are unavailable to the caller, so an override targeting one reports `PUG020`. |
| `cases/inheritance.extend.mixins.block.pug` | partial | `PugFiles/Inheritance/MixinBlock.pug` | Inherited named block inside a mixin caller block retained; extend spelling translated to extends. |
| `cases/inheritance.extend.mixins.pug` | partial | `PugFiles/Inheritance/ChildMixin.pug` | Typed child mixin and its caller block retained; JS truthiness uses explicit null check and extend uses extends. |
| `cases/inheritance.extend.pug` | partial | `PugFiles/Inheritance/Extends.pug` | Identical inheritance.pug template covers block replacement; only distinct feature is unsupported extend alias. |
| `cases/inheritance.extend.recursive.pug` | partial | `PugFiles/Inheritance/Recursive.pug` | Four-level nested inherited blocks preserved; PugJS basedir-rooted path translated to relative path. |
| `cases/inheritance.extend.whitespace.pug` | partial | `PugFiles/Inheritance/Whitespace.pug`; `PugFiles/Inheritance/Whitespace.pretty` | Blank lines and indentation retained; compact and pretty snapshots protect override bodies across blank lines. Pretty empty-script closing tag uses Pug block indentation; extend spelling translated to extends. |
| `cases/inheritance.pug` | migrated | `PugFiles/Inheritance/Extends.pug` | Head and content overrides preserve layout scaffolding. |
| `cases/layout.append.pug` | migrated | `PugFiles/Inheritance/Append.pug` | Explicit block append across two inheritance levels; extensionless base path retained. |
| `cases/layout.append.without-block.pug` | migrated | `PugFiles/Inheritance/AppendShort.pug` | Short append syntax across two inheritance levels. |
| `cases/layout.multi.append.prepend.block.pug` | migrated | `PugFiles/Inheritance/RepeatedOperations.pug` | Four ordered operations on replaced content plus independent head prepend/append retained. |
| `cases/layout.prepend.pug` | migrated | `PugFiles/Inheritance/Prepend.pug` | Explicit block prepend across two inheritance levels. |
| `cases/layout.prepend.without-block.pug` | migrated | `PugFiles/Inheritance/PrependShort.pug` | Short prepend syntax across two inheritance levels. |
| `cases/mixin-at-end-of-file.pug` | migrated | `PugFiles/Mixins/AtEndOfFile.pug` | Included final mixin declaration accepts caller content. |
| `cases/mixin-block-with-space.pug` | migrated | `PugFiles/Mixins/BlockWithSpace.pug` | Trailing spaces after block retained; unused JS optional argument uses nullable typed default. |
| `cases/mixin-hoist.pug` | migrated | `PugFiles/Mixins/Hoist.pug` | Mixin captures model title adapted to existing Name property, rendered as Pug. |
| `cases/mixin-via-include.pug` | migrated | `PugFiles/Mixins/ViaInclude.pug` | Included mixin calls another declaration defined later in the same file. |
| `cases/mixin.attrs.pug` | partial | `PugFiles/Mixins/MultilineArguments.pug` | Four multiline ordinary arguments retained with C# types/continuations. Mixin attribute dictionaries, attribute-call lists, id/class/spread suffixes, and inline text unsupported. |
| `cases/mixin.block-tag-behaviour.pug` | partial | `PugFiles/Mixins/ColonBlock.pug` | Colon caller block retained. Duplicate mixin declarations and dot/pipeless mixin-call suffix unsupported. |
| `cases/mixin.blocks.pug` | partial | `PugFiles/Mixins/CallerBlocks.pug` | Three form calls (GET/POST/missing caller block) and nested block forwarding preserved. Final +baz()=expression call suffix unsupported. |
| `cases/mixin.merge.pug` | excluded | — | Entire case exercises unsupported mixin-call attributes, shorthand suffixes, implicit attributes bag and spread merging. |
| `cases/mixins-unused.pug` | partial | `PugFiles/Mixins/Unused.pug` | Non-rendering of uncalled mixin retained. Upstream additionally inspects generated JavaScript for dead-code removal, which is a nonportable backend assertion. |
| `cases/mixins.pug` | partial | `PugFiles/Mixins/DeclarationsAndCalls.pug` | Typed declaration with space before parameter list, multiline nested argument expression and parameterless list calls retained. Duplicate declarations and computed mixin names unsupported. |
| `cases/mixins.rest-args.pug` | excluded | — | Variadic rest parameters unsupported; C# params is explicitly rejected, so replacing it with array arguments would remove the tested behavior. |
| `cases/yield-before-conditional-head.pug` | excluded | — | Include-body yield placeholder unsupported, including ordering before a conditional. |
| `cases/yield-before-conditional.pug` | excluded | — | Caller content through include yield before conditional unsupported. |
| `cases/yield-head.pug` | excluded | — | Include-body yield placeholder between script tags unsupported. |
| `cases/yield-title-head.pug` | excluded | — | Include-body yield placeholder nested in title unsupported. |
| `cases/yield-title.pug` | excluded | — | Caller title text passed to include yield unsupported. |
| `cases/yield.pug` | excluded | — | Caller script tags inserted at include yield unsupported. |

### Attribute cases

| Upstream | Status | Local fixtures | Adaptation or exclusion |
| --- | --- | --- | --- |
| `cases/attrs.pug` | partial | `PugFiles/Attributes/AttributeSyntax.pug` | Literal, Boolean and quoted attributes and trusted spreads use one list per tag. [Leading commas](../../../../Docs/attributes.md#commas) are invalid. JavaScript date conversion is omitted. |
| `cases/attrs-data.pug` | partial | `PugFiles/Attributes/DataString.pug` | The string value is preserved. Pug.NET does not automatically serialize objects or arrays to JSON or dates to ISO strings. [`HtmlWriterExtensionsTests.WriteAttributes_ShouldFormatValuesUsingInvariantCulture`](../Runtime/HtmlWriterExtensionsTests.cs) checks numeric formatting. |
| `cases/attrs.js.pug` | migrated | `PugFiles/Attributes/AttributeExpressions.pug` | A C# local function, arrays, dictionary spreads and a nullable variable exercise expression evaluation, ordering and omission. |
| `cases/attrs.colon.pug` | migrated | `PugFiles/Attributes/AttributeNames.pug` | Covers all four Vue-style cases. The fixture also checks [literal names that resemble spreads](../../../../Docs/attributes.md#attribute-spreads), including a valueless attribute inside an interpolated tag. |
| `cases/attrs.unescaped.pug` | migrated | `PugFiles/Escaping/TrustedAttribute.pug` | A trusted attribute preserves embedded template syntax. |
| `cases/classes.pug` | partial | `PugFiles/Attributes/ClassValues.pug` | Shorthand precedes the attribute list. The fixture checks class order, arrays, hyphens and underscores. [Class values](../../../../Docs/attributes.md#classes-and-styles) do not use JavaScript predicate-object semantics. |
| `cases/classes-empty.pug` | partial | `PugFiles/Attributes/ClassValues.pug` | Both `null` and `undefined` map to C# `null`. Pug.NET retains an empty string as `class=""`. PugJS suppresses it. |
| `cases/escaping-class-attribute.pug` | migrated | `PugFiles/Escaping/ClassAttributes.pug` | All six escaped and trusted cases. |
| `cases-es2015/attr.pug` | migrated | `PugFiles/Attributes/TemplateLiteral.pug` | A C# interpolated string replaces the JavaScript template literal. |

### Inline rendering assertions

The 202 inline render assertions in `pug.test.js` are numbered 000–201 in source order. The upstream column gives the source line number. The corresponding NUnit cases in [`PugTests.Compatibility.cs`](PugTests.Compatibility.cs) retain their three-digit assertion indices.

- `CompileText_ShouldRenderPugJsInlineCase` checks the 168 indices in the **Render indices** column using `EmptyModel` and compact output.
- `CompileText_ShouldLocateSyntaxErrors` checks the source line for 031, 032, 034, 035 and 155. These forms place shorthand after the attribute list.
- The last column accounts for the remaining 29 assertions, including duplicates, cases covered elsewhere and unsupported behavior.

| Upstream | Status | Render indices | Local behavior or other coverage |
| --- | --- | --- | --- |
| pug.test.js:20 should support doctypes | partial | 000, 002, 006, 008 | 001 and 003 map to `PugFiles/DoctypeKeyword.pug`. 004 maps to `PugFiles/DoctypeDefault.pug`. 005 and 007 use a doctype option that Pug.NET does not expose. |
| pug.test.js:44 should support Buffers | partial | — | 009 maps to [`TemplateCompilerTests.Compile_StreamShouldCompileAndLeaveSourceOpen`](../Compilation/TemplateCompilerTests.Sources.cs). It compiles a UTF-8 stream and checks that the caller can still read it. |
| pug.test.js:48 should support line endings | partial | 010, 012 | LF and CRLF are covered. 011 uses bare CR. 013–015 use a doctype option. `PugTests.CompileText_VoidElementShouldUseDocumentModeClosingSyntax` checks explicit HTML mode. |
| pug.test.js:64 should support single quotes | migrated | 016–018 | Inline text, piped text and a path expression. |
| pug.test.js:73 should support block-expansion | migrated | 019–021 | Nested links and class shorthand. |
| pug.test.js:88 should support tags | partial | 022–030, 033, 036–039, 041 | 031, 032, 034 and 035 are syntax errors. For 040, [`TagTokenTests.TryTokenize_ShouldReportMultipleNamespaceSeparators`](../Lexer/TokenTests.Tag.cs) checks `PUG011`. |
| pug.test.js:159 should support nested tags | partial | 043–044 | 042 maps to `PugFiles/Nesting.pug`. In 043, consecutive piped lines concatenate without added newlines. |
| pug.test.js:202 should support variable length newlines | migrated | 045 | Blank lines with different indentation between list items. |
| pug.test.js:230 should support tab conversion | migrated | 046 | Tab-indented lists and blank lines. |
| pug.test.js:258 should support newlines | migrated | 047–050 | Blank lines and adjacent tags and expressions. |
| pug.test.js:320 should support text | partial | 051–057 | 051, 052 and 057 concatenate piped lines and preserve explicit spaces. |
| pug.test.js:330 should support pipe-less text | partial | 058–063 | 059–063 preserve the indentation, blank lines and final line breaks present in pipeless text. |
| pug.test.js:354 should support tag text | migrated | 064–068 | Inline text, mixed content and parentheses after a tag or attribute list. |
| pug.test.js:371 should support tag text block | partial | 069–070 | 069 concatenates piped lines. For 071, [`ElementNodeTests.Parse_ShouldRejectIndentedBodyAfterCompletedElement`](../Parser/NodeTests.Element.cs) checks rejection of an indented body after inline content. |
| pug.test.js:386 should support tag text interpolation | migrated | 072–077 | Inline and piped interpolation, null fallbacks, escaped and trusted values. |
| pug.test.js:413 should support flexible indentation | migrated | 078 | Nested tags with different indentation widths. |
| pug.test.js:420 should support interpolation values | partial | 079–080, 082–084 | 081 maps to 080. In 084, C# renders `false` as `False`. |
| pug.test.js:432 should support test html 5 mode | migrated | 085–087 | Valueless, true and false Boolean attributes with `doctype html`. |
| pug.test.js:447 should support multi-line attrs | partial | 088–089, 091 | 090 uses an invalid [leading comma](../../../../Docs/attributes.md#commas). |
| pug.test.js:466 should support attrs | partial | 092–101, 103–104, 107–138 | 102, 105 and 106 duplicate 101, 103 and 104 respectively. |
| pug.test.js:677 should support class attr array | migrated | 139 | A string array produces a space-separated class list. |
| pug.test.js:684 should support attr parens | migrated | 140 | Nested parentheses in an attribute and a buffered expression. |
| pug.test.js:691 should support code attrs | partial | 141, 143–150 | 142 maps to 141. |
| pug.test.js:719 should support code attrs class | partial | 151–154, 156–158 | 155 is a syntax error because the class shorthand follows the attribute list. |
| pug.test.js:751 should support code buffering | partial | 159, 161–162 | 160 maps to 159. In 162, C# renders `false` as `False`. |
| pug.test.js:758 should support script text | partial | 163 | Pipeless script bodies retain their source whitespace. A parsed script body renders nested tags. |
| pug.test.js:779 should support comments | migrated | 164–166 | Rendered comments preserve spaces and literal content. |
| pug.test.js:802 should support unbuffered comments | migrated | 167–168 | Silent comments produce no markup. |
| pug.test.js:816 should support literal html | partial | — | For 169, the [lexer snapshot](../Lexer/PugFiles/RawHtml.json) records rejection of an unprefixed HTML line. `PugFiles/InlineHtml.pug` renders literal markup in inline and piped text. |
| pug.test.js:823 should support code | partial | 170–175, 180, 183 | 176–179 and 181 give [unbuffered code](../../../../Docs/code.md#unbuffered-code-cannot-own-pug-blocks) an indented Pug body. 182 gives one to [inline content](../../../../Docs/tags.md#inline-content-completes-the-body). Both forms are invalid. |
| pug.test.js:915 should support each | partial | 184, 186–192 | 185 uses a JavaScript object with a length and indexed properties. Those properties alone do not make a .NET object enumerable. |
| pug.test.js:1011 should support if | migrated | 193–194 | A collection length check and the `iframe` tag name. |
| pug.test.js:1026 should support unless | migrated | 195–196 | Empty and populated collections. |
| pug.test.js:1044 should support else | migrated | 197 | The fallback branch renders for an empty collection. |
| pug.test.js:1056 should else if | migrated | 198 | Iteration exercises all three branches. |
| pug.test.js:1074 should include block | excluded | — | 199 requires a caller body on an include and a `yield` placeholder. Pug.NET supports [caller blocks on mixins](../../../../Docs/mixins.md#caller-blocks) only. |
| pug.test.js:1088 should not fail on js newlines | migrated | 200–201 | Text preserves the Unicode line and paragraph separators. |

### API and runtime assertions

| Upstream | Status | Local equivalent or reference | Scope or reason |
| --- | --- | --- | --- |
| pug.test.js:1093 should display error line number correctly up to token level | migrated | `PugTests.CompileText_ShouldLocateSyntaxErrors` | Malformed final attribute on line 13 retains its source-line location. Pug.NET reports structured diagnostics. |
| pug.test.js:1121 does not produce warnings for issue-1593 | partial | `PugFiles/Composition/IncludedInheritedLayout.pug` | The fixture checks successful compilation and the rendered layout. Warnings alone do not fail the test. |
| pug.test.js:1124 should support caching (pass 1) | excluded | [`TemplateCompilerTests.CompileFile_RepeatedCompilationShouldLoadDistinctAssemblies`](../Compilation/TemplateCompilerTests.AssemblyLoading.cs) | Compiling the same entry twice loads distinct assemblies. Pug.NET does not maintain a global cache of compiled renderers. |
| pug.test.js:1132 should support caching (pass 2) | excluded | [`TemplateCompilerTests.CompileFile_ReusedCompilerShouldReadEntryAgainAndReuseIncludedSource`](../Compilation/TemplateCompilerTests.CompositionCache.cs) | A reused compiler reads the entry again and reuses the unchanged include. The PugJS cache poisoning scenario does not apply. |
| pug.test.js:1147 should support .pug.render(str, fn) | partial | `PugTests.CompileText_ShouldRenderPugJsInlineCase` | The inline cases check the rendered string. Pug.NET has no Node callback overload. |
| pug.test.js:1154 should support .pug.render(str, options, fn) | partial | `TemplateCompilerTests.Compile_ShouldReadSelectedModelProperty` | Typed .NET models supply the locals. Node callbacks are unsupported. |
| pug.test.js:1161 should support .pug.render(str, options, fn) cache | excluded | [Compilation lifecycle](../../../../Docs/compilation.md#compilation-lifecycle) | The PugJS cache option and its filename requirement do not apply. |
| pug.test.js:1179 should support .compile() | migrated | `PugTests.CompileText_ShouldRenderPugJsInlineCase` | Inline cases compile and render with `EmptyModel`. |
| pug.test.js:1184 should support .compile() locals | migrated | `TemplateCompilerTests.Compile_ShouldReadSelectedModelProperty` | Strongly typed locals are the supported counterpart. |
| pug.test.js:1189 should support .compile() locals in 'self' hash | excluded | [Template data and C#](../../../../Docs/data-and-csharp.md#data-scope) | Pug.NET exposes model properties without a `self` option. |
| pug.test.js:1194 should support .compile() no debug | partial | `TemplateCompilerTests.Compile_ShouldReadSelectedModelProperty` | The template reads model properties. Pug.NET does not expose a `compileDebug` switch. |
| pug.test.js:1199 should support .compile() no debug and global helpers | partial | `TemplateCompilerTests.Compile_ShouldReadSelectedModelProperty` | The template reads model properties. JavaScript global helpers and `compileDebug` are unsupported. |
| pug.test.js:1207 should be reasonably fast | excluded | Upstream `fixtures/perf.pug` | The upstream smoke test compiles a template with [unbuffered code owning Pug blocks](../../../../Docs/code.md#unbuffered-code-cannot-own-pug-blocks). Pug.NET rejects this syntax. |
| pug.test.js:1210 allows trailing space (see #1586) | excluded | [Inline tag content](../../../../Docs/tags.md#inline-content-completes-the-body) | A trailing space completes the inline body. An indented `li` cannot follow. |
| pug.test.js:1217 should support pug.compileClient(str) | excluded | [Source generation tests](../SourceGeneration/) | JavaScript source/client function API is not offered. |
| pug.test.js:1227 should support pug.compileClient(str, options) | excluded | [Source generation tests](../SourceGeneration/) | JS client source and self hash API not offered. |
| pug.test.js:1234 should support module syntax in pug.compileClient(str, options) when inlineRuntimeFunctions it true | excluded | [Source generation tests](../SourceGeneration/) | CommonJS exports/inline JS runtime output is outside the scope of Pug.NET. |
| pug.test.js:1249 should support module syntax in pug.compileClient(str, options) when inlineRuntimeFunctions it false | excluded | [Source generation tests](../SourceGeneration/) | CommonJS exports/external JS runtime output is outside the scope of Pug.NET. |
| pug.test.js:1267 will synchronously return a string | partial | `PugTests.CompileFile_ShouldRenderExpectedHtml` with `PugFiles/Basic.pug` | The test checks the HTML returned by asynchronous rendering. |
| pug.test.js:1276 when given a callback, it calls that rather than returning | partial | `PugTests.CompileFile_ShouldRenderExpectedHtml` with `PugFiles/Basic.pug` | The test checks the HTML. Node callback completion is unsupported. |
| pug.test.js:1289 when given a callback, it calls that rather than returning even if there are no options | partial | `PugTests.CompileFile_ShouldRenderExpectedHtml` with `PugFiles/Basic.pug` | This case uses `EmptyModel`. Node callback completion is unsupported. |
| pug.test.js:1299 when given a callback, it calls that with any errors | partial | [`AsyncRenderDelegateExtensionsTests.RenderStringAsync_ShouldPropagateRendererException`](../AsyncRenderDelegateExtensionsTests.cs) | Synchronous and asynchronous renderer failures propagate to the caller. There is no callback error argument. |
| pug.test.js:1308 should support caching (pass 1) | excluded | [Compilation lifecycle](../../../../Docs/compilation.md#compilation-lifecycle) | Global renderFile compiled-function cache unavailable. |
| pug.test.js:1320 should support caching (pass 2) | excluded | [Compilation lifecycle](../../../../Docs/compilation.md#compilation-lifecycle) | Global renderFile poisoned-entry cache behavior unavailable. |
| pug.test.js:1339 returns a string form of a function called `template` | excluded | [Source generation tests](../SourceGeneration/) | JavaScript function-source API unavailable. |
| pug.test.js:1348 accepts the `name` option to rename the resulting function | excluded | [`CodeGenerationOptionsTests`](../CodeGenerationOptionsTests.cs) | JavaScript function naming API unavailable. |
| pug.test.js:1359 should support caching (pass 1) | excluded | [Source generation tests](../SourceGeneration/) | JavaScript client-source cache unavailable. |
| pug.test.js:1372 should support caching (pass 2) | excluded | [Source generation tests](../SourceGeneration/) | JavaScript client-source poisoned-entry cache unavailable. |
| pug.test.js:1390 merges two attribute objects, giving precedensce to the second object | partial | [`HtmlWriterExtensionsTests.WriteAttributes_ShouldApplyOrderedOverrides`](../Runtime/HtmlWriterExtensionsTests.cs) and `HtmlWriterExtensionsTests.WriteAttributes_ShouldMergeExplicitAndSpreadClassValues` | Later values replace ordinary attributes and class values merge. These tests check rendered attributes. Pug.NET has no public JavaScript object merge helper. |
| pug.test.js:1409 Renders the given attributes object | partial | `HtmlWriterExtensionsTests.WriteAttributes_ShouldMergeEnumerableClassValues` and `PugFiles/Attributes/ClassValues.pug` | The tests check rendered class values, including an empty class string. Pug.NET has no public JavaScript `attrs` helper. |
| pug.test.js:1422 is maintained | migrated | `PugTests.RenderStringAsync_ShouldPreservePugJsFilterRelativeIndentation` | The filter receives the original indentation, including the spaces common to all lines. |
| pug.test.js:1461 should list the filename of the template referenced by extends | excluded | [Composition dependency tests](../Composition/TemplateComposerTests.Dependencies.cs) | `CompilationResult` does not expose a list of referenced layouts. |
| pug.test.js:1470 should list the filename of the template referenced by an include | excluded | [Composition dependency tests](../Composition/TemplateComposerTests.Dependencies.cs) | `CompilationResult` does not expose a list of included files. |
| pug.test.js:1479 should list the dependencies of extends dependencies | excluded | [Composition dependency tests](../Composition/TemplateComposerTests.Dependencies.cs) | Transitive layout dependencies are internal to compilation. |
| pug.test.js:1491 should list the dependencies of include dependencies | excluded | [`TemplateGenerationTests.Create_ShouldTrackEachRepeatedNestedDependencyOnce`](../SourceGeneration/TemplateGenerationTests.Dependencies.cs) | Source generation tracks nested include fingerprints internally. `CompilationResult` exposes no public dependency list. |
| pug.test.js:1506 should have a name attribute | excluded | No corresponding Pug.NET API | PugJS module name export is not a renderer contract. |

### Invalid inputs

[`PugTests.Compatibility.cs`](PugTests.Compatibility.cs) covers 20 of the 22 upstream anti-cases. For 18 of them, `PugTests.CompileText_ShouldReportPugJsInvalidSyntax` gives the translated source the upstream filename.

The test checks that compilation fails, returns no renderer and reports an error with a line number in that document. The expected prefix distinguishes Pug.NET diagnostics (`PUG`) from Roslyn diagnostics (`CS`).

| Upstream | Status | Local test or reference | Expected result or exclusion |
| --- | --- | --- | --- |
| `anti-cases/attrs.unescaped.pug` | excluded | [Attribute spreads](../../../../Docs/attributes.md#attribute-spreads) | A later ordinary attribute replaces an earlier value with the same name. |
| `anti-cases/case-when.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | `when` outside a `case` (`PUG`). |
| `anti-cases/case-without-with.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | A `case` without a `when` branch (`PUG`). |
| `anti-cases/else-condition.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | A condition after `else` (`PUG`). |
| `anti-cases/else-without-if.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | An `else` without an `if` (`PUG`). |
| `anti-cases/inlining-a-mixin-after-a-tag.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | An inline mixin call after a tag (`PUG`). |
| `anti-cases/key-char-ending-badly.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | Unexpected text after a quoted attribute name (`PUG`). |
| `anti-cases/key-ending-badly.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | An invalid attribute operator (`PUG`). |
| `anti-cases/mismatched-inline-tag.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | A mismatched closing delimiter in tag interpolation (`PUG`). |
| `anti-cases/mixin-args-syntax-error.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | Malformed mixin arguments (`CS`). |
| `anti-cases/mixins-blocks-with-bodies.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | A body on a mixin block placeholder (`PUG`). |
| `anti-cases/multiple-non-nested-tags-on-a-line.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | Adjacent tags without block expansion (`PUG`). |
| `anti-cases/non-existant-filter.pug` | migrated | `PugTests.RenderStringAsync_ShouldRejectPugJsUnknownFilter` | Rendering throws `KeyNotFoundException` naming the missing filter. |
| `anti-cases/non-mixin-block.pug` | migrated | `PugTests.CompileText_ShouldRejectPugJsBlockOutsideMixin` | Compilation fails with an error and returns no renderer. The test allows any diagnostic code. |
| `anti-cases/open-brace-in-attributes.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | An unclosed bracket in an attribute expression (`CS`). |
| `anti-cases/self-closing-tag-with-block.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | An indented body on `input` (`PUG`). |
| `anti-cases/self-closing-tag-with-body.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | Inline text on `input` (`PUG`). |
| `anti-cases/self-closing-tag-with-code.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | A buffered expression on `input` (`PUG`). |
| `anti-cases/tabs-and-spaces.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | Mixed tabs and spaces in indentation (`PUG`). |
| `anti-cases/unclosed-interpolated-call.pug` | excluded | [PugJS migration guide](../../../../Docs/pugjs-migration.md#3-review-compatibility-differences) | Pug.NET does not support interpolated mixin names. |
| `anti-cases/unclosed-interpolated-tag.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | An unclosed mixin argument list (`CS`). |
| `anti-cases/unclosed-interpolation.pug` | migrated | `CompileText_ShouldReportPugJsInvalidSyntax` | An unclosed dynamic tag expression (`PUG`). |

### Error reporting

`PugTests.CompileFile_ShouldLocatePugJsDependencyErrors` opens the named entry under [`PugFiles/Auxiliary/Invalid/`](PugFiles/Auxiliary/Invalid/) and checks the filename and line reported for the error.

| Upstream | Status | Local test or reference | Scope or reason |
| --- | --- | --- | --- |
| error.reporting.test.js:31 | migrated | `PugTests.CompileText_ShouldLocatePugJsSyntaxWithoutFilename` | The diagnostic has no document and points to line 1. |
| error.reporting.test.js:38 | migrated | `PugTests.CompileText_ShouldLocateSyntaxErrors` with `foo(` | The diagnostic points to line 1 of `upstream.pug`. |
| error.reporting.test.js:45 | migrated | `SyntaxLayoutChild.pug` | Layout syntax error in `SyntaxError.pug` on line 2. |
| error.reporting.test.js:55 | migrated | `BindingLayoutChild.pug` | The layout calls a non-callable value. C# reports the error in `BindingError.pug` on line 2. |
| error.reporting.test.js:65 | migrated | `SyntaxInclude.pug` | Included syntax error in `SyntaxError.pug` on line 2. |
| error.reporting.test.js:75 | migrated | `BindingInclude.pug` | Included binding error in `BindingError.pug` on line 2. |
| error.reporting.test.js:84 | partial | `BindingInclude.pug` | The same location is checked. Pug.NET has no `compileDebug` option. |
| error.reporting.test.js:97 | migrated | `SyntaxLayoutIncludeChild.pug` | Nested include syntax error in `SyntaxError.pug` on line 2. |
| error.reporting.test.js:108 | migrated | `BindingLayoutIncludeChild.pug` | Nested include binding error in `BindingError.pug` on line 2. |
| error.reporting.test.js:119 | migrated | `UnknownBlock.pug` | The unknown override points to line 6 of `UnknownBlock.pug`. |
| error.reporting.test.js:129 | migrated | `PugTests.CompileText_ShouldLocateSyntaxErrors` with `ul?` | The unexpected character is reported on line 1. |
| error.reporting.test.js:135 | migrated | `PugTests.CompileText_ShouldLocateSyntaxErrors` with `include:verbatim` | Both malformed filtered includes report line 1. |
| error.reporting.test.js:143 | migrated | `PugTests.CompileText_ShouldLocateSyntaxErrors` with `mixin test` | Blank lines preserve the location of the malformed tag on line 4. |
| error.reporting.test.js:156 | excluded | [`AsyncRenderDelegateExtensionsTests.RenderStringAsync_ShouldPropagateRendererException`](../AsyncRenderDelegateExtensionsTests.cs) | Pug.NET propagates the renderer exception without rewriting its message. |
| error.reporting.test.js:167 | excluded | `AsyncRenderDelegateExtensionsTests.RenderStringAsync_ShouldPropagateRendererException` | Pug.NET has no `compileDebug` option or runtime source excerpts. |
| error.reporting.test.js:180 | excluded | `AsyncRenderDelegateExtensionsTests.RenderStringAsync_ShouldPropagateRendererException` | A synthetic filename does not rewrite the exception message. |
| error.reporting.test.js:192 | excluded | `AsyncRenderDelegateExtensionsTests.RenderStringAsync_ShouldPropagateRendererException` | Rendering does not reload the file to add a source excerpt. |
| error.reporting.test.js:206 | excluded | [Mixin cases](PugFiles/Mixins/) and `AsyncRenderDelegateExtensionsTests` | Pug.NET does not reproduce JavaScript null-property messages or add source excerpts. |
| error.reporting.test.js:216 | excluded | [Inheritance cases](PugFiles/Inheritance/) and `AsyncRenderDelegateExtensionsTests` | Pug.NET does not reproduce JavaScript undefined-property messages or add source excerpts. |
| error.reporting.test.js:229 | excluded | [Attributes](../../../../Docs/attributes.md) | Pug.NET accepts one attribute list. The PugJS deprecation warning does not apply. |
| error.reporting.test.js:247 | excluded | C# language contract | C# cannot throw string/non-Exception objects. |
| error.reporting.test.js:253 | excluded | [Template source loading](../../../../Docs/compilation.md#template-source-loading) and [`TemplateComposerTests.Compose_ShouldReportRelativeReferenceWithoutSourcePathAtDirective`](../Composition/TemplateComposerTests.Sources.cs) | Relative references need a physical source path. PugJS filename and `basedir` option errors do not apply. |

### Other suites

| Upstream | Status | Local equivalent or reference | Scope or reason |
| --- | --- | --- | --- |
| plugins.test.js #3295 lexer plugin in tag interpolation | excluded | `PugFiles/Interpolation/InlineTagContexts.pug` | Pug.NET covers tag interpolation but has no public hook for replacing `lexer.advance`. |
| duplicate-block/index.test.js both ajax branches | partial | `PugFiles/Inheritance/BlocksInIf.pug` and [`InheritanceComposerTests.TryCompose_ShouldApplyOperationAtEachRepeatedTargetIndentation`](../Composition/InheritanceComposerTests.cs) | The rendering fixture takes the `ajax` branch. The composition test checks repeated targets. A conditional doctype falls outside the preamble. |
| extends-not-top-level/index.test.js nested extends | migrated | `PugTests.CompileFile_ShouldLocatePugJsDependencyErrors` with `NestedExtends.pug` | The nested declaration is rejected on line 3. |
| extends-not-top-level/index.test.js duplicate extends | migrated | `PugTests.CompileFile_ShouldLocatePugJsDependencyErrors` with `DuplicateExtends.pug` | The second declaration is rejected on line 2. |
| eachOf/index.test.js Proper Usage: Brackets; No Brackets | migrated | `PugFiles/Iteration/MapEntries.pug` | JS Map destructuring becomes typed dictionary key/value bindings; non-destructuring iteration uses a projected KeyValuePair sequence. |
| eachOf/index.test.js Inproper Usage: Only left-side bracket; Only right-side bracket; Only one value inside brackets; No brackets | excluded | [`EachTokenTests.TryTokenize_ShouldReportInvalidDeclarationDiagnostic` and `EachTokenTests.TryTokenize_ShouldReportMissingInKeywordAtKeywordLocation`](../Lexer/TokenTests.Each.cs) | The JavaScript `each ... of` grammar is unsupported. [Pug.NET loops](../../../../Docs/iteration.md#each) require typed parenthesized bindings and the `in` keyword. |
| regression-2436/index.test.js same layout nesting | excluded | [`TemplateComposerTests.Compose_ShouldRejectContextDependentCycle`](../Composition/TemplateComposerTests.Inheritance.cs) | Reusing a layout still active in the reference chain reports a [circular reference](../../../../Docs/diagnostics.md) (`PUG019`), even if an override would end the recursion. |
| regression-2436/index.test.js different layout nesting | migrated | `PugFiles/Composition/NestedDifferentLayout.pug` | Distinct nested layout retains independent block namespace and expected text. |
| shadowed-block/index.test.js ajax true and false | migrated | `PugFiles/Inheritance/ShadowedBlock.pug` | ajax is unused in every template, so two identical upstream renders consolidate to one case. |
| markdown-it/index.test.js inline and include markdown equivalence | excluded | [Filter cases](PugFiles/Filters/) and [filtered includes](PugFiles/FilteredIncludes/) | The local filters exercise inline content and literal includes. They do not implement the npm `markdown-it` transformation. |

### Examples

| Upstream | Status | Local equivalent or reference | Scope or reason |
| --- | --- | --- | --- |
| examples.test.js / ../examples/attributes.js | migrated | `PugFiles/CrossFeature/ExampleAttributes.pug` | C# local data preserves attribute/text composition. |
| examples.test.js / ../examples/code.js | migrated | `PugFiles/CrossFeature/ExampleCode.pug` | Typed dictionaries and C# statements preserve multiline code, keyed iteration and conditions. |
| examples.test.js / ../examples/dynamicscript.js | partial | `PugFiles/CrossFeature/ExampleDynamicScript.pug` | The template stores JSON in a local C# string and uses trusted interpolation inside a pipeless script. It does not call `JSON.stringify`. |
| examples.test.js / ../examples/each.js | migrated | `PugFiles/CrossFeature/ExampleEach.pug` | Typed dictionary iteration preserves keys and rendered values. |
| examples.test.js / ../examples/extend.js | migrated | `PugFiles/CrossFeature/ExampleExtend.pug` | Inheritance, script replacement, default footer and per-item include retained. |
| examples.test.js / ../examples/form.js | partial | `PugFiles/Attributes/AttributeSyntax.pug` and `PugFiles/TextBlocks.pug` | The fixtures check form attributes and label content. Piped text allows a label and its input to share an indented body. |
| examples.test.js / ../examples/includes.js | migrated | `PugFiles/CrossFeature/ExampleIncludes.pug` | Nested Pug includes plus trusted literal CSS include retained. |
| examples.test.js / ../examples/layout-debug.js | excluded | [Filter cases](PugFiles/Filters/) | The npm `markdown-it` filter and debug console dump are unavailable. |
| examples.test.js / ../examples/layout.js | excluded | [Filter cases](PugFiles/Filters/) | The library does not provide the npm `markdown-it` runtime. |
| examples.test.js / ../examples/mixins.js | migrated | `PugFiles/CrossFeature/ExampleMixins.pug` | Typed mixin signatures, included declarations and nested mixin calls retained. |
| examples.test.js / ../examples/rss.js | migrated | `PugFiles/CrossFeature/ExampleRss.pug` | XML document mode, channel metadata and repeated typed item dictionaries. |
| examples.test.js / ../examples/text.js | partial | `PugFiles/Text.pug`, `PugFiles/Interpolation/Interpolation.pug` and `PugFiles/TextBlocks.pug` | The fixtures cover piped text and interpolation. The original combines inline label text with an indented body, which Pug.NET rejects. |
| examples.test.js / ../examples/whitespace.js | migrated | `PugFiles/CrossFeature/ExampleWhitespace.pug` | C# supplies the raw markup. Blank lines and trailing tag text are preserved, and the doctype moves to the preamble. |

### Runners and support files

| Upstream | Status | Local equivalent or reference | Scope or reason |
| --- | --- | --- | --- |
| run.test.js; run-utils.js cases runner | migrated | `PugTests.CompileFile_ShouldRenderExpectedHtml` | [File-based tests](#file-based-tests) check compact or pretty output. The PugJS runtime and client modes share one Pug.NET rendering path. |
| run-es2015.test.js | migrated | `PugFiles/Attributes/TemplateLiteral.pug` | The single ES2015 case has a matching HTML snapshot. |
| run-syntax-errors.test.js | migrated | [Invalid inputs](#invalid-inputs) | The fixture checks 18 syntax cases, a block outside a mixin and an unknown filter. Two upstream cases are excluded. |
| browser/index.html; browser/index.pug | excluded | — | Manual browser harness for the JavaScript bundle. |
| `test/dependencies/*.pug`; `temp/*.pug`; `__snapshots__/pug.test.js.snap` | excluded | [API and runtime assertions](#api-and-runtime-assertions) | These files supply test data for dependency metadata, cache poisoning and JavaScript module snapshots. |
