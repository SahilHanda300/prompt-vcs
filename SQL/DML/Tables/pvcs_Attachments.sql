IF OBJECT_ID(N'dbo.pvcs_Attachments', N'U') IS NULL
CREATE TABLE dbo.pvcs_Attachments
(
    PromptId    NVARCHAR(400) COLLATE Latin1_General_100_BIN2 NOT NULL,
    Version     INT NOT NULL,
    Seq         INT NOT NULL,
    FileName    NVARCHAR(400) NOT NULL,
    ContentType NVARCHAR(200) NOT NULL,
    Base64Data  VARCHAR(MAX) NOT NULL,
    CONSTRAINT PK_pvcs_Attachments PRIMARY KEY (PromptId, Version, Seq),
    CONSTRAINT FK_pvcs_Attachments_pvcs_PromptVersions FOREIGN KEY (PromptId, Version)
        REFERENCES dbo.pvcs_PromptVersions (PromptId, Version) ON DELETE CASCADE
);
GO
