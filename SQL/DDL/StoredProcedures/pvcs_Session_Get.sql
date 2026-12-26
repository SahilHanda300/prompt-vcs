CREATE OR ALTER PROCEDURE dbo.pvcs_Session_Get
    @Token NVARCHAR(128)
AS
    SELECT Token, Username, IsAdmin, ExpiresAtUtc FROM dbo.pvcs_Sessions WHERE Token = @Token;
GO
