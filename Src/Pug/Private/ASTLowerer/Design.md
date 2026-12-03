# AST Lowerer Design

The AST lowerer translates a parsed PUG `Document` into C# that implements its
rendering behavior. Runtime compilation and source generation share the same
lowering rules and receive a Roslyn `CompilationUnitSyntax` as the result.

See [Parser/Design.md](../Parser/Design.md) for the input AST,
[Composition/Design.md](../Composition/Design.md) for input composition,
[GeneratedCode.md](GeneratedCode.md) for output examples, and
[SourceGeneration/Design.md](../SourceGeneration/Design.md) for generator
orchestration and catalog emission.

## Key classes

Requests and rule sets are read-only inputs. Document and node lowerers are
stateless and reusable; `LoweringContext` owns the state of one operation.

| Class | Purpose |
| --- | --- |
| [DocumentLowerer](DocumentLowerer.cs) | Coordinates translation of a complete document into a render implementation. |
| [LoweringRequest](LoweringRequest.cs) | Describes the model, template identity, target C# language version, and output requirements. |
| [LoweringRuleSet](LoweringRuleSet.cs) | Associates each supported parser node type with its lowering behavior. |
| [LoweringContext](LoweringContext.cs) | Provides node lowerers with shared services and state for one operation. |
| [SyntaxLowererBase](Rules/SyntaxLowererBase.cs) | Connects node lowerers to common C# construction and dependency services. |
| [GeneratedNameAllocator](GeneratedNameAllocator.cs) | Keeps generated local names consistent and within the reserved naming boundary. |
| [SourceMappingExtensions](SourceMappingExtensions.cs) | Preserves attribution of embedded C# to its PUG source. |
| [DependencyCollector](../Compilation/DependencyCollector.cs) | Collects type references for a runtime compilation; its lifetime belongs to the caller. |

## Workflow

```mermaid
flowchart TD
    data["Runtime model type or Roslyn model symbol"] --> request["LoweringRequest: model and output requirements"]
    document["Parsed Document"] --> lowerer["DocumentLowerer"]
    request --> lowerer
    lowerer --> context["LoweringContext: operation services"]
    rules["LoweringRuleSet: supported constructs"] --> context
    context --> nodes["Node lowerers: translate construct behavior"]
    nodes --> output["C# render implementation with source mappings"]
    output --> runtime["Runtime compiler"]
    output --> generator["Source generator"]
```

`DocumentLowerer` owns the complete output contract. Node lowerers own individual
PUG constructs, using `LoweringContext` for nested content, names, source mapping,
and dependency reporting. The runtime compiler and source generator remain
responsible for compilation and publication.

Each render owns its cancellation token and writer. The shared lowering path
provides the token to output and filters and preserves the original render
failure during cleanup. Reusable generated delegates and rendering options
do not retain invocation tokens.

The input document has already passed parser validation. Lowering translates
that valid structure without repeating source validation.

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

Every supported concrete node type must have exactly one lowering rule.
Duplicate or missing registrations are errors. New parser constructs need a
corresponding lowering behavior before they can participate in the shared pipeline.

## Runtime and source-generation inputs

Each request carries the effective C# language version. Runtime compilation
resolves it in `CompilationOptions`. Source generation reads it from the
consuming project's Roslyn parse options. The version is available to node
lowerers through the lowering context.

Both compilation paths describe the model type and its public readable properties
through `LoweringRequest`, preserving explicitly dynamic property types in both
paths without depending on JSON-specific model types. Runtime compilation supplies a `DependencyCollector` for
metadata references. Source generation passes no collector because Roslyn owns
the consuming compilation's references. Independent runtime compilations use
separate collectors; documents targeting one compilation may deliberately share one.

Named-template identity is deterministic for a normalized logical path and model
type; anonymous runtime templates receive unique identities. Template identifiers
must avoid the configured reserved prefix, which defaults to `__pug_`. The mixin
caller-content name `block` remains part of the template contract. Catalog
publication belongs to the source generator.

## Source mapping

Source mapping makes C# compiler diagnostics point to the original PUG expression
or statement. Locations supplied by lexing and parsing identify the embedded C#
itself, excluding surrounding PUG syntax, and retain the originating document
through includes and inheritance.

Lowering supports two output contracts:

| Output mode | Requirement |
| --- | --- |
| Direct syntax tree | Runtime compilation must be able to resolve mapped locations from the returned Roslyn tree. |
| Serializable C# | Source generation must preserve those locations when C# is written as text and compiled by the consumer. |

Embedded C# spacing, comments, and multiline positions must survive output
formatting because they determine diagnostic columns. For example, changing
`1+   missing` to `1 + missing` moves the reported position of `missing`.

Runtime compilation exposes mapped errors as PUG source diagnostics; the consumer's
compiler reports them for source-generated output. Errors without a source mapping
remain associated with generated code. A mapping must never attribute unrelated
generated code to a PUG expression.
