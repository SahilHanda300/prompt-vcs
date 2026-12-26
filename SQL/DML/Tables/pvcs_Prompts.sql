IF OBJECT_ID(N'dbo.pvcs_Prompts', N'U') IS NULL
CREATE TABLE dbo.pvcs_Prompts
(
    PromptId    NVARCHAR(400) COLLATE Latin1_General_100_BIN2 NOT NULL CONSTRAINT PK_pvcs_Prompts PRIMARY KEY,
    Name        NVARCHAR(MAX) NOT NULL,
    Owner       NVARCHAR(256) COLLATE Latin1_General_100_BIN2 NULL,
    IsFavorite  BIT NOT NULL CONSTRAINT DF_pvcs_Prompts_IsFavorite DEFAULT (0),
    DevVersion  INT NULL,
    QaVersion   INT NULL,
    ProdVersion INT NULL
);
GO
