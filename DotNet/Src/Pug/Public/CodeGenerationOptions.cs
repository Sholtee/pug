/********************************************************************************
* CodeGenerationOptions.cs                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis.CSharp;

namespace Pug
{
    using Properties;

    /// <summary>
    /// Configures template expansion and the C# emitted for templates.
    /// </summary>
    /// <remarks>
    /// Runtime compilers snapshot these settings when they are constructed. For source generation,
    /// set the corresponding MSBuild properties in the consuming project.
    /// </remarks>
    public record CodeGenerationOptions
    {
        /// <summary>
        /// The default prefix reserved for generated parameters and local variables. It is <c>__pug_</c>.
        /// </summary>
        public const string DefaultInternalVariableNamePrefix = "__pug_";

        /// <summary>
        /// The default token limit for block operations in one inheritance chain.
        /// </summary>
        public const int DefaultMaxInheritanceExpansionTokens = 10_000;

        /// <summary>
        /// Gets or initializes the prefix reserved for generated parameters and local variables.
        /// </summary>
        /// <remarks>
        /// The default is <see cref="DefaultInternalVariableNamePrefix"/>. The configured value is
        /// prepended verbatim to names such as <c>request</c>, <c>options</c>, <c>htmlWriter</c>, and
        /// allocator-generated locals. Template-authored C# and data properties must not declare names
        /// that begin with the configured prefix.
        /// </remarks>
        /// <example><code>CodeGenerationOptions options = new() { InternalVariableNamePrefix = "_custom_" };</code></example>
        /// <exception cref="ArgumentException">The assigned value is <see langword="null"/>, empty, or an invalid C# identifier prefix.</exception>
        public string InternalVariableNamePrefix
        {
            get;
            init
            {
                if (value is not { Length: > 0 } || !SyntaxFacts.IsValidIdentifier($"{value}value"))
                    throw new ArgumentException(Resources.CodeGenerationOptions_InvalidInternalVariableNamePrefix, nameof(value));

                field = value;
            }
        } = DefaultInternalVariableNamePrefix;

        /// <summary>
        /// Gets the cumulative token limit for block operations in each inheritance chain.
        /// </summary>
        /// <remarks>
        /// The default is <see cref="DefaultMaxInheritanceExpansionTokens"/>. Each replacement, append,
        /// or prepend counts its body, including indentation tokens, once per matching block. The original
        /// layout costs nothing. Replacing previously inserted content does not restore the budget.
        /// Zero allows only empty operations. Exceeding the limit reports
        /// <see cref="DiagnosticCode.InheritanceExpansionLimitExceeded"/>.
        /// </remarks>
        /// <example><code>CodeGenerationOptions options = new() { MaxInheritanceExpansionTokens = 20_000 };</code></example>
        /// <exception cref="ArgumentOutOfRangeException">The assigned value is negative.</exception>
        public int MaxInheritanceExpansionTokens
        {
            get;
            init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        } = DefaultMaxInheritanceExpansionTokens;

        /// <summary>
        /// Gets the default code-generation settings.
        /// </summary>
        public static CodeGenerationOptions Default { get; } = new();
    }
}
