using System.Diagnostics;
using Cuyahoga.Core.Persistence;
using Cuyahoga.Modules.ForumArchive.Import;
using Cuyahoga.Web.Mvc;
using Microsoft.AspNetCore.Mvc;

namespace Cuyahoga.Modules.ForumArchive.Pages.Modules.ForumArchive
{
	/// <summary>
	/// The content of the archive and the import from YetAnotherForum: choose a board and its forums, and the import
	/// replaces the content of the archive with them.
	/// </summary>
	public class EditForumArchiveModel : ModuleAdminPageModel<ForumArchiveModule>
	{
		private readonly ISessionManager _sessionManager;

		public EditForumArchiveModel(ISessionManager sessionManager)
		{
			this._sessionManager = sessionManager;
		}

		public (int Forums, int Topics, int Posts) Counts { get; private set; }

		public bool HasYafTables { get; private set; }

		public IList<YafBoard> Boards { get; private set; } = [];

		/// <summary>
		/// The board to import, or null when there is more than one and none is chosen.
		/// </summary>
		[BindProperty(SupportsGet = true)]
		public int? BoardId { get; set; }

		public IList<YafForum> Forums { get; private set; } = [];

		[BindProperty]
		public int[] ForumIds { get; set; } = [];

		public void OnGet()
		{
			Load();
		}

		public void OnPost()
		{
			if (BoardId != null && ForumIds.Length > 0)
			{
				try
				{
					var stopwatch = Stopwatch.StartNew();
					ArchiveContent content = new YafImporter(this._sessionManager.OpenSession()).Read(BoardId.Value, ForumIds);
					Module.ReplaceContent(content);
					ShowMessage($"Imported {content.Forums.Count} forums, {content.Topics.Count} topics and "
						+ $"{content.Posts.Count} posts in {stopwatch.Elapsed.TotalSeconds:0.0} seconds. "
						+ "Rebuild the search index (Admin > Rebuild index) to find them with the search of the site.");
				}
				catch (Exception ex)
				{
					ShowException(ex);
				}
			}
			else
			{
				ShowError("Choose the forums to import.");
			}
			Load();
		}

		private void Load()
		{
			Title = "Forum archive";
			Counts = Module.GetContentCounts();
			var importer = new YafImporter(this._sessionManager.OpenSession());
			HasYafTables = importer.HasYafTables();
			if (!HasYafTables)
			{
				return;
			}
			Boards = importer.GetBoards();
			if (BoardId == null && Boards.Count == 1)
			{
				BoardId = Boards[0].Id;
			}
			if (BoardId != null)
			{
				Forums = importer.GetForums(BoardId.Value);
			}
		}
	}
}
