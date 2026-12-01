INSERT INTO cuyahoga_moduletype ([name], assemblyname, classname, path, editpath, inserttimestamp, updatetimestamp) 
VALUES ('DropDownMenu', 'Cuyahoga.Modules.DropDownMenu', 'Cuyahoga.Modules.DropDownMenu.DropDownMenuModule', 'Modules/DropDownMenu/DropDownMenu.ascx', null, current_timestamp, current_timestamp)
go

INSERT INTO cuyahoga_version (assembly, major, minor, patch) VALUES ('Cuyahoga.Modules.DropDownMenu', 1, 5, 2)
go
