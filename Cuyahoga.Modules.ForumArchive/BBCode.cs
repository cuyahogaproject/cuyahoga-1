using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Cuyahoga.Modules.ForumArchive
{
	/// <summary>
	/// The BBCode of YetAnotherForum 1.9 posts as HTML or as plain text (for the search index).
	/// </summary>
	/// <remarks>
	/// The text is HTML-encoded first and only the known tags become HTML, so a post can't add its own markup. Links and
	/// images only get http(s), ftp, mailto and site-relative urls. Unknown or unbalanced tags stay as they are.
	/// </remarks>
	public static class BBCode
	{
		private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;
		// Placeholders for the parts that are ready (code blocks, links of bare urls): kept out of the other rules.
		private const char PlaceholderMark = '\u0001';
		// Nested tags are converted from the inside out, with a limit for malformed posts.
		private const int MaxNesting = 20;

		private static readonly Regex CodeBlock = new Regex(@"\n?\[code(?:=[^\]]*)?\](.*?)\[/code\]\n?", Options);
		private static readonly Regex BareUrl = new Regex(@"(?<![=\]""'\w/])((?:https?|ftp)://[^\s\[\]<>""']+|www\.[^\s\[\]<>""']+\.[^\s\[\]<>""']+)", Options);
		private static readonly Regex Placeholder = new Regex(PlaceholderMark + @"(\d+)" + PlaceholderMark, Options);

		private static readonly Regex Bold = new Regex(@"\[b\](.*?)\[/b\]", Options);
		private static readonly Regex Italic = new Regex(@"\[i\](.*?)\[/i\]", Options);
		private static readonly Regex Underline = new Regex(@"\[u\](.*?)\[/u\]", Options);
		private static readonly Regex Strike = new Regex(@"\[s\](.*?)\[/s\]", Options);
		private static readonly Regex Color = new Regex(@"\[color=(#?[a-z0-9]{1,20})\](.*?)\[/color\]", Options);
		private static readonly Regex Size = new Regex(@"\[size=([1-7])\](.*?)\[/size\]", Options);
		private static readonly Regex Url = new Regex(@"\[url\](.*?)\[/url\]", Options);
		private static readonly Regex UrlWithText = new Regex(@"\[url=([^\]]*)\](.*?)\[/url\]", Options);
		private static readonly Regex Email = new Regex(@"\[email\](.*?)\[/email\]", Options);
		private static readonly Regex EmailWithText = new Regex(@"\[email=([^\]]*)\](.*?)\[/email\]", Options);
		private static readonly Regex Image = new Regex(@"\[img\](.*?)\[/img\]", Options);
		private static readonly Regex Topic = new Regex(@"\[topic=(\d{1,9})\](.*?)\[/topic\]", Options);
		// The innermost quote: no other quote inside.
		private static readonly Regex Quote = new Regex(@"\[quote(?:=([^\]]*))?\]((?:(?!\[quote).)*?)\[/quote\]", Options);
		private static readonly Regex List = new Regex(@"\[list(=1|=a)?\]((?:(?!\[list).)*?)\[/list\]", Options);
		private static readonly Regex ListItem = new Regex(@"\[\*\]", Options);

		// No line break right before or after a block (the code blocks take the line breaks around them).
		private static readonly Regex BreakAroundBlock = new Regex(
			@"<br />\n(?=</?(?:blockquote|ul|ol|li)\b)|(?<=</?(?:blockquote|ul|ol|li)\b[^>]*>)<br />\n", Options);

		private static readonly Regex AnyTag = new Regex(
			@"\[/?(?:b|i|u|s|color|size|url|email|topic|quote|code|list|\*)(?:=[^\]]*)?\]", Options);
		private static readonly Regex Whitespace = new Regex(@"\s+", Options);

		// [size=1] to [size=7], like the font sizes of HTML.
		private static readonly string[] FontSizes = { "70%", "85%", "100%", "120%", "150%", "180%", "220%" };

		/// <summary>
		/// The post as HTML.
		/// </summary>
		/// <param name="bbcode">The text of the post.</param>
		/// <param name="topicUrl">The url of a topic of the archive, for [topic=id] links.</param>
		public static string ToHtml(string bbcode, Func<int, string> topicUrl)
		{
			if (String.IsNullOrEmpty(bbcode))
			{
				return String.Empty;
			}
			var ready = new List<string>();
			string text = bbcode.Replace("\r\n", "\n").Replace('\r', '\n').Replace(PlaceholderMark, ' ');

			// Code blocks as they are, without the other rules.
			text = CodeBlock.Replace(text, match => Hold(ready,
				"<pre class=\"code\"><code>" + Encode(match.Groups[1].Value.Trim('\n')) + "</code></pre>"));
			text = BareUrl.Replace(text, match => LinkBareUrl(match.Value, ready));

			string html = Encode(text);
			html = ReplaceNested(html, Bold, match => "<strong>" + match.Groups[1].Value + "</strong>");
			html = ReplaceNested(html, Italic, match => "<em>" + match.Groups[1].Value + "</em>");
			html = ReplaceNested(html, Underline, match => "<u>" + match.Groups[1].Value + "</u>");
			html = ReplaceNested(html, Strike, match => "<s>" + match.Groups[1].Value + "</s>");
			html = ReplaceNested(html, Color, match =>
				"<span style=\"color: " + match.Groups[1].Value + "\">" + match.Groups[2].Value + "</span>");
			html = ReplaceNested(html, Size, match =>
				"<span style=\"font-size: " + FontSizes[match.Groups[1].Value[0] - '1'] + "\">" + match.Groups[2].Value + "</span>");
			html = Url.Replace(html, match => Link(match.Groups[1].Value, match.Groups[1].Value, match.Value));
			html = UrlWithText.Replace(html, match => Link(match.Groups[1].Value, match.Groups[2].Value, match.Value));
			html = Email.Replace(html, match => MailLink(match.Groups[1].Value, match.Groups[1].Value, match.Value));
			html = EmailWithText.Replace(html, match => MailLink(match.Groups[1].Value, match.Groups[2].Value, match.Value));
			html = Image.Replace(html, match => Img(match.Groups[1].Value, match.Value));
			html = Topic.Replace(html, match =>
				"<a href=\"" + Encode(topicUrl(Int32.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))) + "\">"
				+ match.Groups[2].Value + "</a>");
			html = ReplaceNested(html, List, ListToHtml);
			html = ReplaceNested(html, Quote, QuoteToHtml);

			html = html.Replace("\n", "<br />\n");
			html = BreakAroundBlock.Replace(html, String.Empty);
			// The placeholders can contain placeholders (a code block in a quote is in the text of the quote).
			return Placeholder.Replace(html, match => ready[Int32.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)]);
		}

		/// <summary>
		/// The text of the post without the tags (for the search index): the texts of links, quotes and code blocks stay,
		/// images go.
		/// </summary>
		public static string ToText(string bbcode)
		{
			if (String.IsNullOrEmpty(bbcode))
			{
				return String.Empty;
			}
			string text = Image.Replace(bbcode, String.Empty);
			text = AnyTag.Replace(text, " ");
			return Whitespace.Replace(text, " ").Trim();
		}

		private static string ReplaceNested(string html, Regex regex, MatchEvaluator evaluator)
		{
			for (int i = 0; i < MaxNesting; i++)
			{
				string result = regex.Replace(html, evaluator);
				if (result == html)
				{
					break;
				}
				html = result;
			}
			return html;
		}

		private static string QuoteToHtml(Match match)
		{
			var html = new StringBuilder("<blockquote class=\"quote\">");
			if (match.Groups[1].Success && match.Groups[1].Value.Length > 0)
			{
				// The name is already encoded.
				html.Append("<cite>").Append(match.Groups[1].Value).Append("</cite>");
			}
			html.Append(match.Groups[2].Value.Trim('\n'));
			html.Append("</blockquote>");
			return html.ToString();
		}

		private static string ListToHtml(Match match)
		{
			string tag = match.Groups[1].Success ? "ol" : "ul";
			string type = match.Groups[1].Value == "=a" ? " type=\"a\"" : String.Empty;
			IEnumerable<string> items = ListItem.Split(match.Groups[2].Value)
				.Skip(1)
				.Select(item => "<li>" + item.Trim('\n') + "</li>");
			return "<" + tag + type + ">" + String.Concat(items) + "</" + tag + ">";
		}

		/// <summary>
		/// A link for a url in the text, without the punctuation that ends the sentence.
		/// </summary>
		private static string LinkBareUrl(string url, List<string> ready)
		{
			string trailing = String.Empty;
			while (url.Length > 0 && ".,;:!?)".Contains(url[^1]) && !(url[^1] == ')' && url.Contains('(')))
			{
				trailing = url[^1] + trailing;
				url = url[..^1];
			}
			string href = url.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "http://" + url : url;
			return Hold(ready, "<a href=\"" + Encode(href) + "\" rel=\"nofollow\">" + Encode(url) + "</a>") + trailing;
		}

		/// <param name="encodedUrl">The url, HTML-encoded.</param>
		/// <param name="text">The text of the link, HTML.</param>
		/// <param name="original">The tag, when the url isn't allowed.</param>
		private static string Link(string encodedUrl, string text, string original)
		{
			string url = SafeUrl(encodedUrl);
			return url != null ? "<a href=\"" + Encode(url) + "\" rel=\"nofollow\">" + text + "</a>" : original;
		}

		private static string MailLink(string encodedAddress, string text, string original)
		{
			string address = WebUtility.HtmlDecode(encodedAddress).Trim();
			return address.Contains('@') && !address.Contains(':')
				? "<a href=\"mailto:" + Encode(address) + "\">" + text + "</a>"
				: original;
		}

		private static string Img(string encodedUrl, string original)
		{
			string url = SafeUrl(encodedUrl);
			return url != null && !url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
				? "<img src=\"" + Encode(url) + "\" alt=\"\" loading=\"lazy\" />"
				: original;
		}

		/// <summary>
		/// The url when it may be a link: http(s), ftp, mailto, a site-relative url or www.*; otherwise null.
		/// </summary>
		private static string SafeUrl(string encodedUrl)
		{
			string url = WebUtility.HtmlDecode(encodedUrl).Trim();
			if (url.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
			{
				return "http://" + url;
			}
			if (url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal))
			{
				return url;
			}
			return Uri.TryCreate(url, UriKind.Absolute, out Uri uri)
				&& (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeFtp
					|| uri.Scheme == Uri.UriSchemeMailto)
				? url
				: null;
		}

		private static string Hold(List<string> ready, string html)
		{
			ready.Add(html);
			return PlaceholderMark + (ready.Count - 1).ToString(CultureInfo.InvariantCulture) + PlaceholderMark;
		}

		private static string Encode(string text)
		{
			return WebUtility.HtmlEncode(text);
		}
	}
}
