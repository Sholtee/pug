/********************************************************************************
* CaseLowerer.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using Parser;

    /// <summary>
    /// Lowers case sections while preserving explicit fall-through labels.
    /// </summary>
    internal sealed class CaseLowerer : SyntaxLowererBase, ILoweringRuleRegistrar
    {
        #region Private
        private void Lower(CaseNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            List<SwitchSectionSyntax> sections = [];
            List<SwitchLabelSyntax> labels = [];
            SwitchSectionSyntax? defaultSection = null;
            bool containsDefault = false;

            foreach (CaseSection section in node.Sections)
            {
                if (section.Value is null)
                {
                    labels.Add(DefaultSwitchLabel());
                    containsDefault = true;
                }
                else
                    labels.Add(CaseSwitchLabel(context.SetSourceMapping(section.Value.Value)));

                if (section.Body is null)
                    continue;

                SwitchSectionSyntax loweredSection = CreateSection(section.Body);

                if (containsDefault)
                    defaultSection = loweredSection;
                else
                    sections.Add(loweredSection);

                labels = [];
                // CaseNode.Parse enforces a single default. This flag only tracks the current
                // label group, so it resets together with labels.
                containsDefault = false;
            }

            // We have a trailing body-less group
            if (labels.Count > 0)
            {
                SwitchSectionSyntax trailingSection = CreateSection(null);

                if (containsDefault)
                    defaultSection = trailingSection;
                else
                    sections.Add(trailingSection);
            }

            if (defaultSection is not null)
                sections.Add(defaultSection);

            output.Add
            (
                SwitchStatement
                (
                    context.SetSourceMapping(node.Value),
                    List(sections)
                )
            );

            SwitchSectionSyntax CreateSection(Block? body)
            {
                List<StatementSyntax> statements = [];

                if (body is not null)
                    context.Lower(body, statements);

                statements.Add(BreakStatement());

                return SwitchSection
                (
                    List(labels),
                    SingletonList<StatementSyntax>
                    (
                        Block(statements)
                    )
                );
            }
        }
        #endregion

        /// <inheritdoc/>
        public LoweringRuleSet Register(LoweringRuleSet rules) => rules.Register<CaseNode>(Lower);
    }
}
