namespace Cuyahoga.Modules.ForumArchive.Domain
{
	/// <summary>
	/// A topic of the archive. The id is the id of the topic in YetAnotherForum.
	/// </summary>
	public class ArchivedTopic
	{
		public virtual int Id { get; set; }

		public virtual ArchivedForum Forum { get; set; }

		public virtual string Title { get; set; }

		/// <summary>
		/// The name of the user who started the topic.
		/// </summary>
		public virtual string StartedBy { get; set; }

		public virtual DateTime Posted { get; set; }

		public virtual DateTime? LastPosted { get; set; }

		public virtual string LastPostedBy { get; set; }

		public virtual int NumPosts { get; set; }

		public virtual int Views { get; set; }

		/// <summary>
		/// A sticky topic (or announcement) stays at the top of the forum.
		/// </summary>
		public virtual bool IsSticky { get; set; }
	}
}
