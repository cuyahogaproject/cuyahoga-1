using Cuyahoga.Core.Util;
using Xunit;

namespace Cuyahoga.Core.Tests.Util
{
	public class SiteUrlsTests
	{
		[Fact]
		public void Https_url_also_matches_the_url_with_port_443_of_the_WebForms_site()
		{
			Assert.Equal(
				new[]
				{
					"https://www.example.org", "https://www.example.org/",
					"https://www.example.org:443", "https://www.example.org:443/"
				},
				SiteUrls.GetLookupUrls("https://WWW.example.org"));
		}

		[Fact]
		public void Port_goes_before_the_path_base()
		{
			Assert.Contains("https://example.org:443/cuyahoga", SiteUrls.GetLookupUrls("https://example.org/Cuyahoga"));
		}

		[Fact]
		public void Http_url_also_matches_the_url_with_port_80()
		{
			Assert.Contains("http://example.org:80", SiteUrls.GetLookupUrls("http://example.org"));
		}

		[Fact]
		public void Url_with_a_port_is_looked_up_as_is()
		{
			Assert.Equal(new[] { "http://localhost:5080", "http://localhost:5080/" },
				SiteUrls.GetLookupUrls("http://localhost:5080"));
		}
	}
}
