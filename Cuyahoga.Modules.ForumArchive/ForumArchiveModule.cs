using System.Globalization;
using Cuyahoga.Core;
using Cuyahoga.Core.Domain;
using Cuyahoga.Core.Persistence;
using Cuyahoga.Core.Search;
using Cuyahoga.Core.Util;
using Cuyahoga.Modules.ForumArchive.Domain;
using NHibernate;

namespace Cuyahoga.Modules.ForumArchive
{
	/// <summary>
	/// What the archive shows.
	/// </summary>
	public enum ForumArchiveView
	{
		/// <summary>The forums per category.</summary>
		Board,
		/// <summary>The topics of a forum.</summary>
		Forum,
		/// <summary>The posts of a topic.</summary>
		Topic,
		/// <summary>The page of a topic with a post.</summary>
		Post,
		/// <summary>A forum, topic or post that isn't in the archive.</summary>
		NotFound
	}

	/// <summary>
	/// A read-only archive of a YetAnotherForum board: the forums, topics and posts are imported once from the
	/// YetAnotherForum tables (see <see cref="Import.YafImporter"/>) and keep their ids, so the urls of the old forum
	/// (forum.aspx?g=posts&amp;t=12) still find them.
	/// </summary>
	/// <remarks>
	/// The urls of the archive: the section url (the forums), {section url}/forum/{id}, {section url}/topic/{id} and
	/// {section url}/post/{id}, with /page/{n} for the next pages of a forum or topic.
	/// </remarks>
	[Transactional]
	public class ForumArchiveModule : ModuleBase, INHibernateModule, ISearchable
	{
		/// <summary>
		/// The topics per page of a forum, as in the old forum (so the page numbers of the old urls are the same).
		/// </summary>
		public const int TopicsPerPage = 15;

		/// <summary>
		/// The posts per page of a topic, as in the old forum.
		/// </summary>
		public const int PostsPerPage = 20;

		private readonly ISessionManager _sessionManager;

		public ForumArchiveModule(ISessionManager sessionManager)
		{
			this._sessionManager = sessionManager;
		}

		/// <summary>
		/// The text above the archive (section setting NOTICE), for example where the discussions are now. Can be null.
		/// </summary>
		public string Notice { get; private set; }

		public ForumArchiveView CurrentView { get; private set; } = ForumArchiveView.Board;

		/// <summary>
		/// The id of the forum, topic or post of the current view.
		/// </summary>
		public int CurrentId { get; private set; }

		/// <summary>
		/// The page of the forum or topic, starting at 1.
		/// </summary>
		public int CurrentPage { get; private set; } = 1;

		public override void ReadSectionSettings()
		{
			base.ReadSectionSettings();
			string notice = base.Section.Settings.GetValueOrDefault("NOTICE");
			Notice = String.IsNullOrWhiteSpace(notice) ? null : notice.Trim();
		}

		/// <summary>
		/// /forum/{id}, /topic/{id} or /post/{id}, optionally followed by /page/{n}.
		/// </summary>
		protected override void ParsePathInfo()
		{
			base.ParsePathInfo();
			string[] parameters = base.ModuleParams?.Where(parameter => parameter.Length > 0).ToArray() ?? [];
			if (parameters.Length == 0)
			{
				SetView(ForumArchiveView.Board, 0, 1);
				return;
			}
			ForumArchiveView view = parameters[0].ToLowerInvariant() switch
			{
				"forum" => ForumArchiveView.Forum,
				"topic" => ForumArchiveView.Topic,
				"post" => ForumArchiveView.Post,
				_ => ForumArchiveView.NotFound
			};
			int page = 1;
			bool valid = view != ForumArchiveView.NotFound
				&& (parameters.Length == 2
					|| (parameters.Length == 4 && view != ForumArchiveView.Post
						&& String.Equals(parameters[2], "page", StringComparison.OrdinalIgnoreCase)
						&& TryParsePositive(parameters[3], out page)));
			if (valid && TryParsePositive(parameters[1], out int id))
			{
				SetView(view, id, page);
			}
			else
			{
				SetView(ForumArchiveView.NotFound, 0, 1);
			}
		}

		/// <summary>
		/// Shows what an url of the old forum asked for: forum.aspx?g=topics&amp;f={forum}, ?g=posts&amp;t={topic},
		/// ?g=posts&amp;m={message}, with &amp;p={page}. Other pages of the old forum (profiles, search, ...) show the
		/// forums.
		/// </summary>
		/// <param name="query">The value of a query string parameter, or null.</param>
		/// <returns>Whether the query string was an url of the old forum.</returns>
		public bool ApplyLegacyQuery(Func<string, string> query)
		{
			string page = query("g");
			if (String.IsNullOrEmpty(page))
			{
				return false;
			}
			if (!TryParsePositive(query("p"), out int pageNumber))
			{
				pageNumber = 1;
			}
			if (page == "topics" && TryParsePositive(query("f"), out int forumId))
			{
				SetView(ForumArchiveView.Forum, forumId, pageNumber);
			}
			else if (page == "posts" && TryParsePositive(query("m"), out int postId))
			{
				SetView(ForumArchiveView.Post, postId, 1);
			}
			else if (page == "posts" && TryParsePositive(query("t"), out int topicId))
			{
				SetView(ForumArchiveView.Topic, topicId, pageNumber);
			}
			else
			{
				SetView(ForumArchiveView.Board, 0, 1);
			}
			return true;
		}

		/// <summary>
		/// The forums of the archive, per category.
		/// </summary>
		public IList<ArchivedForum> GetForums()
		{
			return this._sessionManager.OpenSession()
				.CreateQuery("from ArchivedForum f where f.Section.Id = :sectionId "
					+ "order by f.CategorySortOrder, f.CategoryName, f.SortOrder, f.Name")
				.SetInt32("sectionId", base.Section.Id)
				.List<ArchivedForum>();
		}

		/// <summary>
		/// A forum of this archive, or null.
		/// </summary>
		public ArchivedForum GetForum(int forumId)
		{
			ArchivedForum forum = this._sessionManager.OpenSession().Get<ArchivedForum>(forumId);
			return forum != null && forum.Section.Id == base.Section.Id ? forum : null;
		}

		/// <summary>
		/// A page of the topics of a forum: the sticky topics first, then the last active topics.
		/// </summary>
		/// <param name="page">The page, starting at 1.</param>
		public IList<ArchivedTopic> GetTopics(ArchivedForum forum, int page)
		{
			return this._sessionManager.OpenSession()
				.CreateQuery("from ArchivedTopic t where t.Forum.Id = :forumId order by t.IsSticky desc, t.LastPosted desc, t.Id desc")
				.SetInt32("forumId", forum.Id)
				.SetFirstResult((page - 1) * TopicsPerPage)
				.SetMaxResults(TopicsPerPage)
				.List<ArchivedTopic>();
		}

		/// <summary>
		/// A topic of this archive, or null.
		/// </summary>
		public ArchivedTopic GetTopic(int topicId)
		{
			ArchivedTopic topic = this._sessionManager.OpenSession().Get<ArchivedTopic>(topicId);
			return topic != null && topic.Forum.Section.Id == base.Section.Id ? topic : null;
		}

		/// <summary>
		/// A page of the posts of a topic, the oldest first.
		/// </summary>
		/// <param name="page">The page, starting at 1.</param>
		public IList<ArchivedPost> GetPosts(ArchivedTopic topic, int page)
		{
			return this._sessionManager.OpenSession()
				.CreateQuery("from ArchivedPost p where p.Topic.Id = :topicId order by p.Posted, p.Id")
				.SetInt32("topicId", topic.Id)
				.SetFirstResult((page - 1) * PostsPerPage)
				.SetMaxResults(PostsPerPage)
				.List<ArchivedPost>();
		}

		/// <summary>
		/// A post of this archive, or null.
		/// </summary>
		public ArchivedPost GetPost(int postId)
		{
			ArchivedPost post = this._sessionManager.OpenSession().Get<ArchivedPost>(postId);
			return post != null && post.Topic.Forum.Section.Id == base.Section.Id ? post : null;
		}

		/// <summary>
		/// The page of its topic that has the post, starting at 1.
		/// </summary>
		public int GetPageOfPost(ArchivedPost post)
		{
			long postsBefore = this._sessionManager.OpenSession()
				.CreateQuery("select count(*) from ArchivedPost p where p.Topic.Id = :topicId "
					+ "and (p.Posted < :posted or (p.Posted = :posted and p.Id < :postId))")
				.SetInt32("topicId", post.Topic.Id)
				.SetDateTime("posted", post.Posted)
				.SetInt32("postId", post.Id)
				.UniqueResult<long>();
			return (int)(postsBefore / PostsPerPage) + 1;
		}

		/// <summary>
		/// The number of forums, topics and posts in the archive.
		/// </summary>
		public (int Forums, int Topics, int Posts) GetContentCounts()
		{
			IList<ArchivedForum> forums = GetForums();
			return (forums.Count, forums.Sum(forum => forum.NumTopics), forums.Sum(forum => forum.NumPosts));
		}

		/// <summary>
		/// Replaces the content of the archive with the imported forums, topics and posts.
		/// </summary>
		/// <exception cref="InvalidOperationException">A forum is already in the archive of another section.</exception>
		[Transaction(TransactionMode.Requires)]
		public virtual void ReplaceContent(ArchiveContent content)
		{
			ISession session = this._sessionManager.OpenSession();
			int[] forumIds = content.Forums.Select(forum => forum.Id).ToArray();
			if (forumIds.Length > 0)
			{
				IList<ArchivedForum> elsewhere = session
					.CreateQuery("from ArchivedForum f where f.Id in (:forumIds) and f.Section.Id <> :sectionId")
					.SetParameterList("forumIds", forumIds)
					.SetInt32("sectionId", base.Section.Id)
					.List<ArchivedForum>();
				if (elsewhere.Count > 0)
				{
					throw new InvalidOperationException(String.Format(CultureInfo.InvariantCulture,
						"The forum '{0}' is already in the archive of the section '{1}' (id {2}).",
						elsewhere[0].Name, elsewhere[0].Section.Title, elsewhere[0].Section.Id));
				}
			}

			DeleteContent(session);
			foreach (ArchivedForum forum in content.Forums)
			{
				forum.Section = base.Section;
				session.Save(forum);
			}
			foreach (ArchivedTopic topic in content.Topics)
			{
				session.Save(topic);
			}
			foreach (ArchivedPost post in content.Posts)
			{
				session.Save(post);
			}
			session.Flush();
		}

		/// <summary>
		/// Deletes the archive of the section (when the section is deleted).
		/// </summary>
		[Transaction(TransactionMode.Requires)]
		public override void DeleteModuleContent()
		{
			DeleteContent(this._sessionManager.OpenSession());
		}

		private void DeleteContent(ISession session)
		{
			// SQL that works on all databases; the entities are read-only, so there is nothing in the session to update.
			session.CreateSQLQuery("DELETE FROM cm_forumarchive_post WHERE topicid IN (SELECT t.topicid FROM "
					+ "cm_forumarchive_topic t INNER JOIN cm_forumarchive_forum f ON f.forumid = t.forumid WHERE f.sectionid = :sectionId)")
				.SetInt32("sectionId", base.Section.Id)
				.ExecuteUpdate();
			session.CreateSQLQuery("DELETE FROM cm_forumarchive_topic WHERE forumid IN "
					+ "(SELECT f.forumid FROM cm_forumarchive_forum f WHERE f.sectionid = :sectionId)")
				.SetInt32("sectionId", base.Section.Id)
				.ExecuteUpdate();
			session.CreateSQLQuery("DELETE FROM cm_forumarchive_forum WHERE sectionid = :sectionId")
				.SetInt32("sectionId", base.Section.Id)
				.ExecuteUpdate();
		}

		#region ISearchable

		/// <summary>
		/// A search result per topic, with the text of all its posts.
		/// </summary>
		public SearchContent[] GetAllSearchableContent()
		{
			ISession session = this._sessionManager.OpenSession();
			IList<ArchivedTopic> topics = session
				.CreateQuery("from ArchivedTopic t join fetch t.Forum f where f.Section.Id = :sectionId")
				.SetInt32("sectionId", base.Section.Id)
				.List<ArchivedTopic>();
			ILookup<int, ArchivedPost> postsByTopic = session
				.CreateQuery("from ArchivedPost p where p.Topic.Forum.Section.Id = :sectionId order by p.Posted, p.Id")
				.SetInt32("sectionId", base.Section.Id)
				.List<ArchivedPost>()
				.ToLookup(post => post.Topic.Id);
			string site = base.Section.Node?.Site?.Name ?? String.Empty;
			return topics
				.Select(topic =>
				{
					List<string> texts = postsByTopic[topic.Id].Select(post => BBCode.ToText(post.Body)).ToList();
					return new SearchContent
					{
						Title = topic.Title,
						Summary = Text.TruncateText(texts.FirstOrDefault() ?? String.Empty, 200),
						Contents = String.Join(Environment.NewLine, texts),
						Author = topic.StartedBy ?? String.Empty,
						ModuleType = base.Section.ModuleType.Name,
						Path = base.SectionUrl + "/topic/" + topic.Id.ToString(CultureInfo.InvariantCulture),
						Category = topic.Forum.Name,
						Site = site,
						DateCreated = topic.Posted,
						DateModified = topic.LastPosted ?? topic.Posted,
						SectionId = base.Section.Id
					};
				})
				.ToArray();
		}

		// The archive doesn't change after the import: rebuild the index after an import.
#pragma warning disable CS0067
		public event IndexEventHandler ContentCreated;
		public event IndexEventHandler ContentUpdated;
		public event IndexEventHandler ContentDeleted;
#pragma warning restore CS0067

		#endregion

		private void SetView(ForumArchiveView view, int id, int page)
		{
			CurrentView = view;
			CurrentId = id;
			CurrentPage = page;
		}

		private static bool TryParsePositive(string value, out int number)
		{
			return Int32.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number > 0;
		}
	}

	/// <summary>
	/// The content of an archive, for <see cref="ForumArchiveModule.ReplaceContent"/>.
	/// </summary>
	public class ArchiveContent
	{
		public IList<ArchivedForum> Forums { get; init; } = new List<ArchivedForum>();
		public IList<ArchivedTopic> Topics { get; init; } = new List<ArchivedTopic>();
		public IList<ArchivedPost> Posts { get; init; } = new List<ArchivedPost>();
	}
}
