-- One row per prompt, for browsing the database in SSMS. The app does not read it.
CREATE OR ALTER VIEW dbo.pvcs_PromptSummary
AS
SELECT p.PromptId, p.Name, p.Owner, p.IsFavorite, p.ProdVersion,
       (SELECT COUNT(*) FROM dbo.pvcs_PromptVersions v WHERE v.PromptId = p.PromptId) AS VersionCount,
       b.BuildVersion AS LatestBuildVersion, b.Status AS LatestBuildStatus, b.BuiltAt AS LatestBuiltAt
FROM dbo.pvcs_Prompts p
OUTER APPLY (SELECT TOP (1) BuildVersion, Status, BuiltAt FROM dbo.pvcs_Builds x WHERE x.PromptId = p.PromptId ORDER BY x.Seq DESC) b;
GO
