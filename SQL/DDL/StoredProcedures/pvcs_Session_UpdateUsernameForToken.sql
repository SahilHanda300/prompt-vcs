CREATE OR ALTER PROCEDURE dbo.pvcs_Session_UpdateUsernameForToken
    @Token NVARCHAR(128), @NewUsername NVARCHAR(256)
AS
    UPDATE dbo.pvcs_Sessions SET Username = @NewUsername WHERE Token = @Token;
GO
