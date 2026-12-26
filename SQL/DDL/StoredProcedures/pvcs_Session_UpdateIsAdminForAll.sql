CREATE OR ALTER PROCEDURE dbo.pvcs_Session_UpdateIsAdminForAll
    @Username NVARCHAR(256), @IsAdmin BIT
AS
    UPDATE dbo.pvcs_Sessions SET IsAdmin = @IsAdmin WHERE Username = @Username;
GO
