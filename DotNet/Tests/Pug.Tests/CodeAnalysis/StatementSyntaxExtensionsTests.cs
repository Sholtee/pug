/********************************************************************************
* StatementSyntaxExtensionsTests.cs                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.CodeAnalysis.Tests
{
    [TestFixture]
    internal sealed class StatementSyntaxExtensionsTests
    {
        [TestCase("{ goto done; done: ; }", "goto")]
        [TestCase("switch (value) { case 1: goto default; default: break; }", "goto")]
        [TestCase("while (ready) goto case 2;", "goto")]
        [TestCase("[A] break;", "break")]
        [TestCase("[A] continue;", "continue")]
        [TestCase("for (;;) { [A] return value; }", "return")]
        [TestCase("switch (value) { default: continue; }", "continue")]
        [TestCase("{ while (ready) break; continue; return; }", "continue")]
        [TestCase("try { Work(); } catch { if (failed) break; }", "break")]
        public static void TryFindEscapingJump_ShouldIdentifyTheFirstProhibitedKeyword(string source, string expectedKeyword)
        {
            StatementSyntax statement = ParseStatement(source);
            int expectedStart = source.IndexOf(expectedKeyword, StringComparison.Ordinal);

            Assert.That(statement.TryFindEscapingJump(out SyntaxToken keyword), Is.True);
            Assert.That(keyword, Is.EqualTo(statement.FindToken(expectedStart)));
        }

        [TestCase("for (;;) break;")]
        [TestCase("foreach (var item in items) continue;")]
        [TestCase("foreach (var (key, value) in pairs) break;")]
        [TestCase("do continue; while (ready);")]
        [TestCase("while (ready) switch (value) { default: continue; }")]
        [TestCase("switch (value) { default: break; }")]
        [TestCase("{ void Local() { return; } }")]
        [TestCase("void Local() { goto done; done: ; }")]
        [TestCase("Invoke(() => { goto done; done: ; });")]
        [TestCase("Action action = () => { return; };")]
        [TestCase("Invoke(delegate { return; });")]
        [TestCase("if (Any(x => { return x; })) Act();")]
        public static void TryFindEscapingJump_ShouldIgnoreJumpsWithLocalTargets(string source)
        {
            StatementSyntax statement = ParseStatement(source);

            Assert.That(statement.TryFindEscapingJump(out _), Is.False);
        }
    }
}
