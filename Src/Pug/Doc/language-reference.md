# Language reference

The PUG language follows the indentation-oriented structure of PugJS while
using C# expressions and .NET data types. This reference is organized by
language feature, following the same broad shape as the PugJS language
reference.

| Feature | Contents |
| --- | --- |
| [Tags](tags.md) | Nesting, shorthand, block expansion, dynamic names, and self-closing tags |
| [Attributes](attributes.md) | C# values, classes, styles, Boolean attributes, escaping, and spreads |
| [Plain text](plain-text.md) | Inline, piped, and pipeless text |
| [Interpolation](interpolation.md) | Escaped and trusted values, rendered expressions, and inline tags |
| [Conditionals](conditionals.md) | `if`, `else if`, `else`, and `unless` |
| [Iteration](iteration.md) | Typed `each` bindings, indexes, dictionary keys, empty collections, and `while` |
| [Case](case.md) | C# switch expressions, `when`, `default`, and grouped labels |
| [Code](code.md) | Namespace imports and buffered or unbuffered C# |
| [Comments](comments.md) | Rendered and silent comments |
| [Doctypes](doctype.md) | Declarations, shortcuts, and document-sensitive rendering |
| [Filters](filters.md) | Runtime filters and filtered includes |
| [Includes](includes.md) | Compile-time template composition and source resolution |
| [Template inheritance](inheritance.md) | Layouts and replace, prepend, or append blocks |
| [Mixins](mixins.md) | Typed reusable blocks, calls, and caller content |

For the .NET hosting APIs, see [runtime compilation](compilation.md),
[source-generated templates](source-generation.md), and
[template data and C#](data-and-csharp.md).
