IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
CREATE TABLE [Categories] (
    [Id] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    CONSTRAINT [PK_Categories] PRIMARY KEY ([Id])
);

CREATE TABLE [Readers] (
    [Id] uniqueidentifier NOT NULL,
    [DisplayName] nvarchar(100) NOT NULL,
    [PreferredLanguage] nvarchar(10) NOT NULL,
    CONSTRAINT [PK_Readers] PRIMARY KEY ([Id])
);

CREATE TABLE [Sources] (
    [Id] uniqueidentifier NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [FeedUrl] nvarchar(2048) NOT NULL,
    [Language] nvarchar(10) NOT NULL,
    [Health] nvarchar(30) NOT NULL,
    CONSTRAINT [PK_Sources] PRIMARY KEY ([Id])
);

CREATE TABLE [Stories] (
    [Id] uniqueidentifier NOT NULL,
    [Headline] nvarchar(500) NOT NULL,
    [CategoryId] uniqueidentifier NULL,
    [Status] nvarchar(30) NOT NULL,
    CONSTRAINT [PK_Stories] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Stories_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE SET NULL
);

CREATE TABLE [Articles] (
    [Id] uniqueidentifier NOT NULL,
    [SourceId] uniqueidentifier NOT NULL,
    [StoryId] uniqueidentifier NULL,
    [Title] nvarchar(500) NOT NULL,
    [Extract] nvarchar(4000) NOT NULL,
    [Headline] nvarchar(500) NOT NULL,
    [Link] nvarchar(2048) NOT NULL,
    [Language] nvarchar(10) NOT NULL,
    [PublishedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Articles] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Articles_Sources_SourceId] FOREIGN KEY ([SourceId]) REFERENCES [Sources] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Articles_Stories_StoryId] FOREIGN KEY ([StoryId]) REFERENCES [Stories] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [Interactions] (
    [ReaderId] uniqueidentifier NOT NULL,
    [StoryId] uniqueidentifier NOT NULL,
    [Kind] nvarchar(30) NOT NULL,
    [OccurredAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_Interactions] PRIMARY KEY ([ReaderId], [StoryId], [Kind]),
    CONSTRAINT [FK_Interactions_Readers_ReaderId] FOREIGN KEY ([ReaderId]) REFERENCES [Readers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Interactions_Stories_StoryId] FOREIGN KEY ([StoryId]) REFERENCES [Stories] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [Snaps] (
    [Id] uniqueidentifier NOT NULL,
    [StoryId] uniqueidentifier NOT NULL,
    [Language] nvarchar(10) NOT NULL,
    [Text] nvarchar(2000) NOT NULL,
    CONSTRAINT [PK_Snaps] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Snaps_Stories_StoryId] FOREIGN KEY ([StoryId]) REFERENCES [Stories] ([Id]) ON DELETE CASCADE
);

CREATE UNIQUE INDEX [IX_Articles_Link] ON [Articles] ([Link]);

CREATE INDEX [IX_Articles_SourceId] ON [Articles] ([SourceId]);

CREATE INDEX [IX_Articles_StoryId] ON [Articles] ([StoryId]);

CREATE UNIQUE INDEX [IX_Categories_Name] ON [Categories] ([Name]);

CREATE INDEX [IX_Interactions_StoryId] ON [Interactions] ([StoryId]);

CREATE UNIQUE INDEX [IX_Snaps_StoryId_Language] ON [Snaps] ([StoryId], [Language]);

CREATE UNIQUE INDEX [IX_Sources_FeedUrl] ON [Sources] ([FeedUrl]);

CREATE INDEX [IX_Stories_CategoryId] ON [Stories] ([CategoryId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261224200421_InitialCreate', N'10.0.16');

COMMIT;
GO

BEGIN TRANSACTION;
IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'FeedUrl', N'Health', N'Language', N'Name') AND [object_id] = OBJECT_ID(N'[Sources]'))
    SET IDENTITY_INSERT [Sources] ON;
INSERT INTO [Sources] ([Id], [FeedUrl], [Health], [Language], [Name])
VALUES ('10000000-0000-0000-0000-000000000001', N'https://feeds.bbci.co.uk/hindi/rss.xml', N'Healthy', N'hi', N'BBC Hindi'),
('10000000-0000-0000-0000-000000000002', N'https://feeds.bbci.co.uk/news/technology/rss.xml', N'Healthy', N'en', N'BBC Technology'),
('10000000-0000-0000-0000-000000000003', N'https://feeds.npr.org/1001/rss.xml', N'Healthy', N'en', N'NPR News'),
('10000000-0000-0000-0000-000000000004', N'https://rss.nytimes.com/services/xml/rss/nyt/World.xml', N'Healthy', N'en', N'New York Times World'),
('10000000-0000-0000-0000-000000000005', N'https://rss.nytimes.com/services/xml/rss/nyt/Technology.xml', N'Healthy', N'en', N'New York Times Technology'),
('10000000-0000-0000-0000-000000000006', N'https://www.theguardian.com/world/rss', N'Healthy', N'en', N'The Guardian World'),
('10000000-0000-0000-0000-000000000007', N'https://www.theguardian.com/technology/rss', N'Healthy', N'en', N'The Guardian Technology'),
('10000000-0000-0000-0000-000000000008', N'http://rss.cnn.com/rss/edition_world.rss', N'Healthy', N'en', N'CNN World'),
('10000000-0000-0000-0000-000000000009', N'https://www.france24.com/fr/rss', N'Healthy', N'fr', N'France 24 Français'),
('10000000-0000-0000-0000-000000000010', N'https://www.aljazeera.com/xml/rss/all.xml', N'Healthy', N'en', N'Al Jazeera'),
('10000000-0000-0000-0000-000000000011', N'https://www.theverge.com/rss/index.xml', N'Healthy', N'en', N'The Verge'),
('10000000-0000-0000-0000-000000000012', N'https://techcrunch.com/feed/', N'Healthy', N'en', N'TechCrunch'),
('10000000-0000-0000-0000-000000000013', N'https://feeds.arstechnica.com/arstechnica/index', N'Healthy', N'en', N'Ars Technica'),
('10000000-0000-0000-0000-000000000014', N'https://www.wired.com/feed/rss', N'Healthy', N'en', N'Wired'),
('10000000-0000-0000-0000-000000000015', N'https://www.engadget.com/rss.xml', N'Healthy', N'en', N'Engadget'),
('10000000-0000-0000-0000-000000000016', N'https://www.polygon.com/rss/index.xml', N'Healthy', N'en', N'Polygon'),
('10000000-0000-0000-0000-000000000017', N'https://www.espn.com/espn/rss/news', N'Healthy', N'en', N'ESPN News'),
('10000000-0000-0000-0000-000000000018', N'https://www.nasa.gov/rss/dyn/breaking_news.rss', N'Healthy', N'en', N'NASA News'),
('10000000-0000-0000-0000-000000000019', N'https://www.sciencedaily.com/rss/all.xml', N'Healthy', N'en', N'ScienceDaily'),
('10000000-0000-0000-0000-000000000020', N'https://www.cnbc.com/id/100003114/device/rss/rss.html', N'Healthy', N'en', N'CNBC News');
IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'FeedUrl', N'Health', N'Language', N'Name') AND [object_id] = OBJECT_ID(N'[Sources]'))
    SET IDENTITY_INSERT [Sources] OFF;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261224201820_SeedNewsSources', N'10.0.16');

COMMIT;
GO

IF FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') = 1
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM sys.fulltext_catalogs
        WHERE name = 'FTC_Articles'
    )
    BEGIN
        CREATE FULLTEXT CATALOG [FTC_Articles] AS DEFAULT;
    END;

    IF NOT EXISTS (
        SELECT 1
        FROM sys.fulltext_indexes
        WHERE object_id = OBJECT_ID('dbo.Articles')
    )
    BEGIN
        CREATE FULLTEXT INDEX ON [dbo].[Articles]
        (
            [Headline] LANGUAGE 1033,
            [Extract] LANGUAGE 1033
        )
        KEY INDEX [PK_Articles]
        ON [FTC_Articles]
        WITH CHANGE_TRACKING AUTO;
    END;
END;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261226135840_AddFullTextSearch', N'10.0.16');
GO

BEGIN TRANSACTION;
DROP INDEX [IX_Articles_Link] ON [Articles];
DECLARE @var nvarchar(max);
SELECT @var = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Articles]') AND [c].[name] = N'Link');
IF @var IS NOT NULL EXEC(N'ALTER TABLE [Articles] DROP CONSTRAINT ' + @var + ';');
ALTER TABLE [Articles] ALTER COLUMN [Link] nvarchar(850) NOT NULL;
CREATE UNIQUE INDEX [IX_Articles_Link] ON [Articles] ([Link]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261226140800_LimitArticleLinkLength', N'10.0.16');

COMMIT;
GO

BEGIN TRANSACTION;
DECLARE @var1 nvarchar(max);
SELECT @var1 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Articles]') AND [c].[name] = N'Extract');
IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [Articles] DROP CONSTRAINT ' + @var1 + ';');
ALTER TABLE [Articles] ALTER COLUMN [Extract] nvarchar(4000) NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261228051240_MakeArticleExtractNullable', N'10.0.16');

COMMIT;
GO

BEGIN TRANSACTION;
UPDATE [Sources] SET [FeedUrl] = N'https://feeds.bbci.co.uk/hindi/rss.xml', [Language] = N'hi', [Name] = N'BBC Hindi'
WHERE [Id] = '10000000-0000-0000-0000-000000000001';
SELECT @@ROWCOUNT;


UPDATE [Sources] SET [FeedUrl] = N'https://www.france24.com/fr/rss', [Language] = N'fr', [Name] = N'France 24 Français'
WHERE [Id] = '10000000-0000-0000-0000-000000000009';
SELECT @@ROWCOUNT;


INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261229182337_UpdateNewsSourceLanguages', N'10.0.16');

COMMIT;
GO

