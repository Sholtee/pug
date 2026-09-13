# AST Lowerer Design

## Purpose

The AST lowerer converts a parsed PUG document into a Roslyn C# syntax tree. Like tokenization and node parsing, it uses separate modules:

- `DocumentLowerer` combines rules and per-operation context, and creates document-wide C# scaffolding.
- `LoweringRuleSet` dispatches concrete parser nodes to registered lowerers.
- Concrete lowerers generate C# for related node types.
- `LoweringContext` holds per-operation mutable state, including an optional runtime `DependencyCollector`, and lowers nested blocks.
- `SyntaxLowererBase` provides shared Roslyn construction helpers.

See [GeneratedCode.md](GeneratedCode.md) for generated syntax and behavior.

See [SourceGeneration/Design.md](../SourceGeneration/Design.md) for source-generator orchestration and catalog emission.

## Design goals

- Keep each PUG construct's lowering logic isolated and independently testable.
- Explicitly register supported nodes.
- Keep orchestration, per-operation state, and syntax construction separate.
- Reuse Roslyn construction code without passing a separate helper object through every call.
- Support data types from runtime reflection and source generators.
- Keep statement order, generated names, and type-reference collection deterministic.
- Collect metadata references only for runtime compilations.

## High-level flow

```text
Document
   |
   v
DocumentLowerer              Owns the selected rule set and creates the C# scaffolding
   |
   `-- LoweringContext       Holds state for this operation and lowers nested blocks
          |
          +-- LoweringRuleSet
          |      |
          |      `-- ElementLowerer, OutputLowerer, CaseLowerer, ...
          |
          +-- DependencyCollector?
          |
          `-- GeneratedNameAllocator
   |
   v
CompilationUnitSyntax
```

`Document` and `Block` are structural inputs, not registered node rules. `DocumentLowerer` handles the document boundary; `LoweringContext` iterates blocks and dispatches each `Node`.

## Lowering request

`LoweringRequest` holds immutable caller inputs outside the parsed document.

```csharp
internal sealed record LoweringRequest
{
    public static LoweringRequest CreateForRuntime(Type dataType, string? documentName, DependencyCollector dependencyCollector, bool requiresSerializableOutput = false);

    public static LoweringRequest CreateForSourceGeneration(ITypeSymbol dataType, string documentName);

    public IReadOnlyDictionary<string, TypeSyntax> DataProperties { get; }

    public CodeGenerationOptions CodeGeneration { get; }

    public TypeSyntax DataType { get; }

    public string GeneratedTypeName { get; }

    public bool RequiresSerializableOutput { get; }
}
```

The name `DataType` follows parser properties such as `ExpressionSyntax Value` and `ExpressionSyntax Items`.

The factories retain metadata for public readable instance properties and expose types as `TypeSyntax` to lowerers:

- Runtime compilation creates a `DependencyCollector` and calls `CreateForRuntime`. The factory reflects data properties, converts reflection-backed `Type` values to fully qualified syntax, and registers them with the collector.
- Symbol-backed callers use `CreateForSourceGeneration` without a `DependencyCollector`. See the [source-generation requirements](../SourceGeneration/Design.md#lowering-request).

Generated holder naming:

- Holders are internal to the consuming assembly, in namespace `Pug.Generated`.
- A stable identity produces a deterministic `Template_<hash>` name. Hashing both the identity and `DataType` avoids collisions between data contracts for the same template.
- Runtime identity comes from the `SourceDocument` logical name, with normalized path separators and Unicode. The machine-specific physical path is used only for I/O. Anonymous documents have no logical name and receive a random `Template_<guid>` name.
- `TemplatePath` retains the normalized logical name for `TemplateSourceAttribute`. Anonymous runtime templates omit source metadata.

Deterministic names use SHA-256 over the normalized identity's UTF-8 bytes, a null separator, and normalized `DataType` syntax. The first 128 bits become 32 uppercase hexadecimal characters. Random runtime names use the same format for a new GUID.

## Document-lowering entry point

`DocumentLowerer` composes the internal lowering subsystem and exposes its public entry point. Its parameterless constructor reuses one immutable default rule set. Its primary constructor accepts alternative rules for focused tests or explicit composition. Each operation receives an optional `DependencyCollector`; the lowerer does not retain it.

```csharp
internal sealed class DocumentLowerer(LoweringRuleSet rules) : SyntaxLowererBase
{
    private static readonly LoweringRuleSet s_defaultRules = LoweringRuleSet.CreateDefault();

    public DocumentLowerer() : this(s_defaultRules)
    {
    }

    public CompilationUnitSyntax Lower(Document document, LoweringRequest request, DependencyCollector? dependencyCollector = null)
    {
        LoweringContext context = new(rules, request, dependencyCollector);
        return CreateCompilationUnit(document, context);
    }
}
```

`DocumentLowerer` neither switches over node types nor builds elements, loops, filters, or mixins.

## Dependency-collector ownership

`DependencyCollector` collects runtime metadata references. Source generation does not need it because Roslyn manages the consuming compilation's references. Its lifetime is independent of `DocumentLowerer` and `Document`:

- The usual one-document/one-compilation flow passes a fresh context to one `Lower` call.
- Documents share a context only when intentionally emitted into one compilation with a shared reference set.
- Reusing a `DocumentLowerer` must not make independent documents share a context.
- Source generation passes `null`, producing the same type syntax without collecting runtime references.

This prevents reference leaks between unrelated outputs and allows safe reuse of stateless lowerers and rules.

## Syntax lowerer base

`SyntaxLowererBase` is a stateless internal base class for concrete lowerers.

It provides only reusable Roslyn operations:

- Converting reflection types to fully qualified `TypeSyntax` values.
- Registering reflection types through `DependencyCollector` when one is present.
- Creating supported literal expressions.
- Creating generated C# attributes.
- Creating object expressions with constructor arguments and initializers.
- Qualifying generated names.

```csharp
internal abstract class SyntaxLowererBase
{
    public static TypeSyntax CreateType(DependencyCollector? dependencyCollector, Type type);

    protected static TypeSyntax CreateType(LoweringContext context, Type type);

    protected static TypeSyntax CreateType(LoweringContext context, Type type, params IReadOnlyList<TypeSyntax> typeArguments);

    protected static ExpressionSyntax CreateLiteral(LoweringContext context, object? value);

    protected static AttributeSyntax CreateAttribute(LoweringContext context, Type type, IReadOnlyCollection<object?>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null);

    protected static ObjectCreationExpressionSyntax CreateObject(LoweringContext context, Type type, IReadOnlyCollection<ExpressionSyntax>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null);
}
```

Concrete lowerers inherit and call these helpers directly with the current `LoweringContext`. The generic type overload fills the reflection type's directly declared generic parameters with caller-supplied Roslyn syntax.

All type helpers share conversion and optional reference-registration logic. `LoweringRequest.CreateForRuntime` calls the public static `DependencyCollector` overload directly. Type construction needs no context, and `LoweringContext` holds no separate syntax-factory instance.

Construct-specific helpers belong in their lowerers: attribute-item creation in `ElementLowerer`, and mixin callback creation in `MixinLowerer`.

## Lowering rule set

`LoweringRuleSet` maps each concrete `Node` type to a typed lowering delegate.

```csharp
internal delegate void LowerNodeDelegate<in TNode>(TNode node, LoweringContext context, IList<StatementSyntax> output) where TNode : Node;

internal interface ILoweringRuleRegistrar
{
    LoweringRuleSet Register(LoweringRuleSet rules);
}
```

Conceptual API:

```csharp
internal sealed class LoweringRuleSet
{
    public LoweringRuleSet Register<TLowerer>() where TLowerer : ILoweringRuleRegistrar, new();

    public LoweringRuleSet Register<TNode>(LowerNodeDelegate<TNode> lower) where TNode : Node;

    public void Lower(Node node, LoweringContext context, IList<StatementSyntax> output);

    public static LoweringRuleSet CreateDefault();
}
```

Registration and dispatch rules:

- Registration is explicit and needs no reflection.
- Lowerers implement `ILoweringRuleRegistrar` and expose a public parameterless constructor for `Register<TLowerer>()`.
- Registration returns a new `ImmutableDictionary`-backed rule set without changing the original.
- Immutable rule sets allow concurrent registration and dispatch.
- Each concrete node type has exactly one registration.
- Duplicate registration fails during default rule-set construction.
- Dispatch matches the exact runtime node type, with no base-node fallback.
- Missing registrations produce an internal lowering error with the node type and source span.
- Caller-visible exception text belongs in `Resources.resx`.

Each rule set retains its delegates and their lowerer instances for its lifetime. These lowerers are stateless and retain no `DependencyCollector`.

### Default registrations

`CreateDefault` explicitly constructs and registers every lowering module:

```csharp
public static LoweringRuleSet CreateDefault() => new LoweringRuleSet()
    .Register<CaseLowerer>()
    .Register<ConditionalLowerer>()
    .Register<EachLowerer>()
    .Register<ElementLowerer>()
    .Register<FilterLowerer>()
    .Register<MixinLowerer>()
    .Register<OutputLowerer>()
    .Register<SimpleStatementLowerer>();
```

Dispatch uses exact node types, so registration order has no effect. The fixed order makes composition easy to review.

Default mappings:

| Registered node | Owning lowerer |
| --- | --- |
| `CaseNode` | `CaseLowerer` |
| `ConditionalNode` | `ConditionalLowerer` |
| `EachNode` | `EachLowerer` |
| `ElementNode` | `ElementLowerer` |
| `FilterNode` | `FilterLowerer` |
| `MixinDeclarationNode` | `MixinLowerer` |
| `MixinCallNode` | `MixinLowerer` |
| `MixinBlockNode` | `MixinLowerer` |
| `OutputNode` | `OutputLowerer` |
| `TextNode` | `OutputLowerer` |
| `DoctypeNode` | `SimpleStatementLowerer` |
| `CommentNode` | `SimpleStatementLowerer` |
| `CodeNode` | `SimpleStatementLowerer` |
| `WhileNode` | `SimpleStatementLowerer` |

A lowerer with multiple node types registers an overload for each concrete type:

```csharp
internal sealed class OutputLowerer : SyntaxLowererBase, ILoweringRuleRegistrar
{
    public LoweringRuleSet Register(LoweringRuleSet rules) =>
        rules
            .Register<OutputNode>(Lower)
            .Register<TextNode>(Lower);

    private void Lower(OutputNode node, LoweringContext context, IList<StatementSyntax> output)
    {
        // Lower the output container.
    }

    private void Lower(TextNode node, LoweringContext context, IList<StatementSyntax> output)
    {
        // Lower one text expression.
    }
}
```

Each new concrete parser node needs one typed registration in its lowerer. A new lowering module also needs one construction call in `CreateDefault`.

## Lowering context

Each lowering operation creates a `LoweringContext`, keeping mutable lowering and compilation state separate from reusable lowerers.

Responsibilities:

- Dispatching nodes through `LoweringRuleSet`.
- Recursively lowering a `Block` into statements or a C# `BlockSyntax`.
- Allocating identifiers with the configured reserved prefix and deterministic suffixes, such as `__pug_entry_0` and `__pug_hasValues_0` with the default settings.
- Providing stable expressions for generated variables such as `__pug_output`, `__pug_htmlWriter`, and `__pug_options` with the default settings.
- Carrying the current `LoweringRequest`.
- Carrying the optional `DependencyCollector` for runtime metadata references.
- Applying source mappings to embedded C# and finalizing serializable syntax without reformatting mapped code.

Conceptual API:

```csharp
internal sealed class LoweringContext
{
    public LoweringContext(LoweringRuleSet rules, LoweringRequest request, DependencyCollector? dependencyCollector);

    public void Lower(Block block, IList<StatementSyntax> output);

    public SyntaxList<StatementSyntax> Lower(Block block);

    public BlockSyntax LowerAsBlock(Block block);

    public ExpressionSyntax SetSourceMapping(CSharpSyntax<ExpressionSyntax> syntax);

    public StatementSyntax SetSourceMapping(CSharpSyntax<StatementSyntax> syntax);

    public CompilationUnitSyntax FinalizeUnit(CompilationUnitSyntax unit);

    public ExpressionSyntax HtmlWriter { get; }

    public ExpressionSyntax Options { get; }

    public ExpressionSyntax Output { get; }

    public LoweringRequest Request { get; }

    public DependencyCollector? DependencyCollector { get; }

    public GeneratedNameAllocator Names { get; }
}
```

Lowerers lower child blocks through this context, never by calling other lowerers directly. This centralizes recursive dispatch, generated names, and source mapping.

Generated parameters and locals use the configured reserved prefix, which defaults to `__pug_`.
Template identifiers and data-property names must avoid the selected prefix. The mixin callback
keeps its required name, `block`. The allocator uses per-prefix counters without
inspecting or renaming user identifiers.

## Source mapping

Source mapping points C# compiler diagnostics to embedded C# in the PUG document. Each mapping covers one user-authored expression or statement, not its enclosing token or node. PUG syntax such as `=`, `if`, attribute separators, and indentation therefore cannot shift the reported C# column.

### Span ownership and propagation

`CSharpSyntax<TSyntax>` pairs a Roslyn node with an optional `SourceSpan`. The span stores its `SourceDocument`, first position, and position just after the syntax. Locations are one-based, matching public `SourceLocation` values and Roslyn's enhanced `#line` coordinates.

The component that knows the exact C# boundary creates the span:

- `ExpressionReader` uses Roslyn's parsed `SpanStart` and `Span.End`, then trims outer syntax whitespace without changing the span. Before parsing, same-width whitespace replaces PUG's backtick continuation marker to keep later-line offsets aligned.
- `UnbufferedCodeToken` parses a temporary C# block, subtracting the parser-only wrapper from each statement span. Statements receive separate mappings, even within one token.
- Lexer tokens and parser nodes pass `CSharpSyntax<TSyntax>` unchanged, without rebuilding spans from their larger ranges.

Included and inherited expressions retain their original `SourceDocument`. One lowered compilation unit can therefore map expressions to different logical files.

### Lowering boundary

Lowerers call `LoweringContext.SetSourceMapping` only when inserting user-authored C# into generated syntax:

| Lowerer | Mapped syntax |
| --- | --- |
| `OutputLowerer` | Rendered and interpolated output expressions |
| `ElementLowerer` | Element-name, attribute-value, and attribute-spread expressions |
| `ConditionalLowerer` | `if`, `unless`, and `else if` conditions |
| `EachLowerer` | The enumerated-items expression |
| `CaseLowerer` | The switch expression and non-default case labels |
| `FilterLowerer` | Filter arguments and expressions embedded in filter content |
| `MixinLowerer` | Parameter-default and call-argument expressions |
| `SimpleStatementLowerer` | Individual unbuffered C# statements and `while` conditions |

Syntax without a `SourceSpan` has no source mapping. `SetSourceMapping` leaves it unchanged rather than assigning the surrounding PUG node's location.

### Directive form and isolation

`SourceMappingExtensions.WithSourceMapping` wraps a mapped node in structured directive trivia. Serialized form:

```csharp
#line (6, 12) - (6, 17) "Layout.pug"
Title
#line default
#line hidden
```

The line-span form includes line and column bounds and supports multiline expressions. The opening directive starts a generated line; the node keeps its comments, whitespace, and multiline indentation. `#line default` ends the span; `#line hidden` prevents later generated syntax from inheriting its PUG location.

The path uses `SourceDocument.Name`, not machine-specific `FilePath`; a missing document uses `<anonymous>`. Characters that could end or corrupt the directive are percent-encoded. Backslashes stay literal because `#line` file names do not use C# string escapes.

### Direct and serializable output

`LoweringRequest.RequiresSerializableOutput` selects between two equivalent mapping paths:

| Output path | Mapping behavior |
| --- | --- |
| Direct syntax tree | `SetSourceMapping` immediately returns the mapped node. `FinalizeUnit` returns the compilation unit unchanged, so neither generated nor user-authored syntax is normalized. |
| Serializable C# text | Mapping is deferred while generated scaffolding is normalized, then the original mapped nodes are restored before serialization. Source generation always uses this path. |

Deferral protects embedded C# from `NormalizeWhitespace`. For example, normalizing `1+   missing` moves `missing` one column left, making compiler diagnostics disagree with the PUG source.

For serializable output, `SetSourceMapping` stores the fully mapped node under a unique `SyntaxAnnotation`. It returns an annotated placeholder: an identifier for an expression, or an empty statement for a statement.

Each occurrence gets a separate annotation, even for repeated syntax values. The placeholder keeps the node's outer trivia so formatting preserves directive boundaries and adjacent generated-token indentation.

When deferred mappings exist, `FinalizeUnit`:

1. Prepends `#line hidden` to hide scaffolding before the first mapped node.
2. Normalizes the compilation unit with placeholders, using `\n` line endings.
3. Restores each stored, unnormalized mapped node in place of its placeholder.
4. Removes horizontal whitespace trivia before line breaks, preserving whitespace inside user syntax and string literals.

For serializable output without mappings, finalization only normalizes the generated unit; no directives are needed.

### Diagnostic consumption

Runtime compilation reads errors through `Diagnostic.Location.GetMappedLineSpan()`. `Compiler` adds one to Roslyn's zero-based coordinates to create a public `SourceLocation`. The mapped path becomes the diagnostic's logical `SourceDocument` name.

With at least one mapped error, `Compiler` exposes those errors as `SourceDiagnostic` entries in a `SourceException`, with the complete `CompilationException` as its inner exception. Without a valid mapped path, the failure remains a `CompilationException` for generated or unmapped code; no arbitrary PUG location is assigned.

For source-generated output, the consuming Roslyn compilation reads the same serialized directives directly.

Focused tests cover span calculation, continuation and multiline alignment, per-statement unbuffered-code spans, directive/path escaping, trivia preservation, placeholder restoration, hidden generated code, and no-mapping paths.

End-to-end compilation tests check exact one-based positions at every mapping point above. Generated-source snapshots check that composed templates retain each contributing document's logical name.

## Concrete lowerers

Lowerers group related syntax, following the parser layout without needing one class per small node type.

| Lowerer | Primary inputs |
| --- | --- |
| `ElementLowerer` | `ElementNode` and its attribute items |
| `OutputLowerer` | `OutputNode`, `TextNode` |
| `ConditionalLowerer` | `ConditionalNode` and its branches |
| `EachLowerer` | `EachNode` and its optional empty-source body |
| `CaseLowerer` | `CaseNode` and its sections |
| `MixinLowerer` | `MixinDeclarationNode`, `MixinCallNode`, `MixinBlockNode` |
| `FilterLowerer` | `FilterNode` and filter arguments |
| `SimpleStatementLowerer` | Doctype, comment, code, while, and other simple statements |

Each stateless lowerer inherits `SyntaxLowererBase`, registers its nodes, and generates their C#:

```csharp
internal sealed class ElementLowerer : SyntaxLowererBase, ILoweringRuleRegistrar
{
    public LoweringRuleSet Register(LoweringRuleSet rules) => rules.Register<ElementNode>(Lower);

    private void Lower(ElementNode node, LoweringContext context, IList<StatementSyntax> output)
    {
        output.Add(CreateStartElement(node, context));
        LowerAttributes(node.Attributes, context, output);
        if (node.Body.Nodes.Count > 0)
            output.Add(context.LowerAsBlock(node.Body));
        output.Add(CreateEndElement(node, context));
    }

    private StatementSyntax CreateStartElement(ElementNode node, LoweringContext context)
    {
        // Element-specific Roslyn construction.
    }

    private void LowerAttributes(IReadOnlyList<ElementAttributeItem> attributes, LoweringContext context, IList<StatementSyntax> output)
    {
        // Attribute-specific Roslyn construction using
        // CreateObject(context, ...), CreateLiteral(context, ...), etc.
    }
}
```

Structures outside top-level `Node` instances remain internal to their lowerer, including `ElementAttributeItem`, `ConditionalBranch`, and `CaseSection`.

## Document lowering

`DocumentLowerer` is immutable and inherits `SyntaxLowererBase` to construct C#. It selects rules for each per-operation `LoweringContext` but is not part of the rule set.

It produces document-wide output:

- The warning-disable pragma.
- Sorted template `using` directives.
- The generated type and render-method declaration.
- The request-selected generated holder type name.
- `HtmlWriter` initialization.
- Locals exposing public readable data properties.
- Lowering the document body through `LoweringContext`.

Target differences beyond `DataType` may later need more `LoweringRequest` properties. Node lowerers should remain independent of runtime compilation and source generation.

`DocumentLowerer` emits only the implementation holder and render method, with no catalog options or generator-only behavior. The [source-generation orchestration layer](../SourceGeneration/Design.md#catalog-emission) emits catalogs.

## Runtime data types

`LoweringRequest.DataType` and the name-to-type `DataProperties` map use target-neutral syntax, hiding the data type's origin from lowerers. The optional `DependencyCollector` tracks runtime types introduced by generated syntax within one emitted runtime compilation.

For runtime compilation:

```text
DependencyCollector + System.Type
   -> LoweringRequest.CreateForRuntime
   -> SyntaxLowererBase.CreateType(DependencyCollector, Type)
   -> TypeSyntax + reference registration in that collector
   -> deterministic document-backed name or random anonymous-runtime name
   -> DocumentLowerer.Lower(..., DependencyCollector)
```

See the [source-generation design](../SourceGeneration/Design.md#high-level-flow) for the symbol-backed flow.

The public static `SyntaxLowererBase.CreateType` overload handles reflection type conversion and optional reference tracking for requests and lowerers. The stateless internal base needs no separate converter type.

## Suggested file layout

```text
Private/ASTLowerer/
|-- Design.md
|-- GeneratedCode.md
|-- DocumentLowerer.cs
|-- LoweringContext.cs
|-- LoweringRequest.cs
|-- LoweringRuleSet.cs
|-- GeneratedNameAllocator.cs
|-- SyntaxLowererBase.cs
`-- Rules/
    |-- CaseLowerer.cs
    |-- ConditionalLowerer.cs
    |-- EachLowerer.cs
    |-- ElementLowerer.cs
    |-- FilterLowerer.cs
    |-- MixinLowerer.cs
    |-- OutputLowerer.cs
    `-- SimpleStatementLowerer.cs
```

Update the repository directory tree only when this directory is renamed or repurposed; individual implementation files need no entries.

## Verification strategy

Test lowering at three levels:

1. `SyntaxLowererBase`: type, literal, attribute, and object construction, evolving from `SyntaxFactoryBaseTests`. `LoweringRequest` tests cover reflection-backed construction and reference registration.
2. Every concrete lowerer: include empty output (silent comments) and multi-statement output (elements and `each`/`else`).
3. End-to-end snapshots and compilation: lower complete `Document` values, normalize the C#, and verify Roslyn compilation.

A `LoweringRuleSet` coverage test should verify exactly one default registration per concrete parser `Node`.

Lifetime tests should verify that independent runtime operations keep references separate, while documents targeting one runtime compilation accumulate references in an explicitly shared context. See the [source-generation design](../SourceGeneration/Design.md#verification-strategy) for generator tests.

## Implementation order

1. Rename and reshape `SyntaxFactoryBase` as stateless `SyntaxLowererBase`, preserving syntax-construction behavior.
2. Add `LoweringRequest`, `LoweringContext`, and `LoweringRuleSet`.
3. Implement simple statement and output lowerers.
4. Implement element and attribute lowering.
5. Implement conditionals, loops, and case statements.
6. Implement filters and mixins.
7. Implement document scaffolding, collision-resistant holder naming, and both data-type input paths.
8. Add complete rule-registration coverage and end-to-end compilation tests.
