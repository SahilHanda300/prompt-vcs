CREATE OR ALTER PROCEDURE dbo.pvcs_User_SetIsAdmin
    @Username NVARCHAR(256), @IsAdmin BIT
AS
    UPDATE dbo.pvcs_Users SET IsAdmin = @IsAdmin WHERE Username = @Username;
GO
