# Deploying Cuyahoga with Coolify

The site runs as a Docker container (see `Dockerfile`) on a Coolify server, next to a PostgreSQL database that is a
Coolify resource on the same server. Coolify builds the image from the public GitHub repository (branch `prod`) on
every push; GitHub Actions is not involved.

## What the image expects

| Setting | Where | Value |
| --- | --- | --- |
| `CUYAHOGA_CONNECTIONSTRING` | Coolify env | `Host=<internal pg host>;Port=5432;Database=cuyahoga;Username=cuyahoga;Password=...` |
| `CUYAHOGA_NHIBERNATEDRIVER` | Coolify env | `NHibernate.Driver.NpgsqlDriver` |
| `CUYAHOGA_NHIBERNATEDIALECT` | Coolify env | `NHibernate.Dialect.PostgreSQL83Dialect` |
| `CUYAHOGA_SMTPHOST` (and `CUYAHOGA_SMTPPORT`, ...) | Coolify env | The mail server. The default, `localhost`, doesn't exist in the container. |
| `DataPath` | Dockerfile | `/data`: `UserFiles` (served at `/UserFiles`), `files` (Downloads module), `index` (search). |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | Dockerfile | `true`: Traefik terminates HTTPS, the site takes the scheme from `X-Forwarded-Proto`. |

Other things to know:

- **Port:** the site listens on port 8080 and runs as the non-root `app` user (UID 1654).
- **Health check:** `/health` responds as soon as the site runs. It doesn't need the database.
- **Templates:** they are part of the image (`wwwroot/Templates`, `Templates`). Change them in git, not in the admin
  of the live site: a redeploy replaces them.
- **Sign-ins:** the Data Protection keys are not persisted, so users are signed out after a redeploy.

## First deployment

> Restore the database **before** the site first starts. Against an empty database the site shows the installer to
> anyone who visits.

### 1. Database and role

In Coolify, open a terminal on the PostgreSQL resource and run `psql -U postgres`:

```sql
CREATE ROLE cuyahoga LOGIN PASSWORD '<strong password>';
CREATE DATABASE cuyahoga OWNER cuyahoga;
```

The internal host name of the database is the host in "Postgres URL (internal)" of the resource. The site reaches it
over the Docker network of Coolify. The database doesn't need a public port.

### 2. Restore the data

Dump the local database. Use a `pg_dump` with the same major version as the server, or a newer one:

```sh
docker run --rm -e PGPASSWORD=... -v "$PWD:/out" postgres:17-alpine \
  pg_dump -h host.docker.internal -U cuyahoga -d <local database> -Fc -f /out/cuyahoga.dump
scp cuyahoga.dump root@<server>:/tmp/
```

Restore it on the server:

```sh
docker cp /tmp/cuyahoga.dump <pg container>:/tmp/
docker exec -it <pg container> pg_restore -U postgres -d cuyahoga --no-owner --role=cuyahoga /tmp/cuyahoga.dump
```

### 3. The application in Coolify

- **Source:** Public Repository `https://github.com/cuyahogaproject/cuyahoga-1`, branch `prod`, build pack
  Dockerfile.
- **Ports Exposes:** `8080`.
- **Domains:** `https://www.cuyahoga-project.org,https://cuyahoga-project.org`.
- **Health check:** path `/health`, port `8080`.
- **Persistent Storage:** a volume with destination path `/data`.
- **Environment Variables:** the ones from the table above.
- **Auto-deploy:** add a webhook in GitHub (repository Settings > Webhooks, push events) with the URL and secret from
  the Webhooks tab of the application. The secret stays private, even in a public repository. Instead of the webhook,
  you can use the Coolify GitHub App as the source.

Deploy.

### 4. The data folder

Copy the data of the site into the volume. `docker volume ls` shows the name that Coolify gave it.

```sh
tar -C Web.Core/App_Data -czf appdata.tgz . && scp appdata.tgz root@<server>:/tmp/
```

```sh
docker run --rm -v <volume>:/data -v /tmp:/src alpine \
  sh -c 'tar -xzf /src/appdata.tgz -C /data && chown -R 1654:1654 /data'
```

Restart the application.

### 5. Check, then switch DNS

Test the site through the proxy of the server before DNS points to it. Either put the server in your hosts file, or
send the headers that Traefik would send:

```sh
curl -H "Host: www.cuyahoga-project.org" -H "X-Forwarded-Proto: https" http://<server ip>/
```

Check these:

- the public pages,
- logging in, and the admin,
- the Downloads module and the forum archive,
- the images in `/UserFiles`,
- `sitemap.xml`, whose links must be `https://`.

The site is found by its URL (the site URL and the site aliases in the admin). URLs with `:443` that the WebForms
site stored still match.

Then point DNS to the server. Coolify gets the Let's Encrypt certificates once the domains resolve.

## Later deployments

Push to `prod`, and Coolify builds and deploys. The new container takes over when `/health` responds.

## Backups

- **Database:** set up Scheduled Backups on the PostgreSQL resource in Coolify, to S3-compatible storage.
- **`/data` volume:** Coolify doesn't back it up. Use a cron job on the server, for example restic or rsync of
  `/var/lib/docker/volumes/<volume>/_data` to a Storage Box.

## Running the image locally

```sh
docker build -t cuyahoga:local .
docker run --rm -p 8088:8080 -v cuyahoga-data:/data \
  -e CUYAHOGA_CONNECTIONSTRING="Host=host.docker.internal;Port=5432;Database=...;Username=...;Password=..." \
  -e CUYAHOGA_NHIBERNATEDRIVER=NHibernate.Driver.NpgsqlDriver \
  -e CUYAHOGA_NHIBERNATEDIALECT=NHibernate.Dialect.PostgreSQL83Dialect \
  cuyahoga:local
```

The site only answers for its own URLs. Locally, that's an alias such as `http://localhost:5080`:

```sh
curl -H "Host: localhost:5080" http://localhost:8088/
```
