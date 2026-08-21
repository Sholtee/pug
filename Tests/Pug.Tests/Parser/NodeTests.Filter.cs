/********************************************************************************
* NodeTests.Filter.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class FilterNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateFilterWithArgumentsAndContent()
        {
            FilterNode node = AssertParses<FilterNode>
            (
                ":markdown(flavor=\"commonmark\" sanitize=true linkify)\n  # Heading\n  Welcome #{name}"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, 10)));
                    Assert.That(node.Name, Is.EqualTo("markdown"));
                    Assert.That(node.Arguments, Has.Count.EqualTo(3));
                    Assert.That(node.Content.Nodes, Has.Count.EqualTo(2));
                }
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Arguments[0].Name, Is.EqualTo("flavor"));
                    Assert.That(node.Arguments[0].Expression.ToFullString(), Is.EqualTo("\"commonmark\""));
                    Assert.That(node.Arguments[1].Name, Is.EqualTo("sanitize"));
                    Assert.That(node.Arguments[1].Expression.ToFullString(), Is.EqualTo("true"));
                    Assert.That(node.Arguments[2].Name, Is.EqualTo("linkify"));
                    Assert.That(node.Arguments[2].Expression.ToFullString(), Is.EqualTo("true"));
                    Assert.That(node.Arguments[2].HasValue, Is.True);

                    Assert.That(((TextNode) node.Content.Nodes[0]).Expression.ToFullString(), Is.EqualTo("\"  # Heading\\n  Welcome \""));
                    Assert.That(((TextNode) node.Content.Nodes[0]).MustEscape, Is.False);
                    Assert.That(((TextNode) node.Content.Nodes[1]).Expression.ToFullString(), Is.EqualTo("name"));
                }
            );
        }

        [Test]
        public static void Parse_ShouldAllowMissingArgumentsAndContent()
        {
            FilterNode node = AssertParses<FilterNode>(":plain");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Name, Is.EqualTo("plain"));
                    Assert.That(node.Arguments, Is.Empty);
                    Assert.That(node.Content, Is.SameAs(Block.Empty));
                }
            );
        }
    }
}
