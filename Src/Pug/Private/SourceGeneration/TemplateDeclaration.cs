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

            return Pug.Fingerprint.Create(GetComponents());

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
            : Pug.Fingerprint.Create
            (
                diagnostics.SelectMany
                (
                    static diagnostic => new object[] { diagnostic.Id, diagnostic.Severity, diagnostic.GetMessage() }
                )
            );

#if DEBUG
        internal
#else
        private
#endif
        static TemplateDeclaration Read(AttributeData attribute, ITypeSymbol objectType, CancellationToken cancellationToken)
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

        private TemplateDeclaration ReportError(DiagnosticDescriptor descriptor, string message) => new
        (
            DataType,
            TemplatePath,
            MemberName,
            Location,
            [Diagnostic.Create(descriptor, Location, DiagnosticSeverity.Error, null, null, message)]
        );

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private object EqualityKey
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
        /// Gets the fingerprint of the template path and data-type shape, shared by export aliases.
        /// </summary>
        public string Fingerprint => field ??= Pug.Fingerprint.Create(TemplatePath, DataTypeFingerprint);

        /// <summary>
        /// Indicates whether the declaration contains a valid template export.
        /// </summary>
        [MemberNotNullWhen(true, nameof(DataType), nameof(TemplatePath), nameof(MemberName), nameof(DataTypeFingerprint), nameof(Fingerprint))]
        [MemberNotNullWhen(false, nameof(Diagnostics), nameof(DiagnosticFingerprint))]
        public bool IsValid => Diagnostics is null;

        /// <summary>
        /// Compares the declaration inputs used by incremental generation.
        /// </summary>
        public bool Equals(TemplateDeclaration? other) =>
            ReferenceEquals(this, other) || EqualityKey.Equals(other?.EqualityKey);

        /// <inheritdoc/>
        public override int GetHashCode() => EqualityKey.GetHashCode();

        /// <summary>
        /// Resolves the template path relative to the C# file containing the declaration.
        /// Returns a new declaration with a project-relative path using forward-slash separators.
        /// </summary>
        /// <param name="projectDirectory">The project root used to resolve the declaration's source file.</param>
        /// <returns>A resolved declaration, or a declaration carrying an invalid-path diagnostic.</returns>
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
        public TemplateDeclaration ResolvePath(string projectDirectory)
        {
            string
                path = TemplatePath!.Replace('\\', Path.DirectorySeparatorChar),
                sourcePath = Location.SourceTree?.FilePath!;

            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(sourcePath) || Path.IsPathRooted(path) || path.IndexOf(':') >= 0 || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                return InvalidPath();

            try
            {
                if (Path.GetDirectoryName(Path.GetFullPath(Path.Combine(projectDirectory, sourcePath))) is not { Length: > 0 } sourceDirectory)
                    return InvalidPath();

                string
                    fullPath = Path.GetFullPath(Path.Combine(sourceDirectory, path)),
                    projectRoot = Path.GetFullPath(projectDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

                if (fullPath.Length <= projectRoot.Length || !fullPath.StartsWith(projectRoot, Path.DirectorySeparatorChar is '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                    return InvalidPath();

                return new TemplateDeclaration
                (
                    DataType,
                    fullPath[projectRoot.Length..].Replace(Path.DirectorySeparatorChar, '/'),
                    MemberName,
                    Location,
                    Diagnostics
                );
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return InvalidPath();
            }

            TemplateDeclaration InvalidPath() => ReportError(GeneratorDiagnostics.InvalidDeclaration, Resources.SourceGenerator_InvalidPath);
        }

        /// <summary>
        /// Resolves declaration paths once, preserving declaration order and duplicate-export diagnostics.
        /// </summary>
        /// <param name="declarations">The declarations read from assembly attributes.</param>
        /// <param name="options">The generator configuration containing the project directory.</param>
        /// <param name="cancellationToken">The token used to cancel declaration resolution.</param>
        /// <returns>Resolved declarations, including invalid declarations carrying their diagnostics.</returns>
        public static ImmutableArray<TemplateDeclaration> ResolveAll(ImmutableArray<TemplateDeclaration> declarations, GeneratorOptions options, CancellationToken cancellationToken)
        {
            if (!options.IsValid)
                return declarations;

            HashSet<string> memberNames = new(StringComparer.Ordinal);

            ImmutableArray<TemplateDeclaration>.Builder resolved = ImmutableArray.CreateBuilder<TemplateDeclaration>(declarations.Length);

            foreach (TemplateDeclaration declaration in declarations)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!declaration.IsValid)
                    resolved.Add(declaration);
                else if (!memberNames.Add(declaration.MemberName))
                    resolved.Add(declaration.ReportError(GeneratorDiagnostics.DuplicateExport, declaration.MemberName));
                else
                    resolved.Add(declaration.ResolvePath(options.ProjectDirectory));
            }

            return resolved.MoveToImmutable();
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
