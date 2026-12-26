IF OBJECT_ID(N'dbo.pvcs_Sessions', N'U') IS NULL
CREATE TABLE dbo.pvcs_Sessions
(
    Token        NVARCHAR(128) COLLATE Latin1_General_100_BIN2 NOT NULL CONSTRAINT PK_pvcs_Sessions PRIMARY KEY,
    Username     NVARCHAR(256) COLLATE Latin1_General_100_BIN2 NOT NULL,
    IsAdmin      BIT NOT NULL,
    ExpiresAtUtc DATETIME2(7) NOT NULL,
    INDEX IX_pvcs_Sessions_Username (Username)
);
GO
