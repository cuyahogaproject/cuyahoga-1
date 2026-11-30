using Cuyahoga.Modules.ForumArchive;
using Xunit;

namespace Cuyahoga.Web.Core.Tests.Modules
{
	public class BBCodeTests
	{
		private static string Html(string bbcode) => BBCode.ToHtml(bbcode, id => "/13/section.aspx/topic/" + id);

		[Fact]
		public void EncodesHtml()
		{
			Assert.Equal("&lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt; &amp; &quot;q&quot;",
				Html("<script>alert('x')</script> & \"q\""));
		}

		[Fact]
		public void ConvertsLineBreaks()
		{
			Assert.Equal("one<br />\ntwo", Html("one\r\ntwo"));
		}

		[Fact]
		public void ConvertsInlineTags()
		{
			Assert.Equal("<strong>b <em>i</em></strong> <u>u</u> <span style=\"color: red\">c</span> <span style=\"font-size: 150%\">s</span>",
				Html("[b]b [i]i[/i][/b] [u]u[/u] [color=red]c[/color] [size=5]s[/size]"));
		}

		[Fact]
		public void IgnoresUnsafeColors()
		{
			Assert.Equal("[color=red;background:url(x)]c[/color]", Html("[color=red;background:url(x)]c[/color]"));
		}

		[Fact]
		public void ConvertsLinks()
		{
			Assert.Equal("<a href=\"http://example.com/a?b=1&amp;c=2\" rel=\"nofollow\">text</a> "
				+ "<a href=\"https://example.com\" rel=\"nofollow\">https://example.com</a>",
				Html("[url=http://example.com/a?b=1&c=2]text[/url] [url]https://example.com[/url]"));
		}

		[Fact]
		public void DoesNotLinkScriptUrls()
		{
			Assert.Equal("[url=javascript:alert(1)]x[/url]", Html("[url=javascript:alert(1)]x[/url]"));
			Assert.Equal("[img]javascript:alert(1)[/img]", Html("[img]javascript:alert(1)[/img]"));
		}

		[Fact]
		public void QuotesCannotBreakOutOfAttributes()
		{
			Assert.Equal("<a href=\"http://x/&quot;onmouseover=&quot;alert(1)\" rel=\"nofollow\">x</a>",
				Html("[url=http://x/\"onmouseover=\"alert(1)]x[/url]"));
		}

		[Fact]
		public void LinksBareUrls()
		{
			Assert.Equal("See <a href=\"http://example.com/page\" rel=\"nofollow\">http://example.com/page</a>.",
				Html("See http://example.com/page."));
			Assert.Equal("(<a href=\"http://www.example.com\" rel=\"nofollow\">www.example.com</a>)",
				Html("(www.example.com)"));
		}

		[Fact]
		public void ConvertsImages()
		{
			Assert.Equal("<img src=\"http://example.com/a.png\" alt=\"\" loading=\"lazy\" />",
				Html("[img]http://example.com/a.png[/img]"));
		}

		[Fact]
		public void LinksTopicsOfTheArchive()
		{
			Assert.Equal("Read <a href=\"/13/section.aspx/topic/16\">Getting Started</a>.",
				Html("Read [topic=16]Getting Started[/topic]."));
		}

		[Fact]
		public void ConvertsNestedQuotes()
		{
			Assert.Equal("<blockquote class=\"quote\"><cite>martijnb</cite><blockquote class=\"quote\">inner</blockquote>"
				+ "outer</blockquote>reply",
				Html("[quote=martijnb]\n[quote]inner[/quote]\nouter\n[/quote]\nreply"));
		}

		[Fact]
		public void KeepsCodeAsIs()
		{
			Assert.Equal("Code:<pre class=\"code\"><code>if (a &lt; b)\n{\n\t[b]x[/b] http://x.com\n}</code></pre>after",
				Html("Code:\n[code=c#]\nif (a < b)\n{\n\t[b]x[/b] http://x.com\n}\n[/code]\nafter"));
		}

		[Fact]
		public void ConvertsLists()
		{
			Assert.Equal("<ul><li>one</li><li>two</li></ul><ol><li>a</li></ol>",
				Html("[list]\n[*]one\n[*]two\n[/list][list=1][*]a[/list]"));
		}

		[Fact]
		public void LeavesUnknownAndUnbalancedTags()
		{
			Assert.Equal("[SqlException] [b]open", Html("[SqlException] [b]open"));
		}

		[Fact]
		public void ToTextStripsTags()
		{
			Assert.Equal("said bold link code",
				BBCode.ToText("[quote=martijnb]said[/quote] [b]bold[/b] [url=http://x]link[/url] [img]http://x/a.png[/img] [code]code[/code]"));
		}
	}

	public class ForumArchiveModuleTests
	{
		private static ForumArchiveModule Module(string pathInfo)
		{
			var module = new ForumArchiveModule(null);
			if (pathInfo != null)
			{
				module.ModulePathInfo = pathInfo;
			}
			return module;
		}

		[Theory]
		[InlineData(null, ForumArchiveView.Board, 0, 1)]
		[InlineData("/forum/7", ForumArchiveView.Forum, 7, 1)]
		[InlineData("/forum/7/page/3", ForumArchiveView.Forum, 7, 3)]
		[InlineData("/topic/123", ForumArchiveView.Topic, 123, 1)]
		[InlineData("/Topic/123/Page/2", ForumArchiveView.Topic, 123, 2)]
		[InlineData("/post/456", ForumArchiveView.Post, 456, 1)]
		[InlineData("/post/456/page/2", ForumArchiveView.NotFound, 0, 1)]
		[InlineData("/topic/abc", ForumArchiveView.NotFound, 0, 1)]
		[InlineData("/topic/0", ForumArchiveView.NotFound, 0, 1)]
		[InlineData("/other/1", ForumArchiveView.NotFound, 0, 1)]
		public void ParsesPathInfo(string pathInfo, ForumArchiveView view, int id, int page)
		{
			ForumArchiveModule module = Module(pathInfo);
			Assert.Equal(view, module.CurrentView);
			Assert.Equal(id, module.CurrentId);
			Assert.Equal(page, module.CurrentPage);
		}

		[Theory]
		[InlineData("g=posts&t=77", ForumArchiveView.Topic, 77, 1)]
		[InlineData("g=posts&t=77&p=3", ForumArchiveView.Topic, 77, 3)]
		[InlineData("g=posts&m=1062", ForumArchiveView.Post, 1062, 1)]
		[InlineData("g=posts&m=1062&t=77", ForumArchiveView.Post, 1062, 1)]
		[InlineData("g=topics&f=7&p=2", ForumArchiveView.Forum, 7, 2)]
		[InlineData("g=forum&c=2", ForumArchiveView.Board, 0, 1)]
		[InlineData("g=profile&u=3", ForumArchiveView.Board, 0, 1)]
		public void ShowsOldForumUrls(string query, ForumArchiveView view, int id, int page)
		{
			Dictionary<string, string> parameters = query.Split('&').Select(pair => pair.Split('='))
				.ToDictionary(pair => pair[0], pair => pair[1]);
			ForumArchiveModule module = Module(null);
			Assert.True(module.ApplyLegacyQuery(key => parameters.GetValueOrDefault(key)));
			Assert.Equal(view, module.CurrentView);
			Assert.Equal(id, module.CurrentId);
			Assert.Equal(page, module.CurrentPage);
		}

		[Fact]
		public void IgnoresOtherQueryStrings()
		{
			ForumArchiveModule module = Module(null);
			Assert.False(module.ApplyLegacyQuery(key => null));
			Assert.Equal(ForumArchiveView.Board, module.CurrentView);
		}
	}
}
