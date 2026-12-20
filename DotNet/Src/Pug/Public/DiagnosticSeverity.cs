/********************************************************************************
* DiagnosticSeverity.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug
{
    /// <summary>
    /// Specifies the severity of a diagnostic.
    /// </summary>
    public enum DiagnosticSeverity
    {
        /// <summary>
        /// The diagnostic is hidden from normal presentation.
        /// </summary>
        Hidden = 0,

        /// <summary>
        /// The diagnostic provides informational feedback.
        /// </summary>
        Information = 1,

        /// <summary>
        /// The diagnostic describes a potential problem.
        /// </summary>
        Warning = 2,

        /// <summary>
        /// The diagnostic describes an error that prevents processing.
        /// </summary>
        Error = 3
    }
}
