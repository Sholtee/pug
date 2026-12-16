/********************************************************************************
* PugSourceGeneratorTests.Dynamic.cs                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Compilation.Tests;

    internal sealed partial class PugSourceGeneratorTests
    {
        [TestCase("- int count = JsonData.count;\np= count", "<p>42</p>")]
        [TestCase("- decimal? price = JsonData.price;\np= price", "<p>1.25</p>")]
        [TestCase("- System.DayOfWeek day = JsonData.day;\np= day", "<p>Monday</p>")]
        [TestCase("each (int item) in JsonData.items\n  p= item", "<p>1</p><p>2</p>")]
        [TestCase("each (long item) in JsonData.items\n  p= item", "<p>1</p><p>2</p>")]
        [TestCase("each (string item) in JsonData.names\n  p= item", "<p>Ada</p><p>Grace</p>")]
        [TestCase("each (int item, int index) in JsonData.items\n  p= index + item", "<p>1</p><p>3</p>")]
        public static async Task GeneratedTemplate_ShouldConvertJsonScalarsInConsumerCode(string template, string expected)
        {
            AsyncRenderDelegate<JsonModel> render = CreateRenderer<JsonModel>(template);
            JsonModel model = new("{\"count\":42,\"price\":\"1.25\",\"day\":\"Monday\",\"items\":[1,2],\"names\":[\"Ada\",\"Grace\"]}");

            string html = await render.RenderStringAsync(model, RenderOptions.Default).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo(expected));
        }

        [TestCase("p= JsonData.customer.first_name", "<p>Ada &amp; &lt;Pug&gt;</p>")]
        [TestCase("each (dynamic item) in JsonData.items\n  p= item.name", "<p>Grace</p>")]
        [TestCase("p= JsonData.@class + JsonData.number", "<p>Order 42</p>")]
        public static async Task GeneratedTemplate_ShouldRenderJsonModel(string template, string expected)
        {
            AsyncRenderDelegate<JsonModel> render = CreateRenderer<JsonModel>(template);
            JsonModel model = new("{\"customer\":{\"first-name\":\"Ada & <Pug>\"},\"items\":[{\"name\":\"Grace\"}],\"class\":\"Order \",\"number\":4.2e1}");

            string html = await render.RenderStringAsync(model, RenderOptions.Default).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo(expected));
        }

        [Test]
        public static async Task GeneratedTemplate_ShouldPreserveDynamicPropertiesOnOtherModels()
        {
            AsyncRenderDelegate<IDynamicTemplateData> render = CreateRenderer<IDynamicTemplateData>("p= Data.name\np= Data.NAME\np= Items[0].name");
            Mock<IDynamicTemplateData> model = new(MockBehavior.Strict);
            JsonModel data = new("""{"name":"Ada","NAME":"Grace","items":[{"name":"Lin"}]}""");
            model.SetupGet(static value => value.Data).Returns((object) data.JsonData);
            model.SetupGet(static value => value.StaticData).Returns("unused");
            model.SetupGet(static value => value.Items).Returns([(object) data.JsonData.items[0]]);

            string html = await render.RenderStringAsync(model.Object, RenderOptions.Default).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>Ada</p><p>Grace</p><p>Lin</p>"));
            model.VerifyGet(static value => value.Data, Times.Once);
            model.VerifyGet(static value => value.StaticData, Times.Once);
            model.VerifyGet(static value => value.Items, Times.Once);
            model.VerifyNoOtherCalls();
        }
    }
}
