/********************************************************************************
* LoweringContext.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using Compilation;
    using Lexer;
    using Parser;

    /// <summary>
    /// Holds the mutable state and services for one lowering operation.
    /// </summary>
    internal sealed class LoweringContext
    (
        LoweringRuleSet rules,
        LoweringRequest request,
        DependencyCollector? dependencyCollector,
        DocumentMode documentMode,
        CancellationToken cancellationToken = default
    )
    {
        #region Private
        private const string c_sourceMapping = "Pug.SourceMapping";

        private static readonly ExpressionSyntax s_expressionPlaceholder = IdentifierName("__pugMappedExpression");

        private static readonly StatementSyntax s_statementPlaceholder = EmptyStatement();

        private readonly Dictionary<SyntaxAnnotation, CSharpSyntaxNode> _mappedSyntax = [];

        private TSyntax SetSourceMapping<TSyntax>(CSharpSyntax<TSyntax> syntax, TSyntax placeholder) where TSyntax : CSharpSyntaxNode
        {
            if (syntax.SourceSpan is not { } span)
                return syntax.Syntax;

            TSyntax mapped = syntax.Syntax.WithSourceMapping(span);

            if (!Request.RequiresSerializableOutput)
                return mapped;

            // Normalize only generated scaffolding and small placeholders. Keep mapped syntax out of
            // normalization so its comments, spacing, and multiline diagnostic columns remain intact.
            //
            // For example, `p= 1+   missing` becomes `1 + missing`, shifting `missing` from template column 9 to 8.
            // Each occurrence needs its own annotation, even when the same syntax is mapped more than once.
            SyntaxAnnotation annotation = new(c_sourceMapping);
            _mappedSyntax.Add(annotation, mapped);

            // Retain the directive boundaries so generated tokens after the placeholder keep their indentation.
            return placeholder.WithTriviaFrom(mapped).WithAdditionalAnnotations(annotation);
        }
        #endregion

        /// <summary>
        /// Formats generated scaffolding when serializable output was requested.
        /// </summary>
        public CompilationUnitSyntax FinalizeUnit(CompilationUnitSyntax unit)
        {
            if (!Request.RequiresSerializableOutput)
                return unit;

            if (_mappedSyntax.Count is 0)
                return unit.NormalizeWhitespace(eol: "\n");

            unit = unit
                .WithHiddenSourceMapping()
                .NormalizeWhitespace(eol: "\n");

            return unit
                .ReplaceNodes
                (
                    unit.GetAnnotatedNodes(c_sourceMapping),
                    (original, _) => _mappedSyntax[original.GetAnnotations(c_sourceMapping).Single()]
                );
        }

        /// <summary>
        /// Sets the source mapping for an embedded C# expression.
        /// </summary>
        public ExpressionSyntax SetSourceMapping(CSharpSyntax<ExpressionSyntax> syntax) =>
            SetSourceMapping(syntax, s_expressionPlaceholder);

        /// <summary>
        /// Sets the source mapping for an embedded C# statement.
        /// </summary>
        public StatementSyntax SetSourceMapping(CSharpSyntax<StatementSyntax> syntax) =>
            SetSourceMapping(syntax, s_statementPlaceholder);

        /// <summary>
        /// Lowers <paramref name="block"/> into <paramref name="output"/>.
        /// </summary>
        public void Lower(Block block, IList<StatementSyntax> output)
        {
            foreach (Node node in block.Nodes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                rules.Lower(node, this, output);
            }
        }

        /// <summary>
        /// Lowers <paramref name="block"/> into a statement list.
        /// </summary>
        public SyntaxList<StatementSyntax> Lower(Block block)
        {
            List<StatementSyntax> output = [];
            Lower(block, output);
            return List(output);
        }

        /// <summary>
        /// Lowers <paramref name="block"/> into a C# block.
        /// </summary>
        public BlockSyntax LowerAsBlock(Block block) => Block(Lower(block));

        /// <summary>
        /// Gets the active HTML writer expression.
        /// </summary>
        public IdentifierNameSyntax HtmlWriter { get; } = IdentifierName
        (
            request.CodeGeneration.CreateInternalVariableName("htmlWriter")
        );

        /// <summary>
        /// Gets the active render options expression.
        /// </summary>
        public IdentifierNameSyntax Options { get; } = IdentifierName
        (
            request.CodeGeneration.CreateInternalVariableName("options")
        );

        /// <summary>
        /// Gets the active render request expression.
        /// </summary>
        public IdentifierNameSyntax RenderRequest { get; } = IdentifierName
        (
            request.CodeGeneration.CreateInternalVariableName("request")
        );

        /// <summary>
        /// Gets the invocation token exposed to template-authored C#.
        /// </summary>
        public IdentifierNameSyntax Cancellation { get; } = IdentifierName("cancellation");

        /// <summary>
        /// Gets the immutable inputs for this lowering operation.
        /// </summary>
        public LoweringRequest Request { get; } = request;

        /// <summary>
        /// Gets the optional runtime dependency collector.
        /// </summary>
        public DependencyCollector? DependencyCollector { get; } = dependencyCollector;

        /// <summary>
        /// Gets the markup-rendering mode selected by the document type.
        /// </summary>
        public DocumentMode DocumentMode { get; } = documentMode;

        /// <summary>
        /// Gets the generated-name allocator for this lowering operation.
        /// </summary>
        public GeneratedNameAllocator Names { get; } = new(request.CodeGeneration);
    }
}
