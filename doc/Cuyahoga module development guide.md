# Cuyahoga Module Development Guide

Cuyahoga is a web site framework that manages the site structure, templates and authorization. All content management
is done by separate modules, so new functionality can be added without changing the framework itself.

This guide explains how to build a module for the current Cuyahoga: an ASP.NET Core site (`Web.Core`, .NET 10) with
NHibernate 5 for persistence and Castle Windsor 6 for the module services. It starts with the simplest module possible
and then uses the Downloads module, which comes with the sources, to show the rest. The Articles module is a more
advanced example (search, RSS, posting forms).

See also `Web.Core/README.md` for how the site works.

## Contents

- [Requirements](#requirements)
- [How a module is put together](#how-a-module-is-put-together)
- [The simplest module possible](#the-simplest-module-possible)
  - [The module project](#the-module-project)
  - [The module class](#the-module-class)
  - [The view](#the-view)
  - [The install script](#the-install-script)
  - [Running the first module](#running-the-first-module)
- [Display dynamic content](#display-dynamic-content)
  - [The domain](#the-domain)
  - [Mapping the class to the database](#mapping-the-class-to-the-database)
  - [Data access in the module class](#data-access-in-the-module-class)
  - [Displaying objects](#displaying-objects)
- [Path info: passing parameters in the url](#path-info-passing-parameters-in-the-url)
- [The module controller: downloads and forms](#the-module-controller-downloads-and-forms)
- [Module settings](#module-settings)
- [Module administration](#module-administration)
- [Output caching](#output-caching)
- [Make the module searchable](#make-the-module-searchable)
- [Create an RSS feed for the module](#create-an-rss-feed-for-the-module)
- [Language resources](#language-resources)
- [Stylesheets and scripts](#stylesheets-and-scripts)
- [Module services](#module-services)
- [The database scripts](#the-database-scripts)
  - [install.sql](#installsql)
  - [uninstall.sql](#uninstallsql)
  - [Upgrade scripts and versions](#upgrade-scripts-and-versions)
- [Deployment](#deployment)

## Requirements

- The .NET SDK 10. Visual Studio 2022 or newer, Rider, or the `dotnet` command line.
- The Cuyahoga sources, built and running (see `Install.txt`). It doesn't matter which database you use: modules that
  follow this guide are database independent, but they need install scripts for every database type (SQL Server,
  MySQL and PostgreSQL).
- Some experience with ASP.NET Core MVC (view components, Razor) and Razor Pages.

The examples are in C#.

## How a module is put together

A module is one project, `Cuyahoga.Modules.{Name}`: a Razor class library (net10.0) with

- the module class, the domain classes and the NHibernate mappings;
- the view of the module on the public pages (a view component), optionally a module controller, the admin pages
  (Razor Pages) and the language resources;
- the install scripts and other files the site reads or serves (images, e-mail templates).

It references the site, `Cuyahoga.Web.Core`, for `Cuyahoga.Core` and the base classes for module views, controllers
and admin pages (namespace `Cuyahoga.Web.Mvc`). The site doesn't reference the module: a module is deployed as a
folder, `Modules/{Name}`, with its assembly in `Modules/{Name}/bin`, and the site loads it from there when it starts.
So a module can be added to any Cuyahoga site without rebuilding the site.

At runtime:

1. At startup, the site loads the module assemblies from `Modules/*/bin` and adds them to MVC, so it knows their view
   components, controllers, admin pages and views.
2. The module type is registered in the database (`cuyahoga_moduletype`) by the install script of the module, which
   an administrator runs from Admin > Modules.
3. When the module type is activated, `ModuleLoader` registers the module class in the Windsor container (together
   with its module services, and its NHibernate mappings when it uses NHibernate).
4. For every section of that module type on a page, the site creates the module (with the settings of the section and
   the path info of the url) and renders the view component that belongs to the module class. The site finds the view
   component, the controller and the admin pages by their base classes, so there is nothing to register.

Don't add your own modules to the project of the built-in modules (`Modules`): that gets you in trouble when
upgrading to a new Cuyahoga version.

## The simplest module possible

It takes four steps to create a first module that shows 'Hello world':

1. A module project with a module class.
2. A view component and its view.
3. An install script that registers the module type in the database.
4. Installing the module and adding a section with it.

### The module project

Create a Razor class library `Cuyahoga.Modules.Sample` next to the other projects and add it to `Cuyahoga.sln`:

```xml
<Project Sdk="Microsoft.NET.Sdk.Razor">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <RootNamespace>Cuyahoga.Modules.Sample</RootNamespace>
    <Nullable>disable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <AddRazorSupportForMvc>true</AddRazorSupportForMvc>
    <Version>1.0.0</Version>
    <!-- Deploy the module into the site after each build (Directory.Build.targets). -->
    <CuyahogaModule>true</CuyahogaModule>
    <CuyahogaModuleName>Sample</CuyahogaModuleName>
  </PropertyGroup>
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
  </ItemGroup>
  <ItemGroup>
    <EmbeddedResource Include="**\*.hbm.xml" />
    <CuyahogaModuleFile Include="Install\Database\**\*.sql" DeployTo="Modules\Sample\Install\Database\" />
  </ItemGroup>
  <ItemGroup>
    <!-- The site: Cuyahoga.Core and the base classes for modules. Not copied: the site has these assemblies. -->
    <ProjectReference Include="..\Web.Core\Cuyahoga.Web.Core.csproj" Private="false" />
  </ItemGroup>
</Project>
```

`CuyahogaModule`, `CuyahogaModuleName` and the `CuyahogaModuleFile` items are explained in
[Deployment](#deployment). `CuyahogaModuleName` and the folder name in `DeployTo` (`Sample`) have to be the name of
the module type (the `name` column of `cuyahoga_moduletype`).

Don't add a reference from the site to the module: the site loads it from its folder.

### The module class

The module class is the central class of the module. It derives from `Cuyahoga.Core.Domain.ModuleBase` and contains
(or delegates) the functionality that doesn't belong in the views or the admin pages: data access, reading the
section settings, parsing the path info. Name it `{Name}Module`.

```csharp
using Cuyahoga.Core.Domain;

namespace Cuyahoga.Modules.Sample
{
	public class SampleModule : ModuleBase
	{
	}
}
```

The module is created by the Windsor container, so its constructor can ask for Cuyahoga services (see
[Data access in the module class](#data-access-in-the-module-class)). `ModuleBase` is `[Transient]`, so every
section on a page gets its own instance; the site sets `Section`, `SectionUrl` and the path info before the module is
used.

### The view

The view of a module on the public pages is a view component that derives from
`Cuyahoga.Web.Mvc.ModuleViewComponent<TModule>`. It implements `RenderAsync()` and has access to the module
(`Module`) and the page (`PublicPage`: the node, the active section, the user):

```csharp
using Cuyahoga.Web.Mvc;
using Microsoft.AspNetCore.Mvc;

namespace Cuyahoga.Modules.Sample
{
	public class SampleViewComponent : ModuleViewComponent<SampleModule>
	{
		protected override Task<IViewComponentResult> RenderAsync()
		{
			return Task.FromResult<IViewComponentResult>(View("~/Modules/Sample/Sample.cshtml"));
		}
	}
}
```

Return views by their full path. One page renders the views of several modules, so a view can't be found by the
controller or area of the request. Put the views in `Modules/{Name}/` in the project:

```html
<!-- Modules/Sample/Sample.cshtml -->
<p>Hello world</p>
```

Add a `_ViewImports.cshtml` in the root of the project for the namespaces and the tag helpers that the views use:

```cshtml
@using Cuyahoga.Core.Domain
@using Cuyahoga.Web.Mvc
@using Cuyahoga.Modules.Sample
@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers
```

The site wraps the output of the view in the section block (the title of the section and the edit links), so the
view only renders the content.

### The install script

All installed modules are registered in the `cuyahoga_moduletype` table. The module installer (Admin > Modules) does
this with the `install.sql` script of the module, one per database type, in
`Install/Database/{mssql2000|mysql|postgresql}/install.sql`. The SQL Server version for the sample:

```sql
SET DATEFORMAT ymd

INSERT INTO cuyahoga_moduletype (name, assemblyname, classname, path, editpath, inserttimestamp, updatetimestamp)
VALUES ('Sample', 'Cuyahoga.Modules.Sample', 'Cuyahoga.Modules.Sample.SampleModule', 'Modules/Sample/Sample.ascx',
	NULL, '2026-01-01 00:00:00', '2026-01-01 00:00:00')
go

INSERT INTO cuyahoga_version (assembly, major, minor, patch) VALUES ('Cuyahoga.Modules.Sample', 1, 0, 0)
go
```

| Column | Value |
|---|---|
| `name` | The name of the module type. Also the folder of the module files in the site (`Web.Core/Modules/Sample`). |
| `assemblyname` | The assembly of the module class. |
| `classname` | The full name of the module class. |
| `path` | Required, but not used by the ASP.NET Core site (it was the user control of the WebForms site). The built-in modules keep their old `.ascx` path; give it any value. |
| `editpath` | The url of the entry admin page of the module, relative to the site root, or `NULL` when the module has no admin pages (see [Module administration](#module-administration)). |
| `autoactivate` | Optional, default 1: activate the module type when the site starts. An administrator can switch this in Admin > Modules. |

The version record and the assembly version (`<Version>` in the project file) are used for upgrades, see
[Upgrade scripts and versions](#upgrade-scripts-and-versions): give them the same version.

See [The database scripts](#the-database-scripts) for the MySQL and PostgreSQL scripts.

### Running the first module

Build the solution and start `Web.Core`. The build of the module project deploys the module into
`Web.Core/Modules/Sample`: the assembly in `bin`, the install scripts in `Install/Database`. The site loads it at
startup; the log says "Modules: loaded ..., Cuyahoga.Modules.Sample". Then:

1. Go to Admin > Modules. The `Sample` folder shows up as a module that isn't installed. Click Install.
2. Create a section with the Sample module type (Admin > Sections, or on a page in Admin > Site) and put it in a
   placeholder of a page.
3. View the page: the section shows 'Hello world'.

A module type that is installed or switched on is activated at the start of the next request.

## Display dynamic content

You can use any data access strategy in a module, but Cuyahoga uses NHibernate for persistence, and it is convenient
to use it for the modules too: it takes away the boring work and makes the module database independent.

The examples in this chapter are from the Downloads module (`Cuyahoga.Modules.Downloads`). Users can download files, and the download of a file can be restricted to one or
more roles.

### The domain

The Downloads module has one domain class, `File` (`Domain/File.cs`): the metadata of a physical file and the
methods for the authorization check (`IsDownloadAllowed`). Domain classes of a module can reference the core
classes: `File` has a `Section`, a `Publisher` (`User`) and `AllowedRoles` (`IList<Role>`).

NHibernate 5 only supports generic collections: use `IList<T>`, `ISet<T>` and `IDictionary<TKey, TValue>`. Make the
public members `virtual` so NHibernate can create lazy-loading proxies.

With implicit usings, a domain class named `File` clashes with `System.IO.File`; the Downloads module uses an alias
(`using File = Cuyahoga.Modules.Downloads.Domain.File;`).

### Mapping the class to the database

NHibernate needs to know how classes map to tables. Every class has a mapping file next to it, `File.hbm.xml`:

```xml
<?xml version="1.0" encoding="utf-8" ?>
<hibernate-mapping xmlns="urn:nhibernate-mapping-2.2">
	<class name="Cuyahoga.Modules.Downloads.Domain.File, Cuyahoga.Modules.Downloads" table="cm_file">

		<id name="Id" column="fileid" type="Int32" unsaved-value="-1">
			<generator class="native">
				<param name="sequence">cm_file_fileid_seq</param>
			</generator>
		</id>

		<timestamp name="UpdateTimestamp" column="updatetimestamp" />

		<property name="FilePath" column="filepath" type="String" length="255" />
		<property name="Title" column="title" type="String" length="100" not-null="false" />
		<property name="Size" column="filesize" type="Int32" />
		<property name="NrOfDownloads" column="nrofdownloads" type="Int32" />
		<property name="ContentType" column="contenttype" type="String" length="50" />
		<property name="DatePublished" column="datepublished" type="DateTime" />

		<many-to-one name="Section" class="Cuyahoga.Core.Domain.Section, Cuyahoga.Core" column="sectionid" cascade="none" />
		<many-to-one name="Publisher" class="Cuyahoga.Core.Domain.User, Cuyahoga.Core" column="publisherid" cascade="none" />

		<bag name="AllowedRoles" cascade="none" lazy="true" table="cm_filerole">
			<key column="fileid" />
			<many-to-many class="Cuyahoga.Core.Domain.Role, Cuyahoga.Core" column="roleid" />
		</bag>

	</class>
</hibernate-mapping>
```

The `native` generator with a `sequence` parameter works on all three databases: an identity column on SQL Server and
MySQL, the sequence on PostgreSQL. Prefix the tables of a module with `cm_`.

The mapping files have to be embedded resources:

```xml
<ItemGroup>
  <EmbeddedResource Include="**\*.hbm.xml" />
</ItemGroup>
```

Then mark the module class with `Cuyahoga.Core.INHibernateModule`. When the module type is activated, `ModuleLoader`
adds all mappings of the module assembly to the NHibernate configuration (once per assembly):

```csharp
public class DownloadsModule : ModuleBase, INHibernateModule
```

### Data access in the module class

The module class gets the NHibernate session from the `ISessionManager` (`Cuyahoga.Core.Persistence`). Ask for it in
the constructor; Windsor injects it, together with any other core service (`IFileService`, `IUserService`,
`ISectionService`, ...):

```csharp
[Transactional]
public class DownloadsModule : ModuleBase, INHibernateModule
{
	private readonly ISessionManager _sessionManager;
	private readonly IFileService _fileService;

	public DownloadsModule(IFileService fileService, ISessionManager sessionManager)
	{
		this._sessionManager = sessionManager;
		this._fileService = fileService;
	}

	public IList GetAllFiles()
	{
		ISession session = this._sessionManager.OpenSession();
		IQuery q = session.CreateQuery("from File f where f.Section.Id = :sectionId order by f.DatePublished desc");
		q.SetInt32("sectionId", base.Section.Id);
		return q.List();
	}

	[Transaction(TransactionMode.Requires)]
	public virtual void SaveFileInfo(File file)
	{
		ISession session = this._sessionManager.OpenSession();
		session.SaveOrUpdate(file);
	}
}
```

There is one NHibernate session per request; `OpenSession()` returns it. Reads don't need a transaction. Methods that
write get `[Transaction]` (`TransactionMode.Requires` joins a running transaction, `RequiresNew` starts a new one), on
a class with `[Transactional]`. The transaction interceptor only works on `virtual` methods: it commits when the method
returns and rolls back on an exception. Both attributes are in `Cuyahoga.Core.Persistence`.

See the NHibernate documentation for the query language (HQL) and the other query APIs.

### Displaying objects

The view component of the Downloads module (`DownloadsViewComponent`) gets the files from the module, keeps the ones
the user may download and passes a view model to its view:

```csharp
public class DownloadsViewComponent : ModuleViewComponent<DownloadsModule>
{
	protected override Task<IViewComponentResult> RenderAsync()
	{
		string sectionUrl = PublicUrls.GetUrlFromSection(Request, Module.Section);
		var model = new DownloadsModel
		{
			ShowPublisher = Module.ShowPublisher,
			PublishedByText = GetText("PUBLISHEDBY"),
			Files = Module.GetAllFiles().Cast<File>()
				.Where(file => file.IsDownloadAllowed(PublicPage.User))
				.Select(file => new DownloadsModel.FileItem
				{
					Url = sectionUrl + "/download/" + file.Id.ToString(CultureInfo.InvariantCulture),
					Title = file.DisplayTitle,
					// ...
				})
				.ToList()
		};
		return Task.FromResult<IViewComponentResult>(View("~/Modules/Downloads/Downloads.cshtml", model));
	}
}
```

Build view models in the view component rather than passing domain objects to the view: lazy-loaded properties are
then read while the session is certainly open, and the view stays simple.

`PublicUrls` (`Cuyahoga.Web.Mvc`) builds the urls of the public pages: `GetUrlFromSection`, `GetUrlFromNode`,
`GetApplicationPath` (the site root, for links to images: `GetApplicationPath(Request) + "Modules/Downloads/Images/"`).

The view component can also change what the section block shows: `Module.DisplayTitle` sets the title above the
section (the Articles module shows the category there).

## Path info: passing parameters in the url

Query strings still work, but most modules pass their parameters as path info after the section url. For the url
`/23/section.aspx/download/45`, the site loads the page of section 23 and gives the module of section 23 the path info
`/download/45`.

`ModuleBase.ParsePathInfo()` splits the path info into `ModuleParams` (`["download", "45"]`). Override it to put the
module in a specific state, so the rest of the module knows what to do:

```csharp
protected override void ParsePathInfo()
{
	base.ParsePathInfo();
	if (base.ModuleParams != null && base.ModuleParams.Length == 2)
	{
		this._currentAction = (DownloadsModuleActions)Enum.Parse(typeof(DownloadsModuleActions), base.ModuleParams[0], true);
		this._currentFileId = Int32.Parse(base.ModuleParams[1]);
	}
}
```

Only the active section of a page (the one in the url) gets the path info; the other sections of the page get none.

## The module controller: downloads and forms

By default a request for a section url renders the page. When a module has to decide what the response is, for
example to send a file or to handle a form post, it gets a controller that derives from
`Cuyahoga.Web.Mvc.ModuleController<TModule>`. The site calls its `Index` action for every request to the section url
(`{id}/section.aspx/...`), with the module of the active section (and its path info) in `Module`:

```csharp
public class DownloadsController : ModuleController<DownloadsModule>
{
	[HttpGet]
	[HttpHead]
	public IActionResult Index()
	{
		if (Module.CurrentAction != DownloadsModuleActions.Download)
		{
			return PublicPageView();     // the page with all its sections, as usual
		}
		File file = Module.GetFileById(Module.CurrentFileId);
		if (!file.IsDownloadAllowed(PublicPage.User))
		{
			return StatusCode(StatusCodes.Status403Forbidden);
		}
		return File(Module.GetFileAsStream(file, PublicPage.User), file.ContentType, file.FilePath);
	}
}
```

- Name the controller after the module (`{Name}Controller`): controller names must be unique in the site.
- The site only sends a request to the controller when it has an `Index` action for the http method. A form of the
  module posts to the section url and is handled by an `[HttpPost]` action with `[ActionName("Index")]`; see
  `ArticlesController.SaveComment` (it also validates the antiforgery token).
- `PublicPageView()` renders the page; the view component gets the same module instance, so the controller can put
  state in it for the view (for example the validation errors of a form).
- `InvalidateCache()` removes the cached output of the section after a change (see [Output caching](#output-caching)).

A module without a controller always gets the page.

## Module settings

When a module has to be configurable per section, define its settings in the `cuyahoga_modulesetting` table (in the
install script). They show up when an administrator edits a section, and the values are stored in the `Settings` of
the section (`cuyahoga_sectionsetting`).

```sql
INSERT INTO cuyahoga_modulesetting (moduletypeid, name, friendlyname, settingdatatype, iscustomtype, isrequired)
VALUES (@moduletypeid, 'SHOW_PUBLISHER', 'Show publisher', 'System.Boolean', 0, 1)
```

| Column | Value |
|---|---|
| `name` | The key in `Section.Settings`. |
| `friendlyname` | The label in the section editor. |
| `settingdatatype` | A .NET type: `System.Boolean` (a checkbox), `System.String`, `System.Int16`, `System.Int32`, ... or an enum of the module assembly (a dropdown). |
| `iscustomtype` | 1 when `settingdatatype` is a type of the module assembly (an enum). |
| `isrequired` | 1 when the value is required. |

Read the settings in `ReadSectionSettings()`, which the site calls after it sets the section, and expose them as typed
properties. `Section.Settings` is an `IDictionary<string, string>`, whose indexer throws for a missing key: use
`GetValueOrDefault` (`Cuyahoga.Core.Util`):

```csharp
public override void ReadSectionSettings()
{
	base.ReadSectionSettings();
	this._showPublisher = Convert.ToBoolean(base.Section.Settings.GetValueOrDefault("SHOW_PUBLISHER"));
}
```

Override `ValidateSectionSettings()` to check the values when a section is saved; throw an exception with a message
for the administrator when a value is invalid.

## Module administration

A module manages its content with admin pages: Razor Pages in the module project under `Pages/Modules/{Name}/`, with
a model that derives from `Cuyahoga.Web.Mvc.ModuleAdminPageModel<TModule>`.

```cshtml
@* Pages/Modules/Downloads/EditDownloads.cshtml *@
@page "/Modules/Downloads/EditDownloads.aspx"
@model Cuyahoga.Modules.Downloads.Pages.Modules.Downloads.EditDownloadsModel
<div id="moduleadminpane">
	<h1>Downloads management</h1>
	<table class="tbl">
		@foreach (var file in Model.Files)
		{
			<tr>
				<td>@file.Title</td>
				<td><a href="EditFile.aspx@(Model.BaseQueryString)&FileId=@file.Id">Edit</a></td>
			</tr>
		}
	</table>
</div>
```

```csharp
public class EditDownloadsModel : ModuleAdminPageModel<DownloadsModule>
{
	public IReadOnlyList<File> Files { get; private set; }

	public void OnGet()
	{
		Files = Module.GetAllFiles().Cast<File>().ToList();
	}
}
```

- The url of the entry admin page goes in the `editpath` column of `cuyahoga_moduletype`
  (`Modules/Downloads/EditDownloads.aspx`). When a user may edit a section, the page shows an Edit link to it, with
  `?NodeId=..&SectionId=..`. The built-in modules keep the `.aspx` urls of their former WebForms pages; a new module
  can use any url under `/Modules/{Name}/`.
- Everything under `/Modules` is only for users who may edit the section of the url.
- `ModuleAdminPageModel` loads the `Node` and the `Section` from the query string (404 when they don't exist) and the
  module of the section (`Module`). `BaseQueryString` (`?NodeId=1&SectionId=2`) is for links to the other admin pages
  of the module. `CurrentUser` is the logged-in user.
- `ShowMessage`, `ShowError` and `ShowException` fill the message box of the layout.
- After a POST the cached output of the section is removed, so the public page shows the change right away.
- Add `Pages/Modules/_ViewStart.cshtml` to get the module admin layout of the site:

  ```cshtml
  @{
  	Layout = "_ModuleAdminLayout";
  }
  ```

## Output caching

An administrator can give a section a cache duration. The site then caches the output of its view per
`ModuleBase.CacheKey` (the section and the path info) for anonymous users. Override `CacheKey` when the output depends
on more than that.

Put `[NoSectionCache]` (`Cuyahoga.Web.Mvc`) on the view component when its output must never be cached, for example
when it depends on the user or sets cookies.

## Make the module searchable

When the content of a module has to be in the full text search, the module class implements
`Cuyahoga.Core.Search.ISearchable`. The Articles module (`ArticleModule`) is an example.

```csharp
public interface ISearchable
{
	event IndexEventHandler ContentCreated;
	event IndexEventHandler ContentUpdated;
	event IndexEventHandler ContentDeleted;

	SearchContent[] GetAllSearchableContent();
}
```

- `GetAllSearchableContent()` returns all content of the module instance (its section). It is called when the index
  is rebuilt (Admin > Rebuild index). Every module has its own content structure, so the content is passed to the
  indexer as `SearchContent` objects (title, summary, contents, path, author, category, date, ...).
- The events keep the index up to date while content is edited. When the setting `InstantIndexing` is on (default),
  `ModuleAdminPageModel` handles the events of the module: when the module saves an article, it creates a
  `SearchContent` for it and raises `ContentCreated` with an `IndexEventArgs`, and the admin page updates the index.

## Create an RSS feed for the module

To offer an RSS feed, the module class implements `Cuyahoga.Core.ISyndicatable`. It has one method, `GetRssFeed()`,
that returns a `Cuyahoga.Core.Util.RssChannel` with everything for the feed; the module builds it. The Articles module
is the example.

The feed of a section is at `{id}/feed.aspx`, with the path info of the module after it (`{id}/feed.aspx/category/2`),
so `ParsePathInfo` sets the module in the right state for the feed too. The feed is RSS 2.0 and is cached with the cache
duration of the section.

Set `DisplaySyndicationIcon = true` in the view component to show the RSS icon above the section.

## Language resources

The texts of a module in different languages are in resx files in the `Resources` folder of the module project:
`Resources/Strings.resx` (the default) and `Resources/Strings.{culture}.resx` (`Strings.nl.resx`, `Strings.de.resx`,
...). The build embeds the default texts in the module assembly and puts the translations in satellite assemblies
(`{culture}/Cuyahoga.Modules.{Name}.resources.dll`), which are deployed with the module.

`GetText("KEY")` in the view component returns the text in the language of the page (the culture of the node). It
reads the resources `{namespace of the view component}.Resources.Strings`, so the view component has to be in the root
namespace of the project. See the Downloads module. (The built-in modules have a folder per module:
`Search/Resources` with the view component in `Cuyahoga.Modules.Search`.)

## Stylesheets and scripts

A view component can add a stylesheet or a script to the head of the page:

```csharp
RegisterStylesheet("sample", PublicUrls.GetApplicationPath(Request) + "Support/Sample/sample.css");
RegisterJavaScript("sample", PublicUrls.GetApplicationPath(Request) + "Support/Sample/sample.js");
```

The key makes sure a file is added once, also when there are several sections of the module on the page. A cached
section registers the same files.

Of the `Modules` folder, the site only serves `Modules/{Name}/Images` (see [Deployment](#deployment)). Stylesheets,
scripts and other public files go in `Web.Core/wwwroot` (the example above: `wwwroot/Support/Sample/`).

## Module services

A module can bring its own services, registered in the Windsor container when the module type is activated. Define
them in the install script, in `cuyahoga_moduleservice`:

| Column | Value |
|---|---|
| `servicekey` | The unique key of the service in the container. |
| `servicetype` | The assembly-qualified name of the service interface. |
| `classtype` | The assembly-qualified name of the implementation. |
| `lifestyle` | A Castle `LifestyleType` (`Singleton`, `Transient`, ...), `NULL` for singleton. |

The module class gets them through its constructor, like the core services.

Use the Windsor 6 API when you work with the container yourself: `Register(Component.For<X>()...)` and `Resolve`.

## The database scripts

The module installer (Admin > Modules) lists the module folders of the site (`Web.Core/Modules/{Name}`) and runs the
scripts in `Modules/{Name}/Install/Database/{database type}/`. The database type folders are `mssql2000` (SQL Server),
`mysql` and `postgresql`; check the spelling, the installer looks for these exact names. Every database type needs its
own scripts.

The Downloads module has:

```
Install/Database/mssql2000/install.sql
Install/Database/mssql2000/uninstall.sql
Install/Database/mssql2000/0.8.2.sql ... 1.5.2.sql
Install/Database/mysql/...
Install/Database/postgresql/...
```

The installer runs a script in one transaction and splits it into statements: on `go` at the start of a line for SQL
Server, and on `;` at the end of a line for MySQL and PostgreSQL.

### install.sql

Required. It creates the tables of the module, registers the module type (with its settings and services) and adds
the version record. The SQL Server version of the Downloads module (shortened):

```sql
CREATE TABLE cm_file(
fileid int identity(1,1) NOT NULL CONSTRAINT PK_file PRIMARY KEY,
sectionid int NOT NULL,
publisherid int NOT NULL,
filepath nvarchar(255) NOT NULL,
title nvarchar(100) NULL,
filesize int NOT NULL,
nrofdownloads int NOT NULL,
contenttype nvarchar(50) NOT NULL,
datepublished datetime NOT NULL,
inserttimestamp datetime DEFAULT current_timestamp NOT NULL,
updatetimestamp datetime NOT NULL)
go

ALTER TABLE cm_file
ADD CONSTRAINT FK_file_section_sectionid
FOREIGN KEY (sectionid) REFERENCES cuyahoga_section (sectionid)
go

SET DATEFORMAT ymd

DECLARE @moduletypeid int

INSERT INTO cuyahoga_moduletype (name, assemblyname, classname, path, editpath, inserttimestamp, updatetimestamp)
VALUES ('Downloads', 'Cuyahoga.Modules.Downloads', 'Cuyahoga.Modules.Downloads.DownloadsModule',
	'Modules/Downloads/Downloads.ascx', 'Modules/Downloads/EditDownloads.aspx', '2005-05-15 14:36:28.324', '2004-05-15 14:36:28.324')

SELECT @moduletypeid = Scope_Identity()

INSERT INTO cuyahoga_modulesetting (moduletypeid, name, friendlyname, settingdatatype, iscustomtype, isrequired)
VALUES (@moduletypeid, 'SHOW_PUBLISHER', 'Show publisher', 'System.Boolean', 0, 1)
go

INSERT INTO cuyahoga_version (assembly, major, minor, patch) VALUES ('Cuyahoga.Modules.Downloads', 1, 5, 2)
go
```

Look at the MySQL and PostgreSQL scripts of the Downloads module for the differences:

- MySQL: the id of the new module type goes in a user variable (`SELECT @moduletypeid := last_insert_id();`), which
  needs `Allow User Variables=true` in the connection string. Give `TIMESTAMP` columns an explicit default
  (`DEFAULT CURRENT_TIMESTAMP`).
- PostgreSQL: the settings use `currval('cuyahoga_moduletype_moduletypeid_seq')`, the tables of the module get the
  sequences of the `native` generator (`cm_file_fileid_seq`), and booleans are `true`/`false`.

### uninstall.sql

Optional. It removes the version record, the module type with its settings (and services), and the tables of the
module. The installer only offers Uninstall when the script exists.

```sql
DELETE FROM cuyahoga_version WHERE assembly = 'Cuyahoga.Modules.Downloads'
go

DELETE cuyahoga_modulesetting
FROM cuyahoga_modulesetting ms
	INNER JOIN cuyahoga_moduletype mt ON mt.moduletypeid = ms.moduletypeid AND mt.assemblyname = 'Cuyahoga.Modules.Downloads'
go

DELETE FROM cuyahoga_moduletype WHERE assemblyname = 'Cuyahoga.Modules.Downloads'
go

DROP TABLE cm_filerole
go

DROP TABLE cm_file
go
```

### Upgrade scripts and versions

Optional. An upgrade script is named after the version it upgrades to, `{major}.{minor}.{patch}.sql`, and ends with
updating the version record:

```sql
-- 1.5.2.sql
UPDATE cuyahoga_version SET major = 1, minor = 5, patch = 2 WHERE assembly = 'Cuyahoga.Modules.Downloads'
go
```

The installer compares three versions: the version of the module in the database (`cuyahoga_version`), the versions of
the upgrade scripts and the version of the module assembly. It offers Upgrade when there is a script with a higher
version than the database, and the assembly version is at least the version of the highest script. Upgrade runs all
scripts above the database version, in order.

So with every release that changes the database:

1. Raise the version of the module assembly (`<Version>` in the project file).
2. Add an upgrade script with that version, for every database type, that updates the version record.
3. Update `install.sql` so a new installation gets the same result, with the new version in its version record.

## Deployment

A module is a folder in the `Modules` folder of the site, named after the module type:

```
Modules/Downloads/
  bin/Cuyahoga.Modules.Downloads.dll        the module assembly (and .pdb)
  bin/nl/Cuyahoga.Modules.Downloads.resources.dll   the translations, one folder per culture
  Install/Database/{database type}/*.sql    the install scripts
  Images/*.gif                              served at /Modules/Downloads/Images/...
```

Only `Modules/{Name}/Images` is served; the site reads the rest.

**Adding a module to a site**: copy the folder into `Modules` and restart the site (in IIS: recycle the application
pool). The site loads the module assemblies at startup only. Then install the module in Admin > Modules and add
sections with it.

The site loads every assembly in `Modules/*/bin` by name when something asks for it, and the assemblies that reference
`Cuyahoga.Web.Core` as modules at startup. So a module can bring assemblies that it needs and the site doesn't have:
put them in its `bin` folder as well. Assemblies that the site has (Cuyahoga.Core, NHibernate, Castle, ASP.NET Core)
always come from the site; reference the same versions. A module assembly name has to be unique in the site. Problems
with loading a module are in the log at startup ("Modules: ..."); the site starts without that module.

**During development** the build takes care of this. A project with `<CuyahogaModule>true</CuyahogaModule>`
deploys itself into the site after each build (`Directory.Build.targets`):

- the assembly, its symbols and its satellite assemblies go to `Web.Core/Modules/$(CuyahogaModuleName)/bin`;
- the `CuyahogaModuleFile` items are copied to `Web.Core/%(DeployTo)`, keeping the folder structure.

The Downloads module:

```xml
<PropertyGroup>
  <CuyahogaModule>true</CuyahogaModule>
  <CuyahogaModuleName>Downloads</CuyahogaModuleName>
</PropertyGroup>
<ItemGroup>
  <EmbeddedResource Include="**\*.hbm.xml" />
  <CuyahogaModuleFile Include="Install\Database\**\*.sql" DeployTo="Modules\Downloads\Install\Database\" />
  <CuyahogaModuleFile Include="Images\*.gif" DeployTo="Modules\Downloads\Images\" />
</ItemGroup>
```

Build the solution (or the module project) before starting the site: building only `Web.Core` doesn't build the
modules. A module outside the Cuyahoga solution can do the same by importing these targets, or by copying its output
to the module folder of a site.

`dotnet publish Web.Core -c Release` includes everything in `Web.Core/Modules` (and the built-in modules in
`Web.Core/Install/Modules/bin`), so a published site has the modules of the last build: build the solution with the
same configuration first.
