# The Cuyahoga site (Web.Core) with its modules, for hosting in a container (Coolify).
#
# Configuration comes from environment variables, at least:
#   CUYAHOGA_CONNECTIONSTRING   Host=...;Port=5432;Database=...;Username=...;Password=...
#   CUYAHOGA_NHIBERNATEDRIVER   NHibernate.Driver.NpgsqlDriver
#   CUYAHOGA_NHIBERNATEDIALECT  NHibernate.Dialect.PostgreSQL83Dialect
#   CUYAHOGA_SMTPHOST           the mail server (the default, localhost, doesn't exist in the container)
# The data of the site (UserFiles, files, index) is in /data: mount a volume there.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, in its own layer, so it is only redone when a project file changes. Add new projects here.
COPY Cuyahoga.sln global.json Directory.Build.props Directory.Build.targets ./
COPY Core/Cuyahoga.Core.csproj Core/
COPY Modules/Cuyahoga.Modules.csproj Modules/
COPY Web.Core/Cuyahoga.Web.Core.csproj Web.Core/
COPY Cuyahoga.Modules.Articles/Cuyahoga.Modules.Articles.csproj Cuyahoga.Modules.Articles/
COPY Cuyahoga.Modules.Downloads/Cuyahoga.Modules.Downloads.csproj Cuyahoga.Modules.Downloads/
COPY Cuyahoga.Modules.DropDownMenu/Cuyahoga.Modules.DropDownMenu.csproj Cuyahoga.Modules.DropDownMenu/
COPY Cuyahoga.Modules.ForumArchive/Cuyahoga.Modules.ForumArchive.csproj Cuyahoga.Modules.ForumArchive/
COPY Cuyahoga.Modules.RemoteContent/Cuyahoga.Modules.RemoteContent.csproj Cuyahoga.Modules.RemoteContent/
COPY Tests/Cuyahoga.Core.Tests/Cuyahoga.Core.Tests.csproj Tests/Cuyahoga.Core.Tests/
COPY Tests/Cuyahoga.Web.Core.Tests/Cuyahoga.Web.Core.Tests.csproj Tests/Cuyahoga.Web.Core.Tests/
RUN dotnet restore Cuyahoga.sln

COPY . .
# Building the solution builds the modules, which deploy themselves into Web.Core/Modules and Web.Core/Install/Modules/bin
# (Directory.Build.targets). The publish of Web.Core then takes them along (IncludeCuyahogaModuleFiles).
RUN dotnet build Cuyahoga.sln -c Release --no-restore \
    && dotnet publish Web.Core/Cuyahoga.Web.Core.csproj -c Release --no-build -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# curl for the health check (Coolify runs its health checks with curl or wget inside the container). The data folder,
# owned by the (non-root) app user: a new named volume mounted here takes over this ownership.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /data && chown "$APP_UID" /data

ENV DataPath=/data \
    # Behind the reverse proxy of Coolify (Traefik), which terminates HTTPS: take the scheme and client address from the
    # X-Forwarded-* headers, so the site builds https:// urls (feeds, sitemap, redirects).
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true

COPY --from=build /app .

USER $APP_UID
EXPOSE 8080
VOLUME /data

HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
    CMD ["curl", "-fsS", "http://localhost:8080/health"]

ENTRYPOINT ["dotnet", "Cuyahoga.Web.Core.dll"]
