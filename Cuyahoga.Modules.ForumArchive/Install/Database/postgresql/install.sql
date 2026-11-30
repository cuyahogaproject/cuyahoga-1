/*
 *  Table definition
 */

CREATE TABLE cm_forumarchive_forum(
forumid int4 NOT NULL CONSTRAINT PK_forumarchive_forum PRIMARY KEY,
sectionid int4 NOT NULL,
categoryname varchar(100) NOT NULL,
categorysortorder int4 NOT NULL,
name varchar(100) NOT NULL,
description varchar(255),
sortorder int4 NOT NULL,
numtopics int4 NOT NULL,
numposts int4 NOT NULL,
lastposted timestamp,
CONSTRAINT FK_forumarchive_forum_section FOREIGN KEY (sectionid) REFERENCES cuyahoga_section (sectionid));

CREATE TABLE cm_forumarchive_topic(
topicid int4 NOT NULL CONSTRAINT PK_forumarchive_topic PRIMARY KEY,
forumid int4 NOT NULL,
title varchar(200) NOT NULL,
startedby varchar(100),
posted timestamp NOT NULL,
lastposted timestamp,
lastpostedby varchar(100),
numposts int4 NOT NULL,
views int4 NOT NULL,
issticky bool NOT NULL,
CONSTRAINT FK_forumarchive_topic_forum FOREIGN KEY (forumid) REFERENCES cm_forumarchive_forum (forumid));

CREATE INDEX IX_forumarchive_topic_forumid ON cm_forumarchive_topic (forumid, issticky, lastposted);

CREATE TABLE cm_forumarchive_post(
postid int4 NOT NULL CONSTRAINT PK_forumarchive_post PRIMARY KEY,
topicid int4 NOT NULL,
postedby varchar(100),
posted timestamp NOT NULL,
edited timestamp,
body text NOT NULL,
CONSTRAINT FK_forumarchive_post_topic FOREIGN KEY (topicid) REFERENCES cm_forumarchive_topic (topicid));

CREATE INDEX IX_forumarchive_post_topicid ON cm_forumarchive_post (topicid, posted);

/*
 *  Table data
 */

-- first set sequence values, otherwise the inserts will fail due to violation of the pk_constraint
SELECT setval('cuyahoga_moduletype_moduletypeid_seq', (SELECT max(moduletypeid) FROM cuyahoga_moduletype));
SELECT setval('cuyahoga_modulesetting_modulesettingid_seq', (SELECT max(modulesettingid) FROM cuyahoga_modulesetting));

INSERT INTO cuyahoga_moduletype (name, assemblyname, classname, path, editpath, inserttimestamp, updatetimestamp)
VALUES ('ForumArchive', 'Cuyahoga.Modules.ForumArchive', 'Cuyahoga.Modules.ForumArchive.ForumArchiveModule', 'Modules/ForumArchive/ForumArchive.ascx', 'Modules/ForumArchive/EditForumArchive.aspx', '2026-11-30 00:00:00', '2026-11-30 00:00:00');

INSERT INTO cuyahoga_modulesetting (moduletypeid, name, friendlyname, settingdatatype, iscustomtype, isrequired)
VALUES (currval('cuyahoga_moduletype_moduletypeid_seq'), 'NOTICE', 'Notice above the archive', 'System.String', false, false);

INSERT INTO cuyahoga_version (assembly, major, minor, patch) VALUES ('Cuyahoga.Modules.ForumArchive', 1, 0, 0);
