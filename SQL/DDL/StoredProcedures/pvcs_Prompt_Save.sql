CREATE OR ALTER PROCEDURE dbo.pvcs_Prompt_Save
    @Json NVARCHAR(MAX)   -- one PromptRecord
AS
BEGIN
    -- Replaces the prompt and all its child rows. The caller owns the transaction.
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @PromptId NVARCHAR(400) = JSON_VALUE(@Json, '$.Id');

    DELETE FROM dbo.pvcs_Prompts WHERE PromptId = @PromptId;

    INSERT INTO dbo.pvcs_Prompts (PromptId, Name, Owner, IsFavorite, DevVersion, QaVersion, ProdVersion)
    SELECT @PromptId, Name, Owner, IsFavorite, DevVersion, QaVersion, ProdVersion
    FROM OPENJSON(@Json) WITH
    (
        Name        NVARCHAR(MAX) '$.Name',
        Owner       NVARCHAR(256) '$.Owner',
        IsFavorite  BIT           '$.IsFavorite',
        DevVersion  INT           '$.Environments.Dev',
        QaVersion   INT           '$.Environments.Qa',
        ProdVersion INT           '$.Environments.Prod'
    );

    INSERT INTO dbo.pvcs_PromptVersions (PromptId, Version, Content, CreatedAt)
    SELECT @PromptId, Version, Content, CreatedAt
    FROM OPENJSON(@Json, '$.History') WITH
    (
        Version   INT,
        Content   NVARCHAR(MAX),
        CreatedAt DATETIMEOFFSET(7)
    );

    INSERT INTO dbo.pvcs_Attachments (PromptId, Version, Seq, FileName, ContentType, Base64Data)
    SELECT @PromptId, JSON_VALUE(h.value, '$.Version'), a.[key], f.FileName, f.ContentType, f.Base64Data
    FROM OPENJSON(@Json, '$.History') h
    CROSS APPLY OPENJSON(h.value, '$.Attachments') a
    CROSS APPLY OPENJSON(a.value) WITH
    (
        FileName    NVARCHAR(400) '$.fileName',
        ContentType NVARCHAR(200) '$.contentType',
        Base64Data  VARCHAR(MAX)  '$.base64Data'
    ) f;

    INSERT INTO dbo.pvcs_QaCheckpoints
        (PromptId, Seq, Version, CheckedAt, Passed,
         ValidationPassed, ValidationDetail, ValidationDurationMs,
         ContentSafetyPassed, ContentSafetyDetail, ContentSafetyDurationMs,
         TrialGenerationPassed, TrialGenerationDetail, TrialGenerationDurationMs)
    SELECT @PromptId, q.[key], c.*
    FROM OPENJSON(@Json, '$.QaCheckpoints') q
    CROSS APPLY OPENJSON(q.value) WITH
    (
        Version                   INT               '$.Version',
        CheckedAt                 DATETIMEOFFSET(7) '$.Timestamp',
        Passed                    BIT               '$.Passed',
        ValidationPassed          BIT               '$.Checks.Validation.Passed',
        ValidationDetail          NVARCHAR(MAX)     '$.Checks.Validation.Detail',
        ValidationDurationMs      BIGINT            '$.Checks.Validation.DurationMs',
        ContentSafetyPassed       BIT               '$.Checks.ContentSafety.Passed',
        ContentSafetyDetail       NVARCHAR(MAX)     '$.Checks.ContentSafety.Detail',
        ContentSafetyDurationMs   BIGINT            '$.Checks.ContentSafety.DurationMs',
        TrialGenerationPassed     BIT               '$.Checks.TrialGeneration.Passed',
        TrialGenerationDetail     NVARCHAR(MAX)     '$.Checks.TrialGeneration.Detail',
        TrialGenerationDurationMs BIGINT            '$.Checks.TrialGeneration.DurationMs'
    ) c;

    INSERT INTO dbo.pvcs_Builds (PromptId, Seq, BuildVersion, PromptVersion, ArtifactUrl, BuiltAt, Status, Detail)
    SELECT @PromptId, b.[key], c.*
    FROM OPENJSON(@Json, '$.Builds') b
    CROSS APPLY OPENJSON(b.value) WITH
    (
        BuildVersion  INT,
        PromptVersion INT,
        ArtifactUrl   NVARCHAR(2000),
        [Timestamp]   DATETIMEOFFSET(7),
        Status        NVARCHAR(20),
        Detail        NVARCHAR(MAX)
    ) c;
END;
GO
