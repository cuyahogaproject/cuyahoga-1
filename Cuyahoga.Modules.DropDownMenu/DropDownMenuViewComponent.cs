using System.Globalization;
using Cuyahoga.Core.Domain;
using Cuyahoga.Web.Mvc;
using Microsoft.AspNetCore.Mvc;

namespace Cuyahoga.Modules.DropDownMenu
{
	/// <summary>
	/// The menu (DropDownMenu.ascx in the WebForms site): the root page, its children with a drop down of their own
	/// children, and a link to the site administration for administrators.
	/// </summary>
	/// <remarks>
	/// Not cached: the menu depends on the user (the pages the user may see, the admin link).
	/// </remarks>
	[NoSectionCache]
	public class DropDownMenuViewComponent : ModuleViewComponent<DropDownMenuModule>
	{
		protected override Task<IViewComponentResult> RenderAsync()
		{
			Node rootNode = PublicPage.RootNode;
			var model = new DropDownMenuModel
			{
				// The root page is always in the menu, like in the WebForms site.
				Home = CreateLink(rootNode),
				Items = rootNode.ChildNodes
					.Where(IsVisible)
					.Select(node => new DropDownMenuModel.Item(
						CreateLink(node),
						"dropdown_" + node.Id.ToString(CultureInfo.InvariantCulture),
						node.ChildNodes.Where(IsVisible).Select(CreateLink).ToList()))
					.ToList(),
				AdminUrl = PublicPage.UserIsAdministrator ? PublicUrls.GetApplicationPath(Request) + "Admin" : null
			};
			return Task.FromResult<IViewComponentResult>(View("~/Modules/DropDownMenu/DropDownMenu.cshtml", model));
		}

		private bool IsVisible(Node node)
		{
			return node.ShowInNavigation && node.ViewAllowed(PublicPage.User);
		}

		private DropDownMenuModel.Link CreateLink(Node node)
		{
			return new DropDownMenuModel.Link(node.Title, PublicUrls.GetUrlFromNode(Request, node),
				PublicUrls.GetLinkTarget(node));
		}
	}

	public class DropDownMenuModel
	{
		public Link Home { get; init; }

		public IReadOnlyList<Item> Items { get; init; } = [];

		/// <summary>
		/// The url of the site administration, for administrators; otherwise null.
		/// </summary>
		public string AdminUrl { get; init; }

		/// <param name="Target">The target of the link (an external page in a new window), or null.</param>
		public record Link(string Title, string Url, string Target);

		/// <param name="DropDownId">The id of the drop down of the child pages.</param>
		public record Item(Link Link, string DropDownId, IReadOnlyList<Link> Children);
	}
}
