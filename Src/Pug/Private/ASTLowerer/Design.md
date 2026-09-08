# AST Lowerer Design

## Purpose

The AST lowerer converts the parsed PUG document into a Roslyn C# syntax tree. Its structure follows the same modular approach used by tokenization and node parsing:

- `DocumentLowerer` composes the rule set and per-operation context while creating the document-wide C# scaffolding.
- `LoweringRuleSet` dispatches concrete parser nodes to registered lowerers.
- Concrete lowerers own the C# generation for related node types.
- `LoweringContext` holds mutable state, including an optional runtime `CompilationContext`, for one lowering operation and provides recursive block lowering.
- `SyntaxLowererBase` supplies the shared Roslyn construction helpers.

The generated syntax and its intended behavior are documented in [GeneratedCode.md](GeneratedCode.md).

Source-generator orchestration and catalog emission are documented in [SourceGeneration/Design.md](../SourceGeneration/Design.md).

## Design goals

- Keep each PUG construct's lowering logic isolated and independently testable.
- Make the supported node set explicit through registration.
- Keep orchestration, per-operation state, and syntax construction separate.
- Reuse common Roslyn construction code without introducing a detached helper object passed through every lowering call.
- Support data types obtained either from runtime reflection or from a source generator.
- Preserve deterministic statement ordering, name generation, and type-reference collection.
- Scope metadata-reference collection to runtime compilations without requiring it during source generation.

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
          +-- CompilationContext?
          |
          `-- GeneratedNameAllocator
   |
   v
CompilationUnitSyntax
```

`Document` and `Block` are structural inputs and are not registered as ordinary node rules. `DocumentLowerer` handles the document boundary, while `LoweringContext` iterates blocks and dispatches each contained `Node`.

## Lowering request

`LoweringRequest` contains immutable information supplied by the caller that is not part of the parsed document.

```csharp
internal sealed record LoweringRequest
{
    public static LoweringRequest CreateForRuntime(Type dataType, CompilationContext? compilationContext = null, SourceDocument? document = null);

    public static LoweringRequest CreateForSourceGeneration(INamedTypeSymbol dataType, string stableIdentity);

    public IReadOnlyDictionary<string, TypeSyntax> DataProperties { get; }

    public TypeSyntax DataType { get; }

    public string GeneratedTypeName { get; }
}
```

The property is named `DataType`, following existing parser model properties such as `ExpressionSyntax Value` and `ExpressionSyntax Items`.

The factories retain enough type metadata to determine the public readable instance properties while exposing a common `TypeSyntax` boundary to lowerers:

- Runtime compilation creates a `CompilationContext` and constructs the request through `CreateForRuntime`. The factory reflects the data properties, converts its reflection-backed `Type` values to fully qualified syntax, and registers them through that context.
- Symbol-backed callers use `CreateForSourceGeneration` without a `CompilationContext`; the caller requirements are documented in the [source-generation design](../SourceGeneration/Design.md#lowering-request).

Generated holder names use the following policy:

- Every generated implementation holder belongs to the `Pug.Generated` namespace and is internal to its consuming assembly.
- A stable identity produces a deterministic `Template_<hash>` name. The hash includes both the identity and `DataType`, preventing the same template compiled against different data contracts from colliding.
- Runtime compilation derives its stable identity from the associated `SourceDocument` logical name. Path separators and Unicode are normalized, while the machine-specific physical path is used only for I/O. A document without a logical name is anonymous and receives a random `Template_<guid>` name.
- The normalized logical name is retained as `TemplatePath` so named implementation holders can expose their source through `TemplateSourceAttribute`. Anonymous runtime templates omit source metadata.

Deterministic names normalize identity path separators and Unicode, then hash its UTF-8 representation, a null separator, and normalized `DataType` syntax with SHA-256. The first 128 bits are rendered as 32 uppercase hexadecimal characters. Random runtime names use the same 32-character representation for a new GUID.

## Document-lowering entry point

`DocumentLowerer` is the composition root and public entry point of the internal lowering subsystem. Its parameterless constructor reuses one immutable default rule set, while its primary constructor accepts an alternative rule set for focused tests or another explicit composition. An optional `CompilationContext` is supplied to each lowering operation instead of being retained by the lowerer.

```csharp
internal sealed class DocumentLowerer(LoweringRuleSet rules) : SyntaxLowererBase
{
    private static readonly LoweringRuleSet s_defaultRules = LoweringRuleSet.CreateDefault();

    public DocumentLowerer() : this(s_defaultRules)
    {
    }

    public CompilationUnitSyntax Lower(Document document, LoweringRequest request, CompilationContext? compilationContext = null)
    {
        LoweringContext context = new(rules, request, compilationContext);
        return CreateCompilationUnit(document, context);
    }
}
```

`DocumentLowerer` does not contain a switch over node types and does not build elements, loops, filters, or mixins itself.

## Compilation-context ownership

`CompilationContext` collects metadata references for runtime compilation. It is optional because source generation emits into a consuming compilation whose references are already managed by Roslyn. Its lifetime is independent of both `DocumentLowerer` and `Document`:

- The usual one-document/one-compilation runtime flow creates a fresh `CompilationContext` and passes it to one `Lower` call.
- Multiple documents share a `CompilationContext` only when they are intentionally emitted into the same compilation and therefore require one accumulated metadata-reference set.
- Independent documents must not share a context merely because the same `DocumentLowerer` instance processes them.
- Source generation passes `null`; lowering still creates the same generated type syntax but does not collect runtime metadata references.

This ownership keeps metadata references from leaking between unrelated outputs and allows the stateless lowerers and rule set to be reused safely.

## Syntax lowerer base

The existing `SyntaxFactoryBase` becomes `SyntaxLowererBase`. The renamed class remains a stateless, inheritance-based implementation detail shared by the concrete lowerers.

It contains only generally reusable Roslyn construction operations:

- Converting reflection types to fully qualified `TypeSyntax` values.
- Registering reflection types through `CompilationContext` when one is present.
- Creating supported literal expressions.
- Creating generated C# attributes.
- Creating object expressions with constructor arguments and initializers.
- Qualifying generated names.

```csharp
internal abstract class SyntaxLowererBase
{
    public static TypeSyntax CreateType(CompilationContext? compilationContext, Type type);

    protected static TypeSyntax CreateType(LoweringContext context, Type type);

    protected static TypeSyntax CreateType(LoweringContext context, Type type, params IReadOnlyList<TypeSyntax> typeArguments);

    protected static ExpressionSyntax CreateLiteral(LoweringContext context, object? value);

    protected static AttributeSyntax CreateAttribute(LoweringContext context, Type type, IReadOnlyCollection<object?>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null);

    protected static ObjectCreationExpressionSyntax CreateObject(LoweringContext context, Type type, IReadOnlyCollection<ExpressionSyntax>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null);
}
```

The concrete lowerers inherit these operations and use them directly while producing the actual generated code. Their type helpers receive the current `LoweringContext`; the generic overload specializes the reflection type's directly declared generic parameters with caller-supplied Roslyn syntax. Both context-backed helpers and the public static overload taking a `CompilationContext` share the same conversion and conditional reference-registration implementation. `LoweringRequest.CreateForRuntime` uses the compilation-context overload directly. Type-syntax construction itself does not depend on the context being present. There is no separate general-purpose syntax-factory instance in `LoweringContext`.

The base should not accumulate helpers that are meaningful to only one PUG construct. For example, attribute-item creation belongs to `ElementLowerer`, and mixin callback creation belongs to `MixinLowerer`.

## Lowering rule set

`LoweringRuleSet` maps each concrete `Node` type to a typed lowering delegate.

```csharp
internal delegate void LowerNode<in TNode>(TNode node, LoweringContext context, IList<StatementSyntax> output) where TNode : Node;

internal interface ILoweringRuleRegistrar
{
    LoweringRuleSet Register(LoweringRuleSet rules);
}
```

Its conceptual API is:

```csharp
internal sealed class LoweringRuleSet
{
    public LoweringRuleSet Register<TLowerer>() where TLowerer : ILoweringRuleRegistrar, new();

    public LoweringRuleSet Register<TNode>(LowerNode<TNode> lower) where TNode : Node;

    public void Lower(Node node, LoweringContext context, IList<StatementSyntax> output);

    public static LoweringRuleSet CreateDefault();
}
```

Registration and dispatch follow these rules:

- Registration is explicit and does not require reflection.
- Concrete lowerers implement `ILoweringRuleRegistrar` and have a public parameterless constructor so they can be composed through `Register<TLowerer>()`.
- Registration returns a new rule set backed by an `ImmutableDictionary`; it never mutates the original rule set.
- Registration and dispatch may run concurrently because every published rule set is immutable.
- Each concrete node type has exactly one registration.
- Duplicate registration fails while the default rule set is being constructed.
- Dispatch uses the exact runtime node type; it does not silently fall back to a base-node handler.
- A missing registration is an internal lowering error reported with the node type and source span.
- Any exception text that can surface to a caller is stored in `Resources.resx`.

Each immutable rule-set instance retains its registered instance delegates, and therefore also retains their concrete lowerer instances for its lifetime. These instances are stateless and do not retain a `CompilationContext`.

### Default registrations

`CreateDefault` explicitly constructs every lowering module and asks it to register its rules:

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

Registration order has no dispatch semantics because rules are selected by the exact concrete node type. The order above is deterministic only to keep the composition easy to review.

The default mappings are:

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

Adding a concrete parser node requires adding exactly one typed registration to its owning lowerer. Adding an entirely new lowering module additionally requires one construction call in `CreateDefault`.

## Lowering context

`LoweringContext` is created once per lowering operation. It separates mutable lowering and compilation state from the reusable lowerer instances.

Its responsibilities include:

- Dispatching nodes through `LoweringRuleSet`.
- Recursively lowering a `Block` into statements or a C# `BlockSyntax`.
- Allocating generated identifiers with the reserved `__` prefix and deterministic suffixes, such as `__entry_0` and `__hasValues_0`.
- Providing stable expressions for generated variables such as `__htmlWriter` and `__options`.
- Carrying the current `LoweringRequest`.
- Carrying the optional `CompilationContext` used for runtime metadata-reference collection.
- Applying source annotations or line mapping consistently if source mapping is introduced.

Its conceptual surface is:

```csharp
internal sealed class LoweringContext
{
    public LoweringContext(LoweringRuleSet rules, LoweringRequest request, CompilationContext? compilationContext);

    public void Lower(Block block, IList<StatementSyntax> output);

    public SyntaxList<StatementSyntax> Lower(Block block);

    public BlockSyntax LowerAsBlock(Block block);

    public ExpressionSyntax HtmlWriter { get; }

    public ExpressionSyntax Options { get; }

    public LoweringRequest Request { get; }

    public CompilationContext? CompilationContext { get; }

    public GeneratedNameAllocator Names { get; }
}
```

Concrete lowerers always lower child blocks through this context. They do not invoke other concrete lowerers directly. This keeps recursive dispatch, generated-name handling, and future source mapping centralized.

All generated implementation parameters and local variables use the reserved
`__` prefix, including the renderer's `__output` parameter. Template identifiers
and data-property names must avoid this prefix. The mixin callback parameter
retains its required name, `block`. The allocator distinguishes generated names
with per-prefix counters; it does not inspect or rename user identifiers.

## Source mapping

Preserve the exact span of embedded C# separately from its enclosing PUG token. `ExpressionToken.ReadExpression` and `UnbufferedCodeToken.ParseStatements` know these boundaries; tokens and parser nodes must carry them through lowering.

`LoweringContext` applies Roslyn line-span directives to user-authored expressions and statements before generated wrappers are added. Generated scaffolding remains under `#line hidden`. Directives use the originating `SourceDocument`, so composed sources retain their identity.

Compilation diagnostics use `Diagnostic.Location.GetMappedLineSpan()`. Convert Roslyn's zero-based positions to the one-based `SourceLocation` API. Diagnostics outside mapped syntax remain unmapped and identify generated-code failures.

Tests cover expressions, attributes, conditions, unbuffered code, multiline input, and composed sources, asserting the mapped document and exact start position.

## Concrete lowerers

Lowerers are grouped by related syntax, mirroring the current parser node layout without requiring one class for every small node type.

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

Each lowerer is stateless, inherits `SyntaxLowererBase`, registers its supported nodes, and contains the actual C# generation for those nodes:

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

Structures that are not top-level `Node` instances remain implementation details of their owning lowerer. Examples include `ElementAttributeItem`, `ConditionalBranch`, and `CaseSection`.

## Document lowering

`DocumentLowerer` is immutable after construction and inherits `SyntaxLowererBase` because it also constructs generated C# syntax. It selects the rule set used by each per-operation `LoweringContext`, but is not itself part of that rule set.

It is responsible for document-wide output:

- The warning-disable pragma.
- Sorted template `using` directives.
- The generated type and render-method declaration.
- The request-selected generated holder type name.
- `HtmlWriter` initialization.
- Locals exposing public readable data properties.
- Lowering the document body through `LoweringContext`.

Target-specific differences that cannot be represented by `DataType` alone may later become additional `LoweringRequest` properties. Node lowerers should remain independent of whether their statements are hosted by runtime compilation or source generation.

`DocumentLowerer` emits only the implementation holder and render method. It does not accept catalog options or contain source-generator-only behavior. Catalog emission belongs to the [source-generation orchestration layer](../SourceGeneration/Design.md#catalog-emission).

## Runtime data types

`LoweringRequest.DataType` and the name-to-type `DataProperties` map use target-neutral syntax metadata, so node and document lowerers do not need to know where the data type originated. When supplied, the separate `CompilationContext` tracks runtime types introduced by generated syntax and is scoped to the emitted runtime compilation.

For runtime compilation:

```text
CompilationContext + System.Type
   -> LoweringRequest.CreateForRuntime
   -> SyntaxLowererBase.CreateType(CompilationContext, Type)
   -> TypeSyntax + reference registration in that CompilationContext
   -> deterministic document-backed name or random anonymous-runtime name
   -> DocumentLowerer.Lower(..., CompilationContext)
```

The corresponding symbol-backed flow is documented in the [source-generation design](../SourceGeneration/Design.md#high-level-flow).

The public static `SyntaxLowererBase.CreateType` overload owns reflection type conversion and optional reference tracking for both the request-construction path and concrete lowerers. A separate converter type is unnecessary because the base is stateless and internal.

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

The repository directory structure documentation should be updated only if the directory is renamed or repurposed; adding the individual implementation files does not require listing each file in the root directory tree.

## Verification strategy

The lowering subsystem should have tests at three levels:

1. `SyntaxLowererBase` tests for type, literal, attribute, and object construction. These evolve from the existing `SyntaxFactoryBaseTests`; `LoweringRequest` tests cover reflection-backed construction and reference registration.
2. Focused tests for every concrete lowerer, including empty output such as silent comments and multi-statement output such as elements and `each`/`else`.
3. End-to-end snapshots and compilation tests that lower complete `Document` values, normalize the resulting C# syntax, and verify that Roslyn can compile it.

`LoweringRuleSet` should also have a coverage test proving that every concrete parser `Node` has exactly one default registration.

Compilation-context lifetime tests should verify that independent runtime lowering operations do not share collected references, while documents intentionally lowered into the same runtime compilation accumulate references in their explicitly shared context. Source-generation verification is covered in the [source-generation design](../SourceGeneration/Design.md#verification-strategy).

## Implementation order

1. Rename and reshape `SyntaxFactoryBase` as a stateless `SyntaxLowererBase` without changing its existing syntax-construction behavior.
2. Add `LoweringRequest`, `LoweringContext`, and `LoweringRuleSet`.
3. Implement simple statement and output lowerers.
4. Implement element and attribute lowering.
5. Implement conditionals, loops, and case statements.
6. Implement filters and mixins.
7. Implement document scaffolding, collision-resistant holder naming, and both data-type input paths.
8. Add complete rule-registration coverage and end-to-end compilation tests.
