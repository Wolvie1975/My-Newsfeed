-- Profile removal, part 1 of 2 (docs/f-redesign/build.md, Phase 1a). Additive and repeatable; nothing is dropped here.
-- Run after a fresh backup and BEFORE deploying the web and admin builds without profiles. 026 drops the profile tables
-- afterwards, and only once the user confirms.
--
-- 1. dbo.MyDailyFeedTopics: the site's one list of Your topics. Every profile topic is copied in, de-duplicated on
--    (Terms, ExceptTerms, Hub), keeping the earliest CreatedAt and the latest LastViewedAt.
-- 2. Saved: every profile's Saved list (021 moved the shared list into the first profile) is merged back into the
--    shared list, dbo.MyDailyFeedSavedList (Id 1), de-duplicated by URL (the newest save wins), newest first.
-- 3. dbo.MyDailyFeedContentRequests.ProfileId becomes nullable, without its foreign key, so requests can be sent
--    without a profile. 026 drops the column.
-- 4. The web role may write dbo.MyDailyFeedTopics (the admin role only reads it).
--
-- Repeatable: the topic copy skips topics already copied, and the Saved merge is idempotent (the same URLs merge to the
-- same list). Prints what it copied.
SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.MyDailyFeedProfiles', N'U') IS NULL OR OBJECT_ID(N'dbo.MyDailyFeedProfileTopics', N'U') IS NULL
    THROW 50000, 'Run 020_profiles.sql and 023_news_section.sql first (or this database never had profiles).', 1;
IF OBJECT_ID(N'dbo.MyDailyFeedSavedList', N'U') IS NULL
    THROW 50000, 'Run 018_shared_saved_articles.sql first.', 1;

-- ---------- 1. Site topics ----------
IF OBJECT_ID(N'dbo.MyDailyFeedTopics', N'U') IS NULL
    CREATE TABLE dbo.MyDailyFeedTopics (
        Id            int IDENTITY(1,1) NOT NULL CONSTRAINT PK_MyDailyFeedTopics PRIMARY KEY,
        Terms         nvarchar(300)  NOT NULL,   -- "Chiefs stadium, Arrowhead": comma-separated alternatives
        ExceptTerms   nvarchar(200)  NULL,       -- "Chiefs": comma-separated
        Hub           nvarchar(16)   NULL,       -- NULL = all sections
        CreatedAt     datetime2      NOT NULL CONSTRAINT DF_MyDailyFeedTopics_Created DEFAULT SYSUTCDATETIME(),
        LastViewedAt  datetime2      NULL,
        CONSTRAINT CK_MyDailyFeedTopics_Hub
            CHECK (Hub IS NULL OR Hub IN (N'headlines', N'sports', N'entertainment', N'tech'))
    );

DECLARE @topics int;
INSERT dbo.MyDailyFeedTopics (Terms, ExceptTerms, Hub, CreatedAt, LastViewedAt)
SELECT t.Terms, t.ExceptTerms, t.Hub, MIN(t.CreatedAt), MAX(t.LastViewedAt)
FROM dbo.MyDailyFeedProfileTopics AS t
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.MyDailyFeedTopics AS s
    WHERE s.Terms = t.Terms
      AND ISNULL(s.ExceptTerms, N'') = ISNULL(t.ExceptTerms, N'')
      AND ISNULL(s.Hub, N'') = ISNULL(t.Hub, N''))
GROUP BY t.Terms, t.ExceptTerms, t.Hub;
SET @topics = @@ROWCOUNT;

-- ---------- 2. Saved: profile lists back into the shared list ----------
IF NOT EXISTS (SELECT 1 FROM dbo.MyDailyFeedSavedList WHERE Id = 1)
    INSERT dbo.MyDailyFeedSavedList (Id, Articles) VALUES (1, N'[]');

DECLARE @before int = (SELECT COUNT(*) FROM dbo.MyDailyFeedSavedList AS l CROSS APPLY OPENJSON(l.Articles) WHERE l.Id = 1);
DECLARE @merged nvarchar(max);
WITH items AS (
    -- Every saved item from the shared list and every profile list; SharedArticles writes camelCase JSON (Web defaults).
    SELECT CAST(j.[value] AS nvarchar(max)) AS Item, JSON_VALUE(j.[value], '$.url') AS Url,
           TRY_CONVERT(datetimeoffset, JSON_VALUE(j.[value], '$.savedAt')) AS SavedAt
    FROM dbo.MyDailyFeedSavedList AS l CROSS APPLY OPENJSON(l.Articles) AS j
    WHERE l.Id = 1
    UNION ALL
    SELECT CAST(j.[value] AS nvarchar(max)), JSON_VALUE(j.[value], '$.url'),
           TRY_CONVERT(datetimeoffset, JSON_VALUE(j.[value], '$.savedAt'))
    FROM dbo.MyDailyFeedProfileSaved AS p CROSS APPLY OPENJSON(p.Articles) AS j
),
ranked AS (
    SELECT Item, Url, SavedAt,
           ROW_NUMBER() OVER (PARTITION BY Url ORDER BY SavedAt DESC) AS Pick
    FROM items
    WHERE Url IS NOT NULL
)
SELECT @merged = N'[' + ISNULL(STRING_AGG(Item, N',') WITHIN GROUP (ORDER BY SavedAt DESC, Url), N'') + N']'
FROM ranked
WHERE Pick = 1;

UPDATE dbo.MyDailyFeedSavedList SET Articles = @merged WHERE Id = 1 AND Articles <> @merged;
DECLARE @after int = (SELECT COUNT(*) FROM OPENJSON(@merged));
IF @after > 500
    PRINT N'Warning: the shared Saved list now holds ' + CAST(@after AS nvarchar(10))
        + N' items, over SharedArticles.Maximum (500). Remove some in Saved before the next save, or raise the limit.';

-- ---------- 3. Requests without a profile ----------
DECLARE @fk sysname, @sql nvarchar(max);
DECLARE fks CURSOR LOCAL FAST_FORWARD FOR
    SELECT f.name
    FROM sys.foreign_keys AS f
    JOIN sys.foreign_key_columns AS c ON c.constraint_object_id = f.object_id
    WHERE f.parent_object_id = OBJECT_ID(N'dbo.MyDailyFeedContentRequests')
      AND COL_NAME(c.parent_object_id, c.parent_column_id) = N'ProfileId';
OPEN fks;
FETCH NEXT FROM fks INTO @fk;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'ALTER TABLE dbo.MyDailyFeedContentRequests DROP CONSTRAINT ' + QUOTENAME(@fk) + N';';
    EXEC sys.sp_executesql @sql;
    FETCH NEXT FROM fks INTO @fk;
END;
CLOSE fks;
DEALLOCATE fks;

IF COL_LENGTH(N'dbo.MyDailyFeedContentRequests', N'ProfileId') IS NOT NULL
   AND COLUMNPROPERTY(OBJECT_ID(N'dbo.MyDailyFeedContentRequests'), N'ProfileId', 'AllowsNull') = 0
    ALTER TABLE dbo.MyDailyFeedContentRequests ALTER COLUMN ProfileId int NULL;

-- ---------- 4. Grants ----------
IF DATABASE_PRINCIPAL_ID(N'MyNewspaperWebApp') IS NOT NULL
    GRANT INSERT, UPDATE, DELETE ON dbo.MyDailyFeedTopics TO [MyNewspaperWebApp];

COMMIT TRANSACTION;

PRINT N'025: copied ' + CAST(@topics AS nvarchar(10)) + N' topic(s); shared Saved list ' + CAST(@before AS nvarchar(10))
    + N' -> ' + CAST(@after AS nvarchar(10)) + N' item(s).';
