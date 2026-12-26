CREATE OR ALTER PROCEDURE dbo.pvcs_Store_Load
AS
    -- Result sets are read by position in ServerStore.LoadAsync.
    SET NOCOUNT ON;
    SELECT PromptId, Name, Owner, IsFavorite, DevVersion, QaVersion, ProdVersion FROM dbo.pvcs_Prompts;
    SELECT PromptId, Version, Content, CreatedAt FROM dbo.pvcs_PromptVersions ORDER BY PromptId, Version;
    SELECT PromptId, Version, FileName, ContentType, Base64Data FROM dbo.pvcs_Attachments ORDER BY PromptId, Version, Seq;
    SELECT PromptId, Version, CheckedAt, Passed,
           ValidationPassed, ValidationDetail, ValidationDurationMs,
           ContentSafetyPassed, ContentSafetyDetail, ContentSafetyDurationMs,
           TrialGenerationPassed, TrialGenerationDetail, TrialGenerationDurationMs
    FROM dbo.pvcs_QaCheckpoints ORDER BY PromptId, Seq;
    SELECT PromptId, BuildVersion, PromptVersion, ArtifactUrl, BuiltAt, Status, Detail FROM dbo.pvcs_Builds ORDER BY PromptId, Seq;
GO
