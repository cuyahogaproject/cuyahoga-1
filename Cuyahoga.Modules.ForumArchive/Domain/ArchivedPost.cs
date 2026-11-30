namespace Cuyahoga.Modules.ForumArchive.Domain
{
	/// <summary>
	/// A post of the archive. The id is the id of the message in YetAnotherForum.
	/// </summary>
	public class ArchivedPost
	{
		public virtual int Id { get; set; }

		public virtual ArchivedTopic Topic { get; set; }

		/// <summary>
		/// The name of the user who wrote the post.
		/// </summary>
		public virtual string PostedBy { get; set; }

		public virtual DateTime Posted { get; set; }

		public virtual DateTime? Edited { get; set; }

		/// <summary>
		/// The text of the post as it was written: BBCode (see <see cref="BBCode"/>).
		/// </summary>
		public virtual string Body { get; set; }
	}
}
