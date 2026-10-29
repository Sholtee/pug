/********************************************************************************
* TemplateDiagnostics.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Pug.Compilation
{
    /// <summary>
    /// Contains the diagnostics produced while checking a template.
    /// </summary>
    public class TemplateDiagnostics
    {
        internal TemplateDiagnostics(DiagnosticBag diagnostics)
        {
            Diagnostics = diagnostics.ToReadOnlyList().ToImmutableArray();
            IsSuccess = !diagnostics.HasErrors;
        }

        internal TemplateDiagnostics(TemplateDiagnostics original)
        {
            Diagnostics = original.Diagnostics;
            IsSuccess = original.IsSuccess;
        }

        /// <summary>
        /// Gets an immutable snapshot of the diagnostics in reporting order, including warnings on success.
        /// </summary>
        public IReadOnlyList<SourceDiagnostic> Diagnostics { get; }

        /// <summary>
        /// Gets whether checking completed without error diagnostics. Warnings do not prevent success.
        /// </summary>
        public virtual bool IsSuccess { get; }
    }
}
