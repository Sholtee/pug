/********************************************************************************
* JsonModelTests.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

[assembly: Pug.PugTemplate("PugFiles/Json.pug", typeof(Pug.JsonModel), "Json")]
[assembly: Pug.PugTemplate("PugFiles/JsonScalars.pug", typeof(Pug.JsonModel), "JsonScalars")]
[assembly: Pug.PugTemplate("PugFiles/JsonMembers.pug", typeof(Pug.JsonModel), "JsonMembers")]
[assembly: Pug.PugTemplate("PugFiles/Dynamic.pug", typeof(Pug.IntegrationTests.IDynamicPageData), "Dynamic")]

namespace Pug.IntegrationTests
{
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "The packaged generator references this public consumer contract.")]
    public interface IDynamicPageData
    {
        dynamic Data { get; }
    }

    [TestFixture]
    internal static class JsonModelTests
    {
        private static JsonModel ReadJsonModel(string fileName, JsonModelOptions? options = null)
        {
            using Stream json = File.OpenRead
            (
                Path.Combine(TestContext.CurrentContext.TestDirectory, "JsonFiles", fileName)
            );
            return new JsonModel(json, options);
        }

        private sealed class DynamicPageData(dynamic data) : IDynamicPageData
        {
            public dynamic Data { get; } = data;
        }

        [Test]
        public static async Task GeneratedTemplate_ShouldConvertPackagedJsonScalars()
        {
            JsonModel model = ReadJsonModel("Scalars.json");

            string html = await Templates.JsonScalars.RenderStringAsync(model, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p disabled=\"disabled\" data-count=\"42\">Monday</p>"));
        }

        [Test]
        public static async Task GeneratedTemplate_ShouldEnumerateJsonObjectMembers()
        {
            JsonModel model = ReadJsonModel("Members.json");

            string html = await Templates.JsonMembers.RenderStringAsync(model, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>first_name:Ada</p>"));
        }

        [Test]
        public static async Task GeneratedTemplate_ShouldConsumePackagedJsonModel()
        {
            JsonModel model = ReadJsonModel
            (
                "Page.json",
                JsonModelOptions.Default with
                {
                    IgnoreCase = true
                }
            );

            string html = await Templates.Json.RenderStringAsync(model, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<h1>Ada &amp; &lt;Pug&gt;</h1><p>Grace</p>"));
        }

        [Test]
        public static async Task GeneratedTemplate_ShouldConsumePackagedStreamModel()
        {
            JsonModel model;
            using
            (
                FileStream stream = File.OpenRead
                (
                    Path.Combine(TestContext.CurrentContext.TestDirectory, "JsonFiles", "Stream.json")
                )
            )
                model = new JsonModel
                (
                    stream,
                    JsonModelOptions.Default with
                    {
                        IgnoreCase = true
                    }
                );

            string html = await Templates.Json.RenderStringAsync(model, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<h1>Áda &amp; &lt;Pug&gt;</h1><p>Grace</p>"));
        }

        [Test]
        public static async Task GeneratedTemplate_ShouldConsumeOtherDynamicModels()
        {
            JsonModel model = ReadJsonModel("Dynamic.json");
            IDynamicPageData page = new DynamicPageData((object) model.JsonData);

            string html = await Templates.Dynamic.RenderStringAsync(page, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>Ada</p>"));
        }
    }
}
