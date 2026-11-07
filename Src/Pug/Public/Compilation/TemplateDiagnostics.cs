/********************************************************************************
* TemplateDiagnostics.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Compilation
{
    /// <summary>
    /// Contains the diagnostics produced while checking a template.
    /// </summary>
    public class TemplateDiagnostics
    {
        internal TemplateDiagnostics(DiagnosticBag diagnostics)
        {
            Diagnostics = diagnostics.ToReadOnlyList();
            IsSuccess = !diagnostics.HasErrors;
        }

        /// <summary>
        /// Gets an immutable snapshot of the diagnostics in reporting order, including warnings on success.
        /// </summary>
        public IReadOnlyList<Diagnostic> Diagnostics { get; }

        /// <summary>
        /// Gets whether checking completed without error diagnostics. Warnings do not prevent success.
        /// </summary>
        public virtual bool IsSuccess { get; }
    }
}
