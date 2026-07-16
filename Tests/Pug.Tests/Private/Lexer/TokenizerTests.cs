/********************************************************************************
* TokenizerTests.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class TokenizerTests
    {
        [Test]
        public static void TryTokenize_ShouldThrowWhenCurrentModeRejectsInput()
        {
            SourceReader source = new(new StringReader(","));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => Tokenizer.TryTokenize(source, Tokenizer.Attributes).ToArray()
            )!;
            Assert.That(error.Message, Does.Contain(nameof(AttributeToken)));
            Assert.That(error.Message, Does.Contain(nameof(EndAttributesToken)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldThrowWithDefaultAndStatementExpectedTokensWhenDefaultRejectsInput()
        {
            SourceReader source = new(new StringReader("?"));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => Tokenizer.TryTokenize(source).ToArray()
            )!;
            Assert.That(error.Message, Does.Contain(nameof(IndentToken)));
            Assert.That(error.Message, Does.Contain(nameof(NewlineToken)));
            Assert.That(error.Message, Does.Contain(nameof(OutdentToken)));
            Assert.That(error.Message, Does.Contain(nameof(BlockToken)));
            Assert.That(error.Message, Does.Contain(nameof(YieldToken)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Read(0, 1).ToString(), Is.EqualTo("?"));
        }

        [Test]
        public static void TryTokenize_ShouldRejectRawHtml()
        {
            SourceReader source = new(new StringReader("<strong>Raw HTML</strong>"));

            Assert.Throws<InvalidOperationException>(
                () => Tokenizer.TryTokenize(source).ToArray());
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldReturnUnbufferedCodeAndRenderedExpressionTokens()
        {
            AssertTokenize(
                "- var x = 10",
                new UnbufferedCodeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 13),
                    Value = "var x = 10"
                },
                new Location(1, 13));
            AssertTokenize(
                "-\n  var x = 10",
                new UnbufferedCodeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(2, 13),
                    Value = "var x = 10"
                },
                new Location(2, 13));
            AssertTokenize(
                "= title",
                new RenderedExpressionToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 8),
                    Value = "title",
                    MustEscape = true
                },
                new Location(1, 8));

            static void AssertTokenize(string input, Token expectedToken, Location expectedLocation)
            {
                SourceReader source = new(new StringReader(input));

                Token token = Tokenizer.TryTokenize(source, Tokenizer.Statement).First();

                Assert.That(token, Is.EqualTo(expectedToken));
                Assert.That(source.Location, Is.EqualTo(expectedLocation));
            }
        }

        [Test]
        public static void TryTokenize_ShouldCommit()
        {
            SourceReader source = new(new StringReader(":  strong"));

            Token token = Tokenizer.TryTokenize(source, Tokenizer.Tag).First();

            Assert.That(
                token,
                Is.EqualTo(new ColonToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 4)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 4)));
        }

        [Test]
        public static void TryTokenize_ShouldPrioritizeWhileWithoutShadowingWhilePrefixedTag()
        {
            AssertTokenizes(
                "while keepGoing",
                new WhileToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 16),
                    Value = "keepGoing"
                });
            AssertTokenizes(
                "while-loop",
                new TagToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 11),
                    Value = "while-loop"
                });

            static void AssertTokenizes(string input, Token expectedToken)
            {
                SourceReader source = new(new StringReader(input));

                Token token = Tokenizer.TryTokenize(source, Tokenizer.Statement).First();

                Assert.That(token, Is.EqualTo(expectedToken));
                Assert.That(source.Location, Is.EqualTo(expectedToken.End));
            }
        }

        [Test]
        public static void TryTokenize_ShouldPrioritizeWhenWithoutShadowingWhenPrefixedTag()
        {
            AssertTokenizes
            (
                "when Role.Admin",
                new WhenToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 16),
                    Value = "Role.Admin"
                }
            );
            AssertTokenizes
            (
                "when-ever",
                new TagToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 10),
                    Value = "when-ever"
                }
            );

            static void AssertTokenizes(string input, Token expectedToken)
            {
                SourceReader source = new(new StringReader(input));

                Token token = Tokenizer.TryTokenize(source, Tokenizer.Statement).First();

                Assert.That(token, Is.EqualTo(expectedToken));
                Assert.That(source.Location, Is.EqualTo(expectedToken.End));
            }
        }

        [Test]
        public static void TryTokenize_ShouldTokenizePipeTextUsingTextModeRegistrations()
        {
            SourceReader source = new(new StringReader("| Hello #{name}!"));

            Token[] tokens = Tokenizer.TryTokenize(source, Tokenizer.Statement).ToArray();

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new PipeToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2)
                    },
                    new TextToken
                    {
                        Start = new Location(1, 3),
                        End = new Location(1, 9),
                        Value = "Hello "
                    },
                    new TextInterpolationToken
                    {
                        Start = new Location(1, 9),
                        End = new Location(1, 16),
                        Value = "name",
                        MustEscape = true
                    },
                    new TextToken
                    {
                        Start = new Location(1, 16),
                        End = new Location(1, 17),
                        Value = "!"
                    }
                }));
        }

        [Test]
        public static void TryTokenize_ShouldProcessIndentAfterTagAndOutdentAfterText()
        {
            SourceReader source = new(new StringReader("p\n  | hello\nspan"));

            Token[] tokens = Tokenizer.TryTokenize(source).Take(6).ToArray();

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new TagToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2),
                        Value = "p"
                    },
                    new IndentToken
                    {
                        Start = new Location(2, 1),
                        End = new Location(2, 3),
                        Value = 2
                    },
                    new PipeToken
                    {
                        Start = new Location(2, 3),
                        End = new Location(2, 4)
                    },
                    new TextToken
                    {
                        Start = new Location(2, 5),
                        End = new Location(2, 10),
                        Value = "hello"
                    },
                    new OutdentToken
                    {
                        Start = new Location(3, 2),
                        End = new Location(3, 3)
                    },
                    new TagToken
                    {
                        Start = new Location(3, 1),
                        End = new Location(3, 5),
                        Value = "span"
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(3, 5)));
        }

        [Test]
        public static void TryTokenize_ShouldTokenizeAttributeListUsingAttributeModeRegistrations()
        {
            SourceReader source = new(new StringReader("a(href=\"/\", disabled) Home"));

            Token[] tokens = Tokenizer.TryTokenize(source, Tokenizer.Statement).ToArray();

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new TagToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2),
                        Value = "a"
                    },
                    new StartAttributesToken
                    {
                        Start = new Location(1, 2),
                        End = new Location(1, 3)
                    },
                    new AttributeToken
                    {
                        Start = new Location(1, 3),
                        End = new Location(1, 11),
                        Name = "href",
                        Value = "\"/\"",
                        MustEscape = true
                    },
                    new AttributeToken
                    {
                        Start = new Location(1, 13),
                        End = new Location(1, 21),
                        Name = "disabled",
                        Value = "disabled",
                        MustEscape = false
                    },
                    new EndAttributesToken
                    {
                        Start = new Location(1, 21),
                        End = new Location(1, 22)
                    },
                    new TextToken
                    {
                        Start = new Location(1, 23),
                        End = new Location(1, 27),
                        Value = "Home"
                    }
                }));
        }

        [Test]
        public static void TryTokenize_ShouldTokenizeFilterArgumentsAndMultilineContent()
        {
            SourceReader source = new(new StringReader(":my-own-filter(addStart addEnd)\n  Filter\n  Body"));

            Token[] tokens = Tokenizer.TryTokenize(source, Tokenizer.Statement).ToArray();

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new FilterToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 15),
                        Value = "my-own-filter"
                    },
                    new StartAttributesToken
                    {
                        Start = new Location(1, 15),
                        End = new Location(1, 16)
                    },
                    new AttributeToken
                    {
                        Start = new Location(1, 16),
                        End = new Location(1, 24),
                        Name = "addStart",
                        Value = "addStart",
                        MustEscape = false
                    },
                    new AttributeToken
                    {
                        Start = new Location(1, 25),
                        End = new Location(1, 31),
                        Name = "addEnd",
                        Value = "addEnd",
                        MustEscape = false
                    },
                    new EndAttributesToken
                    {
                        Start = new Location(1, 31),
                        End = new Location(1, 32)
                    },
                    new PipelessTextToken
                    {
                        Start = new Location(2, 1),
                        End = new Location(3, 7),
                        Value = "  Filter\n  Body"
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(3, 7)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldTokenizeAndAttributesAfterAttributeList()
        {
            SourceReader source = new(new StringReader("a()&attributes(attrs)"));

            Token[] tokens = Tokenizer.TryTokenize(source, Tokenizer.Statement).ToArray();

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new TagToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2),
                        Value = "a"
                    },
                    new StartAttributesToken
                    {
                        Start = new Location(1, 2),
                        End = new Location(1, 3)
                    },
                    new EndAttributesToken
                    {
                        Start = new Location(1, 3),
                        End = new Location(1, 4)
                    },
                    new AndAttributesToken
                    {
                        Start = new Location(1, 4),
                        End = new Location(1, 22),
                        Value = "attrs"
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 22)));
        }

        [Test]
        public static void TryTokenize_ShouldRejectAndAttributesInsideAttributeList()
        {
            SourceReader source = new(new StringReader("a(&attributes(attrs))"));

            Assert.Throws<InvalidOperationException>(
                () => Tokenizer.TryTokenize(source, Tokenizer.Statement).ToArray());
        }

        [Test]
        public static void TryTokenize_ShouldReturnToDefaultModeAfterDotToken()
        {
            SourceReader source = new(new StringReader("div.\n  kutya\n    cica\np"));

            Token[] tokens = Tokenizer.TryTokenize(source).ToArray();

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new TagToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 4),
                        Value = "div"
                    },
                    new DotToken
                    {
                        Start = new Location(1, 4),
                        End = new Location(1, 5)
                    },
                    new PipelessTextToken
                    {
                        Start = new Location(2, 1),
                        End = new Location(3, 9),
                        Value = "  kutya\n    cica"
                    },
                    new NewlineToken
                    {
                        Start = new Location(4, 1),
                        End = new Location(4, 1)
                    },
                    new TagToken
                    {
                        Start = new Location(4, 1),
                        End = new Location(4, 2),
                        Value = "p"
                    }
                }));
        }

        [Test]
        public static void TryTokenize_ShouldReturnToDefaultModeAfterEmptyPipelessTextBlock()
        {
            SourceReader source = new(new StringReader("p.\nspan"));

            Token[] tokens = Tokenizer.TryTokenize(source).ToArray();

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new TagToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2),
                        Value = "p"
                    },
                    new DotToken
                    {
                        Start = new Location(1, 2),
                        End = new Location(1, 3)
                    },
                    new NewlineToken
                    {
                        Start = new Location(2, 1),
                        End = new Location(2, 1)
                    },
                    new TagToken
                    {
                        Start = new Location(2, 1),
                        End = new Location(2, 5),
                        Value = "span"
                    }
                }));
        }

        [Test]
        public static void TryTokenize_ShouldKeepPipelessTextModeAcrossTextInterpolation()
        {
            SourceReader source = new(new StringReader("p.\n  #{name}\n  Welcome\nspan"));

            Token[] tokens = Tokenizer.TryTokenize(source).ToArray();

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new TagToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2),
                        Value = "p"
                    },
                    new DotToken
                    {
                        Start = new Location(1, 2),
                        End = new Location(1, 3)
                    },
                    new PipelessTextToken
                    {
                        Start = new Location(2, 1),
                        End = new Location(2, 3),
                        Value = "  "
                    },
                    new TextInterpolationToken
                    {
                        Start = new Location(2, 3),
                        End = new Location(2, 10),
                        Value = "name",
                        MustEscape = true
                    },
                    new PipelessTextToken
                    {
                        Start = new Location(2, 10),
                        End = new Location(3, 10),
                        Value = "\n  Welcome"
                    },
                    new NewlineToken
                    {
                        Start = new Location(4, 1),
                        End = new Location(4, 1)
                    },
                    new TagToken
                    {
                        Start = new Location(4, 1),
                        End = new Location(4, 5),
                        Value = "span"
                    }
                }));
        }

        [TestCase("mixin card()span", "span")]
        [TestCase("block content extra", " extra")]
        public static void TryTokenize_ShouldAllowOnlyLineEndAfterCompletedStatements(string input, string remaining)
        {
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => Tokenizer.TryTokenize(source).ToArray()
            )!;

            Assert.That(error.Message, Does.Contain(nameof(EosToken)));
            Assert.That(error.Message, Does.Contain(nameof(IndentToken)));
            Assert.That(error.Message, Does.Contain(nameof(NewlineToken)));
            Assert.That(error.Message, Does.Contain(nameof(OutdentToken)));
            Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
        }

        [Test]
        public static void TryTokenize_ShouldKeepTextInterpolationInTextMode()
        {
            SourceReader source = new(new StringReader("p #{name}!"));

            Token[] tokens = Tokenizer.TryTokenize(source).ToArray();

            Assert.That
            (
                tokens,
                Is.EqualTo
                (
                    new Token[]
                    {
                        new TagToken
                        {
                            Start = new Location(1, 1),
                            End = new Location(1, 2),
                            Value = "p"
                        },
                        new TextInterpolationToken
                        {
                            Start = new Location(1, 3),
                            End = new Location(1, 10),
                            Value = "name",
                            MustEscape = true
                        },
                        new TextToken
                        {
                            Start = new Location(1, 10),
                            End = new Location(1, 11),
                            Value = "!"
                        }
                    }
                )
            );
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldKeepTagModifiersRepeatable()
        {
            SourceReader source = new(new StringReader("div.alpha#main.beta&attributes(attrs)#tail"));

            Token[] tokens = Tokenizer.TryTokenize(source).ToArray();

            Assert.That
            (
                tokens,
                Is.EqualTo
                (
                    new Token[]
                    {
                        new TagToken
                        {
                            Start = new Location(1, 1),
                            End = new Location(1, 4),
                            Value = "div"
                        },
                        new ClassToken
                        {
                            Start = new Location(1, 4),
                            End = new Location(1, 10),
                            Value = "alpha"
                        },
                        new IdToken
                        {
                            Start = new Location(1, 10),
                            End = new Location(1, 15),
                            Value = "main"
                        },
                        new ClassToken
                        {
                            Start = new Location(1, 15),
                            End = new Location(1, 20),
                            Value = "beta"
                        },
                        new AndAttributesToken
                        {
                            Start = new Location(1, 20),
                            End = new Location(1, 38),
                            Value = "attrs"
                        },
                        new IdToken
                        {
                            Start = new Location(1, 38),
                            End = new Location(1, 43),
                            Value = "tail"
                        }
                    }
                )
            );
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldAllowMultipleClassDeclarations()
        {
            SourceReader source = new(new StringReader("div.primary.rounded"));

            Token[] tokens = Tokenizer.TryTokenize(source).ToArray();

            Assert.That
            (
                tokens,
                Is.EqualTo
                (
                    new Token[]
                    {
                        new TagToken
                        {
                            Start = new Location(1, 1),
                            End = new Location(1, 4),
                            Value = "div"
                        },
                        new ClassToken
                        {
                            Start = new Location(1, 4),
                            End = new Location(1, 12),
                            Value = "primary"
                        },
                        new ClassToken
                        {
                            Start = new Location(1, 12),
                            End = new Location(1, 20),
                            Value = "rounded"
                        }
                    }
                )
            );
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldContinueWithLayoutAfterTagRenderedExpression()
        {
            SourceReader source = new(new StringReader("p= title\nspan"));

            Token[] tokens = Tokenizer.TryTokenize(source).ToArray();

            Assert.That
            (
                tokens,
                Is.EqualTo
                (
                    new Token[]
                    {
                        new TagToken
                        {
                            Start = new Location(1, 1),
                            End = new Location(1, 2),
                            Value = "p"
                        },
                        new RenderedExpressionToken
                        {
                            Start = new Location(1, 2),
                            End = new Location(1, 9),
                            Value = "title",
                            MustEscape = true
                        },
                        new NewlineToken
                        {
                            Start = new Location(2, 1),
                            End = new Location(2, 1)
                        },
                        new TagToken
                        {
                            Start = new Location(2, 1),
                            End = new Location(2, 5),
                            Value = "span"
                        }
                    }
                )
            );
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldReturnEosInPipelessTextMode()
        {
            SourceReader source = new(new StringReader(string.Empty));

            Token[] tokens = Tokenizer.TryTokenize(source, Tokenizer.PipelessText).ToArray();

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new EosToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 1)
                    }
                }));
        }
    }
}
