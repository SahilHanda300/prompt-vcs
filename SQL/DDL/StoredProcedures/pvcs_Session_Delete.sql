CREATE OR ALTER PROCEDURE dbo.pvcs_Session_Delete
    @Token NVARCHAR(128)
AS
    DELETE FROM dbo.pvcs_Sessions WHERE Token = @Token;
GO
