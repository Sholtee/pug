/********************************************************************************
* TestCompilationOptions.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.TestUtilities
{
    using Compilation;

    /// <summary>
    /// Provides runtime compilation settings appropriate for the test host.
    /// </summary>
    internal static class TestCompilationOptions
    {
        #region Private
        private static CompilationOptions CreateDefault()
        {
#if NETCOREAPP
            return CompilationOptions.Default with
            {
                AssemblyLoader = new AssemblyLoadContextCompiledAssemblyLoader()
            };
#else
            return CompilationOptions.Default;
#endif
        }
        #endregion

        /// <summary>
        /// Gets runtime compilation settings appropriate for the current test host.
        /// </summary>
        public static CompilationOptions Default { get; } = CreateDefault();
    }
}
