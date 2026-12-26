-- A deleted account must never keep a usable session, however it was deleted.
CREATE OR ALTER TRIGGER dbo.pvcs_Users_DeleteSessions ON dbo.pvcs_Users
AFTER DELETE
AS
BEGIN
    SET NOCOUNT ON;
    DELETE s FROM dbo.pvcs_Sessions s INNER JOIN deleted d ON d.Username = s.Username;
END;
GO
