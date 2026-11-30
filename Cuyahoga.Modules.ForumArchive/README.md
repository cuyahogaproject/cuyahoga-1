# ForumArchive module

A read-only archive of a YetAnotherForum board. It replaces the YetAnotherForum module of Cuyahoga 1.x (YAF.NET
1.9), which doesn't run on the ASP.NET Core site: the forums, topics and posts are imported once into the tables of
this module and stay readable, searchable and linkable.

- The forums per category, the topics of a forum (sticky topics first, then the last active ones, 15 per page) and the
  posts of a topic (20 per page), like the old forum.
- The BBCode of the posts is shown as HTML (quotes, code, links, images, lists, colors, sizes, links to topics). The
  text is HTML-encoded first and only http(s), ftp and mailto links are allowed, so posts can't add their own markup.
- The archive keeps the ids of YetAnotherForum, so the old forum urls still work (see [Urls](#urls)).
- The topics are in the search of the site (Admin > Rebuild index after an import).
- Works on SQL Server, MySQL and PostgreSQL. The import reads YetAnotherForum tables in the database of the site, which
  is where the YetAnotherForum module put them (SQL Server).

Not archived: attachments, polls, avatars, signatures and user profiles. Of the users only the names are kept, no
e-mail addresses or IP addresses. Deleted and unapproved posts, deleted topics and the links of moved topics are left
out. Subforums become forums of the category of their parent.

## Urls

| Url | Shows |
|---|---|
| the section (or page) url | the forums |
| `{section url}/forum/{id}`, `.../forum/{id}/page/{n}` | the topics of a forum |
| `{section url}/topic/{id}`, `.../topic/{id}/page/{n}` | the posts of a topic |
| `{section url}/post/{id}` | the page of the topic with the post |
| `forum.aspx?g=topics&f={id}&p={n}` | the old url of a forum |
| `forum.aspx?g=posts&t={id}&p={n}` | the old url of a topic |
| `forum.aspx?g=posts&m={id}` | the old url of a post |

The old urls are urls of the page of the forum (`/home/forum.aspx?g=...`, `/13/view.aspx?g=...`), so put the archive
section on the page where the forum was. Other old forum pages (profiles, search, ...) show the forums. A forum, topic
or post that isn't in the archive gets a 404.

The output of the section isn't cached (the old urls are query strings, which the section cache doesn't know).

## Section settings

| Setting | |
|---|---|
| Notice above the archive | Optional text below the read-only notice, for example where the discussions are now. |

## Moving a YetAnotherForum forum to the archive

On a copy of the database first. The import runs in one transaction and can be repeated: it replaces the content of
the archive.

1. Install the module: Admin > Modules > ForumArchive > Install.
2. Delete the YetAnotherForum section from the page of the forum (Admin > Site > the page > Delete). The page can't be
   shown as long as it has a section of a module that isn't in the site. The forum data stays in the yaf_ tables.
3. Add a section with the ForumArchive module to that page, in the placeholder where the forum was.
4. Edit the section (the Edit link on the page, or Modules/ForumArchive/EditForumArchive.aspx): choose the board, check
   the forums to archive and click Import. Forums that guests couldn't read, hidden forums and test forums aren't
   selected by default.
5. Admin > Rebuild index.

The cuyahoga-project.org forum (board 'Cuyahoga Forum', 7 forums) imports in about a second: 1,511 topics and 6,595
posts. The 'Nederlands forum' board is empty; delete its section (nl/forum) as well.

### Cleaning up afterwards

When the archive is fine, the YetAnotherForum module type and tables can go. The site has no uninstall for a module that
isn't there anymore, so on SQL Server:

```sql
DELETE FROM cuyahoga_modulesetting WHERE moduletypeid IN
	(SELECT moduletypeid FROM cuyahoga_moduletype WHERE assemblyname = 'Cuyahoga.Modules.YetAnotherForum')
DELETE FROM cuyahoga_moduletype WHERE assemblyname = 'Cuyahoga.Modules.YetAnotherForum'
```

The yaf_ tables, views, procedures and functions (about 190 objects) can be dropped with the uninstall script of
YetAnotherForum 1.9, or kept: the site doesn't use them after the import.
