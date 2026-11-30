using Cuyahoga.Core.Domain;

namespace Cuyahoga.Modules.ForumArchive.Domain
{
	/// <summary>
	/// A forum of the archive. The id is the id of the forum in YetAnotherForum, so the old forum urls find it.
	/// </summary>
	public class ArchivedForum
	{
		public virtual int Id { get; set; }

		/// <summary>
		/// The ForumArchive section that has the forum.
		/// </summary>
		public virtual Section Section { get; set; }

		/// <summary>
		/// The category of the forum in YetAnotherForum: the archive shows the forums per category.
		/// </summary>
		public virtual string CategoryName { get; set; }

		public virtual int CategorySortOrder { get; set; }

		public virtual string Name { get; set; }

		public virtual string Description { get; set; }

		public virtual int SortOrder { get; set; }

		public virtual int NumTopics { get; set; }

		public virtual int NumPosts { get; set; }

		public virtual DateTime? LastPosted { get; set; }
	}
}
