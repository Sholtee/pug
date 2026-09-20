# AST Lowerer Design

The AST lowerer converts a parsed PUG `Document` into a Roslyn
`CompilationUnitSyntax`. Runtime compilation and source generation share the
same lowering rules and generated render implementation.

See [Parser/Design.md](../Parser/Design.md) for the input AST,
[Composition/Design.md](../Composition/Design.md) for input composition,
[GeneratedCode.md](GeneratedCode.md) for output examples, and
[SourceGeneration/Design.md](../SourceGeneration/Design.md) for generator
orchestration and catalog emission.

## Key classes

Requests and rule sets are read-only inputs; registering a rule returns a new
rule set. Document and node lowerers are reusable and stateless. Each operation
creates its own mutable `LoweringContext` for generated names, source mappings,
and access to the caller's optional dependency collector.

| Class | Purpose |
| --- | --- |
| [DocumentLowerer](DocumentLowerer.cs) | Creates the context, implementation holder, and render-method scaffolding; finalizes the syntax tree. |
| [LoweringRequest](LoweringRequest.cs) | Carries the data type and readable properties as Roslyn syntax, generated identity, and output options. |
| [LoweringRequestFactory](LoweringRequest.cs) | Builds requests from runtime reflection or Roslyn symbols, hiding their differences from node lowerers. |
| [LoweringRuleSet](LoweringRuleSet.cs) | Maps each concrete parser node type to its lowering delegate. |
| [LoweringContext](LoweringContext.cs) | Lowers nested blocks, dispatches nodes, and manages state for one operation. |
| [SyntaxLowererBase](Rules/SyntaxLowererBase.cs) | Adapts shared [SyntaxFactoryBase](../SyntaxFactoryBase.cs) construction helpers to the current context and dependency collector. |
| [GeneratedNameAllocator](GeneratedNameAllocator.cs) | Allocates deterministic local names using the configured reserved prefix. |
| [SourceMappingExtensions](SourceMappingExtensions.cs) | Adds source directives that map embedded C# back to its PUG source. |
| [DependencyCollector](../Compilation/DependencyCollector.cs) | Collects type references for a runtime compilation; its lifetime belongs to the caller. |

## Workflow

```mermaid
flowchart TD
    data["Runtime Type or Roslyn ITypeSymbol"] --> factory["LoweringRequestFactory"]
    factory --> request["Read-only LoweringRequest"]
    document["Parsed Document"] --> lowerer["DocumentLowerer"]
    request --> lowerer
    lowerer --> context["Create context and lower the document body"]
    context --> rules["LoweringRuleSet: dispatch each concrete node"]
    rules --> nodes["Node lowerers: emit C# statements"]
    nodes -->|Nested blocks| context
    nodes --> scaffold["Assemble holder and render method"]
    scaffold --> finalize["Finalize formatting and source mappings"]
    finalize --> output["CompilationUnitSyntax"]
```

`Document` and `Block` are structural boundaries. The document lowerer builds the
outer scaffolding; the context walks blocks and dispatches their nodes. Nested
blocks always return through the context, keeping recursion and operation state
in one place.

## Node lowerers

| Lowerer | Responsibility |
| --- | --- |
| [ElementLowerer](Rules/ElementLowerer.cs) | Elements, attributes, and child content. |
| [OutputLowerer](Rules/OutputLowerer.cs) | Output containers and text expressions. |
| [ConditionalLowerer](Rules/ConditionalLowerer.cs) | Conditional branches. |
| [EachLowerer](Rules/EachLowerer.cs) | Iteration and the optional empty-source branch. |
| [CaseLowerer](Rules/CaseLowerer.cs) | Case expressions and sections. |
| [MixinLowerer](Rules/MixinLowerer.cs) | Mixin declarations, calls, and block callbacks. |
| [FilterLowerer](Rules/FilterLowerer.cs) | Filter invocation and content. |
| [SimpleStatementLowerer](Rules/SimpleStatementLowerer.cs) | Doctypes, comments, unbuffered C#, and while loops. |

Registration is explicit and matches exact node types. Duplicate or missing
registrations fail. A new node needs a typed registration in its lowerer; a new
module also needs registration in `LoweringRuleSet.CreateDefault` and focused tests.

## Runtime and source-generation inputs

Both request factories describe the data type and its public readable properties
using `TypeSyntax`. Runtime compilation supplies a `DependencyCollector` for
metadata references. Source generation passes no collector because Roslyn owns
the consuming compilation's references. Independent runtime compilations use
separate collectors; documents targeting one compilation may deliberately share one.

Named templates get deterministic holder names from their normalized logical path
and data type; anonymous runtime templates get random names. Generated parameters
and locals use the configured reserved prefix, defaulting to `__pug_`. Template
identifiers must avoid that prefix; the mixin callback keeps its required name,
`block`. Catalog emission belongs to the source generator.

## Source mapping

Source mapping makes C# compiler diagnostics point to the original PUG expression
or statement. `CSharpSyntax<TSyntax>` carries the Roslyn node and its optional
`SourceSpan` through lexing and parsing. The span covers the embedded C# itself,
excluding surrounding PUG syntax, and retains its originating document through
includes and inheritance.

When inserting embedded C#, node lowerers call `LoweringContext.SetSourceMapping`.
`SourceMappingExtensions` adds enhanced `#line` directives with line and column
bounds and the document's logical name. Reset and hidden directives prevent
following generated code from inheriting that location. Syntax without a span
stays unmapped.

`LoweringRequest.RequiresSerializableOutput` selects how mappings are preserved:

| Output mode | Handling |
| --- | --- |
| Direct syntax tree | Apply mappings immediately and keep the syntax unchanged during finalization. |
| Serializable C# | Temporarily replace mapped syntax with placeholders, format the generated scaffolding, then restore the original mapped nodes. Source generation uses this mode. |

Preserving embedded C# whitespace is essential: formatting `1+   missing` as
`1 + missing` shifts the diagnostic column. Deferred mapping keeps comments,
spacing, and multiline positions intact while allowing generated code to be
formatted.

Runtime compilation reads mapped locations through Roslyn's `GetMappedLineSpan`
and exposes them as PUG source diagnostics. For source-generated output, the
consuming compiler reads the serialized directives directly. Unmapped errors
remain associated with generated code rather than an arbitrary PUG location.
