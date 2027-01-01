/********************************************************************************
* NodeTests.Filter.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    [TestFixture]
    internal sealed class FilterNodeTests : NodeTest
    {
        [TestCase(":markdown(flavor=\"commonmark\")", "flavor", "\"commonmark\"")]
        [TestCase(":markdown(sanitize=true)", "sanitize", "true")]
        [TestCase(":markdown(linkify)", "linkify", "true")]
        [TestCase(":markdown(@attributes=value)", "@attributes", "value")]
        [TestCase(":markdown('data key'=true)", "data key", "true")]
        public static void Parse_ShouldPreserveArgumentValue(string input, string name, string expression)
        {
            FilterNode node = AssertParses<FilterNode>(input);

            Assert.That(node.Arguments, Has.Count.EqualTo(1));
            Assert.That(node.Arguments[0].Name, Is.EqualTo(name));
            Assert.That(node.Arguments[0].Expression!.ToFullString(), Is.EqualTo(expression));
        }

        [Test]
        public static void Parse_ShouldPreserveInterpolatedContent()
        {
            FilterNode node = AssertParses<FilterNode>(":plain\n  Hello #{name}#[br]");

            Assert.That(node.Content, Has.Count.EqualTo(3));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(((TextNode) node.Content[0]).Expression.ToFullString(), Is.EqualTo("\"  Hello \""));
                    Assert.That(((TextNode) node.Content[0]).MustEscape, Is.False);
                    Assert.That(((TextNode) node.Content[1]).Expression.ToFullString(), Is.EqualTo("name"));
                    Assert.That(((TextNode) node.Content[1]).MustEscape, Is.True);
                    Assert.That(((ElementNode) node.Content[2]).Name.ToFullString(), Is.EqualTo("\"br\""));
                }
            );
        }

        [Test]
        public static void Parse_ShouldAllowMissingArguments()
        {
            FilterNode node = AssertParses<FilterNode>(":plain\n  Text");

            Assert.That(node.Arguments, Is.Empty);
        }

        [Test]
        public static void Parse_ShouldAllowMissingContent()
        {
            FilterNode node = AssertParses<FilterNode>(":plain");

            Assert.That(node.Name, Is.EqualTo("plain"));
            Assert.That(node.Source, Is.EqualTo(Source(1, 1, 7)));
            Assert.That(node.Content, Is.Empty);
        }
    }
}
