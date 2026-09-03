/********************************************************************************
* LoweringContext.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using Compilation;
    using Parser;

    /// <summary>
    /// Holds the mutable state and services for one lowering operation.
    /// </summary>
    internal sealed class LoweringContext(LoweringRuleSet rules, LoweringRequest request, CompilationContext? compilationContext)
    {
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
