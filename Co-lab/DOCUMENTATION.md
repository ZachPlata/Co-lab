# Co-LAB documentation

Co-LAB is a Windows desktop application for peer-to-peer skill bartering among University of the East students. Students list skills they can teach or help with, browse listings from other students, and propose direct skill-for-skill exchanges without money. Access is restricted to `@ue.edu.ph` email addresses, and administrators verify student accounts, manage skill categories, moderate listings, and handle incident reports.

## Tech stack and requirements

- Framework: .NET 10.0 (`net10.0-windows`) with Windows Forms
- Language: C# with nullable reference types enabled
- Database: MySQL / MariaDB via XAMPP (`db_colab`)
- Database driver: `MySql.Data` 26.10.0

## Local setup

1. Start Apache and MySQL in XAMPP.
2. Open phpMyAdmin and import `schema.sql`. This creates `db_colab` with all nine tables, default skill categories, the Terms of Service text, sample skills, and five test accounts.
3. Check the connection string in `DatabaseHelper.cs` if your MySQL server uses a password or a non-default host. By default it connects to `server=localhost; database=db_colab; uid=root`.
4. Build and run `Co-lab.csproj` from Visual Studio or with `dotnet run`.

On startup, `Program.cs` calls `DatabaseHelper.EnsureSchema()`. If you are running against an older local copy of `db_colab`, that method creates `tbl_blocked_students` if it is missing, adds `'Withdrawn'` to `tbl_traderequests.Status`, and converts any legacy `'Under Review'` skill rows to `'Flagged'`.

### Seeded test accounts

All five accounts in `schema.sql` use the password `12345678` (stored as salted PBKDF2-HMAC-SHA256) and the security answer `dog`:

| Name | Email | Role |
| --- | --- | --- |
| Zach Plata | `plata.zachbenedict@ue.edu.ph` | Student |
| Trowa Bugarin | `bugarin.trowabarton@ue.edu.ph` | Student |
| Gabs Katipunan | `katipunan.karisgabriel@ue.edu.ph` | Student |
| Andrei Sarmiento | `sarmiento.andrei@ue.edu.ph` | Student |
| Miguel Borja | `borja.miguelantonio@ue.edu.ph` | Admin |

## Project layout

Root files handle startup, database access, security, and shared UI utilities:

- `Program.cs`: runs the main login-to-portal loop. When a user signs out of `StudentMainForm` or `AdminMainForm`, control loops back to `LoginForm`. Closing the main window exits the app and clears the active session.
- `DatabaseHelper.cs`: holds the MySQL connection string and runs startup schema checks.
- `AuthHelper.cs`: hashes passwords with PBKDF2-HMAC-SHA256 (16-byte random salt, 32-byte hash, 100,000 iterations) and verifies hashes in constant time. Legacy plaintext passwords are migrated to PBKDF2 on successful login.
- `UserSession.cs`: stores the signed-in user's state and runs the 5-second session heartbeat.
- `ModerationHelper.cs`: executes transactional admin blacklisting across `tbl_users`, `tbl_skills`, `tbl_traderequests`, and `tbl_reports`.
- `NotificationHelper.cs` and `NotificationPanel.cs`: create, sync, query, and display in-app notifications.
- `LoadingOverlay.cs` and `ValidationHelper.cs`: shared loading overlay and `ErrorProvider` helpers.

UI forms and user controls are split into three folders:

- `UCAuth/`: `LoginForm`, `TosDialog`, `uc_Login`, `uc_Register`, `uc_ForgotPassword`
- `UCStudents/`: `StudentMainForm`, `uc_UserDashboard`, `uc_ManageSkills`, `uc_SkillExchange`, `uc_SkillCard`, `Propose skill exchange`, `uc_TradeRequests`, `uc_IncomingRequests`, `uc_SentRequests`, `uc_RequestConfirmation`, `uc_Requestdetails`, `ReportDialog`
- `UCAdmin/`: `AdminMainForm`, `uc_AdminDashboard`, `uc_StudentLists`, `uc_StudentVerification`, `uc_SkillCategories`, `uc_ModerateListings`, `uc_ReportedStudents`, `DeclineReasonDialog`

## Authentication and session rules

`LoginForm` swaps between `uc_Login`, `uc_Register`, and `uc_ForgotPassword`.

Registration requires a full name, a `@ue.edu.ph` email address, a password of at least 8 characters, a security question and answer, and acceptance of the Terms of Service via `TosDialog`. New accounts are created with `Role = 'Student'`, `is_verified = 0`, and `VerificationStatus = 'Pending'`.

Password recovery in `uc_ForgotPassword` works in two steps. First the user enters their UE email to load their security question; next they enter the answer and a new password. Five incorrect answers lock recovery for the current session.

During sign-in, `uc_Login` rejects accounts that are blacklisted, accounts whose verification was declined, and accounts that already have an active heartbeat from another device within the last 30 seconds. On success, it generates a random `session_id`, writes `is_logged_in = 1` and `last_active = NOW()` to `tbl_users`, and opens either `StudentMainForm` or `AdminMainForm` based on `Role`.

While either portal is open, a 5-second timer calls `UserSession.Heartbeat()`. The heartbeat checks `is_blacklisted`, verifies that the database `session_id` still matches the local session, refreshes `is_verified` and `VerificationStatus`, and updates `last_active`. If an admin blacklists the student or another login invalidates the session, the form signs the user out and returns to `LoginForm`. If MySQL goes offline, a status pill appears in the header without crashing the app.

## Student portal

`StudentMainForm` has a persistent sidebar with four views (Dashboard, Skill Exchange, My Listings, Trade Requests) plus a Sign Out button and a notification bell in the header. Unverified students see a verification banner and can browse listings and build their profile bio, while publishing listings, proposing trades, and reporting listings stay disabled until an admin approves their account.

### Dashboard and profile bio (`uc_UserDashboard`)

Students maintain their personal inventory of known skills (`tbl_user_skills`) with a category and proficiency level. Known skills are separate from public marketplace listings; a student adds a skill to their bio first and publishes it later from My Listings.

The dashboard also displays four summary cards (known skills, pending incoming requests, accepted trades, outgoing requests), a quick table of pending incoming requests with Accept and Decline buttons, shortcuts to the other views, a read-only Terms of Service viewer, a button to upload a registration form or student ID (up to 5 MB, stored in `tbl_users.VerificationDocument`), and a Blocked Students dialog where traders can review and unblock students they previously blocked.

### My listings (`uc_ManageSkills`)

Verified students publish one of their known skills to `tbl_skills` by adding a desired skill in exchange, a delivery mode (`Online` or `Face-to-Face`), a meeting place or online platform, and a description. Duplicate active listings for the same known skill are blocked.

Listings remain `Active` even while trades are accepted or completed, so a student can accept multiple requests on the same listing and trade repeatedly.

From the bottom action bar, students can:

- Pause or resume a listing. This only toggles between `Active` and `Paused`. Students cannot reactivate a listing that an admin marked as `Flagged`.
- Archive a listing (`Status = 'Archived'`). Archiving hides the listing from the marketplace while keeping past trade history intact. Archiving is blocked if the listing still has any `Accepted` (ongoing) trade. When archived, any remaining `Pending` requests on that listing are automatically marked `Declined` and each requester is notified.

### Skill exchange marketplace (`uc_SkillExchange` and `uc_SkillCard`)

The marketplace loads all `Active` listings from `tbl_skills`, filtered by search keyword and category, and refreshes automatically every 4 seconds when changes occur. Listings owned by a trader who has blocked the signed-in student are hidden from that student's marketplace.

Each card reflects the signed-in student's own relationship to the listing:

- `OwnListing`: the student's own offer (cannot request or report).
- `UserPending`: the student already has a `Pending` proposal on this listing.
- `OngoingTrade`: the student currently has an `Accepted` trade on this listing.
- `Available`: open to propose a trade.

Clicking Request Trade opens `Propose skill exchange` as a modal dialog. Submitting a proposal inserts a `Pending` row into `tbl_traderequests`, sends a notification to the trader about the new proposal, sends a confirmation notification to the requester ("You have placed an ongoing trade request to [name]..."), closes the modal, and refreshes the marketplace card. Once a previous trade is `Completed`, `Declined`, or `Withdrawn`, the same student can propose again.

Clicking Report opens `ReportDialog`, writes a `Pending` incident row to `tbl_reports`, and sends a notification to admins.

### Trade requests and student blocking (`uc_TradeRequests`, `uc_IncomingRequests`, `uc_SentRequests`)

Trade Requests splits into two tabs, both auto-refreshing every 4 seconds:

1. Incoming Requests (`uc_IncomingRequests`): shows `Pending`, `Accepted`, and `Completed` proposals targeting the student's listings. For `Pending` requests, the trader can view details (`uc_Requestdetails`), Accept (after confirming in `uc_RequestConfirmation`), Decline, or Block Student. For `Accepted` trades, the trader can Mark Completed, Cancel Trade (sets status to `Declined`), or Block Student. Every status change notifies the requester.
2. Sent Requests (`uc_SentRequests`): shows all proposals sent by the student across every status (`Pending`, `Accepted`, `Declined`, `Completed`, `Withdrawn`). For `Pending` and `Accepted` requests, the requester can click Withdraw to set `Status = 'Withdrawn'` and notify the trader.

Blocking a student from Incoming Requests inserts `(BlockerUserId, BlockedUserId)` into `tbl_blocked_students`, declines all `Pending` and `Accepted` trades from that requester to the trader, and notifies the requester that the trader declined their trade. All of the trader's listings stay hidden from that requester until the trader removes them from the Blocked Students dialog on the Dashboard, at which point the trader's active listings reappear in the requester's marketplace.

## Admin portal

`AdminMainForm` has a persistent sidebar with six single-responsibility screens, a pending reports badge, a notification bell, and a Sign Out button.

### Admin dashboard (`uc_AdminDashboard`)

Shows live platform counts (total students, active skill listings, flagged skill listings, open incident reports), quick shortcuts to the other admin screens, a Swap Summary dialog, a CSV exporter for `tbl_reports`, and preview tables for pending student verifications, currently blacklisted students, declined/dismissed records, and recent reports.

### Student and user lists (`uc_StudentLists`)

Lists all registered accounts with live search by name, email, role, or status. Selecting a row lets an admin change the account's `Role` (`Student` or `Admin`), while blocking self-demotion. Account Status is read-only here so verification stays in Student Verification and blacklisting stays in Reports and Blacklist.

### Student verification (`uc_StudentVerification`)

Lists non-blacklisted student accounts, sorted with uploaded documents and `Pending` statuses first. Selecting a student previews uploaded images directly in the form (or lets the admin save and open PDF files), displays an optional verification note, and allows the admin to Approve (`is_verified = 1`, `VerificationStatus = 'Verified'`) or Decline (`is_verified = 0`, `VerificationStatus = 'Declined'`).

### Skill categories (`uc_SkillCategories`)

Provides create, update, and delete controls for `tbl_categories`, which populates the category dropdowns across the Student Portal.

### Moderate listings (`uc_ModerateListings`)

Displays all rows from `tbl_skills` with search and status filtering (`All Statuses`, `Active`, `Paused`, `Flagged`, `Archived`). Admins can Approve/Set Active (`Status = 'Active'`), Flag as Suspicious (`Status = 'Flagged'`), or permanently Delete a listing from the database.

### Reports and blacklist (`uc_ReportedStudents`)

Displays incident reports from `tbl_reports` with live refresh and search. Selecting a report shows the reported student, reporter, date, status, and reason. Admins can:

- Dismiss a pending report (`Status = 'Dismissed'`).
- Blacklist the reported student via `ModerationHelper.BlacklistStudent()`. In one transaction, this sets `is_blacklisted = 1`, records `BanReason`, clears `is_logged_in` and `session_id`, pauses all of the student's `Active` listings, declines all of their `Pending` and `Accepted` trade requests, marks the report `Reviewed`, and notifies affected trade partners. Admin accounts are protected from blacklisting.
- Unblacklist a blacklisted student, restoring login access and marking the report `Dismissed` while leaving previously paused listings paused for review.

## Program flow

### Login and registration flow

```mermaid
stateDiagram-v2
    state "Login Screen" as Login
    state "Register Screen" as Register
    state "Forgot Password" as ForgotPassword
    state "Terms of Service Dialog" as TosDialog
    state "Student Portal" as StudentPortal
    state "Admin Portal" as AdminPortal

    [*] --> Login : App launch
    Login --> Login : Invalid credentials / Blacklisted / Declined / Active elsewhere
    Login --> Register : Click Sign up
    Register --> Login : Registered / Back to login
    Login --> ForgotPassword : Click Forgot password
    ForgotPassword --> Login : Reset done / Back to login

    Login --> TosDialog : View TOS (read-only)
    TosDialog --> Login : Close
    Register --> TosDialog : Read & accept TOS
    TosDialog --> Register : Accept / Close

    Login --> StudentPortal : Student login
    StudentPortal --> Login : Sign out / Session invalidated
    Login --> AdminPortal : Admin login
    AdminPortal --> Login : Sign out / Session invalidated
    Login --> [*] : Close window
```

### Student portal navigation

`StudentMainForm` keeps its sidebar visible on every screen, so a student can switch directly between Dashboard, My Listings, Skill Exchange, and Trade Requests, or sign out from any view.

```mermaid
stateDiagram-v2
    state "Student Portal (Persistent Sidebar)" as Portal {
        state "Dashboard, Bio & Blocked Students" as Dashboard
        state "My Listings" as MyListings
        state "Skill Exchange (Hides Blocked Traders)" as SkillExchange
        state "Trade Requests (Incoming / Sent)" as TradeRequests
        state "Terms Dialog" as TosDialog
        state "Propose Trade Dialog" as ProposeTrade
        state "Report Dialog" as ReportDialog
        state "Request Confirmation / Details" as ReqModal

        [*] --> Dashboard

        Dashboard --> MyListings : Sidebar / Shortcut
        MyListings --> Dashboard : Sidebar
        Dashboard --> SkillExchange : Sidebar / Shortcut
        SkillExchange --> Dashboard : Sidebar
        Dashboard --> TradeRequests : Sidebar / Shortcut
        TradeRequests --> Dashboard : Sidebar
        SkillExchange --> TradeRequests : Sidebar
        TradeRequests --> SkillExchange : Sidebar
        MyListings --> SkillExchange : Sidebar
        SkillExchange --> MyListings : Sidebar

        Dashboard --> TosDialog : Read guidelines
        TosDialog --> Dashboard : Close

        SkillExchange --> ProposeTrade : Click Request Trade
        ProposeTrade --> SkillExchange : Proposal sent (notifies both) / Cancel

        SkillExchange --> ReportDialog : Click Report
        ReportDialog --> SkillExchange : Report sent / Cancel

        TradeRequests --> ReqModal : Accept / View Details
        ReqModal --> TradeRequests : Confirm / Close
    }

    [*] --> Portal : Student login
    Portal --> [*] : Sign out / Suspended / Session ended
```

### Admin portal navigation

`AdminMainForm` also keeps its sidebar visible across all six screens.

```mermaid
stateDiagram-v2
    state "Admin Portal (Persistent Sidebar)" as AdminPortal {
        state "Admin Dashboard (Counts Flagged Listings)" as AdminDashboard
        state "Student & User Lists (Roles Only)" as StudentLists
        state "Student Verification" as StudentVerification
        state "Skill Categories" as SkillCategories
        state "Moderate Listings" as ModerateListings
        state "Reports & Blacklist" as ReportedStudents

        [*] --> AdminDashboard

        AdminDashboard --> StudentLists : Sidebar / Shortcut
        StudentLists --> AdminDashboard : Sidebar
        AdminDashboard --> StudentVerification : Sidebar
        StudentVerification --> AdminDashboard : Sidebar
        AdminDashboard --> SkillCategories : Sidebar / Shortcut
        SkillCategories --> AdminDashboard : Sidebar
        AdminDashboard --> ModerateListings : Sidebar / Shortcut
        ModerateListings --> AdminDashboard : Sidebar
        AdminDashboard --> ReportedStudents : Sidebar / Shortcut / Notification
        ReportedStudents --> AdminDashboard : Sidebar
    }

    [*] --> AdminPortal : Admin login
    AdminPortal --> [*] : Sign out / Session ended
```

### Trade request lifecycle

Every transition writes a notification for the other party, and sending a proposal notifies both the trader and the requester.

```mermaid
stateDiagram-v2
    state "Pending" as Pending
    state "Accepted" as Accepted
    state "Declined" as Declined
    state "Completed" as Completed
    state "Withdrawn" as Withdrawn

    [*] --> Pending : Send proposal (notifies trader & requester)

    Pending --> Accepted : Recipient accepts (notifies requester)
    Pending --> Declined : Recipient declines / Listing archived / Trader blocks / Admin blacklists (notifies requester)
    Pending --> Withdrawn : Requester cancels (notifies trader)

    Accepted --> Completed : Recipient marks completed (notifies requester)
    Accepted --> Declined : Recipient cancels / Trader blocks / Admin blacklists (notifies requester)
    Accepted --> Withdrawn : Requester cancels (notifies trader)

    Completed --> [*]
    Declined --> [*]
    Withdrawn --> [*]
```

### Skill listing and moderation lifecycle

Accepting or completing a trade leaves the listing `Active` so other students can keep requesting it. Students can pause, resume, or archive their own listings, while only admins can flag, approve a flagged listing, or permanently delete a row.

```mermaid
stateDiagram-v2
    state "Active" as Active
    state "Paused" as Paused
    state "Flagged" as Flagged
    state "Archived" as Archived
    state "Deleted by Admin" as Deleted

    [*] --> Active : Student publishes skill

    Active --> Active : Trade accepted or completed (reusable)
    Active --> Paused : Student pauses / Admin blacklists student
    Paused --> Active : Student resumes / Admin approves

    Active --> Archived : Student archives (declines Pending)
    Paused --> Archived : Student archives (declines Pending)

    Active --> Flagged : Admin flags
    Paused --> Flagged : Admin flags
    Flagged --> Active : Admin approves

    Active --> Deleted : Admin deletes
    Paused --> Deleted : Admin deletes
    Flagged --> Deleted : Admin deletes

    Archived --> [*]
    Deleted --> [*]
```

## Database tables

`db_colab` contains nine InnoDB tables (`utf8mb4_unicode_ci`):

| Table | Purpose | Main status values |
| --- | --- | --- |
| `tbl_users` | Accounts, roles, PBKDF2 passwords, verification docs, blacklist flags, session tracking | `Role`: `Student`, `Admin`; `VerificationStatus`: `Pending`, `Verified`, `Declined` |
| `tbl_categories` | Admin-managed skill categories | None |
| `tbl_user_skills` | Private profile inventory of skills a student knows | `ProficiencyLevel`: `Beginner`, `Intermediate`, `Advanced`, `Expert` |
| `tbl_skills` | Public marketplace skill listings | `Status`: `Active`, `Paused`, `Flagged`, `Archived` |
| `tbl_traderequests` | Trade proposals between students | `Status`: `Pending`, `Accepted`, `Declined`, `Completed`, `Withdrawn` |
| `tbl_reports` | Student-submitted listing and user reports | `Status`: `Pending`, `Reviewed`, `Dismissed` |
| `tbl_notifications` | In-app notifications for students and admins | `IsRead`: `0`, `1` |
| `tbl_tos` | Read-only Terms of Service text shown in `TosDialog` | None |
| `tbl_blocked_students` | Student-to-student marketplace block relationships | Unique pair `(BlockerUserId, BlockedUserId)` |
