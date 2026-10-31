/********************************************************************************
* UnionAttribute.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Identifies a type whose values belong to a fixed set of case types.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
    internal sealed class UnionAttribute : Attribute;
}
