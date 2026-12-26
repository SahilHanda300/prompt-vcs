IF OBJECT_ID(N'dbo.pvcs_PromptVersions', N'U') IS NULL
CREATE TABLE dbo.pvcs_PromptVersions
(
    PromptId  NVARCHAR(400) COLLATE Latin1_General_100_BIN2 NOT NULL,
    Version   INT NOT NULL,
    Content   NVARCHAR(MAX) NOT NULL,
    CreatedAt DATETIMEOFFSET(7) NOT NULL,
    CONSTRAINT PK_pvcs_PromptVersions PRIMARY KEY (PromptId, Version),
    CONSTRAINT FK_pvcs_PromptVersions_pvcs_Prompts FOREIGN KEY (PromptId) REFERENCES dbo.pvcs_Prompts (PromptId) ON DELETE CASCADE
);
GO
