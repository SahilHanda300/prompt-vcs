CREATE OR ALTER PROCEDURE dbo.pvcs_Session_Insert
    @Token NVARCHAR(128), @Username NVARCHAR(256), @IsAdmin BIT, @ExpiresAtUtc DATETIME2(7)
AS
    INSERT INTO dbo.pvcs_Sessions (Token, Username, IsAdmin, ExpiresAtUtc) VALUES (@Token, @Username, @IsAdmin, @ExpiresAtUtc);
GO
