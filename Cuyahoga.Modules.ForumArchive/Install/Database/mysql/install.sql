/*
 *  Table definition
 */

CREATE TABLE cm_forumarchive_forum(
forumid INT NOT NULL,
sectionid INT NOT NULL,
categoryname VARCHAR(100) NOT NULL,
categorysortorder INT NOT NULL,
name VARCHAR(100) NOT NULL,
description VARCHAR(255),
sortorder INT NOT NULL,
numtopics INT NOT NULL,
numposts INT NOT NULL,
lastposted DATETIME,
FOREIGN KEY (sectionid) REFERENCES cuyahoga_section (sectionid),
PRIMARY KEY (forumid));

CREATE TABLE cm_forumarchive_topic(
topicid INT NOT NULL,
forumid INT NOT NULL,
title VARCHAR(200) NOT NULL,
startedby VARCHAR(100),
posted DATETIME NOT NULL,
lastposted DATETIME,
lastpostedby VARCHAR(100),
numposts INT NOT NULL,
views INT NOT NULL,
issticky TINYINT NOT NULL,
FOREIGN KEY (forumid) REFERENCES cm_forumarchive_forum (forumid),
INDEX IX_forumarchive_topic_forumid (forumid, issticky, lastposted),
PRIMARY KEY (topicid));

CREATE TABLE cm_forumarchive_post(
postid INT NOT NULL,
topicid INT NOT NULL,
postedby VARCHAR(100),
posted DATETIME NOT NULL,
edited DATETIME,
body MEDIUMTEXT NOT NULL,
FOREIGN KEY (topicid) REFERENCES cm_forumarchive_topic (topicid),
INDEX IX_forumarchive_post_topicid (topicid, posted),
PRIMARY KEY (postid));

/*
 *  Table data
 */

INSERT INTO cuyahoga_moduletype (name, assemblyname, classname, path, editpath, inserttimestamp, updatetimestamp)
VALUES ('ForumArchive', 'Cuyahoga.Modules.ForumArchive', 'Cuyahoga.Modules.ForumArchive.ForumArchiveModule', 'Modules/ForumArchive/ForumArchive.ascx', 'Modules/ForumArchive/EditForumArchive.aspx', '2026-11-30 00:00:00', '2026-11-30 00:00:00');

SELECT @moduletypeid := last_insert_id();

INSERT INTO cuyahoga_modulesetting (moduletypeid, name, friendlyname, settingdatatype, iscustomtype, isrequired)
VALUES (@moduletypeid, 'NOTICE', 'Notice above the archive', 'System.String', 0, 0);

INSERT INTO cuyahoga_version (assembly, major, minor, patch) VALUES ('Cuyahoga.Modules.ForumArchive', 1, 0, 0);
