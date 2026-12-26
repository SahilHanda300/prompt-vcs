CREATE OR ALTER PROCEDURE dbo.pvcs_User_Insert
    @Username NVARCHAR(256), @PasswordHash NVARCHAR(512), @IsAdmin BIT
AS
    INSERT INTO dbo.pvcs_Users (Username, PasswordHash, IsAdmin) VALUES (@Username, @PasswordHash, @IsAdmin);
GO
