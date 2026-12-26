CREATE OR ALTER PROCEDURE dbo.pvcs_Store_Reset
AS
    -- Child rows go with their prompt through ON DELETE CASCADE.
    DELETE FROM dbo.pvcs_Prompts;
GO
