
# Query Plans – Issue #7

## 1. Trending Reads Query

### SQL Query

```sql
SELECT
    StoryId,
    COUNT(*) AS ReadCount
FROM dbo.Interactions
WHERE Kind = 'View'
  AND OccurredAt >= DATEADD(HOUR, -6, SYSDATETIMEOFFSET())
GROUP BY StoryId;
```

### Old Execution Plan

- Index Scan on `IX_Interactions_StoryId`
- Clustered Index Seek on `PK_Interactions`
- Additional key lookups were required.

### New Index

```sql
CREATE INDEX IX_Interactions_OccurredAt_Kind_StoryId
ON dbo.Interactions (OccurredAt, Kind, StoryId);
```

### New Execution Plan

- Index Seek on `IX_Interactions_OccurredAt_Kind_StoryId`
- Sort by StoryId
- Stream Aggregate for read counts

Note: The new plan was captured with an explicit index hint to verify index usage. Automatic optimizer selection has not yet been verified.
