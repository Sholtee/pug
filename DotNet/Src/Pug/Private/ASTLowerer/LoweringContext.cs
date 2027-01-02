/********************************************************************************
* LoweringContext.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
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
        DiagnosticBag diagnostics,
        DependencyCollector? dependencyCollector,
        DocumentMode documentMode,
        CancellationToken cancellationToken = default
    )
    {
        #region Private
        /// <summary>
        /// Identifies source-mapping placeholders when <see cref="FinalizeUnit"/> restores the mapped syntax.
        /// </summary>
        private const string c_sourceMapping = "Pug.SourceMapping";

        /// <summary>
        /// Provides a stand-in for a mapped C# expression or type during whitespace normalization.
        /// </summary>
        private static readonly IdentifierNameSyntax s_expressionPlaceholder = IdentifierName("__pugMappedExpression");

        /// <summary>
        /// Provides an empty statement to stand in for a mapped C# statement during whitespace normalization.
        /// </summary>
        private static readonly StatementSyntax s_statementPlaceholder = EmptyStatement();

        /// <summary>
        /// Provides a stand-in for a mapped mixin parameter during whitespace normalization of the signature.
        /// </summary>
        private static readonly ParameterSyntax s_parameterPlaceholder = Parameter
        (
            Identifier("__pugMappedParameter")
        );

        /// <summary>
        /// Provides a stand-in for a mapped mixin argument during whitespace normalization of the call.
        /// </summary>
        private static readonly ArgumentSyntax s_argumentPlaceholder = Argument(s_expressionPlaceholder);

        /// <summary>
        /// Stores mapped nodes and tokens by placeholder annotation so <see cref="FinalizeUnit"/> can restore
        /// each occurrence with its original whitespace, comments, and source directives.
        /// </summary>
        private readonly Dictionary<SyntaxAnnotation, SyntaxNodeOrToken> _mappedSyntax = [];

        private bool RequiresSerializableOutput => Request.Flags.HasFlag(LoweringFlags.RequiresSerializableOutput);

        /// <summary>
        /// Maps embedded C# to its template span when available and saves it behind a placeholder
        /// when serializable output requires whitespace normalization.
        /// </summary>
        private TSyntax SetSourceMapping<TSyntax>(CSharpSyntax<TSyntax> syntax, TSyntax placeholder, Func<TSyntax, TSyntax>? wrap = null) where TSyntax : CSharpSyntaxNode
        {
            if (syntax.SourceSpan is not { } span)
                return wrap is null ? syntax.Syntax : wrap(syntax.Syntax);

            return PreserveMapping
            (
                syntax.Syntax.WithSourceMapping(span, wrap, syntax.LeadingTriviaStart),
                placeholder
            );
        }

        /// <summary>
        /// Protects mapped syntax from whitespace normalization when serializing generated C#.
        /// </summary>
        private TSyntax PreserveMapping<TSyntax>(TSyntax mapped, TSyntax placeholder) where TSyntax : CSharpSyntaxNode
        {
            // Roslyn can consume the mapped node directly when compiling the syntax tree.
            // Placeholders protect its original trivia during whitespace normalization for generated C# text.
            if (!RequiresSerializableOutput)
                return mapped;

            // Normalize only generated scaffolding and small placeholders. Keep mapped syntax out of
            // normalization so its comments, spacing, and multiline diagnostic columns remain intact.
            //
            // For example, `p= 1+   missing` becomes `1 + missing`, shifting `missing` from template column 9 to 8.
            // Retain the directive boundaries so generated tokens after the placeholder keep their indentation.
            return placeholder
                .WithTriviaFrom(mapped)
                .WithAdditionalAnnotations
                (
                    SaveMapping(mapped)
                );
        }

        private SyntaxAnnotation SaveMapping(SyntaxNodeOrToken mapped)
        {
            // Each occurrence needs its own annotation, even when the same syntax is mapped more than once.
            SyntaxAnnotation annotation = new(c_sourceMapping);
            _mappedSyntax.Add(annotation, mapped);
            return annotation;
        }
        #endregion

        /// <summary>
        /// Formats generated scaffolding when serializable output was requested.
        /// </summary>
        public CompilationUnitSyntax FinalizeUnit(CompilationUnitSyntax unit)
        {
            if (!RequiresSerializableOutput)
                return unit;

            const string c_eol = "\n";

            if (_mappedSyntax.Count is 0)
                return unit.NormalizeWhitespace(eol: c_eol);

            unit = unit
                .WithHiddenSourceMapping()
                .NormalizeWhitespace(eol: c_eol);

            return unit.ReplaceSyntax
            (
                unit.GetAnnotatedNodes(c_sourceMapping),
                (original, _) => GetMapping(original).AsNode()!,
                unit.GetAnnotatedTokens(c_sourceMapping),
                (original, _) => GetMapping(original).AsToken(),
                trivia: null,
                computeReplacementTrivia: null
            );

            SyntaxNodeOrToken GetMapping(SyntaxNodeOrToken original) => _mappedSyntax[original.GetAnnotations(c_sourceMapping).Single()];
        }

        /// <summary>
        /// Sets the source mapping for an embedded C# expression.
        /// </summary>
        public ExpressionSyntax SetSourceMapping(CSharpSyntax<ExpressionSyntax> syntax) =>
            SetSourceMapping(syntax, s_expressionPlaceholder);

        /// <summary>
        /// Maps a generated expression prefix to its operand and preserves positions within the operand.
        /// </summary>
        public ExpressionSyntax SetSourceMapping(CSharpSyntax<ExpressionSyntax> syntax, Func<ExpressionSyntax, ExpressionSyntax> wrap) =>
            SetSourceMapping(syntax, s_expressionPlaceholder, wrap);

        /// <summary>
        /// Maps a namespace import to the original name in the template preamble.
        /// </summary>
        public NameSyntax SetSourceMapping(CSharpSyntax<NameSyntax> syntax) =>
            SetSourceMapping(syntax, s_expressionPlaceholder);

        /// <summary>
        /// Sets the source mapping for an embedded C# type.
        /// </summary>
        public TypeSyntax SetSourceMapping(TypeSyntax type, SourceSpan span) => PreserveMapping
        (
            type.WithSourceMapping(span),
            s_expressionPlaceholder
        );

        /// <summary>
        /// Maps a variable name independently of its generated type.
        /// </summary>
        public SyntaxToken SetSourceMapping(SyntaxToken identifier, SourceSpan span)
        {
            SyntaxToken mapped = IdentifierName(identifier)
                .WithSourceMapping(span)
                .Identifier;

            // Formatting would indent the identifier after #line and shift its mapped column.
            return RequiresSerializableOutput
                ? mapped.WithAdditionalAnnotations
                (
                    SaveMapping(mapped)
                )
                : mapped;
        }

        /// <summary>
        /// Sets the source mapping for an authored mixin parameter.
        /// </summary>
        public ParameterSyntax SetSourceMapping(CSharpSyntax<ParameterSyntax> syntax) =>
            SetSourceMapping(syntax, s_parameterPlaceholder);

        /// <summary>
        /// Sets the source mapping for an authored mixin argument.
        /// </summary>
        public ArgumentSyntax SetSourceMapping(CSharpSyntax<ArgumentSyntax> syntax) =>
            SetSourceMapping(syntax, s_argumentPlaceholder);

        /// <summary>
        /// Keeps the statements in a multiline block together, including their original trivia.
        /// </summary>
        public StatementSyntax SetSourceMapping(CodeNode node, int index) => node.Source.Start.Line == node.Source.End.Line
            ? SetSourceMapping(node.Statements[index])
            : PreserveMapping
            (
                node.GetMappedStatement(index),
                s_statementPlaceholder
            );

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
        /// Gets the caller's bag for reporting lowering diagnostics.
        /// </summary>
        public DiagnosticBag Diagnostics { get; } = diagnostics;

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
