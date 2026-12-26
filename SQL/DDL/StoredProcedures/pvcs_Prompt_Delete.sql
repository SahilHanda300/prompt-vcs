CREATE OR ALTER PROCEDURE dbo.pvcs_Prompt_Delete
    @PromptId NVARCHAR(400)
AS
    DELETE FROM dbo.pvcs_Prompts WHERE PromptId = @PromptId;
GO
