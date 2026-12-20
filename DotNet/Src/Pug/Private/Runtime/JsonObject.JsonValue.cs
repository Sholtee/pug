/********************************************************************************
* JsonObject.JsonValue.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Dynamic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;

namespace Pug.Runtime
{
    internal sealed partial class JsonObject
    {
        /// <summary>
        /// Dispatches JSON scalar casts during typed iteration. Calling through this interface keeps
        /// the dynamic binder unreachable in Native AOT applications that only use ordinary CLR values.
        /// </summary>
        private interface IJsonScalar
        {
            T Cast<T>();
        }

        /// <summary>
        /// Keeps a scalar's original value while adding target-aware dynamic conversions.
        /// </summary>
        /// <param name="value">A non-null JSON scalar stored as a string, bool, long, or double.</param>
        /// <param name="ignoreCase">Whether enum conversion ignores case in string values.</param>
        /// <remarks>
        /// JSON null is represented directly as null and never reaches this wrapper. Conversions use
        /// <see cref="TryConvert"/>, while other supported dynamic operations use the original CLR value
        /// through <see cref="MetaObject"/>. Results of those operations are not wrapped again.
        /// </remarks>
        /// <example>
        /// <code>
        /// dynamic data = JsonObject.FromString("""{"name":"Ada","suffix":"da","count":2,"enabled":true,"price":1.5}""");
        /// int count = data.count;                       // TryConvert: stored long becomes int.
        /// int length = data.name.Length;                // BindGetMember: string.Length returns 3.
        /// char letter = data.name[1];                   // BindGetIndex: string indexer returns 'd'.
        /// bool match = data.name.EndsWith(data.suffix); // BindInvokeMember: unwraps both strings.
        /// long next = data.count + 1;                   // BindBinaryOperation: long addition returns 3.
        /// bool disabled = !data.enabled;                // BindUnaryOperation: bool negation returns false.
        /// </code>
        /// </example>
        private sealed class JsonValue(object value, bool ignoreCase) : DynamicObject, IFormattable, IJsonScalar
        {
            #region Private
            /// <summary>
            /// Forwards scalar operations to their CLR values and retains custom conversion binding.
            /// </summary>
            /// <param name="expression">The expression that reads the wrapper at the dynamic call site.</param>
            /// <param name="value">The wrapper being inspected while the call site is bound.</param>
            /// <param name="conversions">
            /// The base DynamicObject metaobject, which connects conversion binding to <see cref="TryConvert"/>.
            /// </param>
            private sealed class MetaObject(Expression expression, JsonValue value, DynamicMetaObject conversions) : DynamicMetaObject(expression, BindingRestrictions.Empty, value)
            {
                /// <summary>
                /// Describes a wrapped operand as its stored CLR value so the language binder can use that type.
                /// </summary>
                /// <param name="operand">The receiver or argument supplied by the dynamic runtime.</param>
                /// <returns>A metaobject reading the scalar's value, or the original operand if it is not wrapped.</returns>
                /// <remarks>
                /// The expression reads Value at execution time rather than capturing this scalar as a
                /// constant, so a cached call site can handle another JsonValue instance. The supplied
                /// scalar.Value tells the binder the current CLR type while it builds the rule.
                /// The wrapper type restriction makes the property access safe and preserves existing
                /// restrictions; the fallback binder adds the restrictions needed by the CLR operation.
                /// </remarks>
                /// <example>
                /// For <c>data.left + data.right</c> with JSON integers 2 and 3, both operands become
                /// expressions reading their stored long values, so the binder selects long addition.
                /// A plain C# argument such as the 1 in <c>data.left + 1</c> is left unchanged.
                /// </example>
                private static DynamicMetaObject UnwrapOperand(DynamicMetaObject operand) => operand.Value is JsonValue scalar
                    ? new DynamicMetaObject
                    (
                        Expression.Property
                        (
                            Expression.Convert(operand.Expression, typeof(JsonValue)),
                            nameof(Value)
                        ),
                        BindingRestrictions
                            .GetTypeRestriction(operand.Expression, typeof(JsonValue))
                            .Merge(operand.Restrictions),
                        scalar.Value
                    )
                    : operand;

                /// <summary>
                /// Retains DynamicObject's conversion binding, including calls to <see cref="TryConvert"/>.
                /// </summary>
                /// <param name="binder">The requested target type and implicit or explicit conversion context.</param>
                /// <returns>The conversion rule produced by the base DynamicObject metaobject.</returns>
                /// <remarks>
                /// Unwrapping here would use ordinary CLR conversions and bypass the JSON scalar conversion rules.
                /// </remarks>
                /// <example>
                /// For a JSON integer <c>data.count</c>, <c>int count = data.count;</c> requests an int
                /// conversion through the base metaobject, which can call <c>TryConvert</c>.
                /// </example>
                public override DynamicMetaObject BindConvert(ConvertBinder binder) => conversions.BindConvert(binder);

                /// <summary>
                /// Binds member access, such as data.name.Length, against the stored CLR value.
                /// </summary>
                /// <param name="binder">The member name and language-specific lookup rules.</param>
                /// <returns>The language binder's member-access rule for the unwrapped receiver.</returns>
                /// <example>
                /// With <c>{"name":"Ada"}</c>, <c>data.name.Length</c> reads string.Length and returns 3.
                /// </example>
                public override DynamicMetaObject BindGetMember(GetMemberBinder binder) => binder.FallbackGetMember
                (
                    UnwrapOperand(this)
                );

                /// <summary>
                /// Binds index access against the stored CLR value after unwrapping scalar index arguments.
                /// </summary>
                /// <param name="binder">The language-specific index lookup and overload rules.</param>
                /// <param name="indexes">The index arguments, which may themselves be wrapped JSON scalars.</param>
                /// <returns>The language binder's index-access rule for the unwrapped receiver and indexes.</returns>
                /// <remarks>
                /// Unwrapping preserves each index's CLR type; it does not call <see cref="TryConvert"/>.
                /// A JSON integer is stored as long, so a string index requiring int still needs an explicit cast.
                /// </remarks>
                /// <example>
                /// With <c>{"name":"Ada","index":1}</c>, <c>data.name[1]</c> returns the char 'd'.
                /// <c>data.name[(int) data.index]</c> also works; <c>data.name[data.index]</c> fails
                /// because its unwrapped index is long, which cannot implicitly become int.
                /// </example>
                public override DynamicMetaObject BindGetIndex(GetIndexBinder binder, DynamicMetaObject[] indexes) => binder.FallbackGetIndex
                (
                    UnwrapOperand(this),
                    indexes
                        .Select(UnwrapOperand)
                        .ToArray()
                );

                /// <summary>
                /// Binds a method call on the stored CLR value after unwrapping scalar arguments.
                /// </summary>
                /// <param name="binder">The method name and language-specific overload resolution rules.</param>
                /// <param name="args">The call arguments, which may themselves be wrapped JSON scalars.</param>
                /// <returns>The language binder's method-call rule for the unwrapped receiver and arguments.</returns>
                /// <remarks>
                /// For example, data.name.EndsWith(data.suffix) resolves string members with string arguments.
                /// Overload resolution uses the stored CLR types and does not apply JSON-specific conversions.
                /// </remarks>
                /// <example>
                /// With <c>{"name":"Ada","suffix":"da"}</c>, <c>data.name.EndsWith(data.suffix)</c>
                /// calls string.EndsWith(string) and returns true.
                /// </example>
                public override DynamicMetaObject BindInvokeMember(InvokeMemberBinder binder, DynamicMetaObject[] args) => binder.FallbackInvokeMember
                (
                    UnwrapOperand(this),
                    args
                        .Select(UnwrapOperand)
                        .ToArray()
                );

                /// <summary>
                /// Binds a unary operation, such as negation or a boolean truth test, on the stored CLR value.
                /// </summary>
                /// <param name="binder">The requested unary operation and language-specific operator rules.</param>
                /// <returns>The language binder's operator rule for the unwrapped receiver.</returns>
                /// <example>
                /// With <c>{"count":2,"enabled":true}</c>, <c>-data.count</c> returns long -2 and
                /// <c>!data.enabled</c> returns false. A condition such as <c>if (data.enabled)</c>
                /// also uses unary binding to test the stored bool.
                /// </example>
                public override DynamicMetaObject BindUnaryOperation(UnaryOperationBinder binder) => binder.FallbackUnaryOperation
                (
                    UnwrapOperand(this)
                );

                /// <summary>
                /// Binds a binary operation, such as addition or comparison, using unwrapped operands.
                /// </summary>
                /// <param name="binder">The requested binary operation and language-specific operator rules.</param>
                /// <param name="arg">The right operand; this metaobject represents the left operand.</param>
                /// <returns>The language binder's operator rule, whose result is an ordinary CLR value.</returns>
                /// <example>
                /// With <c>{"left":6,"right":2}</c>, <c>data.left + data.right</c> returns long 8,
                /// while <c>data.left > data.right</c> returns true.
                /// </example>
                public override DynamicMetaObject BindBinaryOperation(BinaryOperationBinder binder, DynamicMetaObject arg) => binder.FallbackBinaryOperation
                (
                    UnwrapOperand(this),
                    UnwrapOperand(arg)
                );
            }
            #endregion

            /// <summary>
            /// Creates the binding adapter that combines JSON conversions with operations on the stored CLR value.
            /// </summary>
            /// <param name="parameter">The expression that reads this wrapper at the dynamic call site.</param>
            /// <returns>A metaobject forwarding conversions to the base adapter and other supported operations to the scalar.</returns>
            /// <example>
            /// When a call site first binds <c>data.name.Length</c>, the runtime gets this adapter for
            /// <c>data.name</c>, then calls its <c>BindGetMember</c> method to resolve Length.
            /// </example>
            public override DynamicMetaObject GetMetaObject(Expression parameter) => new MetaObject
            (
                parameter,
                this,
                base.GetMetaObject(parameter)
            );

            /// <summary>
            /// Attempts a target-aware scalar conversion for a dynamic assignment or cast.
            /// </summary>
            /// <param name="binder">The requested CLR target type; implicit and explicit requests use the same rules.</param>
            /// <param name="result">The converted scalar on success, or null when conversion fails.</param>
            /// <returns>
            /// True when a value is produced; false for unsupported targets or expected conversion failures
            /// so the dynamic binder can apply its fallback.
            /// </returns>
            /// <remarks>
            /// Nullable targets use their underlying type. Already compatible values are returned unchanged,
            /// strings targeting enums use the model's case rule with <see cref="Enum.Parse(Type, string, bool)"/>, and other
            /// supported scalar targets use <see cref="Convert.ChangeType(object, Type, IFormatProvider)"/>
            /// with invariant culture. Numeric values are not converted to enums, and other incompatible
            /// object targets are declined. Invalid enum names, malformed scalar text, incompatible scalar
            /// conversions, and overflow return false; unexpected exceptions propagate.
            /// </remarks>
            /// <example>
            /// With <c>{"count":2,"name":"Ada"}</c>, both <c>int count = data.count;</c> and
            /// <c>int? optional = data.count;</c> produce 2 from the stored long.
            /// Casting <c>(Guid) data.name</c> or <c>(int) data.name</c> returns false from this hook
            /// and leaves failure handling to the binder.
            /// </example>
            public override bool TryConvert(ConvertBinder binder, out object? result)
            {
                // Non-null Nullable<T> values are boxed as T, so conversion can use the same
                // scalar rules for both target forms. JSON null is never wrapped.
                Type target = Nullable.GetUnderlyingType(binder.Type) ?? binder.Type;
                if (target.IsInstanceOfType(Value))
                {
                    result = Value;
                    return true;
                }

                try
                {
                    if (target.IsEnum && Value is string name)
                    {
                        result = Enum.Parse(target, name, ignoreCase);
                        return true;
                    }

                    if (target.IsEnum || Type.GetTypeCode(target) is TypeCode.Object or TypeCode.Empty or TypeCode.DBNull)
                    {
                        result = null;
                        return false;
                    }

                    result = Convert.ChangeType(Value, target, CultureInfo.InvariantCulture);
                    return true;
                }
                catch (Exception exception) when
                (
                    exception is
                        // Enum.Parse rejects empty or unknown enum names.
                        ArgumentException or
                        // Convert.ChangeType cannot parse scalar text as the target type.
                        FormatException or
                        // Convert.ChangeType does not support the scalar/target type pair.
                        InvalidCastException or
                        // Numeric conversions or enum parsing exceed the target type's range.
                        OverflowException
                )
                {
                    result = null;
                    return false;
                }
            }

            /// <summary>
            /// Uses the same binder conversions as a cast in a dynamic template expression.
            /// </summary>
            public T Cast<T>() => (T) (dynamic) this;

            /// <summary>
            /// Formats the stored scalar with invariant culture and its default format.
            /// </summary>
            public override string ToString() => ToString(null, CultureInfo.InvariantCulture);

            /// <summary>
            /// Forwards formatting to the stored scalar when it implements <see cref="IFormattable"/>.
            /// </summary>
            public string ToString(string? format, IFormatProvider? formatProvider) => Value is IFormattable formattable
                ? formattable.ToString(format, formatProvider)
                : Value.ToString();

            /// <summary>
            /// Gets the original non-null CLR scalar without applying any conversion.
            /// </summary>
            public object Value { get; } = value;
        }

        /// <summary>
        /// Exposes the original scalar to rendering code that inspects CLR types.
        /// </summary>
        public static object? Unwrap(object? value) => value is JsonValue scalar ? scalar.Value : value;

        /// <summary>
        /// Applies JSON scalar conversions during typed iteration, retaining normal casts for other values.
        /// </summary>
        public static T Cast<T>(object? value) =>
            value is IJsonScalar scalar ? scalar.Cast<T>() : (T) value!;
    }
}
