CREATE OR ALTER PROCEDURE dbo.pvcs_User_List
AS
    SELECT Username, PasswordHash, IsAdmin FROM dbo.pvcs_Users ORDER BY Username;
GO
