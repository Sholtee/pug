/********************************************************************************
* ILoweringRuleRegistrar.cs                                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.ASTLowerer
{
    /// <summary>
    /// Registers the node rules owned by a concrete lowerer.
    /// </summary>
    internal interface ILoweringRuleRegistrar
    {
        /// <summary>
        /// Registers the owned node rules in <paramref name="rules"/>.
        /// </summary>
        LoweringRuleSet Register(LoweringRuleSet rules);
    }
}
