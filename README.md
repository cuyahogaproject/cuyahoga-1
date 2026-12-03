# Cuyahoga

Cuyahoga is an open source web site framework (CMS) for .NET. A site consists of pages (nodes) with sections, and each
section shows a module: articles, downloads, remote content (RSS), menus, search, user profiles and more. Modules are
separate assemblies that the site loads at startup, so new ones can be added without changing the site.

The site (`Web.Core`) is an ASP.NET Core application on .NET 10 with NHibernate for data access, and runs on
SQL Server, PostgreSQL or MySQL.

## Quick start with Docker

The quickest way to try Cuyahoga is Docker Compose, which builds the site from the `Dockerfile` and starts it with a
PostgreSQL database:

```sh
docker compose up -d --build
```

Browse to http://localhost:8080. On an empty database the site starts the installer (see [Installing](#installing)).

Settings for the compose file go in an `.env` file next to it: `POSTGRES_PASSWORD` (used only when the database
volume is created), `POSTGRES_DB`, `POSTGRES_USER`, `CUYAHOGA_PORT` (default 8080) and `CUYAHOGA_SMTPHOST`.
`docker compose down` stops the site; `docker compose down -v` also removes the database and the site data.

The image alone (`docker build -t cuyahoga .`) needs the database settings as environment variables (see
[Configuration](#configuration)) and keeps the site data in `/data`: mount a volume there. It listens on port 8080
and answers health checks at `/health`.

## Building and running from source

Requirements: the .NET 10 SDK and a database server (SQL Server, also Express or LocalDB, PostgreSQL or MySQL).

1. Create an empty database.
2. Put the database settings in `Web.Core/appsettings.local.json` (git-ignored), see [Configuration](#configuration).
3. Build the solution:

   ```sh
   dotnet build Cuyahoga.sln
   ```

   Build the solution, not only `Web.Core`: the site doesn't reference the modules. The module projects deploy
   themselves into `Web.Core/Modules` (and the built-in modules into `Web.Core/Install/Modules/bin`), and the site loads
   them from there.
4. Run the site (http://localhost:5080):

   ```sh
   dotnet run --project Web.Core
   ```

To host the site elsewhere (for example IIS with the ASP.NET Core Hosting Bundle, application pool with No Managed
Code), publish it after building the solution:

```sh
dotnet build Cuyahoga.sln -c Release
dotnet publish Web.Core/Cuyahoga.Web.Core.csproj -c Release --no-build -o publish
```

## Configuration

The settings are in the `Cuyahoga` section of `Web.Core/appsettings.json`. Put machine-specific values and passwords in
`appsettings.local.json` next to it, which overrides `appsettings.json`:

```json
{
  "Cuyahoga": {
    "ConnectionString": "Host=localhost;Database=cuyahoga;Username=cuyahoga;Password=***",
    "NHibernateDriver": "NHibernate.Driver.NpgsqlDriver",
    "NHibernateDialect": "NHibernate.Dialect.PostgreSQL83Dialect"
  }
}
```

Environment variables override both: the name of the setting in upper case with a `CUYAHOGA_` prefix, for example
`CUYAHOGA_CONNECTIONSTRING`, `CUYAHOGA_NHIBERNATEDRIVER`, `CUYAHOGA_NHIBERNATEDIALECT` and `CUYAHOGA_SMTPHOST`.

The driver and dialect for each database:

| Database | NHibernateDriver | NHibernateDialect |
|---|---|---|
| SQL Server (default) | `NHibernate.Driver.SqlClientDriver` | `NHibernate.Dialect.MsSql2005Dialect` |
| PostgreSQL | `NHibernate.Driver.NpgsqlDriver` | `NHibernate.Dialect.PostgreSQL83Dialect` |
| MySQL | `Cuyahoga.Core.Persistence.MySqlConnectorDriver, Cuyahoga.Core` | `NHibernate.Dialect.MySQL55Dialect` |

For MySQL, add `Allow User Variables=true` to the connection string.

The site data goes into the data folder (`DataPath`, default `App_Data`): the files of the Downloads module (`files`),
the search index (`index`) and the files uploaded with the editor (`UserFiles`). The site needs write access to the data
folder, and to `wwwroot/Templates` if you want to edit the template stylesheets in the site administration.

## Installing

On the first visit to a site with an empty database, Cuyahoga redirects to the installer (`/Install/Install.aspx`). It
creates the tables, asks for a password for the administrator (at least 5 characters), and then offers to install
more modules and a sample site. The account in the connection string needs permission to create tables.

After that, the site administration is at `/Admin/`. Without the sample site, first create a site there with the url
it really runs at, then add pages and sections.

When a new version of Cuyahoga has a newer database than the one the site uses, administrators are sent to the upgrade
page (`/Install/Upgrade.aspx`), and visitors see a message that the site is being upgraded. Module upgrades are in
Admin > Modules. Back up the database and the data folder before upgrading.

## Tests

- Unit tests (xUnit v3) are in `Tests/Cuyahoga.Core.Tests` and `Tests/Cuyahoga.Web.Core.Tests`:

  ```sh
  dotnet test --project Tests/Cuyahoga.Core.Tests/Cuyahoga.Core.Tests.csproj
  dotnet test --project Tests/Cuyahoga.Web.Core.Tests/Cuyahoga.Web.Core.Tests.csproj
  ```

- End-to-end tests (Playwright) are in `e2e`. Every run creates an empty database and data folder, starts the site on
  port 8081, installs Cuyahoga with the installer and the sample site, and runs the tests. Build the solution first,
  then from `e2e`:

  ```sh
  npm install
  npx playwright install chromium
  npm test               # SQL Server LocalDB (needs sqlcmd)
  npm run test:postgres  # or test:mysql, or test:all for all three
  npm run report         # report of the last run
  ```

  See `e2e/.env.example` for the database servers and other settings.

## Repository layout

| Path | What |
|---|---|
| `Core` | Cuyahoga.Core: domain, services, persistence (NHibernate) and search |
| `Web.Core` | the site: public pages (MVC), site administration and installer (Razor Pages), templates. See [Web.Core/README.md](Web.Core/README.md) |
| `Modules` | the built-in modules |
| `Cuyahoga.Modules.*` | the optional modules: Articles, Downloads, RemoteContent, DropDownMenu |
| `Tests` | unit tests |
| `e2e` | end-to-end tests |
| `doc` | the [module development guide](doc/Cuyahoga%20module%20development%20guide.md) |

## License

BSD license, see [License.txt](License.txt).
