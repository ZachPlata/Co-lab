# Co-LAB Reliability, Validation, Layout & UX Improvement Plan

This plan defines the step-by-step engineering roadmap to make **Co-LAB** bug-free, error-resilient, cleanly laid out in locked `Maximized` mode, and equipped with standardized WinForms `ErrorProvider` validation—while preserving Co-LAB's dark-emerald branding and familiar ADO.NET / WinForms coding patterns.

---

## Core Architectural & Style Decisions

1. **Familiar WinForms & MySQL Patterns (Template-Aligned)**
   - **Database access**: Every query uses `DatabaseHelper.GetConnection()` with explicit `MySqlConnection`, `MySqlCommand`, `DataSet`, `MySqlDataAdapter`, and `MySqlDataReader` (matching the existing `activity` / `WinFormsApp1` style), wrapped in `using` blocks and `try / catch` with parameterized `@parameters` (no string concatenation in SQL).
   - **Validation**: Every input form uses a WinForms `ErrorProvider` (`errorProvider1`) with `errorProvider1.SetError(control, "...")` and `errorProvider1.Clear()` (or `SetError(control, "")` per field), paired with `NeverBlink` and safe `IconPadding` so icons never overlap buttons or labels.
2. **Windowing & Scaling**
   - `AutoScaleMode = AutoScaleMode.None` across **all** Forms and UserControls so WinForms never distorts sizes or positions across different Windows DPI settings.
   - `StudentMainForm` and `AdminMainForm` are locked in `FormWindowState.Maximized` (`FormBorderStyle = FixedSingle`, `MaximizeBox = false`, plus `WndProc` blocking `SC_RESTORE` / `SC_MOVE` / `SC_SIZE`) so panels never shift or un-maximize. Users can still Minimize (`_`) and Close (`✕`).
   - `LoginForm` (`900×600`) and modal dialogs (`TosDialog`, `Propose_skill_exchange`, `uc_RequestConfirmation`, `uc_Requestdetails`, and the new `ReportDialog`) remain fixed-size and centered.
3. **Dark-Emerald Palette**
   - Primary Canvas: `RGB(14, 20, 16)` | Card/Surface: `RGB(20, 28, 23)` / `RGB(24, 34, 27)` | Sidebar: `RGB(12, 17, 14)` | Accent Green: `RGB(74, 222, 128)` / `RGB(46, 125, 70)` | Danger Red: `RGB(239, 68, 68)` / `RGB(185, 28, 28)` | Warning Amber: `RGB(234, 179, 8)`.

---

## Phase 1: Crash Protection, Database Centralization & Schema Hardening

### 1.1 Global Exception Handling ([Program.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/Program.cs))
- Register `Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException)`, `Application.ThreadException`, and `AppDomain.CurrentDomain.UnhandledException`.
- On unhandled exceptions:
  - Write full exception details + timestamp to a local log file (`%LocalAppData%\Co-LAB\logs\error.log`).
  - Show a clean, non-technical `MessageBox` (*"Something went wrong. Please try again or restart Co-LAB."*).
  - Never expose raw stack traces or SQL errors to students.

### 1.2 Centralized DB & Optional Config ([DatabaseHelper.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/DatabaseHelper.cs))
- Replace all 30+ hardcoded `"server=localhost; database=db_colab; uid=root"` strings across `StudentMainForm`, `AdminMainForm`, `UserSession`, `NotificationHelper`, `TosDialog`, `UCAuth/*`, `UCStudents/*`, and `UCAdmin/*` with `DatabaseHelper.GetConnection()`.
- Load connection string from an optional `appsettings.json` next to the executable, automatically falling back to `"server=localhost; database=db_colab; uid=root"` if absent so default XAMPP setups work zero-config.
- Add `DatabaseHelper.LogError(string context, Exception ex)` for consistent local diagnostics instead of silent `catch { }`.

### 1.3 Schema & Runtime Migration Alignment ([schema.sql](file:///D:/Github%20Projects/Co-lab/Co-lab/schema.sql))
- Ensure `tbl_users` supports verification tracking:
  - Update `is_verified` or add `VerificationStatus ENUM('Pending', 'Verified', 'Declined') DEFAULT 'Pending'` (keeping `is_verified` synced for backward compatibility) and `VerificationNote VARCHAR(255) DEFAULT NULL`.
- Ensure `tbl_categories` includes `Description TEXT DEFAULT NULL` directly in `schema.sql` (removing ad-hoc `ALTER TABLE` calls from UI load events).
- Ensure `tbl_reports` includes `ReportedUserId INT DEFAULT NULL` and `ReporterName VARCHAR(100) DEFAULT NULL` directly in `schema.sql` so real reporter names are recorded instead of hardcoded `'Student Peer'`.

**Acceptance Criteria:**
- Zero hardcoded connection strings outside `DatabaseHelper.cs`.
- Unhandled UI/background exceptions log to disk and show a friendly dialog instead of crashing the process.

---

## Phase 2: Logic, Security & Data-Integrity Bug Fixes

### 2.1 Soft-Gate Unverified Student Accounts ([uc_Login.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/UCAuth/uc_Login.cs), [StudentMainForm.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/StudentMainForm.cs), [uc_ManageSkills.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/UCStudents/uc_ManageSkills.cs), [uc_SkillExchange.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/UCStudents/uc_SkillExchange.cs))
- Store `IsVerified` and `VerificationStatus` in `UserSession` upon login.
- If `VerificationStatus == "Declined"`, block login in `uc_Login` with a clear message (showing `VerificationNote` if provided).
- If `is_verified == 0` (`Pending`):
  - Allow login and profile skill setup (`uc_UserDashboard`).
  - Show a persistent, non-intrusive amber status banner in `StudentMainForm`: *"Account Pending Admin Verification — You can browse and set up your skills, but publishing listings and proposing trades are disabled until approved."*
  - Disable `btnPublishListing`, `Request Trade`, and `Report` actions with a clear tooltip/notice until verified.

### 2.2 Blacklisting Side-Effects & Live Session Enforcement ([uc_ReportedStudents.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/UCAdmin/uc_ReportedStudents.cs), [uc_AdminDashboard.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/UCAdmin/uc_AdminDashboard.cs), [UserSession.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/UserSession.cs), [StudentMainForm.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/StudentMainForm.cs))
- Wrap blacklisting in a single `MySqlTransaction`:
  1. Set `tbl_users.is_blacklisted = 1`, `BanReason = @reason`, `is_logged_in = 0`, `session_id = NULL`.
  2. Set all `'Active'` listings of that user in `tbl_skills` to `'Paused'`.
  3. Set all `'Pending'` incoming/outgoing trade requests involving that user in `tbl_traderequests` to `'Declined'` and notify affected counterparties via `NotificationHelper`.
  4. Mark the report `'Reviewed'`.
- Protect Admin accounts: block reporting or blacklisting any user with `Role = 'Admin'`.
- Unbanning rule: setting `is_blacklisted = 0` restores login access while keeping their previously suspended listings `'Paused'` so they manually review and re-activate them.
- Live session validation: update `UserSession.Heartbeat()` to query `is_blacklisted` and `session_id` from `tbl_users`. If the account is blacklisted or `session_id` no longer matches, immediately stop timers, show a suspension/session-ended notice, set `UserSession.SignedOut = true`, and return to `LoginForm`.

### 2.3 Remove Fake Fallback Data ([uc_ReportedStudents.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/UCAdmin/uc_ReportedStudents.cs))
- Delete `_sampleReports` completely.
- When `tbl_reports` has 0 rows, display a clean empty-state label (*"No incident reports found."*).
- When the database is unreachable, display an offline notice rather than fake rows that could accidentally trigger real DB blacklists.

### 2.4 Admin Verification Decline & Fix *"Declined Students"* Panel ([uc_AdminDashboard.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/UCAdmin/uc_AdminDashboard.cs))
- Add a `✗ Decline` button column (`colPendingDecline`) alongside `✓ Approve` in `dgv_PendingStudentVerification` (prompting for an optional reason before declining).
- Fix `LoadDeclinedStudents()` SQL query: remove the `UNION ALL` against `tbl_traderequests` so `dgv_DeclineStudent` **only** shows declined student verifications (`VerificationStatus = 'Declined'`) and dismissed incident reports (`tbl_reports.Status = 'Dismissed'`).

### 2.5 Category Referential Integrity ([uc_SkillCategories.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/UCAdmin/uc_SkillCategories.cs), [uc_UserDashboard.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/UCStudents/uc_UserDashboard.cs))
- Load `cmbCategory` in `uc_UserDashboard` live from `tbl_categories` (removing the hardcoded Designer list).
- On category rename in `uc_SkillCategories`, update `tbl_categories`, `tbl_skills`, **and** `tbl_user_skills` inside one `MySqlTransaction`.
- On category delete, check both `tbl_skills` and `tbl_user_skills`: if any records reference the category, block deletion and show a clear warning explaining how many skills/listings use it.

### 2.6 Non-Blocking Background Timer Resilience ([StudentMainForm.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/StudentMainForm.cs), [AdminMainForm.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/AdminMainForm.cs), Dashboard & Request UCs)
- Background refresh timers (`4s` / `5s`) must never throw unhandled exceptions or pop up modal `MessageBox`es on transient MySQL disconnects.
- If a heartbeat/poll fails with `MySqlException`, show a subtle non-blocking header pill (`"⚠️ Database Disconnected — Retrying..."`) and automatically hide it when connectivity returns.

**Acceptance Criteria:**
- Unverified students see the pending banner and cannot publish/propose/report; declined students cannot log in.
- Blacklisting a student pauses their listings, declines pending requests, and kicks out any active session within 5 seconds.
- No fake `_sampleReports` exist; `dgv_DeclineStudent` never shows peer trade rejections.
- Category renames sync across both `tbl_skills` and `tbl_user_skills`; in-use categories cannot be deleted.

---

## Phase 3: Standardized `ErrorProvider` & Input Validation

### 3.1 Shared `ValidationHelper` Utility (New: `ValidationHelper.cs`)
- Provide a clean, reusable helper for configuring `errorProvider1` on any Form/UserControl:
  - `BlinkStyle = ErrorBlinkStyle.NeverBlink`
  - `IconPadding = 6`
  - `SetError(Control ctrl, string message)` / `ClearAll(ErrorProvider ep)`
- Follow the `Form1.cs` template pattern so code remains easy to read:
  - Validate on field change/leave (`TextChanged` / `SelectedIndexChanged` / `Validating`) after user interaction, and validate all fields on Submit, focusing the first invalid control.

### 3.2 Form-by-Form `ErrorProvider` Coverage
| Screen / Control | `ErrorProvider` Rules & Placement |
|---|---|
| `uc_Login` | Attach `errorProvider1` to `txtEmail` and `pnlPasswordWrapper` (so icon clears `👁` button), paired with existing inline `lblEmailError` / `lblPasswordError`. |
| `uc_Register` | Attach `errorProvider1` to `txtFullName`, `txtEmail`, `pnlPassword`, `pnlConfirmPassword`, `cmbSecurityQuestion`, `txtSecurityAnswer`, and `pnlTos` alongside inline labels. |
| `uc_ForgotPassword` | Attach `errorProvider1` to `txtEmail` (Step 1) and `txtAnswer`, `pnlNewPassword`, `pnlConfirmPassword` (Step 2). |
| `uc_UserDashboard` | Replace `MessageBox` validation on `btnAddSkill_Click` with `errorProvider1` on `txtSkillName` (required, `2–100` chars, no duplicate skill name in user's bio), `cmbCategory`, and `cmbProficiency`. |
| `uc_ManageSkills` | Replace `MessageBox` validation on `btnPublishListing_Click` with `errorProvider1` on `cmbKnownSkills` (must not be placeholder; no duplicate active listing for same `UserSkillId`), `txtDesiredSkill` (`2–150` chars), `txtLocation` (`3–150` chars), and `txtDescription` (`10–500` chars). |
| `Propose_skill_exchange` | Replace `MessageBox` validation on `btnSendRequest_Click` with `errorProvider1` on `cmbReturnSkill` (valid known skill required), `txtLocation` (`3–150` chars), and `txtNotes` (max `500` chars). |
| `uc_SkillCategories` | Replace `MessageBox` validation on `btnAddCategory_Click` / `btnUpdate_Click` with `errorProvider1` on `txtCategoryName` (required, `3–100` chars, unique check) and `txtDescription` (max `300` chars). |
| `ReportDialog` (New) | Replace `Interaction.InputBox` with a themed modal form using `errorProvider1` on `txtReason` (required, `10–500` chars). |

**Acceptance Criteria:**
- Zero validation `MessageBox.Show(...)` calls remain for missing/invalid form fields.
- Every `ErrorProvider` icon has `>= 24px` right-hand clearance and never overlaps `👁` buttons, adjacent labels, or borders.

---

## Phase 4: Fixed Dimensions, Locked Maximized Layouts & Overlap Fixes

### 4.1 Lock `AutoScaleMode.None` & Window States
- Set `AutoScaleMode = AutoScaleMode.None` in every `.Designer.cs` file.
- **Main Portals (`StudentMainForm`, `AdminMainForm`)**:
  - Set `WindowState = FormWindowState.Maximized`, `FormBorderStyle = FormBorderStyle.FixedSingle`, `MaximizeBox = false`.
  - Override `WndProc` to ignore `WM_SYSCOMMAND` `SC_RESTORE` (`0xF120`), `SC_MOVE` (`0xF010`), and `SC_SIZE` (`0xF000`) so the window stays permanently maximized and immovable.
- **Login & Modal Dialogs**:
  - Keep `LoginForm` (`900×600`, `FixedSingle`, `CenterScreen`) and all modal dialogs (`TosDialog`, `Propose_skill_exchange`, `uc_RequestConfirmation`, `uc_Requestdetails`, `ReportDialog`) at fixed pixel dimensions centered on screen/parent.

### 4.2 Fix Specific Overlaps & Misplaced Controls
1. **`StudentMainForm`**:
   - Remove unused `content_studpan` `FlowLayoutPanel` from `panelContent`.
   - Use a right-aligned `FlowLayoutPanel` or explicit right-to-left positioning in `pnlHeader` for `lblWelcome` and `btnNotificationBell` (plus `AutoEllipsis = true` + `MaximumSize` on `lblWelcome`) so long student names never collide with the bell button.
   - Ensure `_notificationPanel` positions cleanly below `btnNotificationBell` and stays within form bounds.
2. **`AdminMainForm`**:
   - Fix sidebar `pnlNavIndicator` z-order by calling `pnlNavIndicator.BringToFront()` in `SetActiveButton` so `DockStyle.Top` buttons never cover the green active indicator bar.
   - Display the logged-in Admin's actual name (`$"🛡️ {UserSession.FullName}"`) in `lblAdminProfile` with safe right-alignment away from `btnNotificationBell`.
3. **`uc_UserDashboard`**:
   - Fix `lblIncomingTitle` / `lblIncomingSub` and `lblMySkillsTitle` / `lblMySkillsSub` positions (stack subtitle cleanly below title or dock/flow them so they never overlap).
   - Anchor/align `pnlUserBadge` to the right margin in `uc_UserDashboard_Resize`.
   - Adjust `pnlIncoming` and `pnlMySkills` heights dynamically on load/resize to fill down to the bottom padding cleanly in `Maximized` mode, and reserve `24px` right margin beside `txtSkillName`/`cmbCategory` for `ErrorProvider` icons.
4. **`uc_ManageSkills`**:
   - In `pnlCreateOffer`, lay out the 4 top-row fields (`cmbKnownSkills`, `txtDesiredSkill`, `cmbDeliveryMode`, `txtLocation`) with explicit proportional widths and `26px` horizontal gaps so `ErrorProvider` icons fit cleanly without colliding with neighboring controls in `Maximized` mode.
5. **`uc_SkillCard` & `uc_SkillExchange`**:
   - Hide `btnReport` (`🚩 Report`) when `CurrentState == CardTradeState.OwnListing`.
   - Ensure `lblOngoingBadge` and `lblDeliveryMode` never overlap `lblCategoryBadge` on narrow/long category names (`MaximumSize` + `AutoEllipsis`).
6. **`Propose_skill_exchange`, `uc_RequestConfirmation`, `uc_Requestdetails`**:
   - Remove the hardcoded `"★ 5.0"` `lblRating` badge (ratings are not part of `schema.sql`).
   - Fix `txtLocation` in `Propose_skill_exchange`: move the `"e.g., UE Manila Library..."` text from `.Text` to `.PlaceholderText` so users don't accidentally submit the example string.
   - Add `AutoEllipsis = true` and `MaximumSize` on `lblTheyOffer` / `lblTheyNeed` so long skill titles never clip past the right border.
7. **`uc_AdminDashboard`, `uc_SkillCategories`, `uc_ModerateListings`, `uc_ReportedStudents`**:
   - Verify all `pnlAdminBadge`, search bars, action toolbars, and `DataGridView` columns fill cleanly at `Maximized` dimensions with zero overlapping labels or clipped buttons.

**Acceptance Criteria:**
- Both `StudentMainForm` and `AdminMainForm` open in `Maximized` and cannot be un-maximized or dragged.
- Zero overlapping labels, buttons, badges, or `ErrorProvider` icons on any screen at `1366×768` and `1920×1080`.

---

## Phase 5: UX Polish & Verification

### 5.1 Replace Legacy `Interaction.InputBox` ([uc_SkillExchange.cs](file:///D:/Github%20Projects/Co-lab/Co-lab/UCStudents/uc_SkillExchange.cs))
- Create a fixed-size, dark-emerald `ReportDialog` (`Form`, `FixedDialog`, `CenterParent`) showing the target listing title & owner, preset quick-reason chips/dropdown + custom details `TextBox`, `ErrorProvider` validation, and `Submit Report` / `Cancel` buttons.

### 5.2 Keyboard Navigation, Anti-Double-Click & Popup Hygiene
- Set logical `TabIndex` order, `AcceptButton` (`Enter`), and `CancelButton` (`Esc`) across `LoginForm`, `uc_Register`, `uc_ForgotPassword`, `TosDialog`, `Propose_skill_exchange`, `uc_RequestConfirmation`, `uc_Requestdetails`, and `ReportDialog`.
- Disable primary action buttons (`btnLogin`, `btnRegister`, `btnPublishListing`, `btnSendRequest`, etc.) during DB operations to prevent duplicate submissions.
- Keep modal `MessageBox.Show(..., MessageBoxButtons.YesNo, ...)` only for destructive/irreversible confirmations (`Sign Out`, `Delete`, `Decline`, `Blacklist`), using clean inline status/toast feedback for routine actions.

### 5.3 End-to-End Verification Checklist
- [ ] `dotnet build` succeeds with 0 warnings and 0 errors.
- [ ] Fresh DB import of `schema.sql` works cleanly with all 5 seeded users (`12345678`).
- [ ] Auth flows: Login, Register (with `ErrorProvider` + `TosDialog`), Forgot Password (lockout after 5 failed attempts), Pending vs. Declined vs. Blacklisted login checks.
- [ ] Student flows: Pending verification banner & gating -> Admin approves -> Student adds bio skill -> Publishes listing -> Proposes trade -> Accepts/Declines/Completes trade -> Reports listing via `ReportDialog`.
- [ ] Admin flows: Approve/Decline pending students -> Verify `dgv_DeclineStudent` excludes peer trade rejections -> Rename/Delete category integrity -> Blacklist active student and verify immediate listing pause + pending trade decline + live session kickout.
- [ ] Offline resilience: Stop MySQL mid-session -> Verify header disconnect pill appears with zero crash/popup spam -> Restart MySQL and verify auto-recovery.
