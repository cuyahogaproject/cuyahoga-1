using System.Globalization;
using Castle.Windsor;
using Cuyahoga.Core.Persistence;
using Cuyahoga.Core.Util;
using Cuyahoga.Web.Core;
using Cuyahoga.Web.Core.Install;
using Cuyahoga.Web.Core.Persistence;
using Cuyahoga.Web.Core.PublicSite;
using Cuyahoga.Web.Core.Security;
using Cuyahoga.Web.Core.Services;
using Cuyahoga.Web.Mvc;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Machine-specific settings (for example the connection string with a password) go in the optional, git-ignored
// appsettings.local.json, like Web.local.config of the WebForms site. Environment variables and command line
// arguments still override them.
builder.Configuration
	.AddJsonFile("appsettings.local.json", optional: true)
	.AddEnvironmentVariables()
	.AddCommandLine(args);

// The modules: the site doesn't reference them, it loads them from their folders (Modules/{module}/bin, the built-in
// modules from Install/Modules/bin). First, so everything after this finds the module assemblies by name.
ModuleAssemblies moduleAssemblies = ModuleAssemblies.Load(builder.Environment.ContentRootPath);

// Cuyahoga core: the unit of work lives per request, the core services come from Windsor.
CuyahogaAppSettings settings = CuyahogaContainer.LoadSettings(builder.Configuration);
builder.Services.AddSingleton(settings);
var httpContextAccessor = new HttpContextAccessor();
builder.Services.AddSingleton<IHttpContextAccessor>(httpContextAccessor);
ContextStorage.Current = new HttpContextItemsStorage(httpContextAccessor);
IWindsorContainer container = CuyahogaContainer.Create(settings, httpContextAccessor);
// Modules resolve services through the static IoC wrapper.
IoC.Initialize(container);
builder.Services.AddCuyahogaCoreServices(container);

// The files of the site: public files in wwwroot, install scripts in the site folder, data in the data folder.
string dataPath = SitePaths.Configure(builder);

// The health check of the container host (docker HEALTHCHECK): /health answers as soon as the site runs.
builder.Services.AddHealthChecks();

// The modules of the database, activated before every page of this site.
builder.Services.AddSingleton<ModuleActivation>();
builder.Services.AddScoped<SearchIndexUpdater>();

builder.Services.AddScoped<TemplateRenderer>();
builder.Services.AddScoped<TemplatePlaceholderProvider>();

// The login: a cookie with the id of the user (Login.aspx, the login form of the User module).
builder.Services.AddAuthentication(CuyahogaAuthentication.SchemeName)
	.AddCookie(CuyahogaAuthentication.SchemeName, CuyahogaAuthentication.Configure);
builder.Services.AddSingleton<IAuthorizationHandler, AdministratorRequirement>();
builder.Services.AddScoped<IAuthorizationHandler, SectionEditorHandler>();
builder.Services.AddAuthorization(options =>
{
	options.AddPolicy(AdministratorRequirement.PolicyName, policy => policy
		.RequireAuthenticatedUser()
		.AddRequirements(new AdministratorRequirement()));
	options.AddPolicy(SectionEditorRequirement.PolicyName, policy => policy
		.RequireAuthenticatedUser()
		.AddRequirements(new SectionEditorRequirement()));
});

// The migrated pages keep the urls of the WebForms pages (/Admin/Users.aspx). The admin home page is also the default
// document of the admin folder (/Admin/), like Default.aspx was in IIS.
builder.Services.AddRazorPages(options =>
{
	options.Conventions.AuthorizeFolder("/Admin", AdministratorRequirement.PolicyName);
	// The admin pages of the modules (in the projects of the modules) are for the editors of the section.
	options.Conventions.AuthorizeFolder("/Modules", SectionEditorRequirement.PolicyName);
	options.Conventions.AddPageRoute("/Admin/Default", "Admin/");
});

// The public pages (PublicSite): the template of the page with the views of its modules (PublicPageTransformer).
builder.Services.AddControllersWithViews()
	// The view components, controllers, admin pages and views of the modules.
	.ConfigureApplicationPartManager(moduleAssemblies.AddApplicationParts);
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<InstallationState>();
builder.Services.AddSingleton<ModuleViewRegistry>();
builder.Services.AddSingleton<ModuleControllerRegistry>();
builder.Services.AddScoped<IPublicPageModules, PublicPageModules>();
builder.Services.AddSingleton<IActionResultExecutor<PublicPageResult>, PublicPageResultExecutor>();
builder.Services.AddSingleton<TemplateLayouts>();
builder.Services.AddScoped<IPageLookup, ServicePageLookup>();
builder.Services.AddScoped<PageResolver>();
builder.Services.AddScoped<SectionRenderer>();
builder.Services.AddSingleton<SectionOutputCache>();
builder.Services.AddSingleton<ISectionOutputCache>(services => services.GetRequiredService<SectionOutputCache>());
builder.Services.AddScoped<PublicPageTransformer>();

var app = builder.Build();

foreach (string problem in moduleAssemblies.Problems)
{
	app.Logger.LogWarning("Modules: {Problem}", problem);
}
app.Logger.LogInformation("Modules: loaded {Modules}.",
	String.Join(", ", moduleAssemblies.Modules.Select(module => module.GetName().Name)));

if (!app.Environment.IsDevelopment())
{
	// The error page (Error.aspx).
	app.UseExceptionHandler("/Error.aspx");
}
// First, so it doesn't need the database (or the installer).
app.UseHealthChecks("/health");
app.UseSiteFiles(dataPath);
app.UseMiddleware<NHibernateSessionMiddleware>();
// The admin folder without trailing slash goes to the folder (like IIS does), so the relative links of the admin pages
// work. The routes ignore the trailing slash, so this can't be left to the admin home page route.
// The admin urls are also normalized to the case of the folder (/admin/Users.aspx -> /Admin/Users.aspx): the routes
// ignore case, but the static files (wwwroot/Admin) don't on a case-sensitive file system (Linux, Docker), and the
// relative links of the admin pages take the case of the url.
app.Use(async (context, next) =>
{
	string path = context.Request.Path.Value ?? String.Empty;
	bool isAdminFolder = String.Equals(path, "/admin", StringComparison.OrdinalIgnoreCase);
	bool isInAdminFolder = path.StartsWith("/admin/", StringComparison.OrdinalIgnoreCase);
	if (isAdminFolder || (isInAdminFolder && !path.StartsWith("/Admin/", StringComparison.Ordinal)
		&& (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))))
	{
		string normalizedPath = "/Admin" + (isAdminFolder ? "/" : path.Substring("/admin".Length));
		context.Response.Redirect(context.Request.PathBase + normalizedPath + context.Request.QueryString, permanent: true);
		return;
	}
	await next(context);
});
// The installer takes over while the database isn't installed or needs an upgrade.
app.UseMiddleware<InstallerMiddleware>();
app.UseRouting();
// Before authentication, which opens the first NHibernate session of the request.
app.UseMiddleware<ModuleActivationMiddleware>();
// A public page renders in the culture of its node.
app.Use(async (context, next) =>
{
	PublicPage page = context.GetPublicPage();
	if (page != null)
	{
		CultureInfo culture = CultureInfo.CreateSpecificCulture(page.ActiveNode.Culture);
		CultureInfo.CurrentCulture = culture;
		CultureInfo.CurrentUICulture = culture;
	}
	await next(context);
});
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
// The RSS feeds of sections ({id}/feed.aspx), the sitemap, the file manager, the login of the User module.
app.MapControllers();
// Every other url can be a public page; the transformer decides.
app.MapDynamicControllerRoute<PublicPageTransformer>("{**path}");
// Anything else isn't there.
app.MapFallbackToController("NotFoundPage", "Error");

app.Run();
