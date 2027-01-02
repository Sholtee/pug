# Internal Code Conventions

- Use this guide together with [`.editorconfig`](../.editorconfig) as the coding-style baseline. When nearby code is inconsistent, follow the documented rules.
- Before editing code, check the project's effective language version, including inherited build settings, and choose language features supported by that version.

## File Headers

- Add a header to each hand-authored C#, TypeScript, or JavaScript file, PowerShell script, and GitHub Actions workflow.
- Use the exact filename with its extension, followed by a blank separator and the license line shown below. Keep the borders aligned.
- Omit the `Description` line for test files or when the [source comments](#source-comments) already explain the file's purpose. Otherwise, describe that purpose in one short sentence.
- Preserve third-party notices, including copyright and license text. Skip generated files, test inputs, snapshots, submodules, temporary artifacts, and formats without comment support.

C#, TypeScript, and JavaScript

```csharp
/********************************************************************************
* Diagnostic.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
```

PowerShell

```powershell
#############################################################################
# Run-Tests.ps1                                                             #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Runs the .NET and Node.js tests and collects coverage.       #
#############################################################################
```

GitHub Actions and other files with hash borders

```yaml
#############################################################################
# pr.yml                                                                    #
#                                                                           #
# License: MIT (see LICENSE)                                                #
# Description: Runs tests on pull requests targeting master.                #
#############################################################################
```

## File Format and Namespace Imports

- Use four spaces per C# indentation level, as configured in `.editorconfig`.
- Use block-scoped namespaces.

Arrange namespace imports in this order:

1. Outside the namespace declaration, place `System` and `System.*` imports first, in alphabetical order.
2. After one empty line, place third-party namespace imports in alphabetical order, also outside the namespace declaration.
3. Inside the current namespace declaration, place library namespace imports without the library prefix, indented one level and before type declarations. For example, inside `namespace Pug`, write `using Properties;` rather than `using Pug.Properties;`.

```csharp
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

namespace Pug
{
    using Properties;
}
```

- Apply the same placement rules to `using static` directives, keeping them in a separate group after ordinary imports at the same scope.
- Remove unused `using` directives. `IDE0005` is enforced as a build error.

## Blocks and Spacing

- Place opening and closing braces for multiline blocks on their own lines, aligned with the declaration or control statement. Indent block contents one level.
- Keep simple auto-properties on one line.
- For an `if`, `else`, or loop body containing one simple statement, omit braces and put the statement on the next line, indented one level. Use braces for multiple statements or a substantial multiline body. Judge each branch independently; a braced `if` does not require braces around a simple `else`.
- Use blank lines to separate logical stages within a method, such as setup, traversal, and result construction. Keep an assignment and its immediate return together; do not insert blank lines between every statement.
- Separate member declarations with a blank line, keeping their attributes and XML documentation attached.

## Types, Construction, and Expressions

- Use explicit types for local variables, `foreach` variables, `using` declarations, and newly declared `out` variables. Reserve `var` for types that cannot be named directly, such as anonymous types.
- Use C# type keywords such as `string`, `int`, and `bool` instead of their framework names.
- In block-bodied methods, constructors, local functions, and property accessors, spell out the constructed type, including in returns, assignments, and nested expressions. The only exception is a direct initializer for an explicitly typed local, including a `using` declaration.
- Prefer target-typed `new()` or `new(...)` for those local initializers, field and auto-property initializers, and simple expression-bodied members (`=>`) when the declared type is explicit. Keep the constructed type when it identifies a concrete implementation or improves clarity.
- Prefer collection expressions such as `[]` when the target collection type is known.
- Spell out the type when constructing a call argument or a collection element, including individual `params` arguments and elements in collection initializers or `[...]` expressions. For example, write `new KeyValuePair<string, object?>("id", value)` in each position.

```csharp
List<Token> tokens = [];
LexerState state = new(source, diagnostics, stringBuilderPool, indentationOffset, parseOptions);
```

- Mark fields `readonly` when their references or values do not change after construction.
- Use primary constructors where possible.
- Use expression-bodied members for simple value access, forwarding calls, and single-expression helpers. Use block bodies for operations with multiple steps, branching statements, or resource scopes. Do not compress a sequence of operations into an expression merely to avoid a block.

## Control Flow and Conditions

- Prefer early `return`, `continue`, or `break` statements for failure and boundary cases when they avoid deep nesting of the main operation. Preserve meaningful branch structure where the alternatives perform different operations.
- Use pattern matching for null checks and type tests: `is null`, `is not null`, and `is SomeType value`. Use property patterns such as `is { } value` when a non-null value must also be captured.
- Use a single property pattern when an `if` condition requires multiple properties of the same object to match, as in `if (obj is { IsEnabled: true, Count: > 0 })`.
- Keep short conditions on one line. For multiline conditions, put the control keyword, opening parenthesis, and closing parenthesis on separate lines; indent the condition one level and place continued `&&` or `||` operators at the ends of lines. Preserve grouping parentheses where they clarify precedence.

```csharp
if
(
    _tokens.Position > position &&
    _tokens.Depth == depth &&
    _tokens.AtStatementStart &&
    Current is not (NewlineToken or IndentToken)
)
    break;
```

- In a `switch` statement, indent case labels one level and their statements another level. Separate case groups with a blank line. When a case needs a braced scope, align the braces with its case label, as configured by `csharp_indent_case_contents_when_block`.

## Local Functions

- When a helper has multiple call sites, all within one method, and performs fewer than 10 logical operations, consider declaring it as a local function at the end of that method.
- Prefer `static` when the local function needs at most three input parameters. If a `static` local function would need more than three, a non-static local function can capture locals or parameters from the enclosing method.

## Method Contracts and Failures

- For internal types and helpers, do not add general input validation or defensive null checks unless the code path explicitly requires it. Internal callers are expected to honor method preconditions; keep hot paths lean.
- Keep exception messages concise.
- Store exception message text in `DotNet/Src/Pug/Properties/Resources.resx` and access it through the generated `Resources` properties; do not embed user-visible exception strings in code.

## Try Methods and Results

- Use at most one `out` parameter unless a required signature, such as `Deconstruct`, needs more. Group related outputs in a small, named `readonly record struct`.
- When a method always produces a usable result under its preconditions, return it directly.
- Use the `bool TryXxx(..., out TResult result)` pattern for methods that attempt to produce a value and may normally fail or find no usable value. Do not encode success or failure solely in a nullable return value or an invalid sentinel.
- Return `true` only when the result is usable. Return `false` for expected failure or absence and assign the result on both paths.
- For reference results that are non-null on success, use `[NotNullWhen(true)] out TResult? result` and assign `null` on failure.
- Callers must check the Boolean result before using success outputs and keep it visibly connected to their use.

A legitimate optional value or empty collection is not itself a failure. Defined domain results, such as `SourceReader.Peek` returning a character code or `-1` for end of input, are usable values and do not require the `Try` pattern. Boolean predicates do not need a `Try` prefix.

## API Options and Requests

- Use `XxxOptions` records for reusable settings.
- Use `XxxRequest` readonly structs for per-call data, including cancellation. Keep them small, accounting for embedded value-type models. Consider a class when copying would be costly. Convenience methods may expose a trailing `CancellationToken`.
- Use init-only properties for options and requests.
- Extend through optional properties whose absence preserves existing behavior, including zero-initialized request members. Preserve signatures and construction paths; do not add new `required` members as compatible extensions.
- Define `default(XxxRequest)` behavior: support it or reject it at the public consuming boundary. Default values bypass initialization and validation.
- Document ownership, lifetime, mutation, and concurrency requirements for referenced objects where relevant; immutability is shallow.

## Declaration Layout

- In method, constructor, and delegate declarations, place input parameters first, followed by `out` parameters, with any `CancellationToken` last even when other inputs are optional.
- Keep parameter lists in method and constructor declarations on one line when they contain fewer than five parameters. Break them across multiple lines only when they contain five or more parameters.
- For a multiline declaration, place the opening parenthesis on the line after the name, one parameter per line indented one level, and the closing parenthesis aligned with the opening parenthesis.

## Invocation and Initializer Layout

- Use a multiline argument list for any method or constructor invocation whose arguments contain another invocation, including calls inside lambda arguments, even when the expression would fit on one line.
- Use a multiline argument list when an argument contains an object, collection, or `with` initializer, and expand that initializer across multiple lines, even when the expression would fit on one line.
- Keep short, simple invocations on one line when neither multiline rule applies.
- For a multiline argument list, place the opening parenthesis on its own line immediately after the invoked expression, each argument on its own line indented one level, and the closing parenthesis on its own line aligned with the opening parenthesis. Apply this layout to multiline constructor calls and target-typed `new` expressions as well.

```csharp
results.Add
(
    CreateResult(value)
);
```

- Format nested calls recursively; each nested multiline argument list adds one indentation level. A short expression-bodied lambda may keep its body on one line, while the enclosing invocation still follows the multiline argument rules.
- Do not flatten other nested expressions solely to reduce their line count.
- Keep short initializers and collection expressions on one line unless the invocation-argument rules require multiline layout.
- For multiline object, collection, or `with` initializers, place braces or brackets on their own lines, indent entries one level, and put each member assignment or element on its own line. Format nested calls and initializers at their corresponding indentation levels.

```csharp
TemplateCompiler compiler = new
(
    TestCompilationOptions.Default with
    {
        SourceFactory = sourceFactory.Object
    }
);
```

## Fluent Call Chains

- Always break fluent call chains across multiple lines, even when the entire chain would fit on one line. Put the receiver or initial call on the first line, then each continued `.Method` on its own line, with sibling calls aligned at the same level.
- Indent a chain continuing an inline initializer one level beyond the declaration; align a call following a multiline invocation with that invocation's closing parenthesis.
- Format each call's arguments according to the invocation rules; a short, simple call such as `.Throws(expected)` may keep its arguments on the method's line.
- When the chain ends the statement, keep the closing parenthesis and semicolon together.

```csharp
sourceFactory
    .Setup
    (
        factory => factory(It.IsAny<SourceDocument>())
    )
    .Throws(expected);
```

For NUnit constraint assertions, apply the [test-specific layout](Testing.md#nunit-assertion-layout).

## Naming and Variable Declarations

- Use `c_camelCase` for non-public constants, including constant fields and method-local constants; use `PascalCase` for public constants as part of the public API.
- Use `s_camelCase` for private and internal static fields.
- Use `_camelCase` for private and internal instance fields.
- Use `camelCase` for non-constant local variables.
- In C# and PowerShell, avoid introducing a local variable that is used only once unless it makes the code substantially easier to read.
- When an inline value's purpose is unclear at the call site, you can use a named argument in C# (`Connect(timeoutSeconds: 30)`) or a named parameter in PowerShell (`Connect-Server -TimeoutSeconds 30`).
- Keep constants at the narrowest useful scope: use method scope when only that method uses the constant, and type scope when multiple members use it, derived types share it, or it represents a type-level concept.
- Avoid public fields; expose state through properties where appropriate. Protected and public non-constant fields, when unavoidable, use `PascalCase`.
- Keep fields and local variables in a single declaration when their type and modifiers allow it. For multiline declarations, place the type and modifiers on the first line and one variable per subsequent line:

```csharp
int
    counter = 0,
    result = 0;
```

## Member Organization

Order members within a type from private implementation details toward the inherited and public surface:

1. Private constants.
2. Private fields, with static fields before instance fields.
3. Private static methods and properties.
4. Private instance methods and properties.
5. Protected members, with constructors first.
6. Public members, with constructors first.

- Place other member kinds, such as nested types and delegates, with the matching accessibility group.
- When any private implementation is substantial (roughly more than 25-30 lines), wrap the private section in a `#region Private` block.

## Source Comments

- Focus each type's XML summary on its purpose. For an extension class, identify the type it extends and the task its helpers support. Reserve details of individual operations for member documentation.
- Give nontrivial internal types and helpers concise XML summaries describing their purpose and result. Do not repeat the signature in prose or add boilerplate documentation to obvious implementation details.
- Use remarks for consequential preconditions, ownership, lifetime, or ordering guarantees that callers must understand.
- Place `//` comments next to the code whose rationale they explain. Document non-obvious ordering, invariants, recovery boundaries, and performance constraints; avoid narrating assignments and method calls.
- Keep implementation algorithms and their explanations in source, following the boundary in [Documentation conventions](Documentation.md).

## TypeScript and JavaScript

- Prefer object destructuring (for example, `{ width, height }`) when reading multiple properties from the same object or reusing one property's value. Use direct access such as `object.width` for a single property read.
- Give every `let` and `const` binding an explicit type. Use a TypeScript type annotation in TypeScript.
- Group consecutive declarations that use the same keyword into one statement. Put `let` or `const` on its own line, then indent each binding on a separate line. Separate bindings with commas and end the statement with a semicolon.

```typescript
let
    lineNumber: number = 1,
    lineText: string = "";
```

- Place module-level helper functions after the module's exports. Place nested helper functions at the end of their enclosing block.
