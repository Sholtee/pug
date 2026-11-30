/********************************************************************************
* PugTests.Dynamic.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using Microsoft.CSharp.RuntimeBinder;
using NUnit.Framework;

namespace Pug.Tests
{
    using Compilation;
    using TestUtilities;

    internal sealed partial class PugTests
    {
        public static IEnumerable<TestCaseData> DynamicCases => GetCases("Dynamic");

        // A comma-decimal culture also checks that dynamic scalar output stays invariant.
        [TestCaseSource(nameof(DynamicCases))]
        [SetCulture("fr-FR")]
        public static async Task CompileFile_ShouldRenderExpectedDynamicHtml(string pugFile, string jsonFile, string outputFile, bool prettyPrint)
        {
            using FileStream json = File.OpenRead(jsonFile);
            JsonModel model = new(json);

            string actual = await RenderFileAsync(pugFile, model, prettyPrint).ConfigureAwait(false);
            string expected = ReadExpectedOutput(outputFile);

            Assert.That(actual.NormalizeLineEndings(), Is.EqualTo(expected));
        }

        [Test]
        public static async Task RenderStringAsync_ShouldReuseTemplateWithDifferentJsonModels()
        {
            CompilationResult<JsonModel> result = s_compiler
                .CompileText<JsonModel>("p= JsonData.customer.first_name");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            string first = await result.RenderDelegate!.RenderStringAsync
            (
                new JsonModel("{\"customer\":{\"first-name\":\"Ada & <Pug>\"}}"),
                RenderOptions.Default
            )
            .ConfigureAwait(false);
            JsonModelOptions options = new() { IgnoreCase = true };
            string second = await result.RenderDelegate!.RenderStringAsync
            (
                new JsonModel("{\"CUSTOMER\":{\"FIRST_NAME\":\"Grace\"}}", options),
                RenderOptions.Default
            )
            .ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(first, Is.EqualTo("<p>Ada &amp; &lt;Pug&gt;</p>"));
                Assert.That(second, Is.EqualTo("<p>Grace</p>"));
            });
        }

        [TestCase("{...JsonData.attrs}", "Save &amp; close")]
        [TestCase("!{...JsonData.attrs}", "Save & close")]
        public static async Task RenderStringAsync_ShouldSpreadJsonMembers(string spread, string expectedTitle)
        {
            CompilationResult<JsonModel> result = s_compiler
                .CompileText<JsonModel>($"button({spread})");
            JsonModel model = new("""{"attrs":{"data-title":"Save & close","disabled":false}}""");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            string html = await result.RenderDelegate!.RenderStringAsync(model, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo($"<button data_title=\"{expectedTitle}\"></button>"));
        }

        [Test]
        public static async Task RenderStringAsync_ShouldRenderJsonStyleEntries()
        {
            CompilationResult<JsonModel> result = s_compiler
                .CompileText<JsonModel>("p(style=JsonData.style)");
            JsonModel model = new("""{"style":{"color":"red"}}""");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            string html = await result.RenderDelegate!.RenderStringAsync(model, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p style=\"color:red;\"></p>"));
        }

        [TestCase("dynamic", """{"first-name":"Ada"}""", "<p>first_name:Ada</p>")]
        [TestCase("string", """{"first-name":"Ada"}""", "<p>first_name:Ada</p>")]
        [TestCase("dynamic", """{"missing":null}""", "<p>missing:</p>")]
        [TestCase("string", """{"missing":null}""", "<p>missing:</p>")]
        [TestCase("dynamic", "{}", "")]
        [TestCase("string", "{}", "")]
        public static async Task RenderStringAsync_ShouldEnumerateJsonObjectMembers(string valueType, string json, string expected)
        {
            CompilationResult<JsonModel> result = s_compiler
                .CompileText<JsonModel>($"each ({valueType} Value, string Key) in JsonData.child\n  p #{{Key}}:#{{Value}}");
            JsonModel model = new($"{{\"child\":{json}}}");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            string html = await result.RenderDelegate!.RenderStringAsync(model, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo(expected));
        }

        [TestCase("dynamic", """{"first-name":"Ada","last-name":"Lovelace"}""", "<p>Ada</p><p>Lovelace</p>")]
        [TestCase("string", """{"first-name":"Ada","last-name":"Lovelace"}""", "<p>Ada</p><p>Lovelace</p>")]
        [TestCase("dynamic", """{"missing":null}""", "<p></p>")]
        [TestCase("string", """{"missing":null}""", "<p></p>")]
        [TestCase("dynamic", "{}", "")]
        [TestCase("string", "{}", "")]
        public static async Task RenderStringAsync_ShouldEnumerateJsonObjectValues(string valueType, string json, string expected)
        {
            CompilationResult<JsonModel> result = s_compiler
                .CompileText<JsonModel>($"each ({valueType} Value) in JsonData.child\n  p= Value");
            JsonModel model = new($"{{\"child\":{json}}}");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            string html = await result.RenderDelegate!.RenderStringAsync(model, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo(expected));
        }

        [Test]
        public static async Task RenderStringAsync_ShouldPropagateMissingJsonMemberFailure()
        {
            AsyncRenderDelegate<JsonModel> render = s_compiler
                .CompileText<JsonModel>("p= JsonData.missing")
                .RenderDelegate!;

            await Assert.ThrowsTaskAsync<RuntimeBinderException>
            (
                () => render.RenderStringAsync(new JsonModel("{}"), RenderOptions.Default).AsTask()
            ).ConfigureAwait(false);
        }
    }
}
