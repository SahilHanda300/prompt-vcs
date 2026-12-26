IF OBJECT_ID(N'dbo.pvcs_QaCheckpoints', N'U') IS NULL
CREATE TABLE dbo.pvcs_QaCheckpoints
(
    PromptId                  NVARCHAR(400) COLLATE Latin1_General_100_BIN2 NOT NULL,
    Seq                       INT NOT NULL,
    Version                   INT NOT NULL,
    CheckedAt                 DATETIMEOFFSET(7) NOT NULL,
    Passed                    BIT NOT NULL,
    ValidationPassed          BIT NOT NULL,
    ValidationDetail          NVARCHAR(MAX) NULL,
    ValidationDurationMs      BIGINT NULL,
    ContentSafetyPassed       BIT NOT NULL,
    ContentSafetyDetail       NVARCHAR(MAX) NULL,
    ContentSafetyDurationMs   BIGINT NULL,
    TrialGenerationPassed     BIT NOT NULL,
    TrialGenerationDetail     NVARCHAR(MAX) NULL,
    TrialGenerationDurationMs BIGINT NULL,
    CONSTRAINT PK_pvcs_QaCheckpoints PRIMARY KEY (PromptId, Seq),
    CONSTRAINT FK_pvcs_QaCheckpoints_pvcs_Prompts FOREIGN KEY (PromptId) REFERENCES dbo.pvcs_Prompts (PromptId) ON DELETE CASCADE
);
GO
