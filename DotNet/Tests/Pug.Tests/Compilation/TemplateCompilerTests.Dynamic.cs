/********************************************************************************
* TemplateCompilerTests.Dynamic.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    internal static partial class TemplateCompilerTests
    {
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
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS1061"));
            });
        }

    }
}
