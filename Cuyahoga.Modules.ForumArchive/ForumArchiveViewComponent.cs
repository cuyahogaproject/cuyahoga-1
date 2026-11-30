using System.Globalization;
using Cuyahoga.Core.Util;
using Cuyahoga.Modules.ForumArchive.Domain;
using Cuyahoga.Web.Mvc;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Cuyahoga.Modules.ForumArchive
{
	/// <summary>
	/// The archive on the public pages: the forums, the topics of a forum or the posts of a topic.
	/// </summary>
	/// <remarks>
	/// The urls of the old forum (forum.aspx?g=posts&amp;t=12) are urls of the page, not of the section, so they reach
	/// the view instead of a controller: the view shows what they ask for. That is why the output isn't cached: the
	/// cache only knows the path info.
	/// </remarks>
	[NoSectionCache]
	public class ForumArchiveViewComponent : ModuleViewComponent<ForumArchiveModule>
	{
		private string _sectionUrl;

		protected override Task<IViewComponentResult> RenderAsync()
		{
			this._sectionUrl = PublicUrls.GetUrlFromSection(Request, Module.Section);
			bool isActiveSection = PublicPage.ActiveSection == null || PublicPage.ActiveSection.Id == Module.Section.Id;
			if (isActiveSection && String.IsNullOrEmpty(Module.ModulePathInfo))
			{
				Module.ApplyLegacyQuery(key => Request.Query[key].FirstOrDefault());
			}

			var model = new ForumArchiveModel
			{
				Text = GetText,
				Notice = Module.Notice,
				Breadcrumbs = { new ForumArchiveModel.Link(Module.Section.Title, this._sectionUrl) }
			};
			switch (Module.CurrentView)
			{
				case ForumArchiveView.Board:
					ShowBoard(model);
					break;
				case ForumArchiveView.Forum:
					ShowForum(model, Module.GetForum(Module.CurrentId), Module.CurrentPage);
					break;
				case ForumArchiveView.Topic:
					ShowTopic(model, Module.GetTopic(Module.CurrentId), Module.CurrentPage, null);
					break;
				case ForumArchiveView.Post:
					ArchivedPost post = Module.GetPost(Module.CurrentId);
					ShowTopic(model, post?.Topic, post != null ? Module.GetPageOfPost(post) : 1, post?.Id);
					break;
				default:
					ShowNotFound(model);
					break;
			}
			return Task.FromResult<IViewComponentResult>(View("~/Modules/ForumArchive/ForumArchive.cshtml", model));
		}

		private void ShowBoard(ForumArchiveModel model)
		{
			model.View = ForumArchiveView.Board;
			model.Categories = Module.GetForums()
				.GroupBy(forum => forum.CategoryName)
				.Select(category => new ForumArchiveModel.Category(category.Key, category
					.Select(forum => new ForumArchiveModel.ForumItem(forum.Name, ForumUrl(forum.Id, 1), forum.Description,
						forum.NumTopics, forum.NumPosts, FormatDate(forum.LastPosted)))
					.ToList()))
				.ToList();
		}

		private void ShowForum(ForumArchiveModel model, ArchivedForum forum, int page)
		{
			if (forum == null || (page > 1 && (page - 1) * ForumArchiveModule.TopicsPerPage >= forum.NumTopics))
			{
				ShowNotFound(model);
				return;
			}
			model.View = ForumArchiveView.Forum;
			model.Title = forum.Name;
			Module.DisplayTitle = forum.Name;
			model.Breadcrumbs.Add(new ForumArchiveModel.Link(forum.Name, ForumUrl(forum.Id, 1)));
			model.Topics = Module.GetTopics(forum, page)
				.Select(topic => new ForumArchiveModel.TopicItem(
					topic.Title,
					TopicUrl(topic.Id, 1),
					topic.StartedBy,
					topic.IsSticky,
					topic.NumPosts - 1,
					topic.Views,
					FormatDate(topic.LastPosted),
					topic.LastPostedBy,
					TopicUrl(topic.Id, PageCount(topic.NumPosts, ForumArchiveModule.PostsPerPage))))
				.ToList();
			model.Pages = GetPages(page, PageCount(forum.NumTopics, ForumArchiveModule.TopicsPerPage),
				number => ForumUrl(forum.Id, number));
		}

		private void ShowTopic(ForumArchiveModel model, ArchivedTopic topic, int page, int? postId)
		{
			if (topic == null || (page > 1 && (page - 1) * ForumArchiveModule.PostsPerPage >= topic.NumPosts))
			{
				ShowNotFound(model);
				return;
			}
			model.View = ForumArchiveView.Topic;
			model.Title = topic.Title;
			Module.DisplayTitle = topic.Title;
			model.ScrollToPost = postId;
			model.Breadcrumbs.Add(new ForumArchiveModel.Link(topic.Forum.Name, ForumUrl(topic.Forum.Id, 1)));
			model.Breadcrumbs.Add(new ForumArchiveModel.Link(topic.Title, TopicUrl(topic.Id, 1)));
			model.Posts = Module.GetPosts(topic, page)
				.Select(post => new ForumArchiveModel.PostItem(
					post.Id,
					post.PostedBy,
					FormatDate(post.Posted),
					post.Edited != null ? FormatDate(post.Edited) : null,
					new HtmlString(BBCode.ToHtml(post.Body, id => TopicUrl(id, 1)))))
				.ToList();
			model.Pages = GetPages(page, PageCount(topic.NumPosts, ForumArchiveModule.PostsPerPage),
				number => TopicUrl(topic.Id, number));
		}

		private void ShowNotFound(ForumArchiveModel model)
		{
			model.View = ForumArchiveView.NotFound;
			// The page is rendered before it is sent, so the status can still change.
			HttpContext.Response.StatusCode = StatusCodes.Status404NotFound;
		}

		private string ForumUrl(int forumId, int page)
		{
			return this._sectionUrl + "/forum/" + forumId.ToString(CultureInfo.InvariantCulture) + PagePath(page);
		}

		private string TopicUrl(int topicId, int page)
		{
			return this._sectionUrl + "/topic/" + topicId.ToString(CultureInfo.InvariantCulture) + PagePath(page);
		}

		private static string PagePath(int page)
		{
			return page > 1 ? "/page/" + page.ToString(CultureInfo.InvariantCulture) : String.Empty;
		}

		private static int PageCount(int count, int pageSize)
		{
			return Math.Max(1, (count + pageSize - 1) / pageSize);
		}

		/// <summary>
		/// The links to the pages: all of them, or the first, the last and the ones around the current page.
		/// </summary>
		private static IReadOnlyList<ForumArchiveModel.PageLink> GetPages(int current, int count, Func<int, string> url)
		{
			if (count <= 1)
			{
				return [];
			}
			var pages = new List<ForumArchiveModel.PageLink>();
			int previous = 0;
			for (int number = 1; number <= count; number++)
			{
				if (number == 1 || number == count || Math.Abs(number - current) <= 2)
				{
					if (number - previous > 1)
					{
						pages.Add(new ForumArchiveModel.PageLink("…", null, false));
					}
					pages.Add(new ForumArchiveModel.PageLink(number.ToString(CultureInfo.CurrentCulture), url(number),
						number == current));
					previous = number;
				}
			}
			return pages;
		}

		private string FormatDate(DateTime? date)
		{
			return date != null
				? TimeZoneUtil.AdjustDateToUserTimeZone(date.Value, PublicPage.User).ToString("g", CultureInfo.CurrentCulture)
				: null;
		}
	}

	public class ForumArchiveModel
	{
		public ForumArchiveView View { get; set; }

		/// <summary>
		/// The texts in the language of the page.
		/// </summary>
		public Func<string, string> Text { get; init; }

		public string Notice { get; init; }

		/// <summary>
		/// The name of the forum or the title of the topic.
		/// </summary>
		public string Title { get; set; }

		public List<Link> Breadcrumbs { get; } = new List<Link>();

		public IReadOnlyList<Category> Categories { get; set; } = [];

		public IReadOnlyList<TopicItem> Topics { get; set; } = [];

		public IReadOnlyList<PostItem> Posts { get; set; } = [];

		public IReadOnlyList<PageLink> Pages { get; set; } = [];

		/// <summary>
		/// The post that the url asked for (an old url of a post).
		/// </summary>
		public int? ScrollToPost { get; set; }

		public record Link(string Text, string Url);

		public record Category(string Name, IReadOnlyList<ForumItem> Forums);

		public record ForumItem(string Name, string Url, string Description, int NumTopics, int NumPosts, string LastPosted);

		public record TopicItem(string Title, string Url, string StartedBy, bool IsSticky, int Replies, int Views,
			string LastPosted, string LastPostedBy, string LastPageUrl);

		public record PostItem(int Id, string PostedBy, string Posted, string Edited, IHtmlContent Body);

		/// <param name="Url">Null for the gap between page numbers.</param>
		public record PageLink(string Text, string Url, bool IsCurrent);
	}
}
