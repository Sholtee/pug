/********************************************************************************
* NodeTests.Conditional.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Exceptions;
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class ConditionalNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateCompleteConditionalChain()
        {
            ConditionalNode node = AssertParses<ConditionalNode>
            (
                "if model.IsVisible\n  p Visible\nelse if model.CanRender\n  | Pending\nelse\n  p Hidden"
            );

            Assert.That(node.Source, Is.EqualTo(Source(1, 1, 19)));
            Assert.That(node.Branches, Has.Count.EqualTo(3));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Branches[0].Source, Is.EqualTo(Source(1, 1, 19)));
                    Assert.That(node.Branches[0].Condition!.Value.ToFullString(), Is.EqualTo("model.IsVisible"));
                    Assert.That(node.Branches[0].IsNegated, Is.False);
                    Assert.That(AssertSingle<ElementNode>(node.Branches[0].Body).Name.ToFullString(), Is.EqualTo("\"p\""));

                    Assert.That(node.Branches[1].Source, Is.EqualTo(Source(3, 1, 24)));
                    Assert.That(node.Branches[1].Condition!.Value.ToFullString(), Is.EqualTo("model.CanRender"));
                    Assert.That(AssertSingle<OutputNode>(node.Branches[1].Body).Content.Nodes, Has.Count.EqualTo(1));

                    Assert.That(node.Branches[2].Source, Is.EqualTo(Source(5, 1, 5)));
                    Assert.That(node.Branches[2].Condition, Is.Null);
                    Assert.That(AssertSingle<ElementNode>(node.Branches[2].Body).Name.ToFullString(), Is.EqualTo("\"p\""));
                }
            );
        }

        [Test]
        public static void Parse_ShouldAllowIfWithoutAlternative()
        {
            ConditionalNode node = AssertParses<ConditionalNode>("if condition: p Body");

            Assert.That(node.Branches, Has.Count.EqualTo(1));
            Assert.That(node.Branches[0].Condition!.Value.ToFullString(), Is.EqualTo("condition"));
            Assert.That(AssertSingle<ElementNode>(node.Branches[0].Body).Name.ToFullString(), Is.EqualTo("\"p\""));
        }

        [Test]
        public static void Parse_ShouldPreserveUnlessConditionAndMarkItNegated()
        {
            ConditionalNode node = AssertParses<ConditionalNode>("unless user.IsAdmin: p Body");

            Assert.That(node.Branches, Has.Count.EqualTo(1));
            Assert.That(node.Branches[0].Condition!.Value.ToFullString(), Is.EqualTo("user.IsAdmin"));
            Assert.That(node.Branches[0].IsNegated, Is.True);
            Assert.That(AssertSingle<ElementNode>(node.Branches[0].Body).Name.ToFullString(), Is.EqualTo("\"p\""));
        }

        [Test]
        public static void Parse_ShouldRequireBranchBody()
        {
            SourceException error = AssertParseThrows("if condition");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 13)));
                    Assert.That(error.Diagnostics[0].Document, Is.SameAs(TestDocument));
                }
            );
        }
    }
}
