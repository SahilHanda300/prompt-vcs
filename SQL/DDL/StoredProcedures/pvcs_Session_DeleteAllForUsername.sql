CREATE OR ALTER PROCEDURE dbo.pvcs_Session_DeleteAllForUsername
    @Username NVARCHAR(256)
AS
    DELETE FROM dbo.pvcs_Sessions WHERE Username = @Username;
GO
