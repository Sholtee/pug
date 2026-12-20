/********************************************************************************
* IsClosedTypeAttribute.cs                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Identifies a class whose direct descendants are restricted to its declaring assembly.
    /// </summary>
    /// <seealso href="https://github.com/dotnet/runtime/blob/af7109c896ccf89111f2246d1db9472428dd50db/src/libraries/System.Private.CoreLib/src/System/Runtime/CompilerServices/IsClosedTypeAttribute.cs#L14">.NET runtime source</seealso>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    internal sealed class IsClosedTypeAttribute : Attribute;
}
