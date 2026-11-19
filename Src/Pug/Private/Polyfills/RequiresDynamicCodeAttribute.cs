/********************************************************************************
* RequiresDynamicCodeAttribute.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace System.Diagnostics.CodeAnalysis
{
    /// <summary>
    /// Indicates that a member requires runtime code generation.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Class, Inherited = false)]
    [method: ExcludeFromCodeCoverage]
    internal sealed class RequiresDynamicCodeAttribute(string message) : Attribute
    {
        [ExcludeFromCodeCoverage]
        public string Message { get; } = message;

        [ExcludeFromCodeCoverage]
        public string? Url { get; set; }
    }
}
