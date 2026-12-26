CREATE OR ALTER PROCEDURE dbo.pvcs_User_SetPasswordHash
    @Username NVARCHAR(256), @PasswordHash NVARCHAR(512)
AS
    UPDATE dbo.pvcs_Users SET PasswordHash = @PasswordHash WHERE Username = @Username;
GO
