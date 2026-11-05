/********************************************************************************
* PugSourceGeneratorTests.RenderingCancellation.cs                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Moq;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    internal sealed partial class PugSourceGeneratorTests
    {
        #region Private
        /// <summary>Compiles a generated catalog so tests invoke the actual emitted rendering delegate.</summary>
        private static AsyncRenderDelegate<object> CreateCancellationRenderer(string template)
        {
            CSharpCompilation compilation = CreateCompilation("[assembly: Pug.PugTemplate(\"Cancellation.pug\", \"Page\")]")
                .WithAssemblyName($"Pug.Cancellation.{Guid.NewGuid():N}");
            GeneratorDriver driver = CreatePugDriver
            (
                new MemoryAdditionalText
                (
                    VirtualPath("Cancellation.pug"),
                    template
                )
            );
            driver.RunGeneratorsAndUpdateCompilation(compilation, out Microsoft.CodeAnalysis.Compilation augmented, out _);
            using MemoryStream assemblyStream = new();
            EmitResult emit = augmented.Emit(assemblyStream);
            Assert.That
            (
                emit.Success,
                Is.True,
                string.Join
                (
                    Environment.NewLine,
                    emit.Diagnostics.Where(static diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)
                )
            );
            Assembly assembly = Assembly.Load
            (
                assemblyStream.ToArray()
            );
            return (AsyncRenderDelegate<object>) assembly
                .GetType("Pug.Templates")!
                .GetProperty("Page")!
                .GetValue(null)!;
        }
        #endregion

        [Test]
        public static void GeneratedRenderAsync_ShouldPreserveTemplateFailureWithCanceledToken()
        {
            AsyncRenderDelegate<object> render = CreateCancellationRenderer("- throw new System.InvalidOperationException(\"template failure\");");
            CancellationToken token = new(true);
            using MemoryStream output = new();

            InvalidOperationException exception = Assert.ThrowsAsync<InvalidOperationException>
            (
                () => render
                (
                    output,
                    new RenderingOptions<object>
                    {
                        Model = new object()
                    },
                    token
                )
                .AsTask()
            )!;

            Assert.That(exception.Message, Is.EqualTo("template failure"));
        }

        [TestCase("p= cancellation.CanBeCanceled")]
        [TestCase("mixin panel()\n  p= cancellation.CanBeCanceled\n+panel()")]
        [TestCase("mixin panel()\n  block\n+panel()\n  p= cancellation.CanBeCanceled")]
        public static async Task GeneratedRenderAsync_ShouldCaptureInvocationTokenInTemplateCode(string template)
        {
            AsyncRenderDelegate<object> render = CreateCancellationRenderer(template);
            using CancellationTokenSource source = new();

            string html = await render.RenderStringAsync
            (
                new RenderingOptions<object>
                {
                    Model = new object()
                },
                source.Token
            )
            .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>True</p>"));
        }

        [Test]
        public static void GeneratedRenderAsync_ShouldForwardFilterCancellationAndDiscardBufferedOutput()
        {
            AsyncRenderDelegate<object> render = CreateCancellationRenderer("p buffered\n:cancel");
            using CancellationTokenSource source = new();
            Mock<AsyncFilterDelegate> filter = new(MockBehavior.Strict);
            filter
                .Setup
                (
                    callback => callback
                    (
                        It.IsAny<FilterRequest>(),
                        source.Token
                    )
                )
                .Callback(source.Cancel)
                .Returns
                (
                    new ValueTask<string>("discarded")
                );
            RenderingOptions<object> options = new RenderingOptions<object>
            {
                Model = new object()
            }
            .WithFilter("cancel", filter.Object);
            using MemoryStream output = new();

            OperationCanceledException exception = Assert.ThrowsAsync<OperationCanceledException>
            (
                () => render(output, options, source.Token).AsTask()
            )!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(source.Token));
                    Assert.That(output.Length, Is.Zero);
                    Assert.That(output.CanWrite, Is.True);
                }
            );
        }
    }
}
