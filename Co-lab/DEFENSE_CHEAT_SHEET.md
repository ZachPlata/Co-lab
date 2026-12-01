# Co-LAB — Complete Technical & Defense Cheat Sheet

> **Purpose:** Quick-reference study guide for oral defense / professor Q&A covering database connections, SQL queries, ADO.NET code, multi-machine LAN setup, security, error handling, and database maintenance — all tied directly to the actual Co-LAB codebase.

---

## 1. System Architecture & Tech Stack (The 30-Second Pitch)

| Layer | Technology Used | Details |
| :--- | :--- | :--- |
| **Frontend / Client** | C# Windows Forms (`.NET 10.0-windows`) | Desktop app (`Co-lab.csproj`), modular `Form` + `UserControl` architecture (`UCAuth/`, `UCStudents/`, `UCAdmin/`) |
| **Database Driver** | `MySql.Data` v26.10.0 (NuGet) | Official ADO.NET connector (`MySqlConnection`, `MySqlCommand`, `MySqlDataReader`, `MySqlDataAdapter`, `MySqlTransaction`) |
| **Database Server** | MySQL / MariaDB via XAMPP | Database name: `db_colab`, Storage Engine: **InnoDB**, Charset: **`utf8mb4_unicode_ci`** |
| **Architecture** | **2-Tier Client–Server** | Multiple Windows desktop clients connect over LAN (TCP Port `3306`) to one centralized MySQL server |

**Why InnoDB instead of MyISAM?**
- Supports **Foreign Keys** (`ON DELETE CASCADE`) for referential integrity.
- Supports **ACID Transactions** (`COMMIT` / `ROLLBACK`), used when blacklisting a student.
- Uses **row-level locking** instead of table-level locking, which is better when multiple machines query the database at the same time.

**Why `utf8mb4_unicode_ci`?**
- Full 4-byte UTF-8 support (handles emojis used in notifications like `🤝`, `🚩`, `⚠️` as well as accented names). `_ci` means case-insensitive comparisons.

---

## 2. Database Connection Code (`DatabaseHelper.cs`)

### Actual Code
```csharp
public static class DatabaseHelper
{
    public static string ConnectionString = "server=localhost; database=db_colab; uid=root";

    public static MySqlConnection GetConnection()
    {
        return new MySqlConnection(ConnectionString);
    }
}
```

### How Each Part Works
- **`public static class`**: No need to instantiate `new DatabaseHelper()`. Any form/control calls `DatabaseHelper.GetConnection()` directly.
- **`ConnectionString`**: Key-value parameters telling the driver where and how to connect:
  - `server=localhost` — Hostname or IP address of the MySQL server (change to server's LAN IP for multi-machine setup).
  - `port=3306` — Optional (defaults to `3306` if omitted).
  - `database=db_colab` — Target schema.
  - `uid=root` — MySQL username.
  - `pwd=...` — MySQL password (omitted when XAMPP root has an empty password; required for remote users).
- **`GetConnection()`**: Returns a **fresh** `MySqlConnection` object every time.
- **Why we always wrap it in `using MySqlConnection conn = DatabaseHelper.GetConnection();`**:
  - Guarantees `conn.Dispose()` is called automatically even if an exception occurs, preventing **connection leaks**.
  - `MySql.Data` uses **Connection Pooling** by default: calling `Close()` / `Dispose()` does not destroy the TCP socket — it returns it to a reusable pool so the next query is fast.

### Startup Schema Migration (`DatabaseHelper.EnsureSchema()`)
Called once in `Program.cs` before `LoginForm` opens. It is **idempotent** (safe to run repeatedly without breaking existing data):
1. `CREATE TABLE IF NOT EXISTS tbl_blocked_students (...)` — adds the blocklist table if missing.
2. Queries `INFORMATION_SCHEMA.COLUMNS` to check if `tbl_traderequests.Status` ENUM includes `'Withdrawn'`; if not, runs `ALTER TABLE ... MODIFY COLUMN`.
3. Runs `UPDATE tbl_skills SET Status = 'Flagged' WHERE Status = 'Under Review'` to normalize legacy rows.
4. Wrapped in `try/catch` so if MySQL is offline at startup, the app still opens cleanly instead of crashing.

---

## 3. Connecting All Machines Over a Network (Multi-Machine LAN Setup)

If the professor asks: *"Right now `ConnectionString` says `localhost`. How do you connect 5 or 10 lab machines to one database?"*

### Architecture Diagram
```
[Client PC 1: Co-LAB.exe] ──┐
[Client PC 2: Co-LAB.exe] ──┼──(LAN / Wi-Fi, TCP Port 3306)──► [Server PC: XAMPP MySQL (db_colab)]
[Client PC 3: Co-LAB.exe] ──┘                                   IP: e.g., 192.168.1.10
```

### Step-by-Step Setup

1. **Designate 1 Machine as the Database Server**
   - Install & start **XAMPP (MySQL)** on this machine only. Import `schema.sql`.
   - Find its local IPv4 address via Command Prompt:
     ```cmd
     ipconfig
     ```
     Look for `IPv4 Address` (e.g., `192.168.1.10`). *(Tip: Assign a static IP or DHCP reservation on the router so the IP doesn't change.)*

2. **Allow Remote Connections in MySQL (`my.ini`)**
   - Open `C:\xampp\mysql\bin\my.ini`.
   - Ensure `skip-networking` is commented out (`#skip-networking`).
   - Set `bind-address = 0.0.0.0` (listens on all network interfaces, not just `127.0.0.1`).
   - Restart MySQL in XAMPP.

3. **Create a Remote MySQL User (Don't use `root@localhost`!)**
   - By default, `root@localhost` only accepts connections from the server itself.
   - In phpMyAdmin (SQL tab), run:
     ```sql
     CREATE USER 'colab_user'@'%' IDENTIFIED BY 'StrongPassword123!';
     GRANT ALL PRIVILEGES ON db_colab.* TO 'colab_user'@'%';
     FLUSH PRIVILEGES;
     ```
   - `'%'` allows connections from any client IP on the LAN (or restrict to `'192.168.1.%'` for tighter security).

4. **Open TCP Port 3306 in Windows Firewall (on the Server PC)**
   - Windows Defender Firewall → **Advanced Settings** → **Inbound Rules** → **New Rule** → **Port** → **TCP** → Specific local ports: **`3306`** → **Allow the connection** → Apply to Private/Domain networks.

5. **Update `ConnectionString` on All Client Machines**
   - In `DatabaseHelper.cs` (or loaded from an external config file like `appsettings.json` in production):
     ```csharp
     public static string ConnectionString =
         "server=192.168.1.10; port=3306; database=db_colab; uid=colab_user; pwd=StrongPassword123!; Connection Timeout=5;";
     ```

6. **Verify Connectivity from a Client Machine**
   ```powershell
   ping 192.168.1.10
   Test-NetConnection -ComputerName 192.168.1.10 -Port 3306
   ```
   `TcpTestSucceeded : True` confirms the firewall and MySQL port are reachable.

### How All Connected Machines Stay in Sync
- **No local database copies** — every machine reads/writes to the same central `db_colab`.
- **4-Second Fingerprint Polling** (`uc_SkillExchange`, `uc_IncomingRequests`, `uc_SentRequests`, `uc_AdminDashboard`):
  - A `System.Windows.Forms.Timer` (4000ms) runs a lightweight `SELECT CONCAT(COUNT(...), MAX(...), ...)` query.
  - Only if the fingerprint string changes does the UI re-query and redraw cards/tables (saves bandwidth and prevents UI flicker).
- **5-Second Session Heartbeat** (`StudentMainForm`, `AdminMainForm` → `UserSession.Heartbeat()`):
  - Updates `last_active = NOW()`, checks `is_blacklisted`, verifies `session_id` still matches, and refreshes `is_verified` status live.
- **Single-Device Login Lock** (`uc_Login.cs`):
  - Uses `TIMESTAMPDIFF(SECOND, last_active, NOW())`: if `is_logged_in = 1` and `inactive_seconds < 30`, login from a second PC is blocked. If the first PC crashed without logging out, the lock expires automatically after 30 seconds.

---

## 4. Database Schema & Relationships (`schema.sql`)

| # | Table | Primary Key | Foreign Keys / Relationships | Key Columns & Purpose |
| :--- | :--- | :--- | :--- | :--- |
| 1 | `tbl_users` | `UserId` | — | Accounts, `Email` (`UNIQUE`), PBKDF2 `Password`, `Role` (`Student`/`Admin`), `VerificationStatus`, `VerificationDocument` (`LONGBLOB`), `is_blacklisted`, `BanReason`, `is_logged_in`, `last_active`, `session_id` |
| 2 | `tbl_categories` | `CategoryId` | — | Admin-managed skill categories (`CategoryName` `UNIQUE`) |
| 3 | `tbl_user_skills` | `UserSkillId` | `UserId` → `tbl_users(UserId)` `ON DELETE CASCADE` | Private student skill inventory/bio (`ProficiencyLevel` ENUM) |
| 4 | `tbl_skills` | `SkillId` | `UserId` → `tbl_users(UserId)` `ON DELETE CASCADE` | Public marketplace listings (`Status`: `Active`, `Paused`, `Flagged`, `Archived`; `DeliveryMode`: `Online`, `Face-to-Face`) |
| 5 | `tbl_traderequests` | `RequestId` | `TargetSkillId` → `tbl_skills(SkillId)` `ON DELETE CASCADE` | Trade proposals (`Status`: `Pending`, `Accepted`, `Declined`, `Completed`, `Withdrawn`) |
| 6 | `tbl_reports` | `ReportId` | Indexed on `ReportedUserId` | Incident reports (`Status`: `Pending`, `Reviewed`, `Dismissed`) |
| 7 | `tbl_notifications` | `NotificationId` | Indexed on `UserId`, `UserEmail`, `TargetRole`, `IsRead` | In-app notifications for students and admins |
| 8 | `tbl_tos` | `TosId` | — | Terms of Service (`LONGTEXT`, `ON UPDATE CURRENT_TIMESTAMP`) |
| 9 | `tbl_blocked_students` | `BlockId` | `BlockerUserId`, `BlockedUserId` → `tbl_users(UserId)` `ON DELETE CASCADE` | Student-to-student blocklist with `UNIQUE KEY (BlockerUserId, BlockedUserId)` |

**What does `ON DELETE CASCADE` do?**
- If a user is deleted from `tbl_users`, MySQL automatically deletes their rows in `tbl_user_skills`, `tbl_skills`, and `tbl_blocked_students` (and deleting a `tbl_skills` row cascades to `tbl_traderequests`) so there are no **orphan records**.

---

## 5. ADO.NET Query Patterns & How Each Works

### The 4 Execution Methods in Co-LAB

| Method | Returns | Used For | Example in Co-LAB |
| :--- | :--- | :--- | :--- |
| **`cmd.ExecuteNonQuery()`** | `int` (rows affected) | `INSERT`, `UPDATE`, `DELETE`, `CREATE`, `ALTER` | Registering user (`uc_Register.cs`), updating heartbeat (`UserSession.cs`), sending notifications (`NotificationHelper.cs`) |
| **`cmd.ExecuteScalar()`** | `object?` (1st column of 1st row) | Single values like `COUNT(*)`, single column lookup | Checking if user is Admin (`ModerationHelper.IsAdminUser`), checking `ENUM` definition (`DatabaseHelper.EnsureSchema`) |
| **`cmd.ExecuteReader()`** | `MySqlDataReader` | Fast, forward-only, read-only row streaming (connected) | Heartbeat check (`UserSession.cs`), reading BLOB verification doc (`uc_StudentVerification.cs`), dashboard stats (`uc_AdminDashboard.cs`) |
| **`MySqlDataAdapter.Fill(ds, "tbl")`** | Fills `DataSet` / `DataTable` | Disconnected in-memory table for binding to `DataGridView` or looping to build UI cards | Marketplace cards (`uc_SkillExchange.cs`), Incoming requests (`uc_IncomingRequests.cs`), Login lookup (`uc_Login.cs`) |

> **Professor Question: `DataReader` vs `DataAdapter` — what's the difference?**
> - `MySqlDataReader` is **connected** and **forward-only** — fast and low memory, requires the connection to stay open while reading.
> - `MySqlDataAdapter` opens/reads into an in-memory `DataTable`/`DataSet` (**disconnected**), so you can close the DB connection immediately and bind the `DataTable` directly to a `DataGridView`.

---

### Parameterized Queries (Preventing SQL Injection)
**Never** concatenate user input into SQL strings like `"WHERE Email = '" + email + "'"`.
Co-LAB uses `@parameter` placeholders everywhere:
```csharp
cmd.CommandText = "SELECT COUNT(*) FROM tbl_users WHERE Email = @Email";
cmd.Parameters.AddWithValue("@Email", email);
```
**How it prevents SQL Injection:**
The SQL query structure and the parameter values are sent **separately** to MySQL. Even if an attacker types `' OR '1'='1`, MySQL treats it strictly as a literal string value, never as executable SQL code.

---

### Key Complex SQL Queries in Co-LAB (Know How to Explain These!)

#### 1. Marketplace Query with Correlated Subqueries & Blocklist Filter (`uc_SkillExchange.cs`)
```sql
SELECT s.*,
       (SELECT COUNT(*) FROM tbl_traderequests r
        WHERE r.TargetSkillId = s.SkillId
          AND ((@userEmail != '' AND r.SenderEmail = @userEmail) OR (@userName != '' AND r.SenderName = @userName))
          AND r.Status = 'Accepted') AS UserAcceptedCount,
       (SELECT COUNT(*) FROM tbl_traderequests r
        WHERE r.TargetSkillId = s.SkillId
          AND ((@userEmail != '' AND r.SenderEmail = @userEmail) OR (@userName != '' AND r.SenderName = @userName))
          AND r.Status = 'Pending') AS UserPendingCount
FROM tbl_skills s
WHERE (s.Status = 'Active' OR s.Status IS NULL)
  AND NOT EXISTS (
      SELECT 1 FROM tbl_blocked_students b
      WHERE b.BlockerUserId = s.UserId AND b.BlockedUserId = @currentUid
  )
  AND (s.SkillTitle LIKE @kw OR s.Description LIKE @kw OR s.OfferedBy LIKE @kw)
ORDER BY s.SkillId DESC;
```
- **Correlated Subqueries** compute whether the logged-in student already has an `Accepted` or `Pending` trade on each card.
- **`NOT EXISTS`** hides listings owned by any trader who blocked the current student.
- **`LIKE @kw`** (with `"%" + keyword + "%"`) implements live keyword search safely via parameters.

#### 2. Multi-Table JOIN for Incoming Requests (`uc_IncomingRequests.cs`)
```sql
SELECT r.RequestId, u.UserId AS RequesterUserId, r.SenderName, s.SkillTitle, r.OfferedSkillTitle, r.Status
FROM tbl_traderequests r
INNER JOIN tbl_skills s ON r.TargetSkillId = s.SkillId
LEFT JOIN tbl_users u ON (r.SenderEmail != '' AND r.SenderEmail = u.Email)
WHERE ((@uid > 0 AND s.UserId = @uid) OR (@user != '' AND s.OfferedBy = @user))
  AND (r.Status NOT IN ('Declined', 'Withdrawn'))
ORDER BY r.RequestId DESC;
```
- **`INNER JOIN`** links each trade request to its target skill listing (must exist).
- **`LEFT JOIN`** pulls optional requester profile info (`UserId`, `College`) from `tbl_users` without dropping the request if a user record is missing.

#### 3. Database Transaction — Atomic Blacklisting (`ModerationHelper.cs`)
```csharp
using MySqlConnection conn = DatabaseHelper.GetConnection();
conn.Open();
using MySqlTransaction tx = conn.BeginTransaction();
try
{
    // 1. Verify target is not an Admin
    // 2. UPDATE tbl_users SET is_blacklisted = 1, BanReason = @reason, is_logged_in = 0, session_id = NULL
    // 3. UPDATE tbl_skills SET Status = 'Paused' WHERE UserId = @uid AND Status = 'Active'
    // 4. UPDATE tbl_traderequests ... SET r.Status = 'Declined' WHERE r.Status IN ('Pending', 'Accepted')
    // 5. UPDATE tbl_reports SET Status = 'Reviewed' WHERE ReportId = @id
    tx.Commit();
}
catch
{
    tx.Rollback();
    throw;
}
```
- **Why use a Transaction?** **Atomicity (ACID)** — either *all 4 tables* update together, or if any step fails (e.g., network drop mid-operation), `tx.Rollback()` undoes everything so the database is never left in a half-banned, inconsistent state.
- Notice every `MySqlCommand` passes `(sql, conn, tx)` so it runs inside the transaction.

#### 4. Session Timeout Calculation (`uc_Login.cs`)
```sql
SELECT ..., TIMESTAMPDIFF(SECOND, last_active, NOW()) AS inactive_seconds
FROM tbl_users WHERE Email = @Email LIMIT 1;
```
- Computes elapsed seconds on the **database server clock** (`NOW()`), avoiding clock-skew bugs between different client PCs!

#### 5. Idempotent Notification Sync (`NotificationHelper.cs`)
```sql
INSERT INTO tbl_notifications (TargetRole, Title, Message, Type, RelatedId, IsRead, CreatedAt)
SELECT 'Admin', '🚩 Pending Incident Report', CONCAT(...), 'Report', r.ReportId, 0, r.ReportDate
FROM tbl_reports r
WHERE r.Status = 'Pending'
  AND NOT EXISTS (
      SELECT 1 FROM tbl_notifications n
      WHERE n.TargetRole = 'Admin' AND n.Type = 'Report' AND n.RelatedId = r.ReportId
  );
```
- Inserts missing notifications in bulk while `NOT EXISTS` prevents duplicate notifications.

#### 6. Binary File (BLOB) Storage & Retrieval (`uc_UserDashboard.cs` & `uc_StudentVerification.cs`)
- **Upload:** Reads file bytes (`File.ReadAllBytes(path)`), enforces a **5 MB limit**, and stores into `tbl_users.VerificationDocument` (`LONGBLOB`) + `VerificationDocName`.
- **Preview:** Reads `(byte[])reader["VerificationDocument"]` into a `MemoryStream` → `Image.FromStream(ms)` for images, or saves to disk for PDFs.

---

## 6. Security & Authentication (`AuthHelper.cs`, `UserSession.cs`, `ValidationHelper.cs`)

| Feature | How It Works in Co-LAB |
| :--- | :--- |
| **Password Hashing** | **PBKDF2-HMAC-SHA256** (`Rfc2898DeriveBytes.Pbkdf2`) with **16-byte random salt**, **32-byte hash**, **100,000 iterations**. Stored as `PBKDF2$100000$<base64Salt>$<base64Hash>`. |
| **Why Salt + Iterations?** | Random salt stops **rainbow table** attacks (two users with `12345678` have completely different hashes). 100,000 iterations slows down brute-force cracking. |
| **Timing Attack Protection** | `CryptographicOperations.FixedTimeEquals()` compares hashes in constant time. |
| **Legacy Migration** | If an old account still has a plaintext password, `uc_Login.cs` verifies it once and immediately re-hashes it to PBKDF2 in the database. |
| **Email Domain Gate** | Regex `^[A-Za-z0-9._%+-]+@ue\.edu\.ph$` enforces UE student/admin emails only. |
| **Role-Based Access Control** | `UserSession.Role` routes to `StudentMainForm` or `AdminMainForm`. Unverified students (`is_verified = 0`) can browse/edit bio but cannot publish listings, propose trades, or report. Admins cannot self-demote or be blacklisted. |
| **Forgot Password Lockout** | `uc_ForgotPassword.cs` locks recovery for the session after 5 wrong security answers. |

---

## 7. Error Handling & Common Database Errors

### How Co-LAB Handles Errors (3 Layers)
1. **Input Validation (`ValidationHelper.cs`)**: `ErrorProvider` icons + inline labels stop bad data before it ever touches the database.
2. **Local `try / catch (MySqlException)`**: Every DB call catches `MySqlException` (and general `Exception`):
   - On Login/Register: displays `"Could not connect to the database. Make sure MySQL is running in XAMPP."`
   - On Background Timers / Heartbeat: returns `HeartbeatResult.Offline` and shows the **DB Offline status pill** (`_lblDbStatusPill`) in the header without crashing or spamming popups.
   - On Transactions (`ModerationHelper`): calls `tx.Rollback()` before rethrowing.
3. **Global Unhandled Exception Handler (`Program.cs`)**:
   ```csharp
   Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
   Application.ThreadException += (s, e) => { MessageBox.Show("Something went wrong..."); };
   ```
   Catches any unexpected UI thread exception so the app doesn't crash with a raw stack trace.

### Common MySQL Errors & How to Fix Them (Professor Favorites!)

| MySQL Error Code | Meaning | Common Cause | How to Fix |
| :--- | :--- | :--- | :--- |
| **1042** (`Unable to connect to any of the specified MySQL hosts`) | Cannot reach MySQL server | XAMPP MySQL is stopped, wrong IP, Port `3306` blocked by firewall, or `bind-address` is `127.0.0.1` | Start MySQL in XAMPP, verify IP, open TCP 3306 in firewall, set `bind-address=0.0.0.0` |
| **1045** (`Access denied for user`) | Wrong credentials or host not allowed | Wrong username/password, or connecting remotely using `root@localhost` | Create `'colab_user'@'%'` and run `GRANT ALL PRIVILEGES` + `FLUSH PRIVILEGES` |
| **1049** (`Unknown database 'db_colab'`) | Database doesn't exist | `schema.sql` was not imported | Import `schema.sql` in phpMyAdmin |
| **1062** (`Duplicate entry for key`) | `UNIQUE` constraint violated | Registering an existing email, duplicate category name, or blocking the same student twice | Check with `SELECT COUNT(*)` first or handle error code `1062` |
| **1451 / 1452** (`Cannot delete/add: foreign key constraint fails`) | Referential integrity violation | Inserting a skill/trade with a non-existent `UserId` or `SkillId` | Ensure parent record exists or use `ON DELETE CASCADE` |
| **1153 / 2006** (`Got a packet bigger than max_allowed_packet` / `MySQL server has gone away`) | Upload too large or idle timeout | Uploading a large `LONGBLOB` verification document | Co-LAB caps uploads at **5 MB**; increase `max_allowed_packet=32M` in `my.ini` if needed |
| **1213** (`Deadlock found when trying to get lock`) | Two transactions locked each other's rows | High concurrency updates on same rows | Keep transactions short, access tables in consistent order, and retry on error `1213` |
| **Connection Pool Exhausted / Timeout** | Too many open connections | Forgot `using` or `conn.Close()` | Always wrap `MySqlConnection` in `using` blocks |

---

## 8. Database Maintenance & Best Practices

If the professor asks: *"How do you maintain this database over time?"*

1. **Backups & Recovery**
   - **Manual:** Export `db_colab` as `.sql` from phpMyAdmin.
   - **Automated (Scheduled via Windows Task Scheduler):**
     ```cmd
     mysqldump -u root db_colab > C:\backups\db_colab_2026-11-30.sql
     ```
   - **Restore:**
     ```cmd
     mysql -u root db_colab < C:\backups\db_colab_2026-11-30.sql
     ```
   - **CSV Reporting:** `uc_AdminDashboard` also has a built-in CSV exporter for `tbl_reports`.

2. **Schema Versioning / Migrations**
   - `DatabaseHelper.EnsureSchema()` runs safe, idempotent DDL checks at startup (`CREATE TABLE IF NOT EXISTS`, `INFORMATION_SCHEMA` inspection before `ALTER TABLE`).
   - For larger production growth, versioned migration scripts (`v1.sql`, `v2.sql`) are tracked in a schema version table.

3. **Data Preservation vs. Deletion (Soft Delete / Archiving)**
   - Students **Archive** (`Status = 'Archived'`) listings instead of hard-deleting them, preserving historical trade records (`tbl_traderequests`) and audit trails. Only Admins can permanently delete violating listings.

4. **Indexing & Query Optimization**
   - Foreign keys and frequently filtered columns (`tbl_notifications.UserId`, `UserEmail`, `TargetRole`, `IsRead`; `tbl_reports.ReportedUserId`; `tbl_users.Email`) are indexed so `WHERE` and `JOIN` queries stay fast as rows grow.
   - Periodic maintenance commands:
     ```sql
     CHECK TABLE tbl_users, tbl_skills, tbl_traderequests;
     ANALYZE TABLE tbl_skills, tbl_traderequests;  -- Updates index statistics for query optimizer
     OPTIMIZE TABLE tbl_notifications, tbl_reports; -- Reclaims fragmented space after deletes
     ```

5. **Data Hygiene / Cleanup**
   - Periodically prune old read notifications (e.g., `DELETE FROM tbl_notifications WHERE IsRead = 1 AND CreatedAt < NOW() - INTERVAL 90 DAY;`).
   - Monitor `tbl_users.VerificationDocument` (`LONGBLOB`) storage growth — keep the 5 MB cap (or migrate files to a shared file server/cloud storage and store only file paths in the DB as the user base scales).
   - Stale sessions (`is_logged_in = 1` after a crash) self-heal automatically via the 30-second `last_active` check.

---

## 9. Rapid-Fire Professor Defense Q&A

- **Q: Why didn't you store passwords in plain text or MD5/SHA-256?**
  **A:** Plaintext exposes passwords if the DB leaks; raw MD5/SHA-256 is too fast and vulnerable to rainbow tables. We use **salted PBKDF2-HMAC-SHA256 with 100,000 iterations** (`AuthHelper.cs`) and constant-time comparison.
- **Q: What happens if two students log into the same account on two different PCs?**
  **A:** `uc_Login.cs` checks `is_logged_in` and `TIMESTAMPDIFF(SECOND, last_active, NOW()) < 30`. If active within 30 seconds, the second login is blocked. Also, each login creates a unique `session_id` GUID checked every 5 seconds by `UserSession.Heartbeat()`.
- **Q: What happens if the server PC loses power or XAMPP crashes while users are logged in?**
  **A:** Every DB call is wrapped in `try/catch`. The 5-second heartbeat catches `MySqlException`, returns `HeartbeatResult.Offline`, and displays an offline status pill in the header without crashing the app. Once MySQL comes back online, the app recovers automatically.
- **Q: What happens if an Admin blacklists a student who is currently logged in?**
  **A:** `ModerationHelper.BlacklistStudent()` runs a single **MySQL Transaction** that sets `is_blacklisted = 1`, clears `session_id`, pauses their active listings, declines their pending/accepted trades, and notifies counterparties. Within 5 seconds, the student's `Heartbeat()` detects `is_blacklisted = 1`, shows the ban reason, and forces them back to `LoginForm`.
- **Q: How do you prevent SQL Injection?**
  **A:** Every single query in the project uses **parameterized queries** (`MySqlCommand.Parameters.AddWithValue("@param", value)`), never string concatenation of user input.
- **Q: Why is `ConnectionString` hardcoded in `DatabaseHelper.cs`? How would you improve it?**
  **A:** It's centralized in one static class for simplicity during development, so changing one line updates the entire app. For production deployment across lab PCs, we can load it from an external `appsettings.json` or encrypted `App.config` file so we don't need to recompile when the server IP changes.
