/********************************************************************************
* SetsRequiredMembersAttribute.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace System.Diagnostics.CodeAnalysis
{
    /// <summary>
    /// Indicates that a constructor initializes all required members.
    /// </summary>
    [AttributeUsage(AttributeTargets.Constructor, Inherited = false)]
    internal sealed class SetsRequiredMembersAttribute : Attribute;
}
