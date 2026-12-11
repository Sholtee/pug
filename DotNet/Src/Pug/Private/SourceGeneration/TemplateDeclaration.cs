/********************************************************************************
* TemplateDeclaration.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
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

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration
{
    using CodeAnalysis;
    using Properties;

    /// <summary>
    /// Captures one assembly declaration with structural equality for incremental generation.
    /// </summary>
    internal sealed record TemplateDeclaration(ITypeSymbol? DataType, string? TemplatePath, string? MemberName, Location Location, IReadOnlyCollection<RoslynDiagnostic>? Diagnostics) : IHasDiagnostics
    {
        #region Private
        private static string GetGenerationKey(string? templatePath, ITypeSymbol? dataType)
        {
            return Fingerprint.Create(GetComponents());

            IEnumerable<FingerprintComponent> GetComponents()
            {
                yield return templatePath;
                yield return dataType?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

                if (dataType is not null)
                    foreach (IPropertySymbol property in dataType.GetProperties())
                    {
                        yield return property.Name;
                        yield return property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                    }
            }
        }

#if DEBUG
        internal
#else
        private
#endif
        static TemplateDeclaration Read(AttributeData attribute, ITypeSymbol? emptyModelType, CancellationToken cancellationToken)
        {
            Location location = attribute.ApplicationSyntaxReference!.GetSyntax(cancellationToken).GetLocation();

            ImmutableArray<TypedConstant> arguments = attribute.ConstructorArguments;

            if (arguments.Length is not (2 or 3) || arguments[0].Value is not string path || arguments[^1].Value is not string memberName)
                return Invalid(Resources.SourceGenerator_InvalidDeclaration);

            if (string.IsNullOrWhiteSpace(path))
                return Invalid(Resources.SourceGenerator_InvalidPath);

            if (!SyntaxFacts.IsValidIdentifier(memberName) || memberName is TemplateCatalogEmitter.CatalogName)
                return Invalid(Resources.SourceGenerator_InvalidMemberName);

            ITypeSymbol? dataType = arguments.Length is 2 ? emptyModelType : arguments[1].Value as ITypeSymbol;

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
                [RoslynDiagnostic.Create(GeneratorDiagnostics.InvalidDeclaration, location, RoslynDiagnosticSeverity.Error, null, null, message)]
            );
        }

        // Copy only the inputs so both lazy keys are recomputed on first use of the new record.
        // This constructor is used by the "with" operator.
        private TemplateDeclaration(TemplateDeclaration original)
        {
            DataType = original.DataType;
            TemplatePath = original.TemplatePath;
            MemberName = original.MemberName;
            Location = original.Location;
            Diagnostics = original.Diagnostics;
        }

        private TemplateDeclaration ReportError(DiagnosticDescriptor descriptor, string message) => new
        (
            DataType,
            TemplatePath,
            MemberName,
            Location,
            [RoslynDiagnostic.Create(descriptor, Location, RoslynDiagnosticSeverity.Error, null, null, message)]
        );

        /// <summary>
        /// Gets the declaration inputs used by incremental equality, including the export name,
        /// diagnostics, and source location in addition to <see cref="GenerationKey"/>.
        /// </summary>
        /// <remarks>
        /// These extra inputs let the catalog and diagnostic locations refresh when an attribute
        /// changes while the shared lowered template can still be reused.
        /// </remarks>
        /// <example>
        /// These attributes share a generation key but have different equality keys because their
        /// export names and source locations differ:
        /// <code>
        /// [assembly: PugTemplate("Views/Home.pug", typeof(PageData), "Home")]
        /// [assembly: PugTemplate("Views/Home.pug", typeof(PageData), "Landing")]
        /// </code>
        /// Moving either attribute to another line also changes its equality key, so diagnostics
        /// follow the new location without requiring the template to be lowered again.
        /// </example>
        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private IStructuralEquatable EqualityKey
        {
            get
            {
                if (field is not null)
                    return field;

                FileLinePositionSpan lineSpan = Location.GetLineSpan();

                return field =
                (
                    GenerationKey,
                    MemberName,
                    // Equals and GetHashCode use StructuralComparisons.StructuralEqualityComparer through
                    // IStructuralEquatable, which recursively compares and hashes its tuple contents,
                    // ignoring array identity.
                    Diagnostics?.Select(static diagnostic => (diagnostic.Id, diagnostic.Severity, diagnostic.GetMessage())).ToArray(),
                    Location.SourceSpan,
                    lineSpan.Path,
                    lineSpan.Span
                );
            }
        }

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
#if DEBUG
        internal
#else
        private
#endif
        TemplateDeclaration ResolvePath(string projectDirectory)
        {
            string
                path = TemplatePath!.Replace('\\', Path.DirectorySeparatorChar),
                sourcePath = Location.SourceTree?.FilePath!;

            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(sourcePath) || path.IndexOf(':') >= 0 || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || Path.IsPathRooted(path))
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
        #endregion

        /// <summary>
        /// Gets the key created from the template path, model type name, and property names/types,
        /// shared by export aliases that use the same lowered template code.
        /// </summary>
        /// <remarks>
        /// Export names, declaration locations, and diagnostics do not affect this key.
        /// Model property changes affect the key even when the model type name stays the same.
        /// </remarks>
        /// <example>
        /// After resolving paths, these declarations refer to the same template and model, so they
        /// share a generation key and one lowered implementation despite exposing different names:
        /// <code>
        /// [assembly: PugTemplate("Views/Home.pug", typeof(PageData), "Home")]
        /// [assembly: PugTemplate("Views/Home.pug", typeof(PageData), "Landing")]
        /// </code>
        /// A different template path or model type produces a different generation key:
        /// <code>
        /// [assembly: PugTemplate("Views/About.pug", typeof(PageData), "About")]
        /// [assembly: PugTemplate("Views/Home.pug", typeof(AdminData), "AdminHome")]
        /// </code>
        /// </example>
        public string GenerationKey => field ??= GetGenerationKey(TemplatePath, DataType);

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
            ReferenceEquals(this, other) || EqualityKey.Equals(other?.EqualityKey, StructuralComparisons.StructuralEqualityComparer);

        /// <inheritdoc/>
        public override int GetHashCode() => EqualityKey.GetHashCode(StructuralComparisons.StructuralEqualityComparer);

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
        /// <param name="options">The generator options provider used to resolve declaration paths.</param>
        /// <returns>
        /// A snapshot containing one resolved declaration per attribute, including invalid
        /// declarations whose diagnostics are reported during source output.
        /// </returns>
        public static IncrementalValueProvider<ImmutableArray<TemplateDeclaration>> CreateProvider(IncrementalGeneratorInitializationContext context, IncrementalValueProvider<GeneratorOptions> options) => context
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
                        context.SemanticModel.Compilation.GetTypeByMetadataName(typeof(EmptyModel).FullName),
                        cancellation
                    )
                )
            )
            .SelectMany(static (items, _) => items)
            .Collect()
            .Combine(options)
            .Select
            (
                static (input, cancellationToken) => ResolveAll(input.Left, input.Right, cancellationToken)
            );
    }
}
