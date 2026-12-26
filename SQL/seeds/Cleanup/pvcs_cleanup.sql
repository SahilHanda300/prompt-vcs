-- Deletes ALL data from the database. This cannot be undone.
-- Stop PromptVCS first, select the PROMPT_VCS database, then run.
-- Generated sites are files, not rows: run pvcs_cleanup.cmd to delete those.

-- Child tables first.
SET NOCOUNT ON;
SET XACT_ABORT ON;


DELETE FROM dbo.pvcs_Builds;
DELETE FROM dbo.pvcs_QaCheckpoints;
DELETE FROM dbo.pvcs_Attachments;
DELETE FROM dbo.pvcs_PromptVersions;
DELETE FROM dbo.pvcs_Prompts;
DELETE FROM dbo.pvcs_Sessions;
DELETE FROM dbo.pvcs_Users;
