/********************************************************************************
* Tokens.cs                                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Identifies a one-based position in a Pug source document.
    /// </summary>
    internal readonly record struct Location(int Line, int Column);

    /// <summary>
    /// Base type for tokens emitted by the Pug lexer.
    /// </summary>
    internal abstract record Token
    {
        /// <summary>
        /// Gets the inclusive source location where the token begins.
        /// </summary>
        public required Location Start { get; init; }

        /// <summary>
        /// Gets the exclusive source location where the token ends.
        /// </summary>
        public required Location End { get; init; }

        protected static bool TryTokenizePlaceholder(SourceReader source, out Token? token)
        {
            _ = source;

            token = null;
            return false;
        }
    }

    /// <summary>
    /// Base type for lexer tokens that carry a typed value.
    /// </summary>
    /// <typeparam name="TValue">The token value type.</typeparam>
    internal abstract record ValueToken<TValue> : Token
    {
        /// <summary>
        /// Gets the value captured by the token.
        /// </summary>
        public required TValue Value { get; init; }
    }

    /// <summary>
    /// Base type for value tokens that may write their value to the rendered output.
    /// </summary>
    /// <typeparam name="TValue">The rendered value type.</typeparam>
    internal abstract record RenderedValueToken<TValue> : ValueToken<TValue>
    {
        /// <summary>
        /// Gets a value indicating whether the token writes content to the rendered output.
        /// </summary>
        public required bool IsRendered { get; init; }
    }

    /// <summary>
    /// Base type for renderable value tokens whose value has escaping semantics.
    /// </summary>
    /// <typeparam name="TValue">The rendered value type.</typeparam>
    internal abstract record RenderedValueTokenEx<TValue> : RenderedValueToken<TValue>
    {
        /// <summary>
        /// Gets a value indicating whether the rendered value must be HTML-escaped.
        /// </summary>
        public required bool MustEscape { get; init; }
    }

    /// <summary>
    /// Base type for value tokens that can declare or pass C# arguments.
    /// </summary>
    /// <typeparam name="TValue">The token value type.</typeparam>
    internal abstract record ArgumentsToken<TValue> : ValueToken<TValue>
    {
        /// <summary>
        /// Gets the comma-separated C# arguments, or <see langword="null" /> when none were provided.
        /// </summary>
        public required string? Arguments { get; init; }
    }

    /// <summary>
    /// Base type for iteration tokens that bind a variable and evaluate a C# expression.
    /// </summary>
    /// <typeparam name="TValue">The iteration binding value type.</typeparam>
    internal abstract record IterationToken<TValue> : ValueToken<TValue>
    {
        /// <summary>
        /// Gets the C# expression that produces the values being iterated.
        /// </summary>
        public required string Expression { get; init; }
    }

    /// <summary>
    /// Represents the <c>:</c> token used by inline tag nesting.
    /// </summary>
    /// <example><code><![CDATA[p: strong Name]]></code></example>
    internal sealed record ColonToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            token = null;

            if (source.Peek(0) != ':')
                return false;

            int spaces = source.Skip(1, " ");

            if (spaces is 0)
                return false;

            token = new ColonToken
            {
                Start = source.Location,
                End = source.Commit(1 + spaces)
            };

            return true;
        }
    }

    /// <summary>
    /// Represents the <c>&amp;attributes</c> token that expands an object into element attributes.
    /// </summary>
    /// <example><code><![CDATA[div#foo(attr-1="foo")&attributes(new Dictionary<string, object?> { ["attr-2"] = "bar" })]]></code></example>
    internal sealed record AndAttributesToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            const string Attributes = "&attributes(";

            token = null;

            if (!source.Read(0, Attributes.Length).Equals(Attributes.AsSpan(), StringComparison.Ordinal))
                return false;

            if (!ExpressionReader.TryReadEnclosed(source, Attributes.Length - 1, '(', out int tokenEnd))
                return false;

            token = new AndAttributesToken
            {
                Start = source.Location,
                Value = source.Read(Attributes.Length, tokenEnd - Attributes.Length - 1).ToString(),
                End = source.Commit(tokenEnd),
            };

            return true;
        }
    }

    /// <summary>
    /// Represents an <c>attribute</c> token for a single attribute name and its C# value expression.
    /// </summary>
    /// <example><code><![CDATA[input(type="checkbox" checked)]]></code></example>
    internal sealed record AttributeToken : RenderedValueTokenEx<string>
    {
        private const string s_whitespace = " \t\r\n";

        /// <summary>
        /// Gets the attribute name.
        /// </summary>
        public required string Name { get; init; }

        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            token = null;

            int leadingWhitespace = source.Skip(0, s_whitespace);

            if (!TryReadName(source, leadingWhitespace, out string name, out int offset))
                return false;

            if (!TryReadValue(source, offset, out string value, out bool mustEscape, out int tokenEnd))
            {
                value = name;
                tokenEnd = offset;
                mustEscape = false;
            }

            int trailingOffset = tokenEnd + source.Skip(tokenEnd, s_whitespace);

            if (source.Peek(trailingOffset) is ',')
                trailingOffset++;

            token = new AttributeToken
            {
                Start = source.Commit(leadingWhitespace),
                End = source.Commit(tokenEnd - leadingWhitespace),
                Name = name,
                Value = value,
                IsRendered = true,
                MustEscape = mustEscape
            };

            source.Commit(trailingOffset - tokenEnd);

            return true;
        }

        private static bool TryReadName(SourceReader source, int start, out string name, out int tokenEnd)
        {
            // ')' closes the attributes list and ',' separates attributes; neither can start a name.
            ReadOnlySpan<char> value = source.ReadUntil(start, "),!='\" \t\r\n");

            if (value.IsEmpty)
            {
                name = string.Empty;
                tokenEnd = start;
                return false;
            }

            name = value.ToString();
            tokenEnd = start + value.Length;
            return true;
        }

        private static bool TryReadValue(SourceReader source, int offset, out string value, out bool mustEscape, out int tokenEnd)
        {
            value = null!;
            mustEscape = false;
            tokenEnd = 0;

            int offsetAfterName = offset + source.Skip(offset, s_whitespace);

            switch (source.Peek(offsetAfterName))
            {
                case '=':
                    mustEscape = true;
                    offsetAfterName++;
                    break;

                case '!' when source.Peek(offsetAfterName + 1) is '=':
                    mustEscape = false;
                    offsetAfterName += 2;
                    break;

                default:
                    return false;
            }

            int valueStart = offsetAfterName + source.Skip(offsetAfterName, s_whitespace);

            switch (source.Peek(valueStart))
            {
                case '\'' or '"':
                    if (!ExpressionReader.TryReadQuoted(source, valueStart, out string text, out tokenEnd))
                        return false;

                    value = text;
                    return true;

                case '(':
                    if (!ExpressionReader.TryReadEnclosed(source, valueStart, '(', out tokenEnd))
                        return false;

                    value = source.Read(valueStart + 1, tokenEnd - valueStart - 2).ToString();
                    return true;

                default:
                    if (!ExpressionReader.TryReadBare(source, valueStart, " \t\r\n),", out string expression, out tokenEnd))
                        return false;

                    value = expression;
                    return true;
            }
        }

    }

    /// <summary>
    /// Represents a <c>block</c> token for an inheritance block declaration or modification.
    /// </summary>
    /// <example><code><![CDATA[block content]]></code></example>
    internal sealed record BlockToken : ValueToken<string>
    {
        private const string
            append = nameof(append),
            prepend = nameof(prepend),
            block = nameof(block);

        /// <summary>
        /// Gets the way the block changes inherited content.
        /// </summary>
        public required BlockMode Mode { get; init; }

        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryReadModifiedBlock(source, append, BlockMode.Append, out token) ||
            TryReadModifiedBlock(source, prepend, BlockMode.Prepend, out token) ||
            TryReadBlock(source, 0, block, BlockMode.Replace, out token);

        /// <summary>
        /// Reads either <c>append name</c>, <c>prepend name</c>, or their <c>block append name</c>/<c>block prepend name</c> aliases.
        /// </summary>
        private static bool TryReadModifiedBlock(SourceReader source, string keyword, BlockMode mode, out Token? token)
        {
            if (TryReadKeyword(source, 0, block, out int offset) && TryReadBlock(source, offset, keyword, mode, out token))
                return true;

            return TryReadBlock(source, 0, keyword, mode, out token);
        }

        /// <summary>
        /// Reads a block directive made of one keyword and a required block name.
        /// </summary>
        private static bool TryReadBlock(SourceReader source, int offset, string keyword, BlockMode mode, out Token? token)
        {
            token = null;

            if (!TryReadKeyword(source, offset, keyword, out int nameStart))
                return false;

            if (!TryReadName(source, nameStart, out string name, out int tokenEnd))
                return false;

            token = new BlockToken
            {
                Start = source.Location,
                End = source.Commit(tokenEnd),
                Value = name,
                Mode = mode
            };

            return true;
        }

        /// <summary>
        /// Reads a keyword followed by at least one space and returns the offset after that separator.
        /// </summary>
        private static bool TryReadKeyword(SourceReader source, int offset, string keyword, out int nextOffset)
        {
            nextOffset = offset;

            if (!source.Read(offset, keyword.Length).Equals(keyword.AsSpan(), StringComparison.Ordinal))
                return false;

            int spaces = source.Skip(offset + keyword.Length, " ");

            if (spaces is 0)
                return false;

            nextOffset = offset + keyword.Length + spaces;
            return true;
        }

        /// <summary>
        /// Reads the single-word block name without consuming following whitespace or inline comments.
        /// </summary>
        private static bool TryReadName(SourceReader source, int start, out string name, out int tokenEnd)
        {
            ReadOnlySpan<char> value = source.ReadUntil(start, " \t\r\n/");

            if (value.IsEmpty)
            {
                name = null!;
                tokenEnd = 0;
                return false;
            }

            name = value.ToString();
            tokenEnd = start + value.Length;
            return true;
        }
    }

    /// <summary>
    /// Represents the <c>blockcode</c> token that starts an indented block of unbuffered C# code.
    /// </summary>
    /// <example><code><![CDATA[-\n  const string title = "Pug"]]></code></example>
    internal sealed record BlockCodeToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            token = null;

            if (source.Peek(0) != '-')
                return false;

            int trailingWhitespace = source.Skip(1, " \t");

            if (source.Peek(1 + trailingWhitespace) is not (-1 or '\r' or '\n'))
                return false;

            token = new BlockCodeToken
            {
                Start = source.Location,
                End = source.Commit(1)
            };

            source.Commit(trailingWhitespace);

            return true;
        }
    }

    /// <summary>
    /// Represents a rendered <c>code</c> token for buffered C# output.
    /// </summary>
    /// <example><code><![CDATA[= pageTitle]]></code></example>
    internal sealed record CodeToken : RenderedValueTokenEx<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            token = null;

            int valueStart;
            bool mustEscape;

            switch (source.Peek(0))
            {
                case '=':
                    valueStart = 1;
                    mustEscape = true;
                    break;

                case '!' when source.Peek(1) == '=':
                    valueStart = 2;
                    mustEscape = false;
                    break;

                default:
                    return false;
            }

            valueStart += source.Skip(valueStart, " \t");

            if (source.Peek(valueStart) is -1 or '\r' or '\n')
                return false;

            ReadOnlySpan<char> value = source.ReadUntil(valueStart, "\r\n");

            token = new CodeToken
            {
                Start = source.Location,
                Value = value.ToString(),
                End = source.Commit(valueStart + value.Length),
                IsRendered = true,
                MustEscape = mustEscape
            };

            return true;
        }
    }

    /// <summary>
    /// Represents an unbuffered <c>code</c> token for a C# statement.
    /// </summary>
    /// <example><code><![CDATA[- var title = "Pug"]]></code></example>
    internal sealed record CodeStatementToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            token = null;

            if (source.Peek(0) != '-')
                return false;

            int valueStart = source.Skip(1, " \t") + 1;

            if (source.Peek(valueStart) is -1 or '\r' or '\n')
                return false;

            ReadOnlySpan<char> value = source.ReadUntil(valueStart, "\r\n");

            token = new CodeStatementToken
            {
                Start = source.Location,
                Value = value.ToString(),
                End = source.Commit(valueStart + value.Length)
            };

            return true;
        }
    }

    /// <summary>
    /// Represents a <c>call</c> token for invoking a mixin.
    /// </summary>
    /// <example><code><![CDATA[+list(new[] { "one", "two" })]]></code></example>
    internal sealed record CallToken : ArgumentsToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>mixin</c> token for declaring a reusable Pug mixin.
    /// </summary>
    /// <example><code><![CDATA[mixin list(string[] items)]]></code></example>
    internal sealed record MixinToken : ArgumentsToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>case</c> token that starts a switch-style selection.
    /// </summary>
    /// <example><code><![CDATA[case role]]></code></example>
    internal sealed record CaseToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>class</c> token emitted by dot class shorthand.
    /// </summary>
    /// <example><code><![CDATA[a.button]]></code></example>
    internal sealed record ClassToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>comment</c> token for buffered or silent Pug comments.
    /// </summary>
    /// <example><code><![CDATA[// This comment is rendered.]]></code></example>
    internal sealed record CommentToken : RenderedValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents the <c>default</c> token in a case block.
    /// </summary>
    /// <example><code><![CDATA[default]]></code></example>
    internal sealed record DefaultToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>doctype</c> token.
    /// </summary>
    /// <example><code><![CDATA[doctype html]]></code></example>
    internal sealed record DoctypeToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents the <c>dot</c> token that starts a pipeless text block after a tag.
    /// </summary>
    /// <example><code><![CDATA[script.\n  console.log('ready')]]></code></example>
    internal sealed record DotToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents an <c>each</c> token for iterating over a C# expression with <c>in</c>.
    /// </summary>
    /// <example><code><![CDATA[each item, index in items]]></code></example>
    internal sealed record EachToken : IterationToken<string>
    {
        /// <summary>
        /// Gets the optional key or index binding.
        /// </summary>
        public required string? Key { get; init; }

        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents an <c>eachOf</c> token for iterating over a C# expression with <c>of</c>.
    /// </summary>
    /// <example><code><![CDATA[each item of items]]></code></example>
    internal sealed record EachOfToken : IterationToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents an <c>else-if</c> token in a conditional chain.
    /// </summary>
    /// <example><code><![CDATA[else if isGuest]]></code></example>
    internal sealed record ElseIfToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents an <c>else</c> token in a conditional chain.
    /// </summary>
    /// <example><code><![CDATA[else]]></code></example>
    internal sealed record ElseToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents the <c>end-attributes</c> token that closes a parenthesized attribute list.
    /// </summary>
    /// <example><code><![CDATA[a(href="//google.com") Google]]></code></example>
    internal sealed record EndAttributesToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents the <c>end-pipeless-text</c> token that closes an indented pipeless text region.
    /// </summary>
    /// <example><code><![CDATA[style.\n  body { color: red; }]]></code></example>
    internal sealed record EndPipelessTextToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents the <c>end-pug-interpolation</c> token that closes inline Pug interpolation.
    /// </summary>
    /// <example><code><![CDATA[p This is #[strong important].]]></code></example>
    internal sealed record EndPugInterpolationToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents the <c>eos</c> token emitted at the end of the source.
    /// </summary>
    /// <example><code><![CDATA[p Done]]></code></example>
    internal sealed record EosToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents an <c>extends</c> token for template inheritance.
    /// </summary>
    /// <example><code><![CDATA[extends layout.pug]]></code></example>
    internal sealed record ExtendsToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>filter</c> token for a named text filter.
    /// </summary>
    /// <example><code><![CDATA[:markdown]]></code></example>
    internal sealed record FilterToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents an <c>id</c> token emitted by id shorthand.
    /// </summary>
    /// <example><code><![CDATA[a#main-link]]></code></example>
    internal sealed record IdToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents an <c>if</c> token for a conditional expression.
    /// </summary>
    /// <example><code><![CDATA[if user.IsAdmin]]></code></example>
    internal sealed record IfToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents an <c>include</c> token for including another Pug file.
    /// </summary>
    /// <example><code><![CDATA[include includes/head.pug]]></code></example>
    internal sealed record IncludeToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents an <c>indent</c> token emitted when a nested block begins.
    /// </summary>
    /// <example><code><![CDATA[ul\n  li One]]></code></example>
    internal sealed record IndentToken : ValueToken<int>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents an <c>interpolated-code</c> token inside text interpolation.
    /// </summary>
    /// <example><code><![CDATA[p Hello #{name}]]></code></example>
    internal sealed record InterpolatedCodeToken : RenderedValueTokenEx<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents an <c>interpolation</c> token for a dynamic tag expression.
    /// </summary>
    /// <example><code><![CDATA[#{tagName} Dynamic tag]]></code></example>
    internal sealed record InterpolationToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents the <c>mixin-block</c> token for yielding caller content inside a mixin.
    /// </summary>
    /// <example><code><![CDATA[mixin wrapper\n  block]]></code></example>
    internal sealed record MixinBlockToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>newline</c> token separating sibling Pug statements.
    /// </summary>
    /// <example><code><![CDATA[p First\np Second]]></code></example>
    internal sealed record NewlineToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents an <c>outdent</c> token emitted when a nested block ends.
    /// </summary>
    /// <example><code><![CDATA[ul\n  li One\np Outside]]></code></example>
    internal sealed record OutdentToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>path</c> token containing the path that follows <c>extends</c> or <c>include</c>.
    /// </summary>
    /// <example><code><![CDATA[include includes/nav.pug]]></code></example>
    internal sealed record PathToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>slash</c> token used for explicit self-closing tags.
    /// </summary>
    /// <example><code><![CDATA[br/]]></code></example>
    internal sealed record SlashToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents the <c>start-attributes</c> token that opens a parenthesized attribute list.
    /// </summary>
    /// <example><code><![CDATA[a(href="//google.com") Google]]></code></example>
    internal sealed record StartAttributesToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents the <c>start-pipeless-text</c> token that opens an indented pipeless text region.
    /// </summary>
    /// <example><code><![CDATA[script.\n  console.log('ready')]]></code></example>
    internal sealed record StartPipelessTextToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents the <c>start-pug-interpolation</c> token that opens inline Pug interpolation.
    /// </summary>
    /// <example><code><![CDATA[p This is #[strong important].]]></code></example>
    internal sealed record StartPugInterpolationToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>tag</c> token for an element name.
    /// </summary>
    /// <example><code><![CDATA[p Hello]]></code></example>
    internal sealed record TagToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>text-html</c> token for a raw HTML-looking text line.
    /// </summary>
    /// <example><code><![CDATA[<strong>Raw HTML</strong>]]></code></example>
    internal sealed record TextHtmlToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>text</c> token for plain text content.
    /// </summary>
    /// <example><code><![CDATA[| Plain text]]></code></example>
    internal sealed record TextToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>when</c> token inside a case block.
    /// </summary>
    /// <example><code><![CDATA[when "admin"]]></code></example>
    internal sealed record WhenToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>while</c> token for a C# while loop.
    /// </summary>
    /// <example><code><![CDATA[while n < 5]]></code></example>
    internal sealed record WhileToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Represents a <c>yield</c> token for yielding a template block.
    /// </summary>
    /// <example><code><![CDATA[yield]]></code></example>
    internal sealed record YieldToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }

    /// <summary>
    /// Describes how a named inheritance block changes existing block content.
    /// </summary>
    internal enum BlockMode
    {
        /// <summary>
        /// Replaces inherited block content.
        /// </summary>
        Replace,

        /// <summary>
        /// Prepends content before inherited block content.
        /// </summary>
        Prepend,

        /// <summary>
        /// Appends content after inherited block content.
        /// </summary>
        Append
    }
}
