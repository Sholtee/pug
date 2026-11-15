/********************************************************************************
* PugTests.Compatibility.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Tests
{
    using Compilation;
    using TestUtilities;

    internal sealed partial class PugTests
    {
        // Inputs come from pug.test.js; documented .NET whitespace and scalar formatting are explicit adaptations.
        [TestCase("doctype xml", "<?xml version=\"1.0\" encoding=\"utf-8\" ?>", TestName = "CompileText_ShouldRenderPugJsInlineCase(000 doctypes)")]
        [TestCase("doctype foo bar baz", "<!DOCTYPE foo bar baz>", TestName = "CompileText_ShouldRenderPugJsInlineCase(002 doctypes)")]
        [TestCase("html", "<html></html>", TestName = "CompileText_ShouldRenderPugJsInlineCase(006 doctypes)")]
        [TestCase("doctype html PUBLIC \"-//W3C//DTD XHTML Basic 1.1//EN", "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML Basic 1.1//EN>", TestName = "CompileText_ShouldRenderPugJsInlineCase(008 doctypes)")]
        [TestCase("p\ndiv\nimg", "<p></p><div></div><img/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(010 line endings)")]
        [TestCase("p\r\ndiv\r\nimg", "<p></p><div></div><img/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(012 line endings)")]
        [TestCase("p 'foo'", "<p>'foo'</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(016 single quotes)")]
        [TestCase("p\n  | 'foo'", "<p>'foo'</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(017 single quotes)")]
        [TestCase("- string path = \"foo\";\na(href=\"/\" + path)", "<a href=\"/foo\"></a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(018 single quotes)")]
        [TestCase("li: a foo\nli: a bar\nli: a baz", "<li><a>foo</a></li><li><a>bar</a></li><li><a>baz</a></li>", TestName = "CompileText_ShouldRenderPugJsInlineCase(019 block-expansion)")]
        [TestCase("li.first: a foo\nli: a bar\nli: a baz", "<li class=\"first\"><a>foo</a></li><li><a>bar</a></li><li><a>baz</a></li>", TestName = "CompileText_ShouldRenderPugJsInlineCase(020 block-expansion)")]
        [TestCase(".foo: .bar baz", "<div class=\"foo\"><div class=\"bar\">baz</div></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(021 block-expansion)")]
        [TestCase("p\ndiv\nimg\nbr/", "<p></p><div></div><img/><br/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(022 tags)")]
        [TestCase("fb:foo-bar", "<fb:foo-bar></fb:foo-bar>", TestName = "CompileText_ShouldRenderPugJsInlineCase(023 tags)")]
        [TestCase("div.something", "<div class=\"something\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(024 tags)")]
        [TestCase("div#something", "<div id=\"something\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(025 tags)")]
        [TestCase(".something", "<div class=\"something\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(026 tags)")]
        [TestCase("#something", "<div id=\"something\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(027 tags)")]
        [TestCase("#foo.bar", "<div class=\"bar\" id=\"foo\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(028 tags)")]
        [TestCase(".bar#foo", "<div class=\"bar\" id=\"foo\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(029 tags)")]
        [TestCase("div#foo(class=\"bar\")", "<div class=\"bar\" id=\"foo\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(030 tags)")]
        [TestCase("div(class=\"bar\")#foo", "<div class=\"bar\" id=\"foo\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(031 tags)")]
        [TestCase("div(id=\"bar\").foo", "<div class=\"foo\" id=\"bar\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(032 tags)")]
        [TestCase("div.foo.bar.baz", "<div class=\"foo bar baz\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(033 tags)")]
        [TestCase("div(class=\"foo\").bar.baz", "<div class=\"foo bar baz\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(034 tags)")]
        [TestCase("div.foo(class=\"bar\").baz", "<div class=\"foo bar baz\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(035 tags)")]
        [TestCase("div.foo.bar(class=\"baz\")", "<div class=\"foo bar baz\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(036 tags)")]
        [TestCase("div.a-b2", "<div class=\"a-b2\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(037 tags)")]
        [TestCase("div.a_b2", "<div class=\"a_b2\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(038 tags)")]
        [TestCase("fb:user", "<fb:user></fb:user>", TestName = "CompileText_ShouldRenderPugJsInlineCase(039 tags)")]
        [TestCase("colgroup\n  col.test", "<colgroup><col class=\"test\"/></colgroup>", TestName = "CompileText_ShouldRenderPugJsInlineCase(041 tags)")]
        [TestCase("a(href=\"#\")\n  | foo \n  | bar \n  | baz", "<a href=\"#\">foo bar baz</a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(043 nested tags)")]
        [TestCase("ul\n  li one\n  ul\n    | two\n    li three", "<ul><li>one</li><ul>two<li>three</li></ul></ul>", TestName = "CompileText_ShouldRenderPugJsInlineCase(044 nested tags)")]
        [TestCase("ul\n  li a\n  \n  li b\n \n         \n  li\n    ul\n      li c\n\n      li d\n  li e", "<ul><li>a</li><li>b</li><li><ul><li>c</li><li>d</li></ul></li><li>e</li></ul>", TestName = "CompileText_ShouldRenderPugJsInlineCase(045 variable length newlines)")]
        [TestCase("ul\n\tli a\n\t\n\tli b\n\t\t\n\t\t\t\t\t\t\n\tli\n\t\tul\n\t\t\tli c\n\n\t\t\tli d\n\tli e", "<ul><li>a</li><li>b</li><li><ul><li>c</li><li>d</li></ul></li><li>e</li></ul>", TestName = "CompileText_ShouldRenderPugJsInlineCase(046 tab conversion)")]
        [TestCase("ul\n  li a\n  \n    \n\n \n  li b\n  li\n    \n        \n \n    ul\n      \n      li c\n      li d\n  li e", "<ul><li>a</li><li>b</li><li><ul><li>c</li><li>d</li></ul></li><li>e</li></ul>", TestName = "CompileText_ShouldRenderPugJsInlineCase(047 newlines)")]
        [TestCase("html\n \n  head\n    != \"test\"\n  \n  \n  \n  body", "<html><head>test</head><body></body></html>", TestName = "CompileText_ShouldRenderPugJsInlineCase(048 newlines)")]
        [TestCase("foo\n= \"something\"\nbar", "<foo></foo>something<bar></bar>", TestName = "CompileText_ShouldRenderPugJsInlineCase(049 newlines)")]
        [TestCase("foo\n= \"something\"\nbar\n= \"else\"", "<foo></foo>something<bar></bar>else", TestName = "CompileText_ShouldRenderPugJsInlineCase(050 newlines)")]
        [TestCase("| foo\n| bar\n| baz", "foobarbaz", TestName = "CompileText_ShouldRenderPugJsInlineCase(051 text)")]
        [TestCase("| foo \n| bar \n| baz", "foo bar baz", TestName = "CompileText_ShouldRenderPugJsInlineCase(052 text)")]
        [TestCase("| (hey)", "(hey)", TestName = "CompileText_ShouldRenderPugJsInlineCase(053 text)")]
        [TestCase("| some random text", "some random text", TestName = "CompileText_ShouldRenderPugJsInlineCase(054 text)")]
        [TestCase("|   foo", "  foo", TestName = "CompileText_ShouldRenderPugJsInlineCase(055 text)")]
        [TestCase("|   foo  ", "  foo  ", TestName = "CompileText_ShouldRenderPugJsInlineCase(056 text)")]
        [TestCase("|   foo  \n|  bar    ", "  foo   bar    ", TestName = "CompileText_ShouldRenderPugJsInlineCase(057 text)")]
        [TestCase("pre\n  code\n    foo\n\n    bar", "<pre><code><foo></foo><bar></bar></code></pre>", TestName = "CompileText_ShouldRenderPugJsInlineCase(058 pipe-less text)")]
        [TestCase("p.\n  foo\n\n  bar", "<p>  foo\n\n  bar</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(059 pipe-less text)")]
        [TestCase("p.\n  foo\n\n\n\n  bar", "<p>  foo\n\n\n\n  bar</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(060 pipe-less text)")]
        [TestCase("p.\n  foo\n    bar\n  foo", "<p>  foo\n    bar\n  foo</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(061 pipe-less text)")]
        [TestCase("script.\n  s.parentNode.insertBefore(g,s)\n", "<script>  s.parentNode.insertBefore(g,s)\n</script>", TestName = "CompileText_ShouldRenderPugJsInlineCase(062 pipe-less text)")]
        [TestCase("script.\n  s.parentNode.insertBefore(g,s)", "<script>  s.parentNode.insertBefore(g,s)</script>", TestName = "CompileText_ShouldRenderPugJsInlineCase(063 pipe-less text)")]
        [TestCase("p some random text", "<p>some random text</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(064 tag text)")]
        [TestCase("p\n  | click\n  a Google\n  | .", "<p>click<a>Google</a>.</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(065 tag text)")]
        [TestCase("p (parens)", "<p>(parens)</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(066 tag text)")]
        [TestCase("p(foo=\"bar\") (parens)", "<p foo=\"bar\">(parens)</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(067 tag text)")]
        [TestCase("option(value=\"\") -- (optional) foo --", "<option value=\"\">-- (optional) foo --</option>", TestName = "CompileText_ShouldRenderPugJsInlineCase(068 tag text)")]
        [TestCase("p\n  | foo \n  | bar \n  | baz", "<p>foo bar baz</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(069 tag text block)")]
        [TestCase("label\n  | Password:\n  input", "<label>Password:<input/></label>", TestName = "CompileText_ShouldRenderPugJsInlineCase(070 tag text block)")]
        [TestCase("- string? name = \"pug\"\n| yo, #{name} is cool\n", "yo, pug is cool", TestName = "CompileText_ShouldRenderPugJsInlineCase(072 tag text interpolation)")]
        [TestCase("- string? name = \"pug\"\np yo, #{name} is cool", "<p>yo, pug is cool</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(073 tag text interpolation)")]
        [TestCase("- string? name = null\n| yo, #{name ?? \"pug\"} is cool", "yo, pug is cool", TestName = "CompileText_ShouldRenderPugJsInlineCase(074 tag text interpolation)")]
        [TestCase("- string? name = null\n| yo, #{name ?? \"'pug'\"} is cool", "yo, 'pug' is cool", TestName = "CompileText_ShouldRenderPugJsInlineCase(075 tag text interpolation)")]
        [TestCase("- string code = \"<script>\"\n| foo #{code} bar", "foo &lt;script&gt; bar", TestName = "CompileText_ShouldRenderPugJsInlineCase(076 tag text interpolation)")]
        [TestCase("- string code = \"<script>\"\n| foo !{code} bar", "foo <script> bar", TestName = "CompileText_ShouldRenderPugJsInlineCase(077 tag text interpolation)")]
        [TestCase("html\n  body\n   h1 Wahoo\n   p test", "<html><body><h1>Wahoo</h1><p>test</p></body></html>", TestName = "CompileText_ShouldRenderPugJsInlineCase(078 flexible indentation)")]
        [TestCase("p Users: #{15}", "<p>Users: 15</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(079 interpolation values)")]
        [TestCase("p Users: #{null}", "<p>Users: </p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(080 interpolation values)")]
        [TestCase("p Users: #{(string?)null ?? \"none\"}", "<p>Users: none</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(082 interpolation values)")]
        [TestCase("p Users: #{0}", "<p>Users: 0</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(083 interpolation values)")]
        [TestCase("p Users: #{false}", "<p>Users: False</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(084 interpolation values)")]
        [TestCase("doctype html\ninput(type=\"checkbox\", checked)", "<!DOCTYPE html><input type=\"checkbox\" checked>", TestName = "CompileText_ShouldRenderPugJsInlineCase(085 test html 5 mode)")]
        [TestCase("doctype html\ninput(type=\"checkbox\", checked=true)", "<!DOCTYPE html><input type=\"checkbox\" checked>", TestName = "CompileText_ShouldRenderPugJsInlineCase(086 test html 5 mode)")]
        [TestCase("doctype html\ninput(type=\"checkbox\", checked= false)", "<!DOCTYPE html><input type=\"checkbox\">", TestName = "CompileText_ShouldRenderPugJsInlineCase(087 test html 5 mode)")]
        [TestCase("a(foo=\"bar\"\n  bar=\"baz\"\n  checked) foo", "<a foo=\"bar\" bar=\"baz\" checked=\"checked\">foo</a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(088 multi-line attrs)")]
        [TestCase("a(foo=\"bar\"\nbar=\"baz\"\nchecked) foo", "<a foo=\"bar\" bar=\"baz\" checked=\"checked\">foo</a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(089 multi-line attrs)")]
        [TestCase("a(foo=\"bar\",\nbar=\"baz\",\nchecked) foo", "<a foo=\"bar\" bar=\"baz\" checked=\"checked\">foo</a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(091 multi-line attrs)")]
        [TestCase("img(src=\"<script>\")", "<img src=\"&lt;script&gt;\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(092 attrs)")]
        [TestCase("a(data-attr=\"bar\")", "<a data-attr=\"bar\"></a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(093 attrs)")]
        [TestCase("a(data-attr=\"bar\", data-attr-2=\"baz\")", "<a data-attr=\"bar\" data-attr-2=\"baz\"></a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(094 attrs)")]
        [TestCase("a(title= \"foo,bar\")", "<a title=\"foo,bar\"></a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(095 attrs)")]
        [TestCase("a(title= \"foo,bar\", href=\"#\")", "<a title=\"foo,bar\" href=\"#\"></a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(096 attrs)")]
        [TestCase("p(class=\"foo\")", "<p class=\"foo\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(097 attrs)")]
        [TestCase("input( type=\"checkbox\", checked )", "<input type=\"checkbox\" checked=\"checked\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(098 attrs)")]
        [TestCase("input( type=\"checkbox\", checked = true )", "<input type=\"checkbox\" checked=\"checked\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(099 attrs)")]
        [TestCase("input(type=\"checkbox\", checked= false)", "<input type=\"checkbox\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(100 attrs)")]
        [TestCase("input(type=\"checkbox\", checked= null)", "<input type=\"checkbox\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(101 attrs)")]
        [TestCase("img(src=\"/foo.png\")", "<img src=\"/foo.png\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(103 attrs)")]
        [TestCase("img(src  =  \"/foo.png\")", "<img src=\"/foo.png\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(104 attrs)")]
        [TestCase("img(src=\"/foo.png\", alt=\"just some foo\")", "<img src=\"/foo.png\" alt=\"just some foo\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(107 attrs)")]
        [TestCase("img(src = \"/foo.png\", alt = \"just some foo\")", "<img src=\"/foo.png\" alt=\"just some foo\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(108 attrs)")]
        [TestCase("p(class=\"foo,bar,baz\")", "<p class=\"foo,bar,baz\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(109 attrs)")]
        [TestCase("a(href= \"http://google.com\", title= \"Some : weird = title\")", "<a href=\"http://google.com\" title=\"Some : weird = title\"></a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(110 attrs)")]
        [TestCase("label(for=\"name\")", "<label for=\"name\"></label>", TestName = "CompileText_ShouldRenderPugJsInlineCase(111 attrs)")]
        [TestCase("meta(name=\"viewport\", content=\"width=device-width\")", "<meta name=\"viewport\" content=\"width=device-width\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(112 attrs)")]
        [TestCase("div(style=\"color= white\")", "<div style=\"color= white\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(113 attrs)")]
        [TestCase("div(style=\"color: white\")", "<div style=\"color: white\"></div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(114 attrs)")]
        [TestCase("p('class'=\"foo\")", "<p class=\"foo\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(115 attrs)")]
        [TestCase("p(\"class\"= \"foo\")", "<p class=\"foo\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(116 attrs)")]
        [TestCase("p(data-lang = \"en\")", "<p data-lang=\"en\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(117 attrs)")]
        [TestCase("p(\"data-dynamic\"= \"true\")", "<p data-dynamic=\"true\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(118 attrs)")]
        [TestCase("p(\"class\"= \"name\", \"data-dynamic\"= \"true\")", "<p class=\"name\" data-dynamic=\"true\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(119 attrs)")]
        [TestCase("p('data-dynamic'= \"true\")", "<p data-dynamic=\"true\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(120 attrs)")]
        [TestCase("p('class'= \"name\", 'data-dynamic'= \"true\")", "<p class=\"name\" data-dynamic=\"true\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(121 attrs)")]
        [TestCase("p('class'= \"name\", 'data-dynamic'= \"true\", yay)", "<p class=\"name\" data-dynamic=\"true\" yay=\"yay\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(122 attrs)")]
        [TestCase("input(checked, type=\"checkbox\")", "<input checked=\"checked\" type=\"checkbox\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(123 attrs)")]
        [TestCase("a(data-foo  = \"{ foo: 'bar', bar= 'baz' }\")", "<a data-foo=\"{ foo: 'bar', bar= 'baz' }\"></a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(124 attrs)")]
        [TestCase("meta(http-equiv=\"X-UA-Compatible\", content=\"IE=edge,chrome=1\")", "<meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge,chrome=1\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(125 attrs)")]
        [TestCase("div(style= \"background: url(/images/test.png)\") Foo", "<div style=\"background: url(/images/test.png)\">Foo</div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(126 attrs)")]
        [TestCase("div(style= \"background = url(/images/test.png)\") Foo", "<div style=\"background = url(/images/test.png)\">Foo</div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(127 attrs)")]
        [TestCase("div(style= new string[] { \"foo\", \"bar\" }[0]) Foo", "<div style=\"foo\">Foo</div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(128 attrs)")]
        [TestCase("div(style= new System.Collections.Generic.Dictionary<string, string> { [\"foo\"] = \"bar\", [\"baz\"] = \"raz\" }[\"foo\"]) Foo", "<div style=\"bar\">Foo</div>", TestName = "CompileText_ShouldRenderPugJsInlineCase(129 attrs)")]
        [TestCase("a(href=\"abcdefg\".Substring(3,3)) Foo", "<a href=\"def\">Foo</a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(130 attrs)")]
        [TestCase("a(href=new { test = \"abcdefg\" }.test.Substring(3,3)) Foo", "<a href=\"def\">Foo</a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(131 attrs)")]
        [TestCase("a(href=new { test = \"abcdefg\" }.test.Substring(3,new int[] { 0,3 }[1])) Foo", "<a href=\"def\">Foo</a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(132 attrs)")]
        [TestCase("rss(xmlns:atom=\"atom\")", "<rss xmlns:atom=\"atom\"></rss>", TestName = "CompileText_ShouldRenderPugJsInlineCase(133 attrs)")]
        [TestCase("rss('xmlns:atom'=\"atom\")", "<rss xmlns:atom=\"atom\"></rss>", TestName = "CompileText_ShouldRenderPugJsInlineCase(134 attrs)")]
        [TestCase("rss(\"xmlns:atom\"=\"atom\")", "<rss xmlns:atom=\"atom\"></rss>", TestName = "CompileText_ShouldRenderPugJsInlineCase(135 attrs)")]
        [TestCase("rss('xmlns:atom'=\"atom\", 'foo'= \"bar\")", "<rss xmlns:atom=\"atom\" foo=\"bar\"></rss>", TestName = "CompileText_ShouldRenderPugJsInlineCase(136 attrs)")]
        [TestCase("a(data-obj= \"{ foo: 'bar' }\")", "<a data-obj=\"{ foo: 'bar' }\"></a>", TestName = "CompileText_ShouldRenderPugJsInlineCase(137 attrs)")]
        [TestCase("meta(content=\"what's up? 'weee'\")", "<meta content=\"what's up? 'weee'\"/>", TestName = "CompileText_ShouldRenderPugJsInlineCase(138 attrs)")]
        [TestCase("body(class=new string[] { \"foo\", \"bar\", \"baz\" })", "<body class=\"foo bar baz\"></body>", TestName = "CompileText_ShouldRenderPugJsInlineCase(139 class attr array)")]
        [TestCase("p(foo=(((\"bar\"))))= (((\"baz\")))", "<p foo=\"bar\">baz</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(140 attr parens)")]
        [TestCase("- string? name = null\np(id= name)", "<p></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(141 code attrs)")]
        [TestCase("- bool name = false\np(id= name)", "<p></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(143 code attrs)")]
        [TestCase("- string? name = \"\"\np(id= name)", "<p id=\"\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(144 code attrs)")]
        [TestCase("- string? name = \"tj\"\np(id= name)", "<p id=\"tj\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(145 code attrs)")]
        [TestCase("- string? name = null\np(id= name ?? \"default\")", "<p id=\"default\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(146 code attrs)")]
        [TestCase("p(id= \"something\")", "<p id=\"something\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(147 code attrs)")]
        [TestCase("p(id = \"something\")", "<p id=\"something\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(148 code attrs)")]
        [TestCase("p(id= (true ? \"foo\" : \"bar\"))", "<p id=\"foo\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(149 code attrs)")]
        [TestCase("option(value=\"\") Foo", "<option value=\"\">Foo</option>", TestName = "CompileText_ShouldRenderPugJsInlineCase(150 code attrs)")]
        [TestCase("- string? name = \"tj\"\np(class= name)", "<p class=\"tj\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(151 code attrs class)")]
        [TestCase("- string? name = \"tj\"\np( class= name )", "<p class=\"tj\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(152 code attrs class)")]
        [TestCase("- string? name = null\np(class= name ?? \"default\")", "<p class=\"default\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(153 code attrs class)")]
        [TestCase("- string? name = null\np.foo(class= name ?? \"default\")", "<p class=\"foo default\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(154 code attrs class)")]
        [TestCase("- string? name = null\np(class= name ?? \"default\").foo", "<p class=\"default foo\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(155 code attrs class)")]
        [TestCase("- string? name = null\np(id = name ?? \"default\")", "<p id=\"default\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(156 code attrs class)")]
        [TestCase("p(id = \"user-\" + 1)", "<p id=\"user-1\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(157 code attrs class)")]
        [TestCase("p(class = \"user-\" + 1)", "<p class=\"user-1\"></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(158 code attrs class)")]
        [TestCase("p= null", "<p></p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(159 code buffering)")]
        [TestCase("p= 0", "<p>0</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(161 code buffering)")]
        [TestCase("p= false", "<p>False</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(162 code buffering)")]
        [TestCase("script.\n  p foo\n\nscript(type=\"text/template\")\n  p foo\n\nscript(type=\"text/template\").\n  p foo", "<script>  p foo\n</script><script type=\"text/template\"><p>foo</p></script><script type=\"text/template\">  p foo</script>", TestName = "CompileText_ShouldRenderPugJsInlineCase(163 script text)")]
        [TestCase("//foo\np bar", "<!--foo--><p>bar</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(164 comments)")]
        [TestCase("p foo\n// bar \np baz", "<p>foo</p><!-- bar --><p>baz</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(165 comments)")]
        [TestCase("// script(src: '/js/validate.js') ", "<!-- script(src: '/js/validate.js') -->", TestName = "CompileText_ShouldRenderPugJsInlineCase(166 comments)")]
        [TestCase("//- foo\np bar", "<p>bar</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(167 unbuffered comments)")]
        [TestCase("p foo\n//- bar \np baz", "<p>foo</p><p>baz</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(168 unbuffered comments)")]
        [TestCase("!= \"test\"", "test", TestName = "CompileText_ShouldRenderPugJsInlineCase(170 code)")]
        [TestCase("= \"test\"", "test", TestName = "CompileText_ShouldRenderPugJsInlineCase(171 code)")]
        [TestCase("- var foo = \"test\"\n=foo", "test", TestName = "CompileText_ShouldRenderPugJsInlineCase(172 code)")]
        [TestCase("- var foo = \"test\"\n| foo\nem= foo\n| bar", "foo<em>test</em>bar", TestName = "CompileText_ShouldRenderPugJsInlineCase(173 code)")]
        [TestCase("!= \"test\"\nh2 something", "test<h2>something</h2>", TestName = "CompileText_ShouldRenderPugJsInlineCase(174 code)")]
        [TestCase("- var foo = \"<script>\";\n= foo\n!= foo", "&lt;script&gt;<script>", TestName = "CompileText_ShouldRenderPugJsInlineCase(175 code)")]
        [TestCase("p foo\n= \"bar\"", "<p>foo</p>bar", TestName = "CompileText_ShouldRenderPugJsInlineCase(180 code)")]
        [TestCase("-\n  var a =\n    5;\np= a", "<p>5</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(183 code)")]
        [TestCase("- string[] items = [\"one\", \"two\", \"three\"];\neach (string item) in items\n  li= item", "<li>one</li><li>two</li><li>three</li>", TestName = "CompileText_ShouldRenderPugJsInlineCase(184 each)")]
        [TestCase("- string[] items = [];\neach (string item) in items\n  li= item", "", TestName = "CompileText_ShouldRenderPugJsInlineCase(186 each)")]
        [TestCase("- System.Collections.Generic.Dictionary<string, string> obj = new() { [\"foo\"] = \"bar\", [\"baz\"] = \"raz\" };\neach (string val) in obj\n  li= val", "<li>bar</li><li>raz</li>", TestName = "CompileText_ShouldRenderPugJsInlineCase(187 each)")]
        [TestCase("- System.Collections.Generic.Dictionary<string, string> obj = new() { [\"foo\"] = \"bar\", [\"baz\"] = \"raz\" };\neach (string key) in obj.Keys\n  li= key", "<li>foo</li><li>baz</li>", TestName = "CompileText_ShouldRenderPugJsInlineCase(188 each)")]
        [TestCase("- System.Collections.Generic.Dictionary<string, string> obj = new() { [\"foo\"] = \"bar\", [\"baz\"] = \"raz\" };\neach (string val, string key) in obj\n  li #{key}: #{val}", "<li>foo: bar</li><li>baz: raz</li>", TestName = "CompileText_ShouldRenderPugJsInlineCase(189 each)")]
        [TestCase("- System.Collections.Generic.Dictionary<string, string>[] users = [new() { [\"name\"] = \"tj\" }];\neach (System.Collections.Generic.Dictionary<string, string> user) in users\n  each (string val, string key) in user\n    li #{key} #{val}", "<li>name tj</li>", TestName = "CompileText_ShouldRenderPugJsInlineCase(190 each)")]
        [TestCase("- string[] users = [\"tobi\", \"loki\", \"jane\"]\neach (string user) in users\n  li= user", "<li>tobi</li><li>loki</li><li>jane</li>", TestName = "CompileText_ShouldRenderPugJsInlineCase(191 each)")]
        [TestCase("- string[] users = [\"tobi\", \"loki\", \"jane\"]\nfor (string user) in users\n  li= user", "<li>tobi</li><li>loki</li><li>jane</li>", TestName = "CompileText_ShouldRenderPugJsInlineCase(192 each)")]
        [TestCase("- string[] users = [\"tobi\", \"loki\", \"jane\"]\nif users.Length > 0\n  p users: #{users.Length}", "<p>users: 3</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(193 if)")]
        [TestCase("iframe(foo=\"bar\")", "<iframe foo=\"bar\"></iframe>", TestName = "CompileText_ShouldRenderPugJsInlineCase(194 if)")]
        [TestCase("- string[] users = [\"tobi\", \"loki\", \"jane\"]\nunless users.Length > 0\n  p no users", "", TestName = "CompileText_ShouldRenderPugJsInlineCase(195 unless)")]
        [TestCase("- string[] users = []\nunless users.Length > 0\n  p no users", "<p>no users</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(196 unless)")]
        [TestCase("- string[] users = []\nif users.Length > 0\n  p users: #{users.Length}\nelse\n  p users: none", "<p>users: none</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(197 else)")]
        [TestCase("- string[] users = [\"tobi\", \"jane\", \"loki\"]\nfor (string user) in users\n  if user == \"tobi\"\n    p awesome #{user}\n  else if user == \"jane\"\n    p lame #{user}\n  else\n    p #{user}", "<p>awesome tobi</p><p>lame jane</p><p>loki</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(198 else if)")]
        [TestCase("p foo\u2028bar", "<p>foo\u2028bar</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(200 not fail on js newlines)")]
        [TestCase("p foo\u2029bar", "<p>foo\u2029bar</p>", TestName = "CompileText_ShouldRenderPugJsInlineCase(201 not fail on js newlines)")]
        public static async Task CompileText_ShouldRenderPugJsInlineCase(string source, string expected)
        {
            CompilationResult<EmptyModel> result = new TemplateCompiler(TestCompilationOptions.Default).CompileText<EmptyModel>(source);
            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

            string actual = await result.RenderDelegate!.RenderStringAsync
            (
                EmptyModel.Instance,
                new RenderOptions
                {
                    PrettyPrint = false
                }
            ).ConfigureAwait(false);

            Assert.That(actual.NormalizeLineEndings(), Is.EqualTo(expected));
        }

        // The upstream anti-cases require a diagnostic with source identity and a line number.
        // Embedded C# syntax errors retain Roslyn codes; template syntax errors use PUG codes.
        [TestCase("when 5\n  .foo\nwhen 6\n  .bar", "case-when")]
        [TestCase("case 5\n  .div", "case-without-with")]
        [TestCase("if true\n  div\nelse false\n  article", "else-condition")]
        [TestCase("else\n  .foo", "else-without-if")]
        [TestCase("foo()+bar()", "inlining-a-mixin-after-a-tag")]
        [TestCase("div(\"foo\"abc)", "key-char-ending-badly")]
        [TestCase("div(foo!~abc)", "key-ending-badly")]
        [TestCase("//- #1871\np #[strong a}", "mismatched-inline-tag")]
        [TestCase("mixin foo(string a, string b)\n+foo(\"a\"b\"b\")", "mixin-args-syntax-error", "CS")]
        [TestCase("mixin foo\n  block\n    bar", "mixins-blocks-with-bodies")]
        [TestCase("foo()bar", "multiple-non-nested-tags-on-a-line")]
        [TestCase("div(title=[)", "open-brace-in-attributes", "CS")]
        [TestCase("input\n  | Inputs cannot have content", "self-closing-tag-with-block")]
        [TestCase("input Input's can't have content", "self-closing-tag-with-body")]
        [TestCase("input= \"Inputs cannot have code\"", "self-closing-tag-with-code")]
        [TestCase("div\n  div\n\tarticle", "tabs-and-spaces")]
        [TestCase("mixin item\n  block\n\n+item( Contact", "unclosed-interpolated-tag", "CS")]
        [TestCase("#{myMixin", "unclosed-interpolation")]
        public static void CompileText_ShouldReportPugJsInvalidSyntax(string source, string name, string expectedCodePrefix = "PUG")
        {
            SourceDocument document = new(name + ".pug");
            CompilationResult<EmptyModel> result = new TemplateCompiler(TestCompilationOptions.Default).CompileText<EmptyModel>(source, document);
            Diagnostic[] errors = result.Diagnostics
                .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .ToArray();

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.RenderDelegate, Is.Null);
                Assert.That(errors, Is.Not.Empty);
                Assert.That
                (
                    errors.Any
                    (
                        diagnostic => diagnostic.Code.StartsWith(expectedCodePrefix, StringComparison.Ordinal) &&
                            diagnostic.Document == document && diagnostic.Location?.Line > 0
                    ),
                    Is.True,
                    string.Join("\n", result.Diagnostics)
                );
            });
        }

        // A caller block outside a mixin has no binding; .NET reports the binding failure at compilation.
        [Test]
        public static void CompileText_ShouldRejectPugJsBlockOutsideMixin()
        {
            CompilationResult<EmptyModel> result = new TemplateCompiler(TestCompilationOptions.Default).CompileText<EmptyModel>("div\n  block");

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.RenderDelegate, Is.Null);
                Assert.That(result.Diagnostics.Any(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error), Is.True);
            });
        }

        [TestCase("foo(", 1)]
        [TestCase("ul?", 1)]
        [TestCase("include:verbatim()!", 1)]
        [TestCase("include:verbatim ", 1)]
        [TestCase("mixin test\n    block\n\ndiv()Test", 4)]
        [TestCase("p.\n  Lorem ipsum dolor sit amet, consectetur\n  adipisicing elit, sed do eiusmod tempor\n  incididunt ut labore et dolore magna aliqua.\np.\n  Ut enim ad minim veniam, quis nostrud\n  exercitation ullamco laboris nisi ut aliquip\n  ex ea commodo consequat.\np.\n  Duis aute irure dolor in reprehenderit\n  in voluptate velit esse cillum dolore eu\n  fugiat nulla pariatur.\na(href=\"#\" Next", 13)]
        public static void CompileText_ShouldLocateSyntaxErrors(string source, int line)
        {
            SourceDocument document = new("upstream.pug");
            CompilationResult<EmptyModel> result = new TemplateCompiler(TestCompilationOptions.Default).CompileText<EmptyModel>(source, document);

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && diagnostic.Document == document && diagnostic.Location?.Line == line), Is.True, string.Join("\n", result.Diagnostics));
            });
        }

        [Test]
        public static void CompileText_ShouldLocatePugJsSyntaxWithoutFilename()
        {
            CompilationResult<EmptyModel> result = new TemplateCompiler(TestCompilationOptions.Default).CompileText<EmptyModel>("foo(");

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.Diagnostics.Any(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && diagnostic.Document is null && diagnostic.Location?.Line == 1), Is.True);
            });
        }

        [TestCase("SyntaxInclude.pug", "SyntaxError.pug", 2)]
        [TestCase("SyntaxLayoutChild.pug", "SyntaxError.pug", 2)]
        [TestCase("SyntaxLayoutIncludeChild.pug", "SyntaxError.pug", 2)]
        [TestCase("BindingInclude.pug", "BindingError.pug", 2)]
        [TestCase("BindingLayoutChild.pug", "BindingError.pug", 2)]
        [TestCase("BindingLayoutIncludeChild.pug", "BindingError.pug", 2)]
        [TestCase("UnknownBlock.pug", "UnknownBlock.pug", 6)]
        [TestCase("DuplicateExtends.pug", "DuplicateExtends.pug", 2)]
        [TestCase("NestedExtends.pug", "NestedExtends.pug", 3)]
        public static void CompileFile_ShouldLocatePugJsDependencyErrors(string entry, string dependency, int line)
        {
            string path = Path.Combine(Environment.CurrentDirectory, "Pug", "PugFiles", "Auxiliary", "Composition", entry);
            CompilationResult<EmptyModel> result = new TemplateCompiler(TestCompilationOptions.Default).CompileFile<EmptyModel>(path);

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && Path.GetFileName(diagnostic.Document?.Name) == dependency && diagnostic.Location?.Line == line), Is.True, string.Join("\n", result.Diagnostics));
            });
        }

        // PUG retains the indentation supplied to runtime filters; PugJS subtracts the first line's indent.
        [Test]
        public static async Task RenderStringAsync_ShouldPreservePugJsFilterRelativeIndentation()
        {
            const string c_source = ":indents\n  x\n   x\n    x\n     x\n  x\n      x\n      x\n     x\n     x\n      x\n    x\n  x\n    x\n  x\n   x";
            AsyncRenderDelegate<EmptyModel> template = new TemplateCompiler(TestCompilationOptions.Default).CompileText<EmptyModel>(c_source).RenderDelegate!;
            RenderOptions options = new RenderOptions().WithFilter
            (
                "indents",
                static request => new ValueTask<string>
                (
                    string.Join
                    (
                        ",",
                        request.Content.Split('\n').Select(static line => line.TakeWhile(static character => character == ' ').Count())
                    )
                )
            );

            string actual = await template.RenderStringAsync(EmptyModel.Instance, options).ConfigureAwait(false);

            Assert.That(actual, Is.EqualTo("2,3,4,5,2,6,6,5,5,6,4,2,4,2,3"));
        }

        // Filters resolve during rendering in .NET, so the upstream missing-filter anti-case fails there.
        [Test]
        public static async Task RenderStringAsync_ShouldRejectPugJsUnknownFilter()
        {
            AsyncRenderDelegate<EmptyModel> template = new TemplateCompiler(TestCompilationOptions.Default).CompileText<EmptyModel>(":not-a-valid-filter\n  foo bar").RenderDelegate!;

            KeyNotFoundException error = (await Assert.ThrowsTaskAsync<KeyNotFoundException>
            (
                async () => await template.RenderStringAsync(EmptyModel.Instance, new RenderOptions()).ConfigureAwait(false)
            ).ConfigureAwait(false))!;

            Assert.That(error.Message, Does.Contain("not-a-valid-filter"));
        }
    }
}
