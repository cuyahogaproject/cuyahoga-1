using System.Data;
using System.Data.Common;
using System.Globalization;
using Cuyahoga.Modules.ForumArchive.Domain;
using NHibernate;

namespace Cuyahoga.Modules.ForumArchive.Import
{
	/// <summary>
	/// Reads a board of YetAnotherForum 1.9 (the yaf_ tables in the database of the site, where the YetAnotherForum
	/// module of Cuyahoga put them) for the archive.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Only what a guest could read goes into the archive: no deleted or unapproved posts, no deleted topics and no
	/// moved-topic links. Of the users only the names are kept (no e-mail addresses, IP addresses or profiles).
	/// Attachments, polls and avatars aren't archived; subforums become forums of the category of their parent.
	/// </para>
	/// <para>
	/// The flags of YetAnotherForum 1.9: forums 2 = hidden, 4 = test; topics 8 = deleted; messages 8 = deleted,
	/// 16 = approved; groups 2 = guest; access masks 1 = read.
	/// </para>
	/// </remarks>
	public class YafImporter
	{
		private const int NameLength = 100;
		private const int DescriptionLength = 255;
		private const int TitleLength = 200;

		private readonly ISession _session;

		/// <param name="session">The session of the site: the YetAnotherForum tables are in the same database.</param>
		public YafImporter(ISession session)
		{
			this._session = session;
		}

		/// <summary>
		/// Are there YetAnotherForum tables in the database?
		/// </summary>
		public bool HasYafTables()
		{
			try
			{
				Query("SELECT COUNT(*) FROM yaf_Board", reader => reader.GetInt32(0));
				return true;
			}
			catch (DbException)
			{
				return false;
			}
		}

		public IList<YafBoard> GetBoards()
		{
			return Query("SELECT BoardID, Name FROM yaf_Board ORDER BY BoardID",
				reader => new YafBoard(reader.GetInt32(0), reader.GetString(1)));
		}

		/// <summary>
		/// The forums of a board, in the order of the board.
		/// </summary>
		public IList<YafForum> GetForums(int boardId)
		{
			return Query(
				"SELECT f.ForumID, f.Name, c.Name, f.NumTopics, f.NumPosts, f.Flags, "
				+ "CASE WHEN EXISTS (SELECT 1 FROM yaf_ForumAccess fa "
				+ "INNER JOIN yaf_Group g ON g.GroupID = fa.GroupID "
				+ "INNER JOIN yaf_AccessMask am ON am.AccessMaskID = fa.AccessMaskID "
				+ "WHERE fa.ForumID = f.ForumID AND (g.Flags & 2) = 2 AND (am.Flags & 1) = 1) THEN 1 ELSE 0 END "
				+ "FROM yaf_Forum f INNER JOIN yaf_Category c ON c.CategoryID = f.CategoryID "
				+ "WHERE c.BoardID = " + Literal(boardId) + " "
				+ "ORDER BY c.SortOrder, c.Name, f.SortOrder, f.Name",
				reader => new YafForum(
					reader.GetInt32(0),
					reader.GetString(1),
					reader.GetString(2),
					reader.GetInt32(3),
					reader.GetInt32(4),
					IsHidden: (reader.GetInt32(5) & 2) == 2,
					IsTest: (reader.GetInt32(5) & 4) == 4,
					GuestCanRead: Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture) == 1));
		}

		/// <summary>
		/// Reads the forums of a board with their topics and posts.
		/// </summary>
		/// <param name="boardId">The board.</param>
		/// <param name="forumIds">The forums of the board to read.</param>
		public ArchiveContent Read(int boardId, IEnumerable<int> forumIds)
		{
			string forumList = String.Join(",", forumIds.Distinct().Select(Literal));
			var content = new ArchiveContent();
			if (forumList.Length == 0)
			{
				return content;
			}

			Dictionary<int, ArchivedForum> forums = Query(
					"SELECT f.ForumID, c.Name, c.SortOrder, f.Name, f.Description, f.SortOrder "
					+ "FROM yaf_Forum f INNER JOIN yaf_Category c ON c.CategoryID = f.CategoryID "
					+ "WHERE c.BoardID = " + Literal(boardId) + " AND f.ForumID IN (" + forumList + ")",
					reader => new ArchivedForum
					{
						Id = reader.GetInt32(0),
						CategoryName = Truncate(reader.GetString(1), NameLength),
						CategorySortOrder = Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture),
						Name = Truncate(reader.GetString(3), NameLength),
						Description = Truncate(GetNullableString(reader, 4), DescriptionLength),
						SortOrder = Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture)
					})
				.ToDictionary(forum => forum.Id);
			if (forums.Count == 0)
			{
				return content;
			}
			string archivedForums = String.Join(",", forums.Keys.Select(Literal));
			const string archivedTopic = "(t.Flags & 8) = 0 AND t.TopicMovedID IS NULL";

			Dictionary<int, ArchivedTopic> topics = Query(
					"SELECT t.TopicID, t.ForumID, t.Topic, t.Views, t.Priority, t.Posted FROM yaf_Topic t "
					+ "WHERE t.ForumID IN (" + archivedForums + ") AND " + archivedTopic,
					reader => new ArchivedTopic
					{
						Id = reader.GetInt32(0),
						Forum = forums[reader.GetInt32(1)],
						Title = Truncate(reader.GetString(2), TitleLength),
						Views = reader.GetInt32(3),
						IsSticky = Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture) > 0,
						Posted = reader.GetDateTime(5)
					})
				.ToDictionary(topic => topic.Id);

			// The name of a guest is in the message, the name of a user in yaf_User.
			IList<ArchivedPost> posts = Query(
				"SELECT m.MessageID, m.TopicID, COALESCE(NULLIF(m.UserName, ''), u.Name), m.Posted, m.Edited, m.Message "
				+ "FROM yaf_Message m INNER JOIN yaf_Topic t ON t.TopicID = m.TopicID "
				+ "LEFT JOIN yaf_User u ON u.UserID = m.UserID "
				+ "WHERE t.ForumID IN (" + archivedForums + ") AND " + archivedTopic + " "
				+ "AND (m.Flags & 8) = 0 AND (m.Flags & 16) = 16 "
				+ "ORDER BY m.TopicID, m.Posted, m.MessageID",
				reader =>
				{
					DateTime posted = reader.GetDateTime(3);
					DateTime? edited = reader.IsDBNull(4) ? null : reader.GetDateTime(4);
					return new ArchivedPost
					{
						Id = reader.GetInt32(0),
						Topic = topics[reader.GetInt32(1)],
						PostedBy = Truncate(GetNullableString(reader, 2), NameLength),
						Posted = posted,
						// The old forum sets the edit date when the message is saved right after posting.
						Edited = edited > posted.AddMinutes(1) ? edited : null,
						Body = GetNullableString(reader, 5) ?? String.Empty
					};
				});

			// The counts and the last posts of what is archived.
			foreach (IGrouping<ArchivedTopic, ArchivedPost> topicPosts in posts.GroupBy(post => post.Topic))
			{
				ArchivedTopic topic = topicPosts.Key;
				ArchivedPost first = topicPosts.First();
				ArchivedPost last = topicPosts.Last();
				topic.StartedBy = first.PostedBy;
				topic.NumPosts = topicPosts.Count();
				topic.LastPosted = last.Posted;
				topic.LastPostedBy = last.PostedBy;
			}
			foreach (ArchivedForum forum in forums.Values)
			{
				List<ArchivedTopic> forumTopics = topics.Values.Where(topic => topic.Forum == forum && topic.NumPosts > 0).ToList();
				forum.NumTopics = forumTopics.Count;
				forum.NumPosts = forumTopics.Sum(topic => topic.NumPosts);
				forum.LastPosted = forumTopics.Max(topic => topic.LastPosted);
			}

			// Topics without posts (all deleted) aren't archived.
			foreach (ArchivedForum forum in forums.Values.OrderBy(forum => forum.CategorySortOrder).ThenBy(forum => forum.SortOrder))
			{
				content.Forums.Add(forum);
			}
			foreach (ArchivedTopic topic in topics.Values.Where(topic => topic.NumPosts > 0).OrderBy(topic => topic.Id))
			{
				content.Topics.Add(topic);
			}
			foreach (ArchivedPost post in posts)
			{
				content.Posts.Add(post);
			}
			return content;
		}

		private IList<T> Query<T>(string sql, Func<DbDataReader, T> read)
		{
			using DbCommand command = this._session.Connection.CreateCommand();
			command.CommandText = sql;
			command.CommandType = CommandType.Text;
			// The command has to be part of the transaction of the session when there is one (SQL Server).
			this._session.GetCurrentTransaction()?.Enlist(command);
			var results = new List<T>();
			using DbDataReader reader = command.ExecuteReader();
			while (reader.Read())
			{
				results.Add(read(reader));
			}
			return results;
		}

		private static string GetNullableString(DbDataReader reader, int ordinal)
		{
			return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
		}

		private static string Truncate(string text, int length)
		{
			return text != null && text.Length > length ? text.Substring(0, length) : text;
		}

		private static string Literal(int value)
		{
			return value.ToString(CultureInfo.InvariantCulture);
		}
	}

	public record YafBoard(int Id, string Name);

	/// <param name="GuestCanRead">Could guests read the forum? Only public forums should be in a public archive.</param>
	public record YafForum(int Id, string Name, string CategoryName, int NumTopics, int NumPosts, bool IsHidden,
		bool IsTest, bool GuestCanRead)
	{
		/// <summary>
		/// Archive the forum by default: guests could read it and it isn't hidden or a test forum.
		/// </summary>
		public bool ArchiveByDefault => GuestCanRead && !IsHidden && !IsTest;
	}
}
