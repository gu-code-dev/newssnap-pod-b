SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

-- Sample categories
;WITH N AS
(
    SELECT TOP (10)
        ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
)
INSERT INTO dbo.Categories (Id, Name)
SELECT
    CONVERT(uniqueidentifier, CONCAT('20000000-0000-0000-0000-', RIGHT('000000000000' + CONVERT(varchar(12), n), 12))),
    CONCAT('Plan Test Category ', n)
FROM N;

-- Sample readers
;WITH N AS
(
    SELECT TOP (400)
        ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
)
INSERT INTO dbo.Readers (Id, DisplayName, PreferredLanguage)
SELECT
    CONVERT(uniqueidentifier, CONCAT('30000000-0000-0000-0000-', RIGHT('000000000000' + CONVERT(varchar(12), n), 12))),
    CONCAT('Plan Test Reader ', n),
    'en'
FROM N;

-- Sample stories
;WITH N AS
(
    SELECT TOP (500)
        ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
)
INSERT INTO dbo.Stories (Id, Headline, CategoryId, Status)
SELECT
    CONVERT(uniqueidentifier, CONCAT('40000000-0000-0000-0000-', RIGHT('000000000000' + CONVERT(varchar(12), n), 12))),
    CONCAT('Plan Test Story ', n),
    CONVERT(uniqueidentifier, CONCAT('20000000-0000-0000-0000-', RIGHT('000000000000' + CONVERT(varchar(12), ((n - 1) % 10) + 1), 12))),
    'Ready'
FROM N;

-- 200,000 sample interactions
;WITH R AS
(
    SELECT TOP (400)
        ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
),
S AS
(
    SELECT TOP (500)
        ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
)
INSERT INTO dbo.Interactions (ReaderId, StoryId, Kind, OccurredAt)
SELECT
    CONVERT(uniqueidentifier, CONCAT('30000000-0000-0000-0000-', RIGHT('000000000000' + CONVERT(varchar(12), R.n), 12))),
    CONVERT(uniqueidentifier, CONCAT('40000000-0000-0000-0000-', RIGHT('000000000000' + CONVERT(varchar(12), S.n), 12))),
    'View',
    CASE
        WHEN (R.n + S.n) % 10 = 0
            THEN DATEADD(MINUTE, -((R.n + S.n) % 360), SYSDATETIMEOFFSET())
        ELSE DATEADD(DAY, -2 - ((R.n + S.n) % 30), SYSDATETIMEOFFSET())
    END
FROM R CROSS JOIN S;

-- Update statistics
UPDATE STATISTICS dbo.Interactions WITH FULLSCAN;
UPDATE STATISTICS dbo.Stories WITH FULLSCAN;
UPDATE STATISTICS dbo.Categories WITH FULLSCAN;

GO

SET SHOWPLAN_TEXT ON;
GO

-- Trending stories view
SELECT *
FROM dbo.vw_TrendingStories;
GO

-- Trending reads query without index hint
SELECT
    StoryId,
    COUNT(*) AS ReadCount
FROM dbo.Interactions
WHERE Kind = 'View'
  AND OccurredAt >= DATEADD(HOUR, -6, SYSDATETIMEOFFSET())
GROUP BY StoryId;
GO

-- Reader top categories procedure
EXEC dbo.sp_ReaderTopCategories
    @ReaderId = '30000000-0000-0000-0000-000000000001';
GO

SET SHOWPLAN_TEXT OFF;
GO

-- Remove temporary sample data
ROLLBACK TRANSACTION;
GO