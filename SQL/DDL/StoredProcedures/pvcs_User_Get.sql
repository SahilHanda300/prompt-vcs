CREATE OR ALTER PROCEDURE dbo.pvcs_User_Get
    @Username NVARCHAR(256)
AS
    SELECT Username, PasswordHash, IsAdmin FROM dbo.pvcs_Users WHERE Username = @Username;
GO
