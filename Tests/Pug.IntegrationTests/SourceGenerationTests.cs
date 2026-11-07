/********************************************************************************
* SourceGenerationTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Text;
using System.Threading.Tasks;

using NUnit.Framework;

[assembly: Pug.PugTemplate("PugFiles/Hello.pug", "Hello")]
[assembly: Pug.PugTemplate("PugFiles/Hello.pug", typeof(int), "ValueHello")]
[assembly: Pug.PugTemplate("PugFiles/Greeting.pug", typeof(Pug.IntegrationTests.PageData), "Greeting")]
[assembly: Pug.PugTemplate("PugFiles/Page.pug", typeof(Pug.IntegrationTests.PageData), "Page")]

namespace Pug.IntegrationTests
{
    [TestFixture]
    internal static class SourceGenerationTests
    {
        [Test]
        public static async Task GeneratedTemplate_ShouldRenderHtmlWithoutModelData()
        {
            using MemoryStream output = new();

            await Templates.Hello
            (
                new RenderRequest<EmptyModel>
                {
                    Output = output,
                    Model = EmptyModel.Instance
                },
                new RenderOptions()
            )
            .ConfigureAwait(false);

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>Hello from the generator</p>"));
        }

        [Test]
        public static async Task GeneratedTemplate_ShouldRenderWithValueTypeModel()
        {
            string html = await Templates.ValueHello.RenderStringAsync
            (
                0,
                new RenderOptions()
            )
            .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>Hello from the generator</p>"));
        }

        [Test]
        public static async Task GeneratedTypedTemplate_ShouldEscapeModelData()
        {
            using MemoryStream output = new();

            await Templates.Greeting
            (
                new RenderRequest<PageData>
                {
                    Output = output,
                    Model = new PageData
                    {
                        Name = "Ada & <Pug>"
                    }
                },
                new RenderOptions()
            )
            .ConfigureAwait(false);

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<h1>Ada &amp; &lt;Pug&gt;</h1>"));
        }

        [Test]
        public static async Task GeneratedTemplate_ShouldRenderIncludedContentInsideInheritedLayout()
        {
            using MemoryStream output = new();

            await Templates.Page
            (
                new RenderRequest<PageData>
                {
                    Output = output,
                    Model = new PageData
                    {
                        Name = "Ada"
                    }
                },
                new RenderOptions()
            )
            .ConfigureAwait(false);

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<main><h1>Ada</h1></main>"));
        }
    }
}
