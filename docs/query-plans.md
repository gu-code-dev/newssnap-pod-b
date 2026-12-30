# Query Plans – Issue #7

## 1. Trending Stories View

### SQL Query

```sql
SELECT *
FROM dbo.vw_TrendingStories;
```

### Execution Plan

The execution plan was captured after inserting representative sample data and updating SQL Server statistics.

Observed operators:

- Index Seek on `IX_Interactions_OccurredAt_Kind_StoryId`
- Hash Match Aggregate for recent interaction counts
- Index Seek on `IX_Articles_PublishedAt_StoryId_SourceId`
- Stream Aggregate for article counts
- Hash Match joins with Stories
- Clustered Index Scan on `PK_Stories`

SQL Server selected the indexes automatically without an explicit index hint.

## 2. Trending Reads Query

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

### Execution Plan

Observed operators:

- Index Seek on `IX_Interactions_OccurredAt_Kind_StoryId`
- Hash Match Aggregate grouped by StoryId
- Compute Scalar

**Important:** The query was executed without an explicit index hint. SQL Server's optimizer automatically selected the intended index.

## 3. Reader Top Categories Procedure

### Stored Procedure

```sql
EXEC dbo.sp_ReaderTopCategories
    @ReaderId = '30000000-0000-0000-0000-000000000001';
```

### Execution Plan

Observed operators:

- Index Seek on `IX_Interactions_ReaderId_Kind_StoryId`
- Index Seek on `IX_Stories_CategoryId`
- Index Scan on `IX_Categories_Name`
- Hash Match Inner Join
- Stream Aggregate for category view counts
- Sort for descending view count and category name

SQL Server automatically selected the reader interaction index without an explicit index hint.

## 4. Test Data and Statistics

Representative test data was temporarily inserted to give SQL Server sufficient rows and statistics for index selection.

- 10 categories
- 400 readers
- 500 stories
- 200,000 interactions
- Statistics updated using `WITH FULLSCAN`

The test data was inserted inside a transaction and rolled back after plan capture. No temporary sample records were retained in the database.

## 5. Conclusion

SQL Server's query optimizer automatically selected the intended indexes for both trending reads and reader-specific category queries.

The execution plans confirm that the new indexes support efficient filtering and aggregation for the Issue #7 queries.