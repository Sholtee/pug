/********************************************************************************
* LoweringContext.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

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
    internal sealed class LoweringContext(LoweringRuleSet rules, LoweringRequest request, CompilationContext? compilationContext)
    {
        private const string c_sourceMapping = "Pug.SourceMapping";

        private readonly Dictionary<SyntaxAnnotation, CSharpSyntaxNode> _mappedSyntax = [];

        /// <summary>
        /// Formats generated scaffolding when serializable output was requested.
        /// </summary>
        public CompilationUnitSyntax FinalizeUnit(CompilationUnitSyntax unit)
        {
            if (_mappedSyntax.Count is 0)
                return Request.RequiresSerializableOutput ? unit.NormalizeWhitespace(eol: "\n") : unit;

            unit = unit.WithHiddenSourceMapping();

            if (!Request.RequiresSerializableOutput)
                return unit;

            unit = unit.NormalizeWhitespace(eol: "\n");

            return unit
                .ReplaceNodes
                (
                    unit.GetAnnotatedNodes(c_sourceMapping),
                    (original, _) => _mappedSyntax[original.GetAnnotations(c_sourceMapping).Single()]
                )
                .WithoutTrailingWhitespace();
        }

        /// <summary>
        /// Sets the source mapping for embedded C# syntax.
        /// </summary>
        public TSyntax SetSourceMapping<TSyntax>(CSharpSyntax<TSyntax> syntax) where TSyntax : CSharpSyntaxNode
        {
            if (syntax.SourceSpan is not { } span)
                return syntax.Syntax;

            TSyntax mapped = syntax.Syntax.WithSourceMapping(span);

            if (!Request.RequiresSerializableOutput)
                return mapped;

            // Serializable output normalizes the generated scaffolding, but normalizing mapped syntax would
            // rewrite its trivia.
            // For example, `p= 1+   missing` becomes `1 + missing`, shifting `missing` from template column 9 to 8,
            // while multiline spaces or tabs are replaced by generated-code indentation. Each mapped node therefore
            // gets a unique annotation that lets FinalizeUnit restore the correct untouched syntax after normalization.
            SyntaxAnnotation annotation = new(c_sourceMapping);
            _mappedSyntax.Add(annotation, mapped);

            return mapped.WithAdditionalAnnotations(annotation);
        }

        /// <summary>
        /// Lowers <paramref name="block"/> into <paramref name="output"/>.
        /// </summary>
        public void Lower(Block block, IList<StatementSyntax> output)
        {
            foreach (Node node in block.Nodes)
                rules.Lower(node, this, output);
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
        public IdentifierNameSyntax HtmlWriter { get; } = IdentifierName("__htmlWriter");

        /// <summary>
        /// Gets the active render options expression.
        /// </summary>
        public IdentifierNameSyntax Options { get; } = IdentifierName("__options");

        /// <summary>
        /// Gets the immutable inputs for this lowering operation.
        /// </summary>
        public LoweringRequest Request { get; } = request;

        /// <summary>
        /// Gets the optional runtime compilation context.
        /// </summary>
        public CompilationContext? CompilationContext { get; } = compilationContext;

        /// <summary>
        /// Gets the generated-name allocator for this lowering operation.
        /// </summary>
        public GeneratedNameAllocator Names { get; } = new();
    }
}
