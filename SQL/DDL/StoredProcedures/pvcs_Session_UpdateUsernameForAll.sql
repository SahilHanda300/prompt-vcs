CREATE OR ALTER PROCEDURE dbo.pvcs_Session_UpdateUsernameForAll
    @OldUsername NVARCHAR(256), @NewUsername NVARCHAR(256)
AS
    UPDATE dbo.pvcs_Sessions SET Username = @NewUsername WHERE Username = @OldUsername;
GO
