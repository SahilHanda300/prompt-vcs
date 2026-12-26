# PromptVCS

Version control for prompts that turns each prompt into a working website.

You submit a prompt such as *"a landing page for a coffee shop"* or *"a
scientific calculator"*. PromptVCS saves it as a version, checks it, and
publishes a self-contained site or app generated from it. Every later edit
becomes a new version that you can compare or roll back.

It runs entirely on your own Windows machine, with SQL Server for storage and
[Claude Code](https://claude.com/claude-code) for generation.

## Contents

- [Quick start](#quick-start)
- [Using a different SQL Server](#using-a-different-sql-server)
- [What the app does](#what-the-app-does)
- [Using the web app](#using-the-web-app)
- [Using the command line](#using-the-command-line)
- [Database](#database)
- [Seed and cleanup scripts](#seed-and-cleanup-scripts)
- [Architecture](#architecture)
- [Configuration](#configuration)
- [Troubleshooting](#troubleshooting)

## Quick start

### 1. Install the prerequisites

| Requirement | Notes |
|---|---|
| Windows 10 or 11 | |
| [.NET 10 SDK](https://dotnet.microsoft.com/download) | Check with `dotnet --version`. |
| SQL Server 2016 SP1 or later | The free Express edition is enough. Your Windows account needs permission to create a database. |
| [Claude Code](https://claude.com/claude-code) | Run `claude` once and sign in with a Claude Pro or Max subscription. |
| Internet connection | Needed for Claude, and for the pages' styling and terminal libraries. |

`sqlcmd` or SQL Server Management Studio (SSMS) is only needed for the
[seed and cleanup scripts](#seed-and-cleanup-scripts).

### 2. Set your SQL Server name

The default is `localhost\SQLEXPRESS01`. If yours is different, see
[Using a different SQL Server](#using-a-different-sql-server).

### 3. Start

From the project folder:

```powershell
.\start.cmd
```

This builds the solution and starts the MCP server, the Runner and the web app
in one window. The database and tables are created automatically.

### 4. Open the app

| Address | What it is |
|---|---|
| <http://localhost:3000> | Web app |
| <http://localhost:5279/terminal> | Web CLI: the command line in your browser |

Register an account. **The first account registered becomes the admin.**
Passwords need at least 8 characters, with both letters and numbers.

To stop everything, press `Ctrl+C` or close the window.

## Using a different SQL Server

The server name is set in **one place**,
[`mcp-server/appsettings.json`](mcp-server/appsettings.json):

```json
"ConnectionStrings": {
  "PromptVcs": "Server=localhost\\SQLEXPRESS01;Database=PROMPT_VCS;Integrated Security=true;TrustServerCertificate=true"
}
```

Change the `Server=` part. In JSON the backslash is written twice (`\\`).

| Your installation | `Server=` value in the file |
|---|---|
| Named instance `SQLEXPRESS01` (default) | `localhost\\SQLEXPRESS01` |
| Named instance `SQLEXPRESS02` | `localhost\\SQLEXPRESS02` |
| Standard Express install | `localhost\\SQLEXPRESS` |
| Default (unnamed) instance | `localhost` |

To see which instances you have and whether they are running:

```powershell
Get-Service 'MSSQL*'
```

A service called `MSSQL$SQLEXPRESS02` is the instance `localhost\SQLEXPRESS02`;
a service called `MSSQLSERVER` is the default instance, `localhost`.

Restart PromptVCS after changing the file. The commands in this README use
`localhost\SQLEXPRESS01`, so replace it with your own name (in commands the
backslash is written once).

## What the app does

### The pipeline

Each submission runs through three stages with no manual steps:

1. **DEV**: the prompt is saved as a new version.
2. **QA**: the prompt is validated (not empty, at most 20,000 characters), then
   Claude screens it for content safety and feasibility.
3. **PROD**: if QA passes, the site is generated and published.

A version that fails QA stays in the history, and the previous published site
remains live.

### Generation

- **Content sites or apps**: you don't choose. Claude infers whether the prompt
  describes a site with content or a working, interactive app.
- **First build**: a content site is built as four sections in parallel; an app
  is built in one piece. A live progress bar shows each stage.
- **Edits**: Claude receives the change and the current page, and updates the
  page instead of starting again.
- **Images**: attach up to 4 reference images of 2 MB each, such as a logo.
  They apply to that submission, so attach them again on a later edit.

### Versions

- Every submission keeps its prompt text, QA result and build record.
- You can compare any two versions, both the prompt and the generated code.
- **Rollback** restores an earlier prompt as a *new* version, which runs through
  QA and generation again. History is never rewritten.

### Accounts

- Users see and manage only their own prompts.
- Admins can see all prompts, manage users, delete prompts and reset the data.
- The web app and command line share the same accounts.

### Claude usage

Generation uses your Claude subscription's limits. A first content build makes
several Claude calls. Opening a published site at `/site/<name>/` also asks
Claude to refresh it, at most once per 60 seconds per site.

## Using the web app

| Task | Where |
|---|---|
| Create a prompt | **Dashboard**: enter a name and the prompt, optionally attach images. |
| Open the generated site | The prompt's page. |
| Download the site as an HTML file | **Download code** on the prompt's page. |
| Submit a new version | The edit form on the prompt's page. |
| Compare or roll back versions | The prompt's page. |
| Rename, favorite or delete | The prompt's page. |
| Change your username or password | **Settings** (admins use **Admin**). |
| Manage users | **Admin**. |

While a site is building, keep the page open to follow the progress bar. Other
pages may wait until the build finishes.

## Using the command line

Use the **Web CLI** at <http://localhost:5279/terminal> (also linked from the web
app's top bar), or run it in a terminal while PromptVCS is running:

```powershell
dotnet run --project PromptVcs.Cli
```

In a terminal, sign in with `login <username> <password>`. A single command can
also be run directly:

```powershell
dotnet run --project PromptVcs.Cli -- ls
```

| Command | Purpose |
|---|---|
| `new <name> <prompt>` | Create a prompt |
| `edit <name> <prompt>` | Submit a new version |
| `ls` | List prompts |
| `show <name> [version]` | View a prompt or one of its versions |
| `diff <name> [v1] [v2]` | Compare versions (default: the last two) |
| `rollback <name> [version]` | Restore an earlier version |
| `dl <name> [path]` | Save the generated site to a file |
| `fav <name>` | Add or remove the favorite star |
| `mv <name> <new-name>` | Rename a prompt |
| `rm <name>` | Delete a prompt |
| `whoami`, `passwd`, `rename`, `logout` | Your account |
| `users`, `adduser`, `updateuser`, `deleteuser`, `reset` | Admin only |
| `help` | Full list and syntax |

## Database

The database is called `PROMPT_VCS`. All T-SQL is in [`SQL/`](SQL), and every
object has the `pvcs_` prefix.

```
SQL/
  DML/Tables/              table definitions
  DDL/StoredProcedures/
  DDL/Functions/
  DDL/Triggers/
  DDL/Views/
  seeds/                   test data, run by hand
  seeds/Cleanup/           run by hand
```

| Table | Holds |
|---|---|
| `pvcs_Users` | Accounts, with hashed passwords |
| `pvcs_Sessions` | Signed-in sessions (30 days) |
| `pvcs_Prompts` | Name, owner, favorite and the DEV/QA/PROD version numbers |
| `pvcs_PromptVersions` | The prompt text of each version |
| `pvcs_Attachments` | Attached images |
| `pvcs_QaCheckpoints` | QA results |
| `pvcs_Builds` | Build history |

The generated site files are not in the database. They are stored in
`mcp-server/site/`.

On every start the server creates the database if it is missing and applies the
table, procedure, function, trigger and view scripts. Tables are only created
when absent, so changing an existing table needs a manual `ALTER TABLE`.

The server keeps a copy of the prompts in memory. **Restart PromptVCS after
changing data directly in SQL.**

## Seed and cleanup scripts

### Test data

Start PromptVCS once so the tables exist, then run:

```powershell
sqlcmd -S localhost\SQLEXPRESS01 -d PROMPT_VCS -C -E -b -i SQL\seeds\pvcs_seeds.sql
```

Restart PromptVCS. This adds three sample prompts and two accounts, both with
the password `Test@1234`:

| Account | Role |
|---|---|
| `seed_admin` | Admin |
| `seed_user` | Regular user |

The sample prompts have history but no generated site. If you seed an empty
database, accounts you register afterwards are regular users.

### Cleanup

> **Warning:** cleanup deletes everything, including your own account, and
> cannot be undone. Neither script asks for confirmation.

Stop PromptVCS first. Clear the database with the command below, or open the
script in SSMS, select `PROMPT_VCS` and press F5:

```powershell
sqlcmd -S localhost\SQLEXPRESS01 -d PROMPT_VCS -C -E -b -i SQL\seeds\Cleanup\pvcs_cleanup.sql
```

Then delete the generated sites:

```powershell
.\SQL\seeds\Cleanup\pvcs_cleanup.cmd
```

## Architecture

```
  Web app (3000)        Command line / Web CLI
        \                       /
         \   MCP over HTTP     /
          v                   v
             MCP server (5279)  ------>  SQL Server
             pipeline, accounts,         mcp-server/site/
             published sites
                    |
                    |  jobs over SignalR
                    v
                  Runner  ------>  Claude Code
```

| Project | Role |
|---|---|
| `mcp-server` | ASP.NET Core server: MCP tools, accounts, storage, published sites and the Web CLI |
| `PromptVcs.Web` | Razor Pages web app; a client of the MCP server |
| `PromptVcs.Cli` | Command-line client of the MCP server |
| `PromptVcs.Runner` | The only process that runs Claude Code |
| `PromptVcs.Core` | Shared logic: pipeline, QA, publishing and sanitizing |

Built with .NET 10, the `ModelContextProtocol` packages, SignalR,
`Microsoft.Data.SqlClient`, DiffPlex and Tailwind CSS (from a CDN, so there is
no Node build step).

## Configuration

No environment variables are needed. These optional ones override the defaults:

| Variable | Used by | Purpose |
|---|---|---|
| `PROMPTVCS_SQL_CONNECTION` | Server | Replaces the connection string in `appsettings.json` |
| `PROMPTVCS_MCP_PORT` | Server | Server port, default `5279` |
| `PROMPTVCS_WEB_PORT` | Web, server, CLI | Web app port, default `3000` |
| `PROMPTVCS_MCP_URL` | Web, CLI | Server endpoint, default `http://localhost:5279/mcp` |
| `PROMPTVCS_RUNNER_HUB_URL` | Runner | Default `http://localhost:5279/runnerhub` |
| `PROMPTVCS_RUNNER_TOKEN` | Server, Runner | Optional shared secret for the Runner connection |
| `PROMPTVCS_LIVE_REFRESH_SECONDS` | Server | How often a visited site may be refreshed, default `60` |
| `PROMPTVCS_CLI_PATH` | Server | CLI DLL used by the Web CLI |
| `PROMPTVCS_SESSION_PATH` | CLI | Where the sign-in session is cached |
| `PROMPTVCS_MOCK_CLAUDE` | Runner | `1` returns canned output instead of calling Claude (testing only) |

`start.cmd` checks ports 3000 and 5279, so update it too if you change them.

## Troubleshooting

| Problem | What to do |
|---|---|
| "The MCP server did not start" | Read the error above the message. Check that SQL Server is running (`Get-Service 'MSSQL*'`) and that the server name in `appsettings.json` is correct. |
| "PromptVCS is already running" | Open <http://localhost:3000>, or close the other window first. |
| QA fails with a Claude error | Run `claude` and sign in again. Check that you haven't reached your usage limit. |
| "An Application Control policy has blocked this file" | Windows Smart App Control is blocking the unsigned build. Check it under Windows Security, App & browser control. |
| Deleted or seeded data doesn't match the app | Restart PromptVCS. |
| Build fails because a file is in use | PromptVCS is still running. Stop it, then start again. |
