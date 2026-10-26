# Internal Code Conventions

This guide supplements the [repository instructions](../AGENTS.md).

For internal types and helpers, do not add general input validation or defensive null checks unless the code path explicitly requires it. Internal callers are expected to honor method preconditions; keep hot paths lean.

Remove unused `using` directives. `IDE0005` is enforced as a build error.

Keep exception messages concise. Store exception message text in `Src/Pug/Properties/Resources.resx` and access it through the generated `Resources` properties; do not embed user-visible exception strings in code.

Place `CancellationToken` parameters last in method, constructor, and delegate declarations. No other parameter, including optional parameters, may follow a cancellation token.

Place all `out` parameters after other input parameters, except that a `CancellationToken` parameter must still be last.

Use the `bool TryXxx(..., out TResult result)` pattern for methods that attempt to produce a value and may normally fail or find no usable value. Return `true` only when the result is usable; return `false` for the expected failure or absence, assigning every output on both paths. Do not encode success or failure solely in a nullable return value or an invalid sentinel. For reference results that are non-null on success, use `[NotNullWhen(true)] out TResult? result` and assign `null` on failure. Callers must check the Boolean result before using success outputs. Follow the parameter-ordering rules above.

A method that always produces a valid value under its internal preconditions should return that value directly. A legitimate optional value or empty collection is not itself a failure. Defined domain results, such as `SourceReader.Peek` returning a character code or `-1` for end of input, are usable values and do not require the `Try` pattern. Boolean predicates do not need a `Try` prefix.

Keep parameter lists in method and constructor declarations on one line when they contain fewer than five parameters. Break a declaration's parameter list across multiple lines only when it contains five or more parameters.

Keep short method invocations on one line. When an invocation's argument list is split across multiple lines, place the opening parenthesis on its own line immediately after the invoked expression, place each argument on its own line indented one level, and place the closing parenthesis on its own line aligned with the opening parenthesis.

For example:

```csharp
Assert.That
(
    actual,
    Is.EqualTo(expected)
);
```

Use primary constructors where possible.

Use these member naming conventions:

- Non-public constants, including constant fields and method-local constants, use `c_camelCase`; public constants use `PascalCase` as part of the public API.
- Private and internal static fields use `s_camelCase`.
- Private and internal instance fields use `_camelCase`.

Non-constant local variables use `camelCase`. Keep constants at the narrowest useful scope: place a constant in a method when only that method uses it, and promote it to a type-level constant when multiple members use it, derived types share it, or it represents a type-level concept. Avoid public fields; expose state through properties where appropriate. Protected and public non-constant fields, when unavoidable, use `PascalCase`.

Keep fields and local variables in a single declaration when their type and modifiers allow them to be declared together; do not spread them across separate declarations. When the declaration spans multiple lines, place the type and modifiers on the first line and list one variable per subsequent line.

Order members within a type from private implementation details toward the inherited and public surface:

1. Private constants.
2. Private fields, with static fields before instance fields.
3. Private static methods and properties.
4. Private instance methods and properties.
5. Protected members, with constructors first.
6. Public members, with constructors first.

Place other member kinds, such as nested types and delegates, with the matching accessibility group. When any private implementation is substantial (roughly more than 15-20 lines), wrap the private section in a `#region Private` block.
