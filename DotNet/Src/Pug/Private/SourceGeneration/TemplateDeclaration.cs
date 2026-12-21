/********************************************************************************
* TemplateDeclaration.cs                                                        *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration
{
    using CodeAnalysis;
    using Properties;

    /// <summary>
    /// Captures a template export and its diagnostic location in the current compilation.
    /// </summary>
    /// <remarks>
    /// A declaration belongs to its syntax tree, even when a replacement tree has the same path
    /// and attribute span. Use <see cref="GenerationKey"/> to share template implementations.
    /// </remarks>
    internal sealed class TemplateDeclaration
    (
        ITypeSymbol? dataType,
        string? templatePath,
        string? memberName,
        Location location,
        IReadOnlyCollection<RoslynDiagnostic>? diagnostics
    ) : IHasDiagnostics
    {
        #region Private
        /// <summary>
        /// Reads and validates the arguments of an assembly-level <see cref="PugTemplateAttribute"/>.
        /// <see cref="ResolveAll"/> resolves the path and checks for export name conflicts.
        /// </summary>
        /// <param name="attribute">The template attribute from the current compilation.</param>
        /// <param name="emptyModelType">The <see cref="EmptyModel"/> symbol used when the attribute omits the model type.</param>
        /// <param name="cancellationToken">The token used to cancel retrieval of the attribute syntax.</param>
        /// <returns>A declaration with the original template path, or one carrying a diagnostic at the attribute location.</returns>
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

            if (!SyntaxFactoryHelpers.IsUnescapedIdentifier(memberName) || memberName is TemplateCatalogEmitter.CatalogName)
                return Invalid(Resources.SourceGenerator_InvalidMemberName);

            ITypeSymbol? dataType = arguments.Length is 2 ? emptyModelType : arguments[1].Value as ITypeSymbol;

            if (dataType is null || !dataType.IsPublicType)
                return Invalid(Resources.SourceGenerator_InvalidDataType);

            return new TemplateDeclaration
            (
                dataType,
                path,
                memberName,
                location,
                null
            );

            TemplateDeclaration Invalid(string message) => new
            (
                null,
                null,
                null,
                location,
                [RoslynDiagnostic.Create(GeneratorDiagnostics.InvalidDeclaration, location, RoslynDiagnosticSeverity.Error, null, null, message)]
            );
        }

        /// <summary>
        /// Enumerates the template and model inputs in generation key order.
        /// </summary>
        private IEnumerable<FingerprintComponent> GetGenerationKeyComponents()
        {
            yield return TemplatePath;
            yield return DataType?.ToFullyQualifiedName();

            if (DataType is null)
                yield break;

            foreach (IPropertySymbol property in DataType.GetProperties())
            {
                yield return property.Name;
                yield return property.Type.ToFullyQualifiedName();
                // The property type name stays the same when a struct becomes ref-like or a getter starts returning by reference.
                yield return (int) DataPropertyFlags.For(property);
                yield return DataType.GetPropertyReceiverType(property)?.ToFullyQualifiedName();
            }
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
                if
                (
                    Path.GetDirectoryName
                    (
                        Path.GetFullPath
                        (
                            Path.Combine(projectDirectory, sourcePath)
                        )
                    ) is not { Length: > 0 } sourceDirectory
                )
                    return InvalidPath();

                string
                    fullPath = Path.GetFullPath
                    (
                        Path.Combine(sourceDirectory, path)
                    ),
                    projectRoot = Path
                        .GetFullPath(projectDirectory)
                        .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

                if (fullPath.Length <= projectRoot.Length || !fullPath.StartsWith(projectRoot, Path.DirectorySeparatorChar is '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                    return InvalidPath();

                return new TemplateDeclaration
                (
                    DataType,
                    fullPath[projectRoot.Length..]
                        .Replace(Path.DirectorySeparatorChar, '/')
                        .Normalize(),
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
        /// Gets the symbol for the declared model type, or for <see cref="EmptyModel"/>
        /// when the attribute omits the model type.
        /// </summary>
        public ITypeSymbol? DataType { get; } = dataType;

        /// <summary>
        /// Gets the template path relative to the declaring C# file. After successful resolution,
        /// the path is relative to the project directory and uses forward slashes.
        /// </summary>
        public string? TemplatePath { get; } = templatePath;

        /// <summary>
        /// Gets the name of the generated <c>Pug.Templates</c> property that exposes this template.
        /// </summary>
        public string? MemberName { get; } = memberName;

        /// <summary>
        /// Gets the source location of the <see cref="PugTemplateAttribute"/> for reporting diagnostics.
        /// </summary>
        public Location Location { get; } = location;

        /// <summary>
        /// Gets the diagnostics from reading or resolving the declaration, or <see langword="null"/>
        /// if the declaration is valid.
        /// </summary>
        public IReadOnlyCollection<RoslynDiagnostic>? Diagnostics { get; } = diagnostics;

        /// <summary>
        /// Gets the key created from the template path, model type, properties, and receiver casts,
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
        public string GenerationKey => field ??= Fingerprint.Create
        (
            GetGenerationKeyComponents()
        );

        /// <summary>
        /// Indicates whether the declaration contains a valid template export.
        /// </summary>
        [MemberNotNullWhen(true, nameof(DataType), nameof(TemplatePath), nameof(MemberName))]
        [MemberNotNullWhen(false, nameof(Diagnostics))]
        public bool IsValid => Diagnostics is null;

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

            // The loop skips empty inputs and starts only after allocating space for every declaration.
            cancellationToken.ThrowIfCancellationRequested();

            HashSet<string> memberNames = new(StringComparer.Ordinal);

            ImmutableArray<TemplateDeclaration>.Builder resolved = ImmutableArray.CreateBuilder<TemplateDeclaration>(declarations.Length);

            foreach (TemplateDeclaration declaration in declarations)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!declaration.IsValid)
                {
                    resolved.Add(declaration);
                    continue;
                }

                string
                    memberName = declaration.MemberName,
                    getterName = $"get_{memberName}";

                TemplateDeclaration result = memberNames.Contains(memberName) || memberNames.Contains(getterName)
                    ? declaration.ReportError(GeneratorDiagnostics.DuplicateExport, memberName)
                    : declaration.ResolvePath(options.ProjectDirectory);
                resolved.Add(result);

                // Reserve both names together so a rejected export cannot interfere with later declarations.
                if (result.IsValid)
                {
                    memberNames.Add(memberName);
                    memberNames.Add(getterName);
                }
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
