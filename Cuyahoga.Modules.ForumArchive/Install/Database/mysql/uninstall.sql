/*
 *  Remove module definitions
 */

DELETE FROM cuyahoga_version WHERE assembly = 'Cuyahoga.Modules.ForumArchive';

DELETE FROM cuyahoga_modulesetting
WHERE moduletypeid IN
	(SELECT mt.moduletypeid FROM cuyahoga_moduletype mt WHERE mt.assemblyname = 'Cuyahoga.Modules.ForumArchive');

DELETE FROM cuyahoga_moduletype WHERE assemblyname = 'Cuyahoga.Modules.ForumArchive';

/*
 *  Remove module specific tables
 */

DROP TABLE cm_forumarchive_post;

DROP TABLE cm_forumarchive_topic;

DROP TABLE cm_forumarchive_forum;
