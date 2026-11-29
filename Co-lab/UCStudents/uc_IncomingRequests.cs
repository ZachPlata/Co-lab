using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using MySql.Data.MySqlClient;

namespace Co_LAB
{
    [System.ComponentModel.DesignerCategory("UserControl")]
    public partial class uc_IncomingRequests : UserControl
    {
        // Internal data model matching tbl_traderequests schema
        public class TradeRequestModel
        {
            public int RequestId { get; set; }
            public int? RequesterUserId { get; set; }
            public string RequesterName { get; set; } = "";
            public string RequesterEmail { get; set; } = "";
            public string RequesterProgram { get; set; } = "";
            public string Initials { get; set; } = "";
            public string WantsSkill { get; set; } = "";
            public string OffersSkill { get; set; } = "";
            public DateTime RequestDateTime { get; set; }
            public string MeetingMode { get; set; } = "Face-to-Face";
            public string Location { get; set; } = "";
            public string Note { get; set; } = "";
            public string Status { get; set; } = "PENDING"; // PENDING, ACCEPTED, COMPLETED, DECLINED, WITHDRAWN
        }

        private List<TradeRequestModel> _requests = new List<TradeRequestModel>();
        private string _lastFingerprint = "";
        private System.Windows.Forms.Timer? _liveRefreshTimer;

        public uc_IncomingRequests()
        {
            InitializeComponent();
            Disposed += (s, e) =>
            {
                _liveRefreshTimer?.Stop();
                _liveRefreshTimer?.Dispose();
            };
        }

        private void uc_IncomingRequests_Load(object sender, EventArgs e)
        {
            LoadIncomingRequests();

            if (!DesignMode)
            {
                _liveRefreshTimer = new System.Windows.Forms.Timer { Interval = 4000 };
                _liveRefreshTimer.Tick += (s, ev) =>
                {
                    if (Visible && !IsDisposed && Parent != null)
                    {
                        LoadIncomingRequests(isBackgroundTick: true);
                    }
                };
                _liveRefreshTimer.Start();
            }
        }

        /// <summary>
        /// Loads real incoming trade proposals from tbl_traderequests joined to tbl_skills for this student.
        /// No fake seeded mock data.
        /// </summary>
        public void LoadIncomingRequests(bool isBackgroundTick = false)
        {
            var loadedList = new List<TradeRequestModel>();

            int uid = UserSession.UserId;
            string studentName = UserSession.FullName?.Trim() ?? string.Empty;

            if (uid <= 0 && string.IsNullOrWhiteSpace(studentName))
            {
                _lastFingerprint = string.Empty;
                _requests = loadedList;
                RenderCards();
                return;
            }

            try
            {
                using MySqlConnection conn = DatabaseHelper.GetConnection();
                MySqlCommand cmd = new MySqlCommand();
                DataSet ds = new DataSet();
                MySqlDataAdapter da = new MySqlDataAdapter();
                conn.Open();
                cmd.CommandText = @"SELECT 
                                        r.RequestId, 
                                        u.UserId AS RequesterUserId,
                                        r.SenderName AS RequesterName, 
                                        r.SenderEmail AS RequesterEmail,
                                        COALESCE(u.College, 'UE Student') AS RequesterProgram, 
                                        s.SkillTitle AS WantsSkill, 
                                        r.OfferedSkillTitle AS OffersSkill, 
                                        r.RequestDate AS RequestDateTime, 
                                        COALESCE(r.MeetingMode, 'Face-to-Face') AS MeetingMode,
                                        r.Location, 
                                        r.Message AS Note, 
                                        r.Status 
                                    FROM tbl_traderequests r 
                                    INNER JOIN tbl_skills s ON r.TargetSkillId = s.SkillId 
                                    LEFT JOIN tbl_users u ON (r.SenderEmail != '' AND r.SenderEmail = u.Email) OR (r.SenderEmail = '' AND r.SenderName = u.FullName) 
                                    WHERE ((@uid > 0 AND s.UserId = @uid) OR (@user != '' AND s.OfferedBy = @user)) 
                                      AND (r.Status NOT IN ('Declined', 'Withdrawn')) 
                                    ORDER BY r.RequestId DESC";
                cmd.Connection = conn;
                cmd.Parameters.AddWithValue("@uid", uid);
                cmd.Parameters.AddWithValue("@user", studentName);
                da.SelectCommand = cmd;
                da.Fill(ds, "incoming");
                conn.Close();

                DataTable dt = ds.Tables["incoming"]!;

                if (dt != null && dt.Rows.Count > 0)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        var req = new TradeRequestModel
                        {
                            RequestId = Convert.ToInt32(row["RequestId"]),
                            RequesterUserId = row["RequesterUserId"] != DBNull.Value ? Convert.ToInt32(row["RequesterUserId"]) : null,
                            RequesterName = row["RequesterName"]?.ToString() ?? "",
                            RequesterEmail = row["RequesterEmail"]?.ToString() ?? "",
                            RequesterProgram = row["RequesterProgram"]?.ToString() ?? "UE Student",
                            WantsSkill = row["WantsSkill"]?.ToString() ?? "",
                            OffersSkill = row["OffersSkill"]?.ToString() ?? "",
                            RequestDateTime = row["RequestDateTime"] != DBNull.Value ? Convert.ToDateTime(row["RequestDateTime"]) : DateTime.Now,
                            MeetingMode = row["MeetingMode"]?.ToString() ?? "Face-to-Face",
                            Location = row["Location"]?.ToString() ?? "",
                            Note = row["Note"]?.ToString() ?? "",
                            Status = (row["Status"]?.ToString() ?? "Pending").ToUpper()
                        };

                        req.Initials = ExtractInitials(req.RequesterName);
                        loadedList.Add(req);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error loading incoming requests: {ex.Message}");
            }

            // Fingerprint check: avoid redrawing if nothing changed during timer ticks
            string currentFingerprint = string.Join(";", loadedList.Select(r => $"{r.RequestId}:{r.Status}"));
            if (isBackgroundTick && currentFingerprint == _lastFingerprint)
            {
                return;
            }

            _lastFingerprint = currentFingerprint;
            _requests = loadedList;
            RenderCards();
        }

        /// <summary>
        /// Renders all request cards inside the vertical scrollable FlowLayoutPanel.
        /// Shows empty state message if no requests exist.
        /// </summary>
        private void RenderCards()
        {
            flpRequests.SuspendLayout();
            for (int i = flpRequests.Controls.Count - 1; i >= 0; i--)
            {
                Control old = flpRequests.Controls[i];
                flpRequests.Controls.RemoveAt(i);
                old.Dispose();
            }

            if (_requests.Count == 0)
            {
                lblEmpty.Visible = true;
                lblEmpty.BringToFront();
                flpRequests.ResumeLayout(true);
                return;
            }

            lblEmpty.Visible = false;

            int cardWidth = GetResponsiveCardWidth();

            foreach (var req in _requests)
            {
                Panel card = CreateRequestCard(req, cardWidth);
                flpRequests.Controls.Add(card);
            }

            flpRequests.ResumeLayout(true);
        }

        private int GetResponsiveCardWidth()
        {
            int scrollbarAllowance = SystemInformation.VerticalScrollBarWidth + 30;
            int availableWidth = flpRequests.ClientSize.Width - scrollbarAllowance;
            return Math.Max(availableWidth, 680);
        }

        private void flpRequests_Resize(object sender, EventArgs e)
        {
            if (flpRequests.Controls.Count == 0) return;

            int newWidth = GetResponsiveCardWidth();
            foreach (Control ctrl in flpRequests.Controls)
            {
                if (ctrl is Panel pnl)
                {
                    pnl.Width = newWidth;
                }
            }
        }

        /// <summary>
        /// Creates a card panel matching the dark theme design.
        /// </summary>
        private Panel CreateRequestCard(TradeRequestModel req, int cardWidth)
        {
            Panel card = new Panel
            {
                Width = cardWidth,
                Height = 175,
                BackColor = Color.FromArgb(25, 36, 29),
                Margin = new Padding(0, 0, 0, 14),
                Padding = new Padding(16)
            };

            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var pen = new Pen(Color.FromArgb(42, 60, 48), 1.5f);
                var rect = new Rectangle(1, 1, card.Width - 3, card.Height - 3);
                using var path = CreateRoundedRectanglePath(rect, 8);
                e.Graphics.DrawPath(pen, path);
            };

            // 1. Circular Avatar with initials
            Panel avatar = new Panel
            {
                Size = new Size(42, 42),
                Location = new Point(16, 16),
                BackColor = Color.Transparent
            };
            avatar.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var brush = new SolidBrush(Color.FromArgb(48, 68, 54));
                using var textBrush = new SolidBrush(Color.FromArgb(200, 230, 210));
                using var font = new Font("Segoe UI", 11.5F, FontStyle.Bold);
                using var sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };

                e.Graphics.FillEllipse(brush, 0, 0, avatar.Width - 1, avatar.Height - 1);
                e.Graphics.DrawString(req.Initials, font, textBrush, new RectangleF(0, 0, avatar.Width, avatar.Height), sf);
            };
            card.Controls.Add(avatar);

            // 2. Title Label: "Request from: [Name] ([Program])"
            Label lblHeader = new Label
            {
                Text = $"Request from: {req.RequesterName} ({req.RequesterProgram})",
                Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(70, 16),
                AutoSize = true
            };
            card.Controls.Add(lblHeader);

            // 3. Status Badge (top right)
            Label lblStatus = new Label
            {
                Text = req.Status,
                Font = new Font("Segoe UI Black", 8F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(card.Width - 120, 16),
                Size = new Size(100, 20)
            };

            switch (req.Status)
            {
                case "PENDING":
                    lblStatus.ForeColor = Color.FromArgb(234, 179, 8); // Amber
                    break;
                case "ACCEPTED":
                    lblStatus.ForeColor = Color.FromArgb(74, 222, 128); // Green
                    break;
                case "COMPLETED":
                    lblStatus.ForeColor = Color.FromArgb(161, 161, 170); // Muted gray
                    break;
                case "DECLINED":
                    lblStatus.ForeColor = Color.FromArgb(239, 68, 68); // Red
                    break;
                default:
                    lblStatus.ForeColor = Color.FromArgb(234, 179, 8);
                    break;
            }
            card.Controls.Add(lblStatus);

            // 4. Trade Offer Detail: Wants: "[Wants]" ⇌ Offers: "[Offers]"
            Label lblExchange = new Label
            {
                Text = $"Wants: \"{req.WantsSkill}\"  ⇌  Offers: \"{req.OffersSkill}\"",
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(200, 215, 205),
                Location = new Point(70, 42),
                AutoSize = true
            };
            card.Controls.Add(lblExchange);

            // 5. Date & Location info
            string locText = string.IsNullOrWhiteSpace(req.Location) ? "" : $"  📍  {req.Location}";
            Label lblMeta = new Label
            {
                Text = $"📅 {req.RequestDateTime:ddd, MMM d, yyyy @ h:mm tt}{locText}",
                Font = new Font("Segoe UI", 8F),
                ForeColor = Color.FromArgb(140, 160, 145),
                Location = new Point(70, 68),
                AutoSize = true
            };
            card.Controls.Add(lblMeta);

            // 6. Note / Message
            string noteText = string.IsNullOrWhiteSpace(req.Note) ? "No message provided." : $"Note: \"{req.Note}\"";
            Label lblNote = new Label
            {
                Text = noteText,
                Font = new Font("Segoe UI", 8F, FontStyle.Italic),
                ForeColor = Color.FromArgb(130, 150, 135),
                Location = new Point(70, 92),
                Size = new Size(card.Width - 90, 20),
                AutoEllipsis = true
            };
            card.Controls.Add(lblNote);

            // 7. Action Buttons (bottom row)
            int btnY = 124;
            int currentBtnX = 70;

            // Details Button
            Button btnDetails = CreateButton("Details", Color.FromArgb(32, 45, 36), Color.FromArgb(220, 235, 225), new Size(78, 28));
            btnDetails.Location = new Point(currentBtnX, btnY);
            btnDetails.Click += (s, e) => ShowRequestDetails(req);
            card.Controls.Add(btnDetails);
            currentBtnX += 86;

            // Conditional Action Buttons based on status
            switch (req.Status)
            {
                case "PENDING":
                    Button btnAccept = CreateButton("✓ Accept", Color.FromArgb(16, 185, 129), Color.White, new Size(88, 28));
                    btnAccept.Font = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold);
                    btnAccept.Location = new Point(currentBtnX, btnY);
                    btnAccept.Click += (s, e) => AcceptRequest(req);
                    card.Controls.Add(btnAccept);
                    currentBtnX += 96;

                    Button btnReject = CreateButton("✗ Decline", Color.FromArgb(239, 68, 68), Color.White, new Size(88, 28));
                    btnReject.Font = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold);
                    btnReject.Location = new Point(currentBtnX, btnY);
                    btnReject.Click += (s, e) => RejectRequest(req);
                    card.Controls.Add(btnReject);
                    currentBtnX += 96;

                    Button btnBlockPending = CreateButton("🚫 Block Student", Color.FromArgb(55, 25, 28), Color.FromArgb(248, 113, 113), new Size(125, 28));
                    btnBlockPending.Font = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold);
                    btnBlockPending.Location = new Point(currentBtnX, btnY);
                    btnBlockPending.Click += (s, e) => BlockRequester(req);
                    card.Controls.Add(btnBlockPending);
                    break;

                case "ACCEPTED":
                    Button btnComplete = CreateButton("🎓 Mark Completed", Color.FromArgb(50, 75, 58), Color.White, new Size(130, 28));
                    btnComplete.Location = new Point(currentBtnX, btnY);
                    btnComplete.Click += (s, e) => MarkCompleted(req);
                    card.Controls.Add(btnComplete);
                    currentBtnX += 138;

                    Button btnCancelOngoing = CreateButton("✕ Cancel Trade", Color.FromArgb(185, 28, 28), Color.White, new Size(120, 28));
                    btnCancelOngoing.Location = new Point(currentBtnX, btnY);
                    btnCancelOngoing.Click += (s, e) => CancelOngoingTrade(req);
                    card.Controls.Add(btnCancelOngoing);
                    currentBtnX += 128;

                    Button btnBlockAccepted = CreateButton("🚫 Block Student", Color.FromArgb(55, 25, 28), Color.FromArgb(248, 113, 113), new Size(125, 28));
                    btnBlockAccepted.Font = new Font("Segoe UI Semibold", 8.5F, FontStyle.Bold);
                    btnBlockAccepted.Location = new Point(currentBtnX, btnY);
                    btnBlockAccepted.Click += (s, e) => BlockRequester(req);
                    card.Controls.Add(btnBlockAccepted);
                    break;

                case "COMPLETED":
                    break;
            }

            return card;
        }

        private Button CreateButton(string text, Color backColor, Color foreColor, Size size)
        {
            Button btn = new Button
            {
                Text = text,
                BackColor = backColor,
                ForeColor = foreColor,
                Size = size,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 8.5F),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        #region Actions & Handlers

        private void AcceptRequest(TradeRequestModel req)
        {
            if (req == null) return;

            using Form dlg = new Form
            {
                Text = "Confirm Trade Request",
                ClientSize = new Size(470, 501),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.FromArgb(24, 24, 27)
            };

            var confirmControl = new UCStudents.uc_RequestConfirmation
            {
                Dock = DockStyle.Fill
            };
            confirmControl.LoadRequest(req);

            dlg.Controls.Add(confirmControl);

            if (dlg.ShowDialog(this) == DialogResult.OK || confirmControl.IsConfirmed)
            {
                UpdateDatabaseStatus(req.RequestId, "Accepted");
                LoadIncomingRequests();
                MessageBox.Show($"Request from {req.RequesterName} is now ACCEPTED!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void RejectRequest(TradeRequestModel req)
        {
            var res = MessageBox.Show(
                $"Are you sure you want to decline this trade request from {req.RequesterName}?",
                "Decline Trade Request",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (res == DialogResult.Yes)
            {
                UpdateDatabaseStatus(req.RequestId, "Declined");
                LoadIncomingRequests();
            }
        }

        private void MarkCompleted(TradeRequestModel req)
        {
            var res = MessageBox.Show(
                $"Mark trade exchange with {req.RequesterName} as COMPLETED?\n\nBoth skills will be marked fulfilled.",
                "Mark Exchange Completed",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (res == DialogResult.Yes)
            {
                UpdateDatabaseStatus(req.RequestId, "Completed");
                LoadIncomingRequests();
                MessageBox.Show($"Trade with {req.RequesterName} marked as COMPLETED!", "Exchange Completed", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void CancelOngoingTrade(TradeRequestModel req)
        {
            var res = MessageBox.Show(
                $"Are you sure you want to cancel this ongoing trade with {req.RequesterName}?",
                "Cancel Ongoing Trade",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (res == DialogResult.Yes)
            {
                UpdateDatabaseStatus(req.RequestId, "Declined");
                LoadIncomingRequests();
                MessageBox.Show($"Ongoing trade with {req.RequesterName} has been cancelled.", "Trade Cancelled", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void BlockRequester(TradeRequestModel req)
        {
            if (req == null) return;

            var res = MessageBox.Show(
                $"Block {req.RequesterName} from requesting any of your skill listings?\n\n" +
                "• All pending and ongoing trades from them will be declined (they will be notified that you declined).\n" +
                "• All of your listings will be hidden from their marketplace until you unblock them in your Dashboard.",
                "Block Student",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (res != DialogResult.Yes) return;

            try
            {
                int blockerId = UserSession.UserId;
                string blockerName = UserSession.FullName?.Trim() ?? string.Empty;
                int blockedUserId = req.RequesterUserId ?? 0;

                using MySqlConnection conn = DatabaseHelper.GetConnection();
                conn.Open();

                if (blockedUserId <= 0)
                {
                    using MySqlCommand lookup = new MySqlCommand(
                        "SELECT UserId FROM tbl_users WHERE (@email != '' AND Email = @email) OR FullName = @name LIMIT 1", conn);
                    lookup.Parameters.AddWithValue("@email", req.RequesterEmail ?? "");
                    lookup.Parameters.AddWithValue("@name", req.RequesterName ?? "");
                    object? uidObj = lookup.ExecuteScalar();
                    if (uidObj != null && uidObj != DBNull.Value)
                    {
                        blockedUserId = Convert.ToInt32(uidObj);
                    }
                }

                if (blockerId <= 0 || blockedUserId <= 0)
                {
                    MessageBox.Show("Could not resolve the student account to block.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var declinedIds = new List<int>();
                using MySqlTransaction tx = conn.BeginTransaction();
                try
                {
                    using (MySqlCommand insBlock = new MySqlCommand(
                        "INSERT IGNORE INTO tbl_blocked_students (BlockerUserId, BlockedUserId) VALUES (@blocker, @blocked)", conn, tx))
                    {
                        insBlock.Parameters.AddWithValue("@blocker", blockerId);
                        insBlock.Parameters.AddWithValue("@blocked", blockedUserId);
                        insBlock.ExecuteNonQuery();
                    }

                    using (MySqlCommand findOpen = new MySqlCommand(
                        @"SELECT r.RequestId
                          FROM tbl_traderequests r
                          INNER JOIN tbl_skills s ON r.TargetSkillId = s.SkillId
                          WHERE (s.UserId = @blocker OR (@blockerName != '' AND s.OfferedBy = @blockerName))
                            AND ((@reqEmail != '' AND r.SenderEmail = @reqEmail) OR (@reqName != '' AND r.SenderName = @reqName))
                            AND r.Status IN ('Pending', 'Accepted')", conn, tx))
                    {
                        findOpen.Parameters.AddWithValue("@blocker", blockerId);
                        findOpen.Parameters.AddWithValue("@blockerName", blockerName);
                        findOpen.Parameters.AddWithValue("@reqEmail", req.RequesterEmail ?? "");
                        findOpen.Parameters.AddWithValue("@reqName", req.RequesterName ?? "");
                        using MySqlDataReader r = findOpen.ExecuteReader();
                        while (r.Read())
                        {
                            declinedIds.Add(Convert.ToInt32(r["RequestId"]));
                        }
                    }

                    if (declinedIds.Count > 0)
                    {
                        using MySqlCommand decCmd = new MySqlCommand(
                            @"UPDATE tbl_traderequests r
                              INNER JOIN tbl_skills s ON r.TargetSkillId = s.SkillId
                              SET r.Status = 'Declined'
                              WHERE (s.UserId = @blocker OR (@blockerName != '' AND s.OfferedBy = @blockerName))
                                AND ((@reqEmail != '' AND r.SenderEmail = @reqEmail) OR (@reqName != '' AND r.SenderName = @reqName))
                                AND r.Status IN ('Pending', 'Accepted')", conn, tx);
                        decCmd.Parameters.AddWithValue("@blocker", blockerId);
                        decCmd.Parameters.AddWithValue("@blockerName", blockerName);
                        decCmd.Parameters.AddWithValue("@reqEmail", req.RequesterEmail ?? "");
                        decCmd.Parameters.AddWithValue("@reqName", req.RequesterName ?? "");
                        decCmd.ExecuteNonQuery();
                    }

                    tx.Commit();
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
                conn.Close();

                string traderName = string.IsNullOrWhiteSpace(blockerName) ? "The trader" : blockerName;
                foreach (int declinedId in declinedIds)
                {
                    NotificationHelper.NotifyTradeStatusUpdate(declinedId, "Declined", traderName);
                }

                LoadIncomingRequests();
                MessageBox.Show(
                    $"{req.RequesterName} has been blocked. Your listings are now hidden from their marketplace until you unblock them in your Dashboard.",
                    "Student Blocked",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not block student: {ex.Message}", "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdateDatabaseStatus(int requestId, string newStatus)
        {
            try
            {
                using MySqlConnection conn = DatabaseHelper.GetConnection();
                conn.Open();

                MySqlCommand cmd = new MySqlCommand();
                cmd.CommandText = "UPDATE tbl_traderequests SET Status = @status WHERE RequestId = @id";
                cmd.Connection = conn;
                cmd.Parameters.AddWithValue("@status", newStatus);
                cmd.Parameters.AddWithValue("@id", requestId);
                cmd.ExecuteNonQuery();

                conn.Close();

                // Notify requester of status change (listings remain Active and reusable for other trades)
                string studentName = string.IsNullOrWhiteSpace(UserSession.FullName) ? "Skill Owner" : UserSession.FullName;
                NotificationHelper.NotifyTradeStatusUpdate(requestId, newStatus, studentName);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error updating request status: {ex.Message}");
            }
        }

        private void ShowRequestDetails(TradeRequestModel req)
        {
            if (req == null) return;

            using Form dlg = new Form
            {
                Text = "Transaction Details",
                ClientSize = new Size(470, 501),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.FromArgb(24, 24, 27)
            };

            var detailsControl = new UCStudents.uc_Requestdetails
            {
                Dock = DockStyle.Fill
            };
            detailsControl.LoadDetails(req);

            dlg.Controls.Add(detailsControl);
            dlg.ShowDialog(this);
        }

        private static string ExtractInitials(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return "U";
            string[] parts = fullName.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1) return parts[0].Substring(0, Math.Min(2, parts[0].Length)).ToUpper();
            return $"{parts[0][0]}{parts[parts.Length - 1][0]}".ToUpper();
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

        #endregion
    }
}
