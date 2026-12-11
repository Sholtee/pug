/********************************************************************************
* FileRenderer.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Pug.Tooling.Common
{
    /// <summary>Renders a template to a file only after the renderer completes successfully.</summary>
    internal static class FileRenderer
    {
        public static async Task WriteFileAsync(string destination, byte[] output, int length)
        {
            Directory.CreateDirectory
            (
                Path.GetDirectoryName(destination)!
            );

            using FileStream fs = new(destination, FileMode.Create);
#if !NETCOREAPP3_1_OR_GREATER
            await fs.WriteAsync(output, 0, length, CancellationToken.None).ConfigureAwait(false);
#else
            await fs.WriteAsync(output.AsMemory(0, length), CancellationToken.None).ConfigureAwait(false);
#endif
        }

        public static async Task RenderFileAsync<T>
        (
            AsyncRenderDelegate<T> render,
            T model,
            string destination,
            RenderOptions options,
            Func<string, byte[], int, Task> writeOutput,
            CancellationToken cancellationToken
        ) where T : notnull
        {
            using MemoryStream output = new();
            await render
            (
                new RenderRequest<T>
                {
                    Model = model,
                    Output = output,
                    CancellationToken = cancellationToken
                },
                options
            ).ConfigureAwait(false);

            await writeOutput
            (
                destination,
                output.GetBuffer(),
                (int) output.Length
            ).ConfigureAwait(false);
        }
    }
}