-- BIN2 collation: usernames are case-sensitive, matching the C# comparisons.
IF OBJECT_ID(N'dbo.pvcs_Users', N'U') IS NULL
CREATE TABLE dbo.pvcs_Users
(
    UserId       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_pvcs_Users PRIMARY KEY,
    Username     NVARCHAR(256) COLLATE Latin1_General_100_BIN2 NOT NULL CONSTRAINT UQ_pvcs_Users_Username UNIQUE,
    PasswordHash NVARCHAR(512) NOT NULL,
    IsAdmin      BIT NOT NULL CONSTRAINT DF_pvcs_Users_IsAdmin DEFAULT (0)
);
GO
