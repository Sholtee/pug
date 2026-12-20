/********************************************************************************
* TemplateCompilerTests.Models.cs                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    internal static partial class TemplateCompilerTests
    {
        private class CaptionModel
        {
            public string Caption { get; } = "Public";
        }

        private sealed class ModelWithHiddenCaption : CaptionModel
        {
            private new int Caption { get; } = 42;
        }

        // The zero case passes the default struct. KeyValuePair also has no == operator.
        [TestCase(0)]
        [TestCase(42)]
        public static async Task Compile_ShouldRenderWithStructModelWithoutEqualityOperator(int value)
        {
            AsyncRenderDelegate<KeyValuePair<int, int>> render = s_compiler
                .CompileText<KeyValuePair<int, int>>("p= Value")
                .RenderDelegate!;

            string html = await render
                .RenderStringAsync
                (
                    new KeyValuePair<int, int>(0, value),
                    RenderOptions.Default
                )
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo($"<p>{value}</p>"));
        }

        [TestCase("Title", "<p>base title</p>")]
        [TestCase("Subtitle", "<p>base subtitle</p>")]
        [TestCase("Caption", "<p>derived caption</p>")]
        public static async Task Compile_ShouldReadSelectedModelProperty(string name, string expected)
        {
            CompilationResult<DerivedPropertyModel> result = s_compiler.CompileText<DerivedPropertyModel>($"p= {name}");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That
            (
                await result.RenderDelegate!
                    .RenderStringAsync
                    (
                        new DerivedPropertyModel(),
                        RenderOptions.Default
                    )
                    .ConfigureAwait(false),
                Is.EqualTo(expected)
            );
        }

        [Test]
        public static async Task Compile_ShouldReadInheritedPublicPropertyHiddenByPrivateProperty()
        {
            CompilationOptions options = TestCompilationOptions.Default with { IgnoreAccessibility = true };
            TemplateCompiler compiler = new(options);
            CompilationResult<ModelWithHiddenCaption> result = compiler.CompileText<ModelWithHiddenCaption>("p= Caption");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That
            (
                await result.RenderDelegate!
                    .RenderStringAsync
                    (
                        new ModelWithHiddenCaption(),
                        RenderOptions.Default
                    )
                    .ConfigureAwait(false),
                Is.EqualTo("<p>Public</p>")
            );
        }

        [Test]
        public static async Task Compile_ShouldPreserveDynamicPropertiesOnOtherModels()
        {
            Mock<IDynamicTemplateData> model = new(MockBehavior.Strict);
            JsonModel data = new("""{"name":"Ada","NAME":"Grace","items":[{"name":"Lin"}]}""");
            model
                .SetupGet(static value => value.Data)
                .Returns((object) data.JsonData);
            model
                .SetupGet(static value => value.StaticData)
                .Returns("unused");
            model
                .SetupGet(static value => value.Items)
                .Returns([(object) data.JsonData.items[0]]);
            CompilationResult<IDynamicTemplateData> result = s_compiler
                .CompileText<IDynamicTemplateData>("p= Data.name\np= Data.NAME\np= Items[0].name");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            string html = await result.RenderDelegate!
                .RenderStringAsync(model.Object, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>Ada</p><p>Grace</p><p>Lin</p>"));
            model.VerifyGet(static value => value.Data, Times.Once);
            model.VerifyGet(static value => value.StaticData, Times.Once);
            model.VerifyGet(static value => value.Items, Times.Once);
            model.VerifyNoOtherCalls();
        }

        [TestCase("p= StaticData.name")]
        [TestCase("p= Items.name")]
        public static void Compile_ShouldPreserveStaticPropertyTypeChecking(string template)
        {
            CompilationResult<IDynamicTemplateData> result = s_compiler
                .CompileText<IDynamicTemplateData>(template);

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.RenderDelegate, Is.Null);
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS1061"));
            });
        }
    }
}
