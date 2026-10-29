/********************************************************************************
* Fingerprint.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Pug
{
    /// <summary>
    /// Represents a typed input to a content fingerprint.
    /// </summary>
    /// <remarks>
    /// The default value represents null. Standard implicit conversions apply before hashing;
    /// numeric values are encoded with the identity of the selected <see cref="int"/> or <see cref="long"/> case.
    /// </remarks>
    internal readonly union FingerprintComponent(string?, int, long, IEnumerable<byte>, Enum);

    /// <summary>
    /// Creates consistent content fingerprints for incremental generation.
    /// </summary>
    internal static class Fingerprint
    {
        #region Private
        private enum ComponentKind : byte
        {
            Null = 0,
            String = 1,
            Bytes = 2,
            Int32 = 3,
            Int64 = 4,
            Enum = 5
        }

        private static byte[] EncodeInt32(int value)
        {
            byte[] bytes = new byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
            return bytes;
        }

        private static byte[] EncodeInt64(long value)
        {
            byte[] bytes = new byte[sizeof(long)];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
            return bytes;
        }

        private static byte[] EncodeEnum(Enum value)
        {
            Type type = value.GetType();

            string
                assemblyName = type.Assembly.GetName().Name,
                typeName = type.FullName;

            int
                assemblyNameLength = Encoding.UTF8.GetByteCount(assemblyName),
                typeNameLength = Encoding.UTF8.GetByteCount(typeName),
                offset = 0;

            byte[] payload = new byte[2 * sizeof(int) + assemblyNameLength + typeNameLength + sizeof(long)];

            BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(offset), assemblyNameLength);
            offset += sizeof(int);
            offset += Encoding.UTF8.GetBytes(assemblyName, 0, assemblyName.Length, payload, offset);

            BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(offset), typeNameLength);
            offset += sizeof(int);
            offset += Encoding.UTF8.GetBytes(typeName, 0, typeName.Length, payload, offset);

            long number = Convert.ToInt64(value, CultureInfo.InvariantCulture);
            BinaryPrimitives.WriteInt64LittleEndian(payload.AsSpan(offset), number);
            return payload;
        }
        #endregion

        /// <summary>
        /// Computes the uppercase hexadecimal SHA-256 digest of typed, length-prefixed components.
        /// </summary>
        /// <remarks>
        /// Supports null, strings, byte sequences, <see cref="int"/>, <see cref="long"/>, and enums.
        /// </remarks>
        public static string Create(params IEnumerable<FingerprintComponent> components)
        {
            using SHA256 algorithm = SHA256.Create();
            byte[] header = new byte[1 + sizeof(int)];

            foreach (FingerprintComponent component in components)
            {
                (ComponentKind kind, byte[] payload) = component switch
                {
                    null => (ComponentKind.Null, []),
                    string text => (ComponentKind.String, Encoding.UTF8.GetBytes(text)),
                    int number => (ComponentKind.Int32, EncodeInt32(number)),
                    long number => (ComponentKind.Int64, EncodeInt64(number)),
                    IEnumerable<byte> bytes => (ComponentKind.Bytes, bytes as byte[] ?? [.. bytes]),
                    Enum value => (ComponentKind.Enum, EncodeEnum(value))
                };

                header[0] = (byte) kind;
                BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(1), payload.Length);

                algorithm.TransformBlock(header, 0, header.Length, null, 0);
                if (payload.Length > 0)
                    algorithm.TransformBlock(payload, 0, payload.Length, null, 0);
            }

            algorithm.TransformFinalBlock([], 0, 0);
            const string c_hexDigits = "0123456789ABCDEF";

            byte[] hash = algorithm.Hash;
            Span<char> characters = stackalloc char[hash.Length * 2];

            for (int i = 0; i < hash.Length; i++)
            {
                characters[i * 2] = c_hexDigits[hash[i] >> 4];
                characters[i * 2 + 1] = c_hexDigits[hash[i] & 0xF];
            }

            return characters.ToString();
        }
    }
}
