CREATE TABLE dbo.Children
(
    Id uniqueidentifier NOT NULL CONSTRAINT PK_Children PRIMARY KEY,
    Name nvarchar(200) NOT NULL,
    CreatedByUserId nvarchar(200) NOT NULL
);

CREATE INDEX IX_Children_CreatedByUserId ON dbo.Children (CreatedByUserId);
