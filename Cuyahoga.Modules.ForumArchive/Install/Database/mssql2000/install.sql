/*
 *  Table definition
 */

CREATE TABLE cm_forumarchive_forum(
forumid int NOT NULL CONSTRAINT PK_forumarchive_forum PRIMARY KEY,
sectionid int NOT NULL,
categoryname nvarchar(100) NOT NULL,
categorysortorder int NOT NULL,
name nvarchar(100) NOT NULL,
description nvarchar(255) NULL,
sortorder int NOT NULL,
numtopics int NOT NULL,
numposts int NOT NULL,
lastposted datetime NULL,
CONSTRAINT FK_forumarchive_forum_section FOREIGN KEY (sectionid) REFERENCES cuyahoga_section (sectionid))
go

CREATE TABLE cm_forumarchive_topic(
topicid int NOT NULL CONSTRAINT PK_forumarchive_topic PRIMARY KEY,
forumid int NOT NULL,
title nvarchar(200) NOT NULL,
startedby nvarchar(100) NULL,
posted datetime NOT NULL,
lastposted datetime NULL,
lastpostedby nvarchar(100) NULL,
numposts int NOT NULL,
views int NOT NULL,
issticky bit NOT NULL,
CONSTRAINT FK_forumarchive_topic_forum FOREIGN KEY (forumid) REFERENCES cm_forumarchive_forum (forumid))
go

CREATE INDEX IX_forumarchive_topic_forumid ON cm_forumarchive_topic (forumid, issticky, lastposted)
go

CREATE TABLE cm_forumarchive_post(
postid int NOT NULL CONSTRAINT PK_forumarchive_post PRIMARY KEY,
topicid int NOT NULL,
postedby nvarchar(100) NULL,
posted datetime NOT NULL,
edited datetime NULL,
body nvarchar(max) NOT NULL,
CONSTRAINT FK_forumarchive_post_topic FOREIGN KEY (topicid) REFERENCES cm_forumarchive_topic (topicid))
go

CREATE INDEX IX_forumarchive_post_topicid ON cm_forumarchive_post (topicid, posted)
go

/*
 *  Table data
 */

SET DATEFORMAT ymd

DECLARE @moduletypeid int

INSERT INTO cuyahoga_moduletype (name, assemblyname, classname, path, editpath, inserttimestamp, updatetimestamp)
VALUES ('ForumArchive', 'Cuyahoga.Modules.ForumArchive', 'Cuyahoga.Modules.ForumArchive.ForumArchiveModule',
	'Modules/ForumArchive/ForumArchive.ascx', 'Modules/ForumArchive/EditForumArchive.aspx', '2026-11-30 00:00:00', '2026-11-30 00:00:00')

SELECT @moduletypeid = Scope_Identity()

INSERT INTO cuyahoga_modulesetting (moduletypeid, name, friendlyname, settingdatatype, iscustomtype, isrequired)
VALUES (@moduletypeid, 'NOTICE', 'Notice above the archive', 'System.String', 0, 0)
go

INSERT INTO cuyahoga_version (assembly, major, minor, patch) VALUES ('Cuyahoga.Modules.ForumArchive', 1, 0, 0)
go
