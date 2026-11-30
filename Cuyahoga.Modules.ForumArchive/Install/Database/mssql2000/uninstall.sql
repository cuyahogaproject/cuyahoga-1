/*
 *  Remove module definitions
 */

DELETE FROM cuyahoga_version WHERE assembly = 'Cuyahoga.Modules.ForumArchive'
go

DELETE cuyahoga_modulesetting
FROM cuyahoga_modulesetting ms
	INNER JOIN cuyahoga_moduletype mt ON mt.moduletypeid = ms.moduletypeid AND mt.assemblyname = 'Cuyahoga.Modules.ForumArchive'
go

DELETE FROM cuyahoga_moduletype
WHERE assemblyname = 'Cuyahoga.Modules.ForumArchive'
go

/*
 *  Remove module specific tables
 */

DROP TABLE cm_forumarchive_post
go

DROP TABLE cm_forumarchive_topic
go

DROP TABLE cm_forumarchive_forum
go
