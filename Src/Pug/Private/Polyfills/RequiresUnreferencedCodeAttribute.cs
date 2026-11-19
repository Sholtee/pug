/********************************************************************************
* RequiresUnreferencedCodeAttribute.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace System.Diagnostics.CodeAnalysis
{
    /// <summary>
    /// Indicates that a member may access code removed by trimming.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Class, Inherited = false)]
    [method: ExcludeFromCodeCoverage]
    internal sealed class RequiresUnreferencedCodeAttribute(string message) : Attribute
    {
        [ExcludeFromCodeCoverage]
        public string Message { get; } = message;

        [ExcludeFromCodeCoverage]
        public string? Url { get; set; }
    }
}
