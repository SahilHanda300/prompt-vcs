-- Test data for local development. The server never runs this on its own.
--
--   sqlcmd -S localhost\SQLEXPRESS01 -d PROMPT_VCS -C -E -b -i SQL\seeds\pvcs_seeds.sql
--
-- Start PromptVCS once first (it creates the tables), and restart it after
-- running this.
-- Safe to run again: rows that already exist are left alone.
--
-- Test accounts (both use the password Test@1234):
--   seed_admin   administrator
--   seed_user    regular user
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

-- Users ----------------------------------------------------------------------
INSERT INTO dbo.pvcs_Users (Username, PasswordHash, IsAdmin)
SELECT s.Username, s.PasswordHash, s.IsAdmin
FROM (VALUES
    (N'seed_admin', N'100000.Dzl0S4dvg6ZEHSYTl/P+hQ==.ACsT2fXYH9p7hN2xpdLUsFroGrtvz4VQ5EmK/XxvL+c=', 1),
    (N'seed_user',  N'100000.uJCUrir16GSp0sCryZr61A==.OKftgX7GMZOmTqr6K+lObcsDIXMUjUmo9GxvxxFJUQs=', 0)
) AS s (Username, PasswordHash, IsAdmin)
WHERE NOT EXISTS (SELECT 1 FROM dbo.pvcs_Users u WHERE u.Username = s.Username);

-- Prompts --------------------------------------------------------------------
-- seed-coffee-shop: two versions, both passed QA, favorite.
IF NOT EXISTS (SELECT 1 FROM dbo.pvcs_Prompts WHERE PromptId = N'seed-coffee-shop')
BEGIN
    INSERT INTO dbo.pvcs_Prompts (PromptId, Name, Owner, IsFavorite, DevVersion, QaVersion, ProdVersion)
    VALUES (N'seed-coffee-shop', N'seed-coffee-shop', N'seed_user', 1, 2, 2, 2);

    INSERT INTO dbo.pvcs_PromptVersions (PromptId, Version, Content, CreatedAt) VALUES
        (N'seed-coffee-shop', 1, N'A landing page for a neighbourhood coffee shop with a menu and opening hours.', '2026-01-10T09:00:00+00:00'),
        (N'seed-coffee-shop', 2, N'A landing page for a neighbourhood coffee shop with a menu, opening hours and a map section.', '2026-01-11T14:30:00+00:00');

    INSERT INTO dbo.pvcs_QaCheckpoints
        (PromptId, Seq, Version, CheckedAt, Passed, ValidationPassed, ContentSafetyPassed, TrialGenerationPassed)
    VALUES
        (N'seed-coffee-shop', 0, 1, '2026-01-10T09:01:00+00:00', 1, 1, 1, 1),
        (N'seed-coffee-shop', 1, 2, '2026-01-11T14:31:00+00:00', 1, 1, 1, 1);

    -- Skipped builds: seed data has no generated site files.
    INSERT INTO dbo.pvcs_Builds (PromptId, Seq, BuildVersion, PromptVersion, BuiltAt, Status, Detail) VALUES
        (N'seed-coffee-shop', 0, 1, 1, '2026-01-10T09:02:00+00:00', N'Skipped', N'Seed data: no site was generated.'),
        (N'seed-coffee-shop', 1, 2, 2, '2026-01-11T14:32:00+00:00', N'Skipped', N'Seed data: no site was generated.');
END;

-- seed-todo-app: version 2 failed QA, so version 1 stays in QA and PROD.
IF NOT EXISTS (SELECT 1 FROM dbo.pvcs_Prompts WHERE PromptId = N'seed-todo-app')
BEGIN
    INSERT INTO dbo.pvcs_Prompts (PromptId, Name, Owner, IsFavorite, DevVersion, QaVersion, ProdVersion)
    VALUES (N'seed-todo-app', N'seed-todo-app', N'seed_user', 0, 2, 1, 1);

    INSERT INTO dbo.pvcs_PromptVersions (PromptId, Version, Content, CreatedAt) VALUES
        (N'seed-todo-app', 1, N'A to-do list app where tasks can be added, completed and removed.', '2026-02-03T10:00:00+00:00'),
        (N'seed-todo-app', 2, N'todo', '2026-02-04T16:45:00+00:00');

    INSERT INTO dbo.pvcs_QaCheckpoints
        (PromptId, Seq, Version, CheckedAt, Passed, ValidationPassed, ValidationDetail, ContentSafetyPassed, TrialGenerationPassed)
    VALUES
        (N'seed-todo-app', 0, 1, '2026-02-03T10:01:00+00:00', 1, 1, NULL, 1, 1),
        (N'seed-todo-app', 1, 2, '2026-02-04T16:46:00+00:00', 0, 0, N'Seed data: example of a failed validation.', 0, 0);

    INSERT INTO dbo.pvcs_Builds (PromptId, Seq, BuildVersion, PromptVersion, BuiltAt, Status, Detail) VALUES
        (N'seed-todo-app', 0, 1, 1, '2026-02-03T10:02:00+00:00', N'Skipped', N'Seed data: no site was generated.');
END;

-- seed-portfolio: owned by the admin, to check that users only see their own.
IF NOT EXISTS (SELECT 1 FROM dbo.pvcs_Prompts WHERE PromptId = N'seed-portfolio')
BEGIN
    INSERT INTO dbo.pvcs_Prompts (PromptId, Name, Owner, IsFavorite, DevVersion, QaVersion, ProdVersion)
    VALUES (N'seed-portfolio', N'seed-portfolio', N'seed_admin', 0, 1, 1, 1);

    INSERT INTO dbo.pvcs_PromptVersions (PromptId, Version, Content, CreatedAt) VALUES
        (N'seed-portfolio', 1, N'A personal portfolio site for a photographer with a gallery and a contact section.', '2026-03-15T08:20:00+00:00');

    INSERT INTO dbo.pvcs_QaCheckpoints
        (PromptId, Seq, Version, CheckedAt, Passed, ValidationPassed, ContentSafetyPassed, TrialGenerationPassed)
    VALUES
        (N'seed-portfolio', 0, 1, '2026-03-15T08:21:00+00:00', 1, 1, 1, 1);

    INSERT INTO dbo.pvcs_Builds (PromptId, Seq, BuildVersion, PromptVersion, BuiltAt, Status, Detail) VALUES
        (N'seed-portfolio', 0, 1, 1, '2026-03-15T08:22:00+00:00', N'Skipped', N'Seed data: no site was generated.');
END;

COMMIT TRANSACTION;

SELECT PromptId, Owner, VersionCount, ProdVersion, LatestBuildStatus
FROM dbo.pvcs_PromptSummary
WHERE Owner IN (N'seed_admin', N'seed_user')
ORDER BY PromptId;
