using System;
using System.Collections.Generic;

namespace Cuyahoga.Core.Util
{
	/// <summary>
	/// The urls of sites and site aliases as they are stored in the database.
	/// </summary>
	public static class SiteUrls
	{
		/// <summary>
		/// The stored urls (lower case) that match the url of a request (scheme, host and path base, without a trailing
		/// slash): the url itself, with a trailing slash, and with the default port written out. The WebForms site only left
		/// out port 80, so its https urls have ':443' (https://www.example.org:443), and those are in the database of an
		/// upgraded site. The ASP.NET Core site never writes the default port.
		/// </summary>
		public static IList<string> GetLookupUrls(string url)
		{
			string lowerUrl = url.ToLowerInvariant();
			var urls = new List<string> { lowerUrl, lowerUrl + "/" };
			if (Uri.TryCreate(lowerUrl, UriKind.Absolute, out Uri uri) && uri.IsDefaultPort
				&& (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
			{
				string authority = uri.Scheme + "://" + uri.Host;
				if (lowerUrl.StartsWith(authority, StringComparison.Ordinal)
					&& !lowerUrl.StartsWith(authority + ":", StringComparison.Ordinal))
				{
					string withPort = authority + ":" + uri.Port + lowerUrl.Substring(authority.Length);
					urls.Add(withPort);
					urls.Add(withPort + "/");
				}
			}
			return urls;
		}
	}
}
