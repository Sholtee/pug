/********************************************************************************
* LoweringContextTests.SourceMapping.cs                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;
    using Lexer;
    using Parser;

    internal sealed partial class LoweringContextTests
    {
        #region Private
        private static LoweringContext CreateContext(bool requiresSerializableOutput)
        {
            DependencyCollector dependencyCollector = new
            (
                new AssemblyReferenceProvider()
            );
            LoweringRequest request = LoweringRequest.CreateForRuntime
            (
                typeof(object),
                "Views/Page.pug",
                dependencyCollector,
                requiresSerializableOutput
            );

            return new LoweringContext
            (
                new LoweringRuleSet(),
                request,
                [],
                dependencyCollector,
                DocumentMode.NonTerse
            );
        }

        private static SourceSpan CreateSpan(int startColumn, int endColumn) => new
        (
            new SourceDocument("Views/Page.pug"),
            new SourceLocation(2, startColumn),
            new SourceLocation(2, endColumn)
        );

        private static CompilationUnitSyntax CreateUnit(ParameterSyntax parameter) => CompilationUnit()
            .AddMembers
            (
                DelegateDeclaration
                (
                    PredefinedType(Token(SyntaxKind.VoidKeyword)),
                    "Render"
                )
                .AddParameterListParameters(parameter)
            );

        private static CompilationUnitSyntax CreateUnit(params StatementSyntax[] statements) => CompilationUnit()
            .AddMembers
            (
                ClassDeclaration("Page")
                    .AddMembers
                    (
                        MethodDeclaration
                        (
                            PredefinedType(Token(SyntaxKind.VoidKeyword)),
                            "Render"
                        )
                        .WithBody
                        (
                            Block(statements)
                        )
                    )
            );

        private static void AssertFinalizedMapping(LoweringContext context, CompilationUnitSyntax unit, string span, string text) => Assert.That
        (
            context.FinalizeUnit(unit).ToFullString(),
            Does.Contain($"\n#line {span} \"Views/Page.pug\"\n{text}\n#line default\n#line hidden\n")
        );
        #endregion

        [Test]
        public void SetSourceMapping_NullSourceShouldReturnOriginalExpression([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            ExpressionSyntax expression = IdentifierName("value");

            Assert.That(context.SetSourceMapping(new CSharpSyntax<ExpressionSyntax>(expression, null)), Is.SameAs(expression));
        }

        [Test]
        public void SetSourceMapping_NullSourceShouldStillWrapExpression([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            ExpressionSyntax wrapped = context.SetSourceMapping
            (
                CSharp
                (
                    IdentifierName("ready")
                ),
                ParenthesizedExpression
            );

            Assert.That(wrapped.ToFullString(), Is.EqualTo("(ready)"));
        }

        [Test]
        public void SetSourceMapping_NullSourceShouldReturnOriginalStatement([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            StatementSyntax statement = ParseStatement("Call();");

            Assert.That(context.SetSourceMapping(new CSharpSyntax<StatementSyntax>(statement, null)), Is.SameAs(statement));
        }

        [Test]
        public void SetSourceMapping_ShouldPreserveImportedName([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            CSharpSyntax<NameSyntax> name = new
            (
                ParseName("App.  Models"),
                CreateSpan(7, 19)
            );
            NameSyntax mapped = context.SetSourceMapping(name);
            CompilationUnitSyntax unit = CompilationUnit()
                .AddUsings
                (
                    UsingDirective(mapped)
                );

            AssertFinalizedMapping(context, unit, "(2, 7) - (2, 19)", "App.  Models");
        }

        [Test]
        public void SetSourceMapping_ShouldPreserveIterationVariableType([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            TypeSyntax type = context.SetSourceMapping
            (
                ParseTypeName("List< int >"),
                CreateSpan(6, 17)
            );
            ParameterSyntax parameter = Parameter
            (
                Identifier("item")
            )
            .WithType(type);
            CompilationUnitSyntax unit = CreateUnit(parameter);

            AssertFinalizedMapping(context, unit, "(2, 6) - (2, 17)", "List< int >");
        }

        [Test]
        public void SetSourceMapping_ShouldPreserveIterationVariableColumn([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            SyntaxToken identifier = context.SetSourceMapping
            (
                Identifier("item"),
                CreateSpan(20, 24)
            );
            ParameterSyntax parameter = Parameter(identifier)
                .WithType
                (
                    IdentifierName("Item")
                );
            CompilationUnitSyntax unit = CreateUnit(parameter);

            AssertFinalizedMapping(context, unit, "(2, 20) - (2, 24)", "item");
        }

        [Test]
        public void SetSourceMapping_ShouldPreserveMixinParameter([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            CSharpSyntax<ParameterSyntax> parameter = new
            (
                ParseParameterList("(int   value)").Parameters[0],
                CreateSpan(12, 23)
            );
            CompilationUnitSyntax unit = CreateUnit
            (
                context.SetSourceMapping(parameter)
            );

            AssertFinalizedMapping(context, unit, "(2, 12) - (2, 23)", "int   value");
        }

        [Test]
        public void SetSourceMapping_ShouldPreserveMixinArgument([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            CSharpSyntax<ArgumentSyntax> argument = new
            (
                ParseArgumentList("(x+   y)").Arguments[0],
                CreateSpan(7, 13)
            );
            InvocationExpressionSyntax call = InvocationExpression
            (
                IdentifierName("Render")
            )
            .AddArgumentListArguments
            (
                context.SetSourceMapping(argument)
            );
            CompilationUnitSyntax unit = CreateUnit
            (
                ExpressionStatement(call)
            );

            AssertFinalizedMapping(context, unit, "(2, 7) - (2, 13)", "x+   y");
        }

        [Test]
        public void SetSourceMapping_SingleLineCodeShouldUseStatementSpan([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            CSharpSyntax<StatementSyntax> statement = new
            (
                ParseStatement("Call(  x );"),
                CreateSpan(3, 14)
            );
            CodeNode node = new
            (
                CreateSpan(1, 14),
                [statement]
            );
            CompilationUnitSyntax unit = CreateUnit
            (
                context.SetSourceMapping(node, 0)
            );

            AssertFinalizedMapping(context, unit, "(2, 3) - (2, 14)", "Call(  x );");
        }

        [Test]
        public void SetSourceMapping_MultilineCodeShouldPreserveOneMappingAcrossStatements([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            SourceSpan span = new
            (
                new SourceDocument("Views/Page.pug"),
                new SourceLocation(2, 1),
                new SourceLocation(4, 16)
            );
            CodeNode node = new
            (
                span,
                [
                    CSharp
                    (
                        ParseStatement("\n    First(  x );\n")
                    ),
                    CSharp
                    (
                        ParseStatement("    Last(  y );")
                    )
                ]
            );
            CompilationUnitSyntax unit = CreateUnit
            (
                context.SetSourceMapping(node, 0),
                context.SetSourceMapping(node, 1)
            );

            AssertFinalizedMapping(context, unit, "(2, 1) - (4, 16)", "\n    First(  x );\n    Last(  y );");
        }

        // Formatting generated scaffolding must not move embedded C# diagnostic columns.
        [Test]
        public void FinalizeUnit_ShouldPreserveMappedExpression([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            SourceSpan source = new
            (
                new SourceDocument("Views/Page.pug"),
                new SourceLocation(2, 3),
                new SourceLocation(2, 18)
            );
            ExpressionSyntax expression = context.SetSourceMapping
            (
                new CSharpSyntax<ExpressionSyntax>
                (
                    ParseExpression("first+   second"),
                    source
                )
            );
            CompilationUnitSyntax unit = CreateUnit
            (
                ExpressionStatement
                (
                    InvocationExpression
                    (
                        IdentifierName("Write"),
                        ArgumentList
                        (
                            SingletonSeparatedList(Argument(expression))
                        )
                    )
                )
            );

            CompilationUnitSyntax finalized = context.FinalizeUnit(unit);

            Assert.That
            (
                finalized.DescendantNodes().OfType<BinaryExpressionSyntax>().Single().ToFullString(),
                Is.EqualTo
                (
                    "\n#pragma warning restore\n\n#line (2, 3) - (2, 18) \"Views/Page.pug\"\n" +
                    "first+   second\n#line default\n#line hidden\n\n#pragma warning disable\n"
                )
            );
        }

        // A multiline code statement retains its internal indentation in both output modes.
        [Test]
        public void FinalizeUnit_ShouldPreserveMappedStatement([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            SourceSpan source = new
            (
                new SourceDocument("Views/Page.pug"),
                new SourceLocation(2, 3),
                new SourceLocation(3, 20)
            );
            StatementSyntax statement = context.SetSourceMapping
            (
                new CSharpSyntax<StatementSyntax>
                (
                    ParseStatement("if (ready)\n    Call(  value );"),
                    source
                )
            );
            CompilationUnitSyntax unit = CreateUnit(statement);

            CompilationUnitSyntax finalized = context.FinalizeUnit(unit);

            Assert.That
            (
                finalized.DescendantNodes().OfType<IfStatementSyntax>().Single().ToFullString(),
                Is.EqualTo
                (
                    "\n#pragma warning restore\n\n#line (2, 3) - (3, 20) \"Views/Page.pug\"\n" +
                    "if (ready)\n    Call(  value );\n#line default\n#line hidden\n\n#pragma warning disable\n"
                )
            );
        }

        // In the generated C# `return (value);`, only `value` comes from Page.pug.
        // The closing `)` must start in a hidden region because it was added by the wrapper.
        // This must hold in the original syntax tree and after parsing the generated C# text.
        [Test]
        public void FinalizeUnit_ShouldHideGeneratedExpressionSuffix([Values] bool requiresSerializableOutput)
        {
            LoweringContext context = CreateContext(requiresSerializableOutput);
            SourceSpan span = new
            (
                new SourceDocument("Page.pug"),
                new SourceLocation(2, 3),
                new SourceLocation(2, 8)
            );
            ExpressionSyntax mapped = context.SetSourceMapping
            (
                new CSharpSyntax<ExpressionSyntax>
                (
                    IdentifierName("value"),
                    span
                ),
                ParenthesizedExpression
            );
            CompilationUnitSyntax unit = context.FinalizeUnit
            (
                CreateUnit(ReturnStatement(mapped))
            );

            SyntaxTree tree = requiresSerializableOutput ? CSharpSyntaxTree.ParseText(unit.ToFullString()) : unit.SyntaxTree;
            ParenthesizedExpressionSyntax wrapper = tree.GetRoot()
                .DescendantNodes()
                .OfType<ParenthesizedExpressionSyntax>()
                .Single();

            Assert.That(tree.GetLineVisibility(wrapper.CloseParenToken.SpanStart), Is.EqualTo(LineVisibility.Hidden));
        }

        [Test]
        public void FinalizeUnit_ShouldHideGeneratedScaffolding()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: true);
            SourceSpan source = new
            (
                new SourceDocument("Views/Page.pug"),
                new SourceLocation(2, 3),
                new SourceLocation(2, 10)
            );
            StatementSyntax statement = context.SetSourceMapping
            (
                new CSharpSyntax<StatementSyntax>
                (
                    ParseStatement("Call();"),
                    source
                )
            );

            CompilationUnitSyntax finalized = context.FinalizeUnit
            (
                CreateUnit(statement)
            );

            Assert.That(finalized.ToFullString(), Does.StartWith("#line hidden\n"));
        }

        [Test]
        public void FinalizeUnit_WithoutMappingsShouldReturnOriginalUnitWhenSerializationNotRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: false);
            CompilationUnitSyntax unit = CompilationUnit()
                .AddMembers
                (
                    ClassDeclaration("Page")
                );

            Assert.That(context.FinalizeUnit(unit), Is.SameAs(unit));
        }

        [Test]
        public void FinalizeUnit_WithoutMappingsShouldNormalizeUnitWhenSerializationRequired()
        {
            LoweringContext context = CreateContext(requiresSerializableOutput: true);
            CompilationUnitSyntax unit = CompilationUnit()
                .AddMembers
                (
                    ClassDeclaration("Page")
                );

            CompilationUnitSyntax finalized = context.FinalizeUnit(unit);

            Assert.That(finalized.ToFullString(), Is.EqualTo("class Page\n{\n}"));
        }
    }
}

