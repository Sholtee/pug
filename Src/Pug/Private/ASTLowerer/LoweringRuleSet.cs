/********************************************************************************
* LoweringRuleSet.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.ASTLowerer
{
    using Parser;
    using Properties;

    /// <summary>
    /// Lowers one concrete parser node into zero or more C# statements.
    /// </summary>
    internal delegate void LowerNodeDelegate<in TNode>(TNode node, LoweringContext context, IList<StatementSyntax> output) where TNode : Node;

    /// <summary>
    /// Registers the node rules owned by a concrete lowerer.
    /// </summary>
    internal interface ILoweringRuleRegistrar
    {
        /// <summary>
        /// Registers the owned node rules in <paramref name="rules"/>.
        /// </summary>
        LoweringRuleSet Register(LoweringRuleSet rules);
    }

    /// <summary>
    /// Dispatches concrete parser nodes to their registered lowering rules.
    /// </summary>
    internal sealed class LoweringRuleSet
    {
        private delegate void UntypedLowerNodeDelegate(Node node, LoweringContext context, IList<StatementSyntax> output);

        private readonly ImmutableDictionary<Type, UntypedLowerNodeDelegate> _rules;

        private LoweringRuleSet(ImmutableDictionary<Type, UntypedLowerNodeDelegate> rules) => _rules = rules;

        /// <summary>
        /// Creates an empty rule set.
        /// </summary>
        public LoweringRuleSet() : this([])
        {
        }

        /// <summary>
        /// Creates <typeparamref name="TLowerer"/> and registers its node rules.
        /// </summary>
        public LoweringRuleSet Register<TLowerer>() where TLowerer : ILoweringRuleRegistrar, new() =>
            new TLowerer().Register(this);

        /// <summary>
        /// Registers the lowering rule for <typeparamref name="TNode"/>.
        /// </summary>
        public LoweringRuleSet Register<TNode>(LowerNodeDelegate<TNode> lower) where TNode : Node
        {
            Type nodeType = typeof(TNode);

            if (_rules.ContainsKey(nodeType))
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture, Resources.LoweringRuleSet_DuplicateRegistration, nodeType.FullName));

            return new LoweringRuleSet
            (
                _rules.Add
                (
                    nodeType,
                    (node, context, output) => lower((TNode) node, context, output)
                )
            );
        }

        /// <summary>
        /// Lowers <paramref name="node"/> using its exact runtime type.
        /// </summary>
        public void Lower(Node node, LoweringContext context, IList<StatementSyntax> output)
        {
            if (!_rules.TryGetValue(node.GetType(), out UntypedLowerNodeDelegate? lower))
                throw new InvalidOperationException
                (
                    string.Format
                    (
                        CultureInfo.InvariantCulture,
                        Resources.LoweringRuleSet_MissingRegistration,
                        node.GetType().FullName,
                        node.Source
                    )
                );

            lower(node, context, output);
        }

        /// <summary>
        /// Creates the default rule set.
        /// </summary>
        public static LoweringRuleSet CreateDefault() => new LoweringRuleSet()
            .Register<CaseLowerer>()
            .Register<ConditionalLowerer>()
            .Register<EachLowerer>()
            .Register<ElementLowerer>()
            .Register<FilterLowerer>()
            .Register<MixinLowerer>()
            .Register<OutputLowerer>()
            .Register<SimpleStatementLowerer>();
    }
}
