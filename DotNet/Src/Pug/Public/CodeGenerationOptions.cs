/********************************************************************************
* CodeGenerationOptions.cs                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;

using Microsoft.CodeAnalysis.CSharp;

namespace Pug
{
    using Properties;

    /// <summary>
    /// Configures the C# emitted for templates.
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
        /// Gets or initializes the prefix reserved for generated parameters and local variables.
        /// </summary>
        /// <remarks>
        /// The value is <see langword="null"/> when it has not been initialized. The <see cref="Default"/>
        /// instance initializes it to <c>__pug_</c>. The configured value is prepended verbatim to names such
        /// as <c>request</c>, <c>options</c>, <c>htmlWriter</c>, and allocator-generated locals. Template-authored
        /// C# and data properties must not declare names that begin with the configured prefix.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The assigned value is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException">The assigned value is empty or is not a valid C# identifier prefix.</exception>
        public string? InternalVariableNamePrefix
        {
            get;
            init
            {
                if (value is not { Length: > 0 } || !SyntaxFacts.IsValidIdentifier($"{value}value"))
                    throw new ArgumentException(Resources.CodeGenerationOptions_InvalidInternalVariableNamePrefix, nameof(value));

                field = value;
            }
        }

        /// <summary>
        /// Workaround for https://github.com/dotnet/roslyn/issues/77313
        /// </summary>
        [MemberNotNullWhen(true, nameof(InternalVariableNamePrefix))]
        public virtual bool IsValid => InternalVariableNamePrefix is not null;

        /// <summary>
        /// Gets the default code-generation settings.
        /// </summary>
        public static CodeGenerationOptions Default { get; } = new()
        {
            InternalVariableNamePrefix = DefaultInternalVariableNamePrefix
        };
    }
}
