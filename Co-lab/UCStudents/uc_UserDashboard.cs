using System;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using MySql.Data.MySqlClient;

namespace Co_LAB
{
    [System.ComponentModel.DesignerCategory("UserControl")]
    public partial class uc_UserDashboard : UserControl
    {
        /// <summary>
        /// Current student's full name matching tbl_users.FullName, tbl_skills.OfferedBy, and tbl_traderequests.SenderName
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentStudentName { get; set; } = string.Empty;

        private System.Windows.Forms.Timer? _liveRefreshTimer;
        private string _lastDashboardFingerprint = "";
        private readonly ErrorProvider _errorProvider;
        private readonly Button _btnBlockedStudents;

        public uc_UserDashboard()
        {
            InitializeComponent();
            _errorProvider = ValidationHelper.Create(this);
            txtSkillName.TextChanged += (s, e) => ValidationHelper.ClearError(_errorProvider, txtSkillName);
            cmbCategory.SelectedIndexChanged += (s, e) => ValidationHelper.ClearError(_errorProvider, cmbCategory);
            cmbProficiency.SelectedIndexChanged += (s, e) => ValidationHelper.ClearError(_errorProvider, cmbProficiency);

            _btnBlockedStudents = new Button
            {
                Text = "🚫 Blocked Students",
                BackColor = Color.FromArgb(45, 24, 26),
                ForeColor = Color.FromArgb(248, 113, 113),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold),
                Size = new Size(148, 32),
                Cursor = Cursors.Hand
            };
            _btnBlockedStudents.FlatAppearance.BorderColor = Color.FromArgb(75, 38, 42);
            _btnBlockedStudents.FlatAppearance.BorderSize = 1;
            _btnBlockedStudents.Click += BtnBlockedStudents_Click;
            Controls.Add(_btnBlockedStudents);
            _btnBlockedStudents.BringToFront();

            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);

            Disposed += (s, e) =>
            {
                _liveRefreshTimer?.Stop();
                _liveRefreshTimer?.Dispose();
            };
        }

        private void uc_UserDashboard_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;

            uc_UserDashboard_Resize(this, EventArgs.Empty);

            if (!string.IsNullOrWhiteSpace(UserSession.FullName))
            {
                CurrentStudentName = UserSession.FullName;
            }

            if (cmbProficiency.Items.Count > 0 && cmbProficiency.SelectedIndex < 0)
            {
                cmbProficiency.SelectedIndex = 1; // Intermediate
            }

            LoadCategories();
            LoadDashboardData();

            _liveRefreshTimer = new System.Windows.Forms.Timer { Interval = 4000 };
            _liveRefreshTimer.Tick += (s, ev) =>
            {
                if (Visible && !IsDisposed && Parent != null)
                {
                    CheckDashboardUpdates();
                }
            };
            _liveRefreshTimer.Start();
        }

        private void CheckDashboardUpdates()
        {
            try
            {
                using MySqlConnection conn = DatabaseHelper.GetConnection();
                MySqlCommand cmd = new MySqlCommand();
                conn.Open();
                cmd.CommandText = @"SELECT CONCAT(
                                      COALESCE((SELECT COUNT(*) FROM tbl_traderequests r JOIN tbl_skills s ON r.TargetSkillId = s.SkillId WHERE s.OfferedBy = @name OR s.UserId = @uid), 0), ':',
                                      COALESCE((SELECT MAX(r.RequestId) FROM tbl_traderequests r JOIN tbl_skills s ON r.TargetSkillId = s.SkillId WHERE s.OfferedBy = @name OR s.UserId = @uid), 0), ':',
                                      COALESCE((SELECT MAX(r.Status) FROM tbl_traderequests r JOIN tbl_skills s ON r.TargetSkillId = s.SkillId WHERE s.OfferedBy = @name OR s.UserId = @uid), '')
                                   )";
                cmd.Connection = conn;
                cmd.Parameters.AddWithValue("@name", CurrentStudentName);
                cmd.Parameters.AddWithValue("@uid", UserSession.UserId);

                string fp = "";
                using (MySqlDataReader reader = cmd.ExecuteReader())
                {
                    if (reader.Read() && reader[0] != DBNull.Value)
                    {
                        fp = reader[0].ToString() ?? "";
                    }
                }
                conn.Close();

                if (fp != _lastDashboardFingerprint)
                {
                    _lastDashboardFingerprint = fp;
                    LoadDashboardData();
                }
            }
            catch { }
        }

        private void LoadCategories()
        {
            cmbCategory.Items.Clear();
            try
            {
                using MySqlConnection conn = DatabaseHelper.GetConnection();
                conn.Open();
                using MySqlCommand cmd = new MySqlCommand("SELECT CategoryName FROM tbl_categories ORDER BY CategoryName ASC", conn);
                using MySqlDataReader r = cmd.ExecuteReader();
                while (r.Read())
                {
                    string? cat = r["CategoryName"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(cat))
                    {
                        cmbCategory.Items.Add(cat);
                    }
                }
            }
            catch
            {
            }

            if (cmbCategory.Items.Count == 0)
            {
                cmbCategory.Items.AddRange(new object[] {
                    "Computer Science & IT",
                    "Graphic & Visual Design",
                    "Engineering & Math",
                    "Music & Arts",
                    "Language & Writing",
                    "Business & Marketing",
                    "Video Editing & Multimedia"
                });
            }

            if (cmbCategory.Items.Count > 0)
            {
                cmbCategory.SelectedIndex = 0;
            }
        }

        /// <summary>
        /// Loads live metrics and table data from MySQL.
        /// When there are no records, tables remain blank without dummy data.
        /// </summary>
        private void RefreshVerificationStatusUI()
        {
            if (_lblVerificationBadge == null || _btnUploadVerification == null) return;

            if (UserSession.IsVerified)
            {
                _lblVerificationBadge.Text = "✓ Verified";
                _lblVerificationBadge.BackColor = Color.FromArgb(20, 60, 35);
                _lblVerificationBadge.ForeColor = Color.FromArgb(74, 222, 128);
                _btnUploadVerification.Visible = true;
                _btnUploadVerification.Enabled = false;
                _btnUploadVerification.BackColor = Color.FromArgb(32, 44, 35);
                _btnUploadVerification.ForeColor = Color.FromArgb(120, 140, 125);
            }
            else
            {
                _lblVerificationBadge.Text = "⏳ Unverified";
                _lblVerificationBadge.BackColor = Color.FromArgb(70, 48, 15);
                _lblVerificationBadge.ForeColor = Color.FromArgb(251, 191, 36);
                _btnUploadVerification.Visible = true;
                _btnUploadVerification.Enabled = true;
                _btnUploadVerification.BackColor = Color.FromArgb(46, 125, 70);
                _btnUploadVerification.ForeColor = Color.White;
            }

            try
            {
                if (UserSession.UserId > 0)
                {
                    MySqlConnection conn = DatabaseHelper.GetConnection();
                    MySqlCommand cmd = new MySqlCommand();
                    conn.Open();
                    cmd.CommandText = "SELECT VerificationDocName FROM tbl_users WHERE UserId = @uid LIMIT 1";
                    cmd.Connection = conn;
                    cmd.Parameters.AddWithValue("@uid", UserSession.UserId);
                    object? docName = cmd.ExecuteScalar();
                    conn.Close();

                    if (docName != null && docName != DBNull.Value && !string.IsNullOrWhiteSpace(docName.ToString()))
                    {
                        _btnUploadVerification.Text = "📄 Update Regform / ID";
                    }
                    else
                    {
                        _btnUploadVerification.Text = "📄 Upload Regform / ID";
                    }
                }
            }
            catch
            {
            }

            LayoutHeaderBadges();
        }

        private void BtnUploadVerification_Click(object? sender, EventArgs e)
        {
            if (UserSession.IsVerified)
            {
                return;
            }

            if (UserSession.UserId <= 0)
            {
                MessageBox.Show("User session is not valid. Please log in again.", "Session Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            using OpenFileDialog ofd = new OpenFileDialog
            {
                Title = "Select Registration Form or Student ID Picture",
                Filter = "Images & PDF (*.jpg;*.jpeg;*.png;*.bmp;*.pdf)|*.jpg;*.jpeg;*.png;*.bmp;*.pdf"
            };

            if (ofd.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                System.IO.FileInfo fi = new System.IO.FileInfo(ofd.FileName);
                if (fi.Length > 5 * 1024 * 1024)
                {
                    MessageBox.Show("File is too large. Please upload a file smaller than 5 MB.", "File Too Large", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                byte[] fileBytes = System.IO.File.ReadAllBytes(ofd.FileName);
                string fileName = fi.Name;

                MySqlConnection conn = DatabaseHelper.GetConnection();
                MySqlCommand cmd = new MySqlCommand();
                conn.Open();
                cmd.CommandText = "UPDATE tbl_users SET VerificationDocument = @doc, VerificationDocName = @name WHERE UserId = @uid";
                cmd.Connection = conn;
                cmd.Parameters.Add("@doc", MySqlDbType.LongBlob).Value = fileBytes;
                cmd.Parameters.AddWithValue("@name", fileName);
                cmd.Parameters.AddWithValue("@uid", UserSession.UserId);
                cmd.ExecuteNonQuery();
                conn.Close();

                RefreshVerificationStatusUI();
                MessageBox.Show("Verification document uploaded! An Admin will review it shortly.", "Uploaded", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not upload document:\n{ex.Message}", "Upload Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LayoutHeaderBadges()
        {
            if (_lblVerificationBadge == null || _btnUploadVerification == null || pnlUserBadge == null) return;

            int padding = 24;
            int availWidth = Math.Max(902, ClientSize.Width - (padding * 2) - (VScroll ? SystemInformation.VerticalScrollBarWidth : 0));
            pnlUserBadge.Location = new Point(padding + availWidth - pnlUserBadge.Width, 18);

            _lblVerificationBadge.Location = new Point(
                pnlUserBadge.Left - _lblVerificationBadge.Width - 12,
                pnlUserBadge.Top + (pnlUserBadge.Height - _lblVerificationBadge.Height) / 2);

            _btnUploadVerification.Location = new Point(
                _lblVerificationBadge.Left - _btnUploadVerification.Width - 12,
                pnlUserBadge.Top + (pnlUserBadge.Height - _btnUploadVerification.Height) / 2);

            if (_btnBlockedStudents != null)
            {
                _btnBlockedStudents.Location = new Point(
                    _btnUploadVerification.Left - _btnBlockedStudents.Width - 10,
                    pnlUserBadge.Top + (pnlUserBadge.Height - _btnBlockedStudents.Height) / 2);
            }
        }

        private void BtnBlockedStudents_Click(object? sender, EventArgs e)
        {
            if (UserSession.UserId <= 0) return;

            using Form dlg = new Form
            {
                Text = "Blocked Students",
                ClientSize = new Size(560, 380),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(14, 20, 16),
                ForeColor = Color.White,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false
            };

            Label lblInfo = new Label
            {
                Text = "Blocked students cannot see your listings in Skill Exchange. Unblocking restores all your active listings to their marketplace.",
                ForeColor = Color.FromArgb(161, 161, 170),
                Font = new Font("Segoe UI", 8.5F),
                Location = new Point(16, 12),
                Size = new Size(528, 34)
            };

            DataGridView dgvBlocked = new DataGridView
            {
                Location = new Point(16, 52),
                Size = new Size(528, 265),
                BackgroundColor = Color.FromArgb(18, 25, 20),
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EnableHeadersVisualStyles = false,
                GridColor = Color.FromArgb(30, 44, 34)
            };
            dgvBlocked.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(20, 28, 23);
            dgvBlocked.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(74, 222, 128);
            dgvBlocked.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
            dgvBlocked.DefaultCellStyle.BackColor = Color.FromArgb(18, 25, 20);
            dgvBlocked.DefaultCellStyle.ForeColor = Color.White;
            dgvBlocked.DefaultCellStyle.SelectionBackColor = Color.FromArgb(34, 52, 40);
            dgvBlocked.DefaultCellStyle.SelectionForeColor = Color.White;

            Button btnUnblock = new Button
            {
                Text = "✓ Unblock Selected",
                BackColor = Color.FromArgb(46, 125, 70),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
                Location = new Point(16, 330),
                Size = new Size(160, 34),
                Cursor = Cursors.Hand
            };
            btnUnblock.FlatAppearance.BorderSize = 0;

            Button btnClose = new Button
            {
                Text = "Close",
                BackColor = Color.FromArgb(28, 38, 30),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 9F),
                Location = new Point(454, 330),
                Size = new Size(90, 34),
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderColor = Color.FromArgb(42, 60, 48);
            btnClose.Click += (s, ev) => dlg.Close();

            void LoadBlockedList()
            {
                try
                {
                    using MySqlConnection conn = DatabaseHelper.GetConnection();
                    conn.Open();
                    using MySqlDataAdapter da = new MySqlDataAdapter(
                        @"SELECT b.BlockedUserId, u.FullName AS `Student Name`, u.Email, b.BlockedAt AS `Blocked On`
                          FROM tbl_blocked_students b
                          INNER JOIN tbl_users u ON b.BlockedUserId = u.UserId
                          WHERE b.BlockerUserId = @uid
                          ORDER BY b.BlockedAt DESC", conn);
                    da.SelectCommand!.Parameters.AddWithValue("@uid", UserSession.UserId);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvBlocked.DataSource = dt;
                    if (dgvBlocked.Columns.Contains("BlockedUserId"))
                        dgvBlocked.Columns["BlockedUserId"].Visible = false;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Could not load blocked students: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            btnUnblock.Click += (s, ev) =>
            {
                if (dgvBlocked.SelectedRows.Count == 0)
                {
                    MessageBox.Show("Select a student to unblock.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                int blockedId = Convert.ToInt32(dgvBlocked.SelectedRows[0].Cells["BlockedUserId"].Value);
                string name = dgvBlocked.SelectedRows[0].Cells["Student Name"].Value?.ToString() ?? "this student";

                if (MessageBox.Show($"Unblock {name}? Your active listings will reappear in their marketplace.", "Confirm Unblock", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;

                try
                {
                    using MySqlConnection conn = DatabaseHelper.GetConnection();
                    conn.Open();
                    using MySqlCommand cmd = new MySqlCommand(
                        "DELETE FROM tbl_blocked_students WHERE BlockerUserId = @blocker AND BlockedUserId = @blocked", conn);
                    cmd.Parameters.AddWithValue("@blocker", UserSession.UserId);
                    cmd.Parameters.AddWithValue("@blocked", blockedId);
                    cmd.ExecuteNonQuery();
                    conn.Close();

                    MessageBox.Show($"{name} has been unblocked.", "Unblocked", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadBlockedList();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Could not unblock student: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            dlg.Controls.Add(lblInfo);
            dlg.Controls.Add(dgvBlocked);
            dlg.Controls.Add(btnUnblock);
            dlg.Controls.Add(btnClose);
            LoadBlockedList();
            dlg.ShowDialog(this);
        }

        public void LoadDashboardData()
        {
            lblUserName.Text = CurrentStudentName;
            RefreshVerificationStatusUI();

            // Load Known Skills (Bio Inventory) independently so metrics errors never block it
            LoadKnownSkills();

            // Load Other Metrics & Trade Requests
            LoadTradeMetrics();
        }

        /// <summary>
        /// Loads the student's known skills directly from tbl_user_skills into dgvMySkills and updates Card 1.
        /// </summary>
        public void LoadKnownSkills()
        {
            int uid = UserSession.UserId;
            string studentName = string.IsNullOrWhiteSpace(UserSession.FullName) ? CurrentStudentName : UserSession.FullName;

            try
            {
                using MySqlConnection conn = DatabaseHelper.GetConnection();
                MySqlCommand cmd = new MySqlCommand();
                DataSet ds = new DataSet();
                MySqlDataAdapter da = new MySqlDataAdapter();
                conn.Open();
                cmd.CommandText = @"SELECT UserSkillId, SkillName, Category, ProficiencyLevel 
                                    FROM tbl_user_skills 
                                    WHERE UserId = @uid OR UserId = (SELECT UserId FROM tbl_users WHERE FullName = @name LIMIT 1) 
                                    ORDER BY UserSkillId DESC";
                cmd.Connection = conn;
                cmd.Parameters.AddWithValue("@uid", uid);
                cmd.Parameters.AddWithValue("@name", studentName);
                da.SelectCommand = cmd;
                da.Fill(ds, "knownSkills");
                conn.Close();

                DataTable dt = ds.Tables["knownSkills"]!;
                BindMySkillsGrid(dt);

                int count = (dt != null) ? dt.Rows.Count : 0;
                lblCard1Value.Text = count.ToString();
            }
            catch (Exception ex)
{
                System.Diagnostics.Debug.WriteLine($"Error loading known skills: {ex.Message}");
                BindMySkillsGrid(null);
            }
        }

        private void LoadTradeMetrics()
        {
            int pendingRequestsCount = 0;
            int acceptedTradesCount = 0;
            int outgoingRequestsCount = 0;
            DataTable? dtIncoming = null;

            int uid = UserSession.UserId;
            string studentName = string.IsNullOrWhiteSpace(UserSession.FullName) ? CurrentStudentName : UserSession.FullName;

            try
            {
                using MySqlConnection conn = DatabaseHelper.GetConnection();
                conn.Open();

                // 1. Pending Incoming Requests (targeted at this student's skills)
                MySqlCommand pCmd = new MySqlCommand();
                pCmd.CommandText = @"SELECT COUNT(*) 
                                     FROM tbl_traderequests r 
                                     INNER JOIN tbl_skills s ON r.TargetSkillId = s.SkillId 
                                     WHERE (s.UserId = @uid OR s.OfferedBy = @name) 
                                       AND (r.Status = 'Pending' OR r.Status IS NULL)";
                pCmd.Connection = conn;
                pCmd.Parameters.AddWithValue("@uid", uid);
                pCmd.Parameters.AddWithValue("@name", studentName);
                using (MySqlDataReader reader = pCmd.ExecuteReader())
                {
                    if (reader.Read() && reader[0] != DBNull.Value)
                        int.TryParse(reader[0].ToString(), out pendingRequestsCount);
                }

                // 2. Accepted Trades (where this student is either owner or requester)
                MySqlCommand aCmd = new MySqlCommand();
                aCmd.CommandText = @"SELECT COUNT(*) 
                                     FROM tbl_traderequests r 
                                     INNER JOIN tbl_skills s ON r.TargetSkillId = s.SkillId 
                                     WHERE (s.UserId = @uid OR s.OfferedBy = @name OR r.SenderName = @name) 
                                       AND r.Status = 'Accepted'";
                aCmd.Connection = conn;
                aCmd.Parameters.AddWithValue("@uid", uid);
                aCmd.Parameters.AddWithValue("@name", studentName);
                using (MySqlDataReader reader = aCmd.ExecuteReader())
                {
                    if (reader.Read() && reader[0] != DBNull.Value)
                        int.TryParse(reader[0].ToString(), out acceptedTradesCount);
                }

                // 3. Outgoing Requests (sent by this student)
                MySqlCommand oCmd = new MySqlCommand();
                oCmd.CommandText = "SELECT COUNT(*) FROM tbl_traderequests WHERE SenderName = @name";
                oCmd.Connection = conn;
                oCmd.Parameters.AddWithValue("@name", studentName);
                using (MySqlDataReader reader = oCmd.ExecuteReader())
                {
                    if (reader.Read() && reader[0] != DBNull.Value)
                        int.TryParse(reader[0].ToString(), out outgoingRequestsCount);
                }

                // 4. Query Incoming Requests for dgvIncoming
                MySqlCommand inCmd = new MySqlCommand();
                inCmd.CommandText = @"SELECT 
                                        r.RequestId, 
                                        r.SenderName AS Requester, 
                                        r.OfferedSkillTitle AS `Their Offer Back`, 
                                        r.MeetingMode AS Mode, 
                                        r.Status 
                                      FROM tbl_traderequests r 
                                      INNER JOIN tbl_skills s ON r.TargetSkillId = s.SkillId 
                                      WHERE (s.UserId = @uid OR s.OfferedBy = @name) 
                                        AND (r.Status = 'Pending' OR r.Status IS NULL) 
                                      ORDER BY r.RequestId DESC";
                inCmd.Connection = conn;
                inCmd.Parameters.AddWithValue("@uid", uid);
                inCmd.Parameters.AddWithValue("@name", studentName);
                DataSet ds = new DataSet();
                MySqlDataAdapter da = new MySqlDataAdapter();
                da.SelectCommand = inCmd;
                da.Fill(ds, "incoming");
                dtIncoming = ds.Tables["incoming"];

                conn.Close();
            }
            catch (Exception ex)
{
                System.Diagnostics.Debug.WriteLine($"Error loading trade metrics: {ex.Message}");
            }

            lblCard2Value.Text = pendingRequestsCount.ToString();
            lblCard3Value.Text = acceptedTradesCount.ToString();
            lblCard4Value.Text = outgoingRequestsCount.ToString();

            BindIncomingGrid(dtIncoming);
        }

        private void BindIncomingGrid(DataTable? dt)
        {
            dgvIncoming.DataSource = null;
            dgvIncoming.AutoGenerateColumns = true;
            dgvIncoming.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvIncoming.DataSource = dt;
            if (dgvIncoming.Columns["RequestId"] is DataGridViewColumn colReq)
            {
                colReq.Visible = false;
            }
            dgvIncoming.Refresh();
        }

        private void BindMySkillsGrid(DataTable? dt)
        {
            dgvMySkills.DataSource = null;
            dgvMySkills.AutoGenerateColumns = true;
            dgvMySkills.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvMySkills.DataSource = dt;
            if (dgvMySkills.Columns["UserSkillId"] is DataGridViewColumn colId)
            {
                colId.Visible = false;
            }
            if (dgvMySkills.Columns["SkillName"] is DataGridViewColumn colName)
            {
                colName.HeaderText = "Skill Name";
            }
            if (dgvMySkills.Columns["ProficiencyLevel"] is DataGridViewColumn colProf)
            {
                colProf.HeaderText = "Proficiency";
            }
            dgvMySkills.Refresh();
        }

        // ==========================================
        // ACTION BUTTONS (ACCEPT / DECLINE / KNOWN SKILLS CRUD)
        // ==========================================

        private void btnAddSkill_Click(object sender, EventArgs e)
        {
            ValidationHelper.ClearAll(_errorProvider);
            string skillName = txtSkillName.Text.Trim();
            Control? firstInvalid = null;

            if (string.IsNullOrWhiteSpace(skillName) || skillName.Length < 2 || skillName.Length > 100)
            {
                ValidationHelper.SetError(_errorProvider, txtSkillName, "Enter a skill name (2–100 characters).");
                firstInvalid ??= txtSkillName;
            }
            else
            {
                foreach (DataGridViewRow r in dgvMySkills.Rows)
                {
                    string existingName = r.Cells["SkillName"]?.Value?.ToString()
                        ?? r.Cells[1]?.Value?.ToString()
                        ?? string.Empty;
                    if (string.Equals(existingName.Trim(), skillName, StringComparison.OrdinalIgnoreCase))
                    {
                        ValidationHelper.SetError(_errorProvider, txtSkillName, "You already added this skill to your bio.");
                        firstInvalid ??= txtSkillName;
                        break;
                    }
                }
            }

            if (cmbCategory.SelectedIndex < 0)
            {
                ValidationHelper.SetError(_errorProvider, cmbCategory, "Please select a category.");
                firstInvalid ??= cmbCategory;
            }

            if (cmbProficiency.SelectedIndex < 0)
            {
                ValidationHelper.SetError(_errorProvider, cmbProficiency, "Please select a proficiency level.");
                firstInvalid ??= cmbProficiency;
            }

            if (firstInvalid != null)
            {
                firstInvalid.Focus();
                return;
            }

            int uid = UserSession.UserId;
            if (uid <= 0)
            {
                try
                {
                    using MySqlConnection lookupConn = DatabaseHelper.GetConnection();
                    MySqlCommand lookupCmd = new MySqlCommand();
                    lookupConn.Open();
                    lookupCmd.CommandText = "SELECT UserId FROM tbl_users WHERE FullName = @name LIMIT 1";
                    lookupCmd.Connection = lookupConn;
                    lookupCmd.Parameters.AddWithValue("@name", CurrentStudentName);
                    using MySqlDataReader reader = lookupCmd.ExecuteReader();
                    if (reader.Read() && reader[0] != DBNull.Value && int.TryParse(reader[0].ToString(), out int parsedUid))
                    {
                        uid = parsedUid;
                        UserSession.UserId = parsedUid;
                    }
                    lookupConn.Close();
                }
                catch { }
            }

            if (uid <= 0)
            {
                MessageBox.Show("User session is not valid. Please log in again.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string category = cmbCategory.SelectedItem?.ToString() ?? "Computer Science & IT";
            string level = cmbProficiency.SelectedItem?.ToString() ?? "Intermediate";

            try
            {
                using MySqlConnection conn = DatabaseHelper.GetConnection();
                MySqlCommand cmd = new MySqlCommand();
                conn.Open();
                cmd.CommandText = "INSERT INTO tbl_user_skills (UserId, SkillName, Category, ProficiencyLevel) VALUES (@uid, @name, @cat, @level)";
                cmd.Connection = conn;
                cmd.Parameters.AddWithValue("@uid", uid);
                cmd.Parameters.AddWithValue("@name", skillName);
                cmd.Parameters.AddWithValue("@cat", category);
                cmd.Parameters.AddWithValue("@level", level);
                int rows = cmd.ExecuteNonQuery();
                conn.Close();

                if (rows > 0)
                {
                    txtSkillName.Clear();
                    LoadDashboardData();
                    MessageBox.Show($"'{skillName}' has been added to your profile inventory!\n\nWhen you're ready to offer it in the marketplace, visit 'My Listings'.", "Skill Added", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
{
                MessageBox.Show($"Could not add skill to database: {ex.Message}", "Database Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnDeleteSkill_Click(object sender, EventArgs e)
        {
            if (dgvMySkills.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a skill from your profile list to remove.", "Select Skill", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var row = dgvMySkills.SelectedRows[0];
            int userSkillId = 0;
            var idCell = row.DataGridView?.Columns.Contains("UserSkillId") == true ? row.Cells["UserSkillId"] :
                         (row.DataGridView?.Columns.Contains("colUserSkillId") == true ? row.Cells["colUserSkillId"] : null);
            if (idCell?.Value != null &&
                int.TryParse(idCell.Value.ToString(), out int parsedId))
            {
                userSkillId = parsedId;
            }

            if (userSkillId <= 0)
            {
                MessageBox.Show("No valid skill selected.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var nameCell = row.DataGridView?.Columns.Contains("SkillName") == true ? row.Cells["SkillName"] :
                           (row.DataGridView?.Columns.Contains("colSkillName") == true ? row.Cells["colSkillName"] : null);
            string skillName = nameCell?.Value?.ToString() ?? "this skill";

            if (MessageBox.Show($"Are you sure you want to remove '{skillName}' from your profile bio?", "Confirm Remove", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                using MySqlConnection conn = DatabaseHelper.GetConnection();
                MySqlCommand cmd = new MySqlCommand();
                conn.Open();
                cmd.CommandText = "DELETE FROM tbl_user_skills WHERE UserSkillId = @id";
                cmd.Connection = conn;
                cmd.Parameters.AddWithValue("@id", userSkillId);
                int rows = cmd.ExecuteNonQuery();
                conn.Close();

                if (rows > 0)
                {
                    MessageBox.Show($"'{skillName}' removed from profile.", "Skill Removed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadDashboardData();
                }
            }
            catch (Exception ex)
{
                MessageBox.Show($"Could not remove skill from database: {ex.Message}", "Database Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnOfferInMarket_Click(object sender, EventArgs e)
        {
            if (FindForm() is StudentMainForm mainForm)
            {
                mainForm.NavigateToManageSkills();
            }
        }

        private void btnAccept_Click(object sender, EventArgs e)
        {
            if (dgvIncoming.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select an incoming request from the table to accept.", "Select Request", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var row = dgvIncoming.SelectedRows[0];
            int reqId = 0;
            if (row.Cells["RequestId"] != null && row.Cells["RequestId"].Value != null &&
                int.TryParse(row.Cells["RequestId"].Value?.ToString(), out int parsedId))
            {
                reqId = parsedId;
            }

            if (reqId <= 0)
            {
                MessageBox.Show("No valid request selected.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                using MySqlConnection conn = DatabaseHelper.GetConnection();
                conn.Open();

                MySqlCommand cmd = new MySqlCommand();
                cmd.CommandText = "UPDATE tbl_traderequests SET Status = 'Accepted' WHERE RequestId = @id";
                cmd.Connection = conn;
                cmd.Parameters.AddWithValue("@id", reqId);
                int rows = cmd.ExecuteNonQuery();

                if (rows > 0)
                {
                    conn.Close();

                    string student = string.IsNullOrWhiteSpace(UserSession.FullName) ? CurrentStudentName : UserSession.FullName;
                    NotificationHelper.NotifyTradeStatusUpdate(reqId, "Accepted", student);

                    MessageBox.Show("Trade request accepted successfully!", "Request Accepted", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadDashboardData();
                }
                else
                {
                    conn.Close();
                }
            }
            catch (Exception ex)
{
                MessageBox.Show($"Could not update trade request in database: {ex.Message}", "Database Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnDecline_Click(object sender, EventArgs e)
        {
            if (dgvIncoming.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select an incoming request from the table to decline.", "Select Request", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var row = dgvIncoming.SelectedRows[0];
            int reqId = 0;
            if (row.Cells["RequestId"] != null && row.Cells["RequestId"].Value != null &&
                int.TryParse(row.Cells["RequestId"].Value?.ToString(), out int parsedId))
            {
                reqId = parsedId;
            }

            if (reqId <= 0)
            {
                MessageBox.Show("No valid request selected.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show("Are you sure you want to decline this trade request?", "Confirm Decline", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                using MySqlConnection conn = DatabaseHelper.GetConnection();
                conn.Open();

                MySqlCommand cmd = new MySqlCommand();
                cmd.CommandText = "UPDATE tbl_traderequests SET Status = 'Declined' WHERE RequestId = @id";
                cmd.Connection = conn;
                cmd.Parameters.AddWithValue("@id", reqId);
                int rows = cmd.ExecuteNonQuery();

                if (rows > 0)
                {
                    conn.Close();

                    string student = string.IsNullOrWhiteSpace(UserSession.FullName) ? CurrentStudentName : UserSession.FullName;
                    NotificationHelper.NotifyTradeStatusUpdate(reqId, "Declined", student);

                    MessageBox.Show("Trade request declined.", "Request Declined", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadDashboardData();
                }
                else
                {
                    conn.Close();
                }
            }
            catch (Exception ex)
{
                MessageBox.Show($"Could not update trade request in database: {ex.Message}", "Database Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }



        // ==========================================
        // SHORTCUT BUTTONS
        // ==========================================

        private void btnPostSkill_Click(object sender, EventArgs e)
        {
            if (FindForm() is StudentMainForm mainForm)
            {
                mainForm.NavigateToManageSkills();
            }
        }

        private void btnBrowseMarketplace_Click(object sender, EventArgs e)
        {
            if (FindForm() is StudentMainForm mainForm)
            {
                mainForm.NavigateToSkillExchange();
            }
        }

        private void btnTradeHistory_Click(object sender, EventArgs e)
        {
            if (FindForm() is StudentMainForm mainForm)
            {
                mainForm.NavigateToTradeRequests();
            }
        }

        private void btnReadRegulations_Click(object sender, EventArgs e)
        {
            using var dlg = new TosDialog(readOnlyMode: true);
            dlg.ShowDialog(this);
        }

        // ==========================================
        // RESPONSIVE LAYOUT (MINIMIZED & MAXIMIZED MODES)
        // ==========================================
        private void uc_UserDashboard_Resize(object? sender, EventArgs e)
        {
            int padding = 24;
            int availWidth = Math.Max(902, ClientSize.Width - (padding * 2) - (VScroll ? SystemInformation.VerticalScrollBarWidth : 0));

            pnlUserBadge.Location = new Point(padding + availWidth - pnlUserBadge.Width, 18);
            LayoutHeaderBadges();

            // 1. Stat cards: 4 columns
            int cardGap = 16;
            int cardWidth = (availWidth - (cardGap * 3)) / 4;
            pnlCard1.Location = new Point(padding, 77);
            pnlCard1.Width = cardWidth;

            pnlCard2.Location = new Point(pnlCard1.Right + cardGap, 77);
            pnlCard2.Width = cardWidth;

            pnlCard3.Location = new Point(pnlCard2.Right + cardGap, 77);
            pnlCard3.Width = cardWidth;

            pnlCard4.Location = new Point(pnlCard3.Right + cardGap, 77);
            pnlCard4.Width = availWidth - (pnlCard4.Left - padding);

            // 2. Row 2: Shortcuts
            pnlShortcuts.Location = new Point(padding, 209);
            pnlShortcuts.Width = availWidth;

            int shortcutBtnGap = 16;
            int shortcutBtnWidth = Math.Max(160, (pnlShortcuts.Width - 40 - (shortcutBtnGap * 3)) / 4);
            btnPostSkill.Location = new Point(20, 41);
            btnPostSkill.Width = shortcutBtnWidth;

            btnBrowseMarketplace.Location = new Point(btnPostSkill.Right + shortcutBtnGap, 41);
            btnBrowseMarketplace.Width = shortcutBtnWidth;

            btnReadRegulations.Location = new Point(btnBrowseMarketplace.Right + shortcutBtnGap, 41);
            btnReadRegulations.Width = shortcutBtnWidth;

            btnTradeHistory.Location = new Point(btnReadRegulations.Right + shortcutBtnGap, 41);
            btnTradeHistory.Width = Math.Max(160, pnlShortcuts.Width - 20 - btnTradeHistory.Left);

            // 3. Row 3: Incoming & My Skills
            int halfWidth = (availWidth - cardGap) / 2;
            int bottomHeight = Math.Max(340, ClientSize.Height - 312 - padding);

            pnlIncoming.Location = new Point(padding, 312);
            pnlIncoming.Width = halfWidth;
            pnlIncoming.Height = bottomHeight;

            lblIncomingSub.Location = new Point(lblIncomingTitle.Right + 8, lblIncomingTitle.Top + 3);
            btnAccept.Left = pnlIncoming.Width - 14 - btnAccept.Width;
            btnDecline.Left = pnlIncoming.Width - 14 - btnDecline.Width;
            dgvIncoming.Width = Math.Max(200, btnAccept.Left - 24);
            dgvIncoming.Height = Math.Max(180, pnlIncoming.Height - dgvIncoming.Top - 16);

            pnlMySkills.Location = new Point(pnlIncoming.Right + cardGap, 312);
            pnlMySkills.Width = availWidth - halfWidth - cardGap;
            pnlMySkills.Height = bottomHeight;

            lblMySkillsSub.Location = new Point(lblMySkillsTitle.Right + 8, lblMySkillsTitle.Top + 3);

            int rightWidth = 154;
            int epGap = 26;
            int leftWidth = Math.Max(140, pnlMySkills.Width - 14 - epGap - rightWidth - epGap);
            txtSkillName.Width = leftWidth;
            cmbCategory.Width = leftWidth;
            cmbProficiency.Left = txtSkillName.Right + epGap;
            cmbProficiency.Width = rightWidth;
            btnAddSkill.Left = cmbCategory.Right + epGap;
            btnAddSkill.Width = rightWidth;

            btnOfferInMarket.Top = pnlMySkills.Height - 14 - btnOfferInMarket.Height;
            btnDeleteSkill.Top = btnOfferInMarket.Top;
            btnOfferInMarket.Left = pnlMySkills.Width - 14 - btnOfferInMarket.Width;
            btnDeleteSkill.Left = 14;

            dgvMySkills.Width = Math.Max(200, pnlMySkills.Width - 28);
            dgvMySkills.Height = Math.Max(120, btnOfferInMarket.Top - dgvMySkills.Top - 10);

            Invalidate(true);
        }

        // ==========================================
        // CUSTOM ROUNDED CORNERS & CARD DRAWING
        // ==========================================

        private void RoundPanel_Paint(object? sender, PaintEventArgs e)
        {
            if (sender is not Control ctrl) return;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(1, 1, ctrl.Width - 3, ctrl.Height - 3);
            using var path = CreateRoundedRectanglePath(rect, 10);
            using var borderPen = new Pen(Color.FromArgb(40, 56, 45), 1.5f);

            // Draw clean subtle border around the rounded card
            e.Graphics.DrawPath(borderPen, path);
        }

        private static GraphicsPath CreateRoundedRectanglePath(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int diameter = radius * 2;
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void dgvMySkills_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {

        }

        private void lblCard2Title_Click(object sender, EventArgs e)
        {

        }

        private void lblCard2Value_Click(object sender, EventArgs e)
        {

        }
    }
}
