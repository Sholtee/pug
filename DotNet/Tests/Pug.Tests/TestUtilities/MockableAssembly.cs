/********************************************************************************
* MockableAssembly.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Reflection;

namespace Pug.TestUtilities
{
    /// <summary>
    /// Provides an assembly type that Moq can proxy on every target framework.
    /// </summary>
    // Assembly is serializable on .NET Framework but lacks the constructor Castle
    // requires. This subclass does not inherit the Serializable attribute.
    internal abstract class MockableAssembly : Assembly
    {
    }
}
