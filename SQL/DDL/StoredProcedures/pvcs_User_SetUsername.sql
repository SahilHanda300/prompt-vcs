CREATE OR ALTER PROCEDURE dbo.pvcs_User_SetUsername
    @OldUsername NVARCHAR(256), @NewUsername NVARCHAR(256)
AS
    UPDATE dbo.pvcs_Users SET Username = @NewUsername WHERE Username = @OldUsername;
GO
