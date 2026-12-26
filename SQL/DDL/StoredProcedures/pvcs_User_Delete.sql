CREATE OR ALTER PROCEDURE dbo.pvcs_User_Delete
    @Username NVARCHAR(256)
AS
    DELETE FROM dbo.pvcs_Users WHERE Username = @Username;
GO
