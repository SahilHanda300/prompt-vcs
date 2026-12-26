IF OBJECT_ID(N'dbo.pvcs_Builds', N'U') IS NULL
CREATE TABLE dbo.pvcs_Builds
(
    PromptId      NVARCHAR(400) COLLATE Latin1_General_100_BIN2 NOT NULL,
    Seq           INT NOT NULL,
    BuildVersion  INT NOT NULL,
    PromptVersion INT NOT NULL,
    ArtifactUrl   NVARCHAR(2000) NULL,
    BuiltAt       DATETIMEOFFSET(7) NOT NULL,
    Status        NVARCHAR(20) NOT NULL CONSTRAINT CK_pvcs_Builds_Status CHECK (Status IN (N'Success', N'Failed', N'Skipped')),
    Detail        NVARCHAR(MAX) NULL,
    CONSTRAINT PK_pvcs_Builds PRIMARY KEY (PromptId, Seq),
    CONSTRAINT FK_pvcs_Builds_pvcs_Prompts FOREIGN KEY (PromptId) REFERENCES dbo.pvcs_Prompts (PromptId) ON DELETE CASCADE
);
GO
