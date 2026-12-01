/********************************************************************************
* Program.cs                                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

using Pug;
using Pug.NativeAotTests;

[assembly: PugTemplate("PugFiles/Attributes.pug", "Attributes")]
[assembly: PugTemplate("PugFiles/Iteration.pug", typeof(Inventory), "Iteration")]
[assembly: PugTemplate("PugFiles/Panels.pug", "Panels")]

namespace Pug.NativeAotTests
{
    internal static class Program
    {
        private static bool MatchesHtml(string expected, string actual, [CallerMemberName] string test = "")
        {
            if (actual == expected)
                return true;

            Console.Error.WriteLine($"{test} failed.\nExpected [{expected}]\nActual   [{actual}]");
            return false;
        }

        private static async Task<bool> Attributes_ShouldSpreadAnonymousProperties()
        {
            string html = await Templates.Attributes.RenderStringAsync(EmptyModel.Instance, RenderOptions.Default)
                .ConfigureAwait(false);
            return MatchesHtml("""<button class="action" title="Save &amp; close" type="button" data-label="A &amp; B">Save</button>""", html);
        }

        private static async Task<bool> Panels_ShouldRender()
        {
            RenderOptions options = RenderOptions.Default
                .WithFilter
                (
                    "heading",
                    static request => new ValueTask<string>($"<h1>{request.Content.Trim()}</h1>")
                );
            string html = await Templates.Panels.RenderStringAsync(EmptyModel.Instance, options)
                .ConfigureAwait(false);
            return MatchesHtml("<section><h1>Stock</h1></section>", html);
        }

        private static async Task<bool> WithFilterProvider_ShouldRenderFromAType()
        {
            RenderOptions options = RenderOptions.Default
                .WithFilterProvider(typeof(RegisteredFilterProvider));
            string html = await Templates.Panels.RenderStringAsync(EmptyModel.Instance, options)
                .ConfigureAwait(false);
            return MatchesHtml("<section><h2>Stock</h2></section>", html);
        }

        private static async Task<bool> Iteration_ShouldRenderTypedCollections()
        {
            Inventory model = new
            (
                ["Jam"],
                new Dictionary<string, int>
                {
                    ["J1"] = 3
                }
            );
            string html = await Templates.Iteration.RenderStringAsync(model, RenderOptions.Default)
                .ConfigureAwait(false);
            return MatchesHtml("""<p>0: Jam</p><input name="J1" value="3"/><p>3</p><p>J1=3</p>""", html);
        }

        private static async Task<int> Main()
        {
            // PublishAot disables dynamic code in the managed runtimeconfig too.
            // A CoreCLR launch of that intermediate DLL still has a trusted platform assembly list.
            if (RuntimeFeature.IsDynamicCodeSupported || AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is not null)
            {
                await Console.Error.WriteLineAsync("Native AOT tests require the published native executable.").ConfigureAwait(false);
                return 1;
            }

            if
            (
                !await Attributes_ShouldSpreadAnonymousProperties().ConfigureAwait(false) ||
                !await Panels_ShouldRender().ConfigureAwait(false) ||
                !await WithFilterProvider_ShouldRenderFromAType().ConfigureAwait(false) ||
                !await Iteration_ShouldRenderTypedCollections().ConfigureAwait(false)
            )
                return 1;

            await Console.Out.WriteLineAsync("Native AOT rendering tests passed.").ConfigureAwait(false);
            return 0;
        }
    }
}
