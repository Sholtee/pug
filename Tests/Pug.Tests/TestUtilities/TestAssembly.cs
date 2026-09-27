/********************************************************************************
* TestAssembly.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Reflection;

namespace Pug.TestUtilities
{
    internal sealed class TestAssembly(string path) : Assembly
    {
        public override AssemblyName GetName() => AssemblyName.GetAssemblyName(Location);

        public override AssemblyName[] GetReferencedAssemblies()
        {
            DependencyTraversalCount++;
            return [];
        }

        public override string Location { get; } = path;

        public int DependencyTraversalCount { get; private set; }
    }
}
