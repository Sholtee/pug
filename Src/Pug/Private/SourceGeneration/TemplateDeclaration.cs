/********************************************************************************
* TemplateDeclaration.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Pug.SourceGeneration
{
    using Properties;

    /// <summary>
    /// Captures one assembly declaration with structural equality for incremental generation.
    /// </summary>
    internal sealed record TemplateDeclaration(ITypeSymbol? DataType, string? TemplatePath, string? MemberName, Location Location, IReadOnlyCollection<Diagnostic>? Diagnostics) : IHasDiagnostics
    {
        #region Private
        private static string? GetDataTypeFingerprint(ITypeSymbol? dataType)
        {
            if (dataType is null)
                return null;

            return Fingerprint.Create(GetComponents());

            IEnumerable<string> GetComponents()
            {
                yield return dataType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

                foreach (IPropertySymbol property in dataType.GetProperties())
                {
                    yield return property.Name;
                    yield return property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                }
            }
        }

        private static string? GetDiagnosticFingerprint(IReadOnlyCollection<Diagnostic>? diagnostics) => diagnostics is null
            ? null
            : Fingerprint.Create
            (
                diagnostics.SelectMany
                (
                    static diagnostic => new object[] { diagnostic.Id, diagnostic.Severity, diagnostic.GetMessage() }
                )
            );

        private static TemplateDeclaration Read(AttributeData attribute, ITypeSymbol objectType, CancellationToken cancellationToken)
        {
            Location location = attribute.ApplicationSyntaxReference!.GetSyntax(cancellationToken).GetLocation();

            ImmutableArray<TypedConstant> arguments = attribute.ConstructorArguments;

            if (arguments.Length is not (2 or 3) || arguments[0].Value is not string path || arguments[^1].Value is not string memberName)
                return Invalid(Resources.SourceGenerator_InvalidDeclaration);

            if (string.IsNullOrWhiteSpace(path))
                return Invalid(Resources.SourceGenerator_InvalidPath);

            if (!SyntaxFacts.IsValidIdentifier(memberName) || memberName is TemplateCatalogEmitter.CatalogName)
                return Invalid(Resources.SourceGenerator_InvalidMemberName);

            ITypeSymbol? dataType = arguments.Length is 2 ? objectType : arguments[1].Value as ITypeSymbol;

            if (dataType is null || !dataType.IsPublicType)
                return Invalid(Resources.SourceGenerator_InvalidDataType);

            try
            {
                return new TemplateDeclaration
                (
                    dataType,
                    path,
                    memberName,
                    location,
                    null
                );
            }
            catch (ArgumentException exception)
            {
                return Invalid(exception.Message);
            }

            TemplateDeclaration Invalid(string message) => new
            (
                null,
                null,
                null,
                location,
                [Diagnostic.Create(GeneratorDiagnostics.InvalidDeclaration, location, DiagnosticSeverity.Error, null, null, message)]
            );
        }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private (string?, string?, string?, string?, TextSpan, string, LinePositionSpan) EqualityKey
        {
            get
            {
                FileLinePositionSpan lineSpan = Location.GetLineSpan();
                return
                (
                    TemplatePath,
                    MemberName,
                    DataTypeFingerprint,
                    DiagnosticFingerprint,
                    Location.SourceSpan,
                    lineSpan.Path,
                    lineSpan.Span
                );
            }
        }
        #endregion

        /// <summary>
        /// Gets the fingerprint of the data-type shape used by template lowering.
        /// </summary>
        public string? DataTypeFingerprint { get; } = GetDataTypeFingerprint(DataType);

        /// <summary>
        /// Gets the fingerprint of the declaration's diagnostics, if present.
        /// </summary>
        public string? DiagnosticFingerprint { get; } = GetDiagnosticFingerprint(Diagnostics);

        /// <summary>
        /// Indicates whether the declaration contains a valid template export.
        /// </summary>
        [MemberNotNullWhen(true, nameof(DataType), nameof(TemplatePath), nameof(MemberName))]
        [MemberNotNullWhen(false, nameof(Diagnostics))]
        public bool IsValid => Diagnostics is null;

        /// <summary>
        /// Compares the declaration inputs used by incremental generation.
        /// </summary>
        public bool Equals(TemplateDeclaration? other) =>
            ReferenceEquals(this, other) || other is not null && EqualityKey == other.EqualityKey;

        /// <inheritdoc/>
        public override int GetHashCode() => EqualityKey.GetHashCode();

        /// <summary>
        /// Resolves the template path relative to the C# file containing the declaration.
        /// Returns the resulting path relative to the project root, with forward-slash separators.
        /// </summary>
        /// <example>
        /// | Step                                       | Value                       |
        /// | ------------------------------------------ | --------------------------- |
        /// | Project directory                          | `C:\App`                    |
        /// | C# file containing the declaration         | `C:\App\Pages\Home.cs`      |
        /// | Template path in the declaration           | `..\Templates\Home.pug`     |
        /// | C# file's directory                        | `C:\App\Pages`              |
        /// | Template path resolved from that directory | `C:\App\Templates\Home.pug` |
        /// | Returned project-relative path             | `Templates/Home.pug`        |
        /// </example>
        public string? ResolvePath(string projectDirectory)
        {
            string
                path = TemplatePath!.Replace('\\', Path.DirectorySeparatorChar),
                sourcePath = Location.SourceTree?.FilePath!;

            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(sourcePath) || Path.IsPathRooted(path) || path.IndexOf(':') >= 0 || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                return null;

            try
            {
                if (Path.GetDirectoryName(Path.GetFullPath(Path.Combine(projectDirectory, sourcePath))) is not { Length: > 0 } sourceDirectory)
                    return null;

                string
                    fullPath = Path.GetFullPath(Path.Combine(sourceDirectory, path)),
                    projectRoot = Path.GetFullPath(projectDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

                if (!fullPath.StartsWith(projectRoot, Path.DirectorySeparatorChar is '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                    return null;

                return fullPath[projectRoot.Length..].Replace(Path.DirectorySeparatorChar, '/');
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return null;
            }
        }

        /// <summary>
        /// Creates an incremental provider for assembly-level <see cref="PugTemplateAttribute"/> declarations.
        /// </summary>
        /// <param name="context">The generator initialization context.</param>
        /// <returns>
        /// One declaration per attribute, including invalid declarations whose diagnostics are
        /// reported during source output.
        /// </returns>
        public static IncrementalValuesProvider<TemplateDeclaration> ReadAll(IncrementalGeneratorInitializationContext context) => context
            .SyntaxProvider
            .ForAttributeWithMetadataName
            (
                typeof(PugTemplateAttribute).FullName,
                static (node, _) => node is CompilationUnitSyntax,
                static (context, cancellation) => context.Attributes.Select
                (
                    attr => Read
                    (
                        attr,
                        context.SemanticModel.Compilation.GetSpecialType(SpecialType.System_Object),
                        cancellation
                    )
                )
            )
            .SelectMany(static (items, _) => items);
    }
}
