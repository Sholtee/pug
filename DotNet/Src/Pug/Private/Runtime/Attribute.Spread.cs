/********************************************************************************
* Attribute.Spread.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Pug.Runtime
{
    public static partial class Attribute
    {
        #region Private
        /// <summary>
        /// Captures the readable instance properties of one spread operand.
        /// </summary>
        private sealed class ObjectAttributes<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(T value) : ReadOnlyDictionary<string, object?>(s_implementation(value))
        {
            private static readonly Func<T, Dictionary<string, object?>> s_implementation = CreateProjection();

            /// <summary>
            /// Builds a projection once per declared type so each spread evaluates only its getters.
            /// </summary>
            private static Func<T, Dictionary<string, object?>> CreateProjection()
            {
                ParameterExpression
                    value = Expression.Parameter(typeof(T)),
                    attributes = Expression.Variable(typeof(Dictionary<string, object?>));

                List<Expression> body = [];

                foreach (PropertyInfo property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
                    if (property.GetMethod is { IsPublic: true } && property.GetIndexParameters().Length is 0)
                        body.Add
                        (
                            Expression.Call
                            (
                                ((Delegate) SetItem).Method,
                                attributes,
                                Expression.Constant(property.Name),
                                Expression.Convert
                                (
                                    Expression.Property(value, property),
                                    typeof(object)
                                )
                            )
                        );

                body.Insert
                (
                    0,
                    Expression.Assign
                    (
                        attributes,
                        Expression.Call
                        (
                            ((Delegate) CreateDict).Method,
                            Expression.Constant(body.Count)
                        )
                    )
                );

                body.Add(attributes);

                return Expression
                    .Lambda<Func<T, Dictionary<string, object?>>>
                    (
                        Expression.Block([attributes], body),
                        value
                    )
                    .Compile();

                // Hidden properties can share a name and must contribute a single dictionary entry.
                static void SetItem(Dictionary<string, object?> dict, string key, object? value) => dict[key] = value;

                static Dictionary<string, object?> CreateDict(int capacity) => new(capacity);
            }
        }
        #endregion

        /// <summary>
        /// Creates a spread from dictionary entries, JSON model members, or the public readable
        /// non-indexed instance properties of <typeparamref name="T"/>.
        /// </summary>
        /// <param name="value">The object supplying attribute names and values.</param>
        /// <param name="mustEscape">Whether the writer should HTML-escape the contributed values.</param>
        /// <example><code>Attribute.Spread(new { title = "Save &amp; close" })</code></example>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AttributeItem Spread<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(T value, bool mustEscape = true) => new
        (
            null,
            value as IDictionary ?? new ObjectAttributes<T>(value),
            AttributeItemFlags.Spread | (mustEscape ? AttributeItemFlags.MustEscape : AttributeItemFlags.None)
        );
    }
}
