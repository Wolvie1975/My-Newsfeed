-- Profile removal, part 2 of 2 (docs/f-redesign/build.md, Phase 1a). DESTRUCTIVE: drops the household profile tables.
-- Run only after 025, after the web and admin builds without profiles are deployed and verified, after a fresh backup,
-- and only once the user has confirmed (AGENTS.md: dropping tables or real household data always needs confirmation).
--
-- Drops: MyDailyFeedProfileTvFollows, MyDailyFeedProfileChannelFollows, MyDailyFeedChannelRollouts,
--        MyDailyFeedProfileSaved, MyDailyFeedProfileTopics, MyDailyFeedProfileDevices, MyDailyFeedProfiles;
--        MyDailyFeedContentRequests.ProfileId; MyDailyFeedHousehold's DefaultPickerMode, ForgetDevicesDays,
--        AdminProfileId and BaseSettings (the table and RequestsSeenAt stay, for Admin's "Mark all seen");
--        YoutubeVideoFeed.IsHouseholdPick (web-owned since 020; the scraper never used it).
-- Repeatable: every step checks that its object still exists.
SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.MyDailyFeedTopics', N'U') IS NULL
    THROW 50000, 'Run 025_profiles_removal_prepare.sql first: it copies the topics and Saved lists this script drops.', 1;

-- Refuse while a profile Saved list holds an item the shared list doesn't (025 not run since the last profile save).
IF OBJECT_ID(N'dbo.MyDailyFeedProfileSaved', N'U') IS NOT NULL
   AND EXISTS (
        SELECT 1
        FROM dbo.MyDailyFeedProfileSaved AS p CROSS APPLY OPENJSON(p.Articles) AS j
        WHERE NOT EXISTS (
            SELECT 1
            FROM dbo.MyDailyFeedSavedList AS l CROSS APPLY OPENJSON(l.Articles) AS s
            WHERE l.Id = 1 AND JSON_VALUE(s.[value], '$.url') = JSON_VALUE(j.[value], '$.url')))
    THROW 50001, 'A profile Saved list has items the shared list does not. Run 025 again first.', 1;

DECLARE @sql nvarchar(max), @name sysname, @table sysname;

-- Foreign keys that point at, or live on, the tables and columns being dropped.
DECLARE fks CURSOR LOCAL FAST_FORWARD FOR
    SELECT f.name, OBJECT_NAME(f.parent_object_id)
    FROM sys.foreign_keys AS f
    WHERE OBJECT_NAME(f.referenced_object_id) = N'MyDailyFeedProfiles'
       OR OBJECT_NAME(f.parent_object_id) IN (N'MyDailyFeedProfileTvFollows', N'MyDailyFeedProfileChannelFollows',
              N'MyDailyFeedChannelRollouts', N'MyDailyFeedProfileSaved', N'MyDailyFeedProfileTopics',
              N'MyDailyFeedProfileDevices', N'MyDailyFeedProfiles');
OPEN fks;
FETCH NEXT FROM fks INTO @name, @table;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'ALTER TABLE dbo.' + QUOTENAME(@table) + N' DROP CONSTRAINT ' + QUOTENAME(@name) + N';';
    EXEC sys.sp_executesql @sql;
    FETCH NEXT FROM fks INTO @name, @table;
END;
CLOSE fks;
DEALLOCATE fks;

DROP TABLE IF EXISTS dbo.MyDailyFeedProfileTvFollows;
DROP TABLE IF EXISTS dbo.MyDailyFeedProfileChannelFollows;
DROP TABLE IF EXISTS dbo.MyDailyFeedChannelRollouts;
DROP TABLE IF EXISTS dbo.MyDailyFeedProfileSaved;
DROP TABLE IF EXISTS dbo.MyDailyFeedProfileTopics;
DROP TABLE IF EXISTS dbo.MyDailyFeedProfileDevices;
DROP TABLE IF EXISTS dbo.MyDailyFeedProfiles;

-- Columns: drop each one's default and check constraints and indexes first.
DECLARE @columns TABLE (TableName sysname, ColumnName sysname);
INSERT @columns VALUES
    (N'MyDailyFeedContentRequests', N'ProfileId'),
    (N'MyDailyFeedHousehold', N'DefaultPickerMode'),
    (N'MyDailyFeedHousehold', N'ForgetDevicesDays'),
    (N'MyDailyFeedHousehold', N'AdminProfileId'),
    (N'MyDailyFeedHousehold', N'BaseSettings'),
    (N'YoutubeVideoFeed', N'IsHouseholdPick');

DECLARE cols CURSOR LOCAL FAST_FORWARD FOR
    SELECT TableName, ColumnName FROM @columns WHERE COL_LENGTH(N'dbo.' + TableName, ColumnName) IS NOT NULL;
DECLARE @column sysname;
OPEN cols;
FETCH NEXT FROM cols INTO @table, @column;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'';
    SELECT @sql += N'ALTER TABLE dbo.' + QUOTENAME(@table) + N' DROP CONSTRAINT ' + QUOTENAME(d.name) + N';'
    FROM sys.default_constraints AS d
    WHERE d.parent_object_id = OBJECT_ID(N'dbo.' + @table)
      AND COL_NAME(d.parent_object_id, d.parent_column_id) = @column;
    SELECT @sql += N'ALTER TABLE dbo.' + QUOTENAME(@table) + N' DROP CONSTRAINT ' + QUOTENAME(k.name) + N';'
    FROM sys.check_constraints AS k
    WHERE k.parent_object_id = OBJECT_ID(N'dbo.' + @table)
      AND (COL_NAME(k.parent_object_id, k.parent_column_id) = @column
           OR CHARINDEX(QUOTENAME(@column), k.definition) > 0);
    SELECT @sql += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON dbo.' + QUOTENAME(@table) + N';'
    FROM sys.indexes AS i
    JOIN sys.index_columns AS ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
    WHERE i.object_id = OBJECT_ID(N'dbo.' + @table) AND i.is_primary_key = 0
      AND COL_NAME(ic.object_id, ic.column_id) = @column;
    SET @sql += N'ALTER TABLE dbo.' + QUOTENAME(@table) + N' DROP COLUMN ' + QUOTENAME(@column) + N';';
    EXEC sys.sp_executesql @sql;
    FETCH NEXT FROM cols INTO @table, @column;
END;
CLOSE cols;
DEALLOCATE cols;

COMMIT TRANSACTION;

SELECT N'026 done' AS [Status],
       (SELECT COUNT(*) FROM sys.tables WHERE name LIKE N'MyDailyFeedProfile%') AS ProfileTablesLeft,
       (SELECT COUNT(*) FROM dbo.MyDailyFeedTopics) AS SiteTopics,
       (SELECT COUNT(*) FROM dbo.MyDailyFeedContentRequests) AS Requests;
