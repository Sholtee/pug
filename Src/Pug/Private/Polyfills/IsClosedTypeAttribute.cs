/********************************************************************************
* IsClosedTypeAttribute.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Identifies a class whose direct descendants are restricted to its declaring assembly.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    internal sealed class IsClosedTypeAttribute : Attribute;
}
