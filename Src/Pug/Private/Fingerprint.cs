/********************************************************************************
* Fingerprint.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace Pug
{
    /// <summary>
    /// Creates consistent content fingerprints for incremental generation.
    /// </summary>
    internal static class Fingerprint
    {
        private static readonly byte[] s_separator = [0];

        /// <summary>
        /// Computes the uppercase hexadecimal SHA-256 digest of UTF-8 components separated by null bytes.
        /// </summary>
        public static string Create(params IEnumerable<object?> components)
        {
            using SHA256 algorithm = SHA256.Create();
            bool first = true;

            foreach (object? component in components)
            {
                if (!first)
                    algorithm.TransformBlock(s_separator, 0, s_separator.Length, null, 0);

                first = false;

                byte[] bytes = component switch
                {
                    IEnumerable<byte> b => [.. b],
                    null => [],
                    _ => Encoding.UTF8.GetBytes(component.ToString())
                };

                algorithm.TransformBlock(bytes, 0, bytes.Length, null, 0);
            }

            algorithm.TransformFinalBlock([], 0, 0);
            return BitConverter.ToString(algorithm.Hash).Replace("-", string.Empty);
        }
    }
}
