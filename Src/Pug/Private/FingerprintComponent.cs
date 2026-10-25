/********************************************************************************
* FingerprintComponent.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug
{
    /// <summary>
    /// Represents a typed input to a content fingerprint.
    /// </summary>
    /// <remarks>
    /// The default value represents null. Standard implicit conversions apply before hashing;
    /// numeric values are encoded with the identity of the selected <see cref="int"/> or <see cref="long"/> case.
    /// </remarks>
    internal union FingerprintComponent(string?, int, long, IEnumerable<byte>, Enum);
}
