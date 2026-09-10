/********************************************************************************
* NodeTests.Case.cs                                                             *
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
    internal sealed class CaseNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateSectionsAndPreserveFallThrough()
        {
            CaseNode node = AssertParses<CaseNode>
            (
                "case state\n  when State.Ready\n  when State.Pending: p Pending\n  default: p Unknown"
            );

            Assert.That(node.Source, Is.EqualTo(Source(1, 1, 11)));
            Assert.That(node.Value.ToFullString(), Is.EqualTo("state"));
            Assert.That(node.Sections, Has.Count.EqualTo(3));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Sections[0].Value!.Value.ToFullString(), Is.EqualTo("State.Ready"));
                    Assert.That(node.Sections[0].Body, Is.Null);

                    Assert.That(node.Sections[1].Value!.Value.ToFullString(), Is.EqualTo("State.Pending"));
                    Assert.That(AssertSingle<ElementNode>(node.Sections[1].Body!).Name.ToFullString(), Is.EqualTo("\"p\""));

                    Assert.That(node.Sections[2].Value, Is.Null);
                    Assert.That(AssertSingle<ElementNode>(node.Sections[2].Body!).Name.ToFullString(), Is.EqualTo("\"p\""));
                }
            );
        }

        [Test]
        public static void Parse_ShouldRejectDuplicateDefaultSection()
        {
            SourceException error = AssertParseThrows
            (
                "case state\n  default: p First\n  default: p Second"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(DefaultToken))));
                    Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(3, 3)));
                    Assert.That(error.Diagnostics[0].Document, Is.SameAs(TestDocument));
                }
            );
        }

        [Test]
        public static void Parse_ShouldRequireSectionList()
        {
            SourceException error = AssertParseThrows("case state");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(error.Diagnostics[0].Document, Is.SameAs(TestDocument));
                }
            );
        }
    }
}
