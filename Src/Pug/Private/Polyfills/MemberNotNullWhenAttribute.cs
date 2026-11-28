/********************************************************************************
* MemberNotNullWhenAttribute.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace System.Diagnostics.CodeAnalysis
{
    /// <summary>
    /// Guarantees non-null members when the method or property returns the specified value.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, AllowMultiple = true, Inherited = false)]
    [ExcludeFromCodeCoverage]
    internal sealed class MemberNotNullWhenAttribute(bool returnValue, params string[] members) : Attribute
    {
        public MemberNotNullWhenAttribute(bool returnValue, string member) : this(returnValue, [member])
        {
        }

        public bool ReturnValue { get; } = returnValue;

        public string[] Members { get; } = members;
    }
}
