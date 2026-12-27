SET SHOWPLAN_TEXT ON;
GO

SELECT
    StoryId,
    COUNT(*) AS ReadCount
FROM dbo.Interactions WITH (INDEX(IX_Interactions_OccurredAt_Kind_StoryId))
WHERE Kind = 'View'
  AND OccurredAt >= DATEADD(HOUR, -6, SYSDATETIMEOFFSET())
GROUP BY StoryId;
GO

SET SHOWPLAN_TEXT OFF;
GO