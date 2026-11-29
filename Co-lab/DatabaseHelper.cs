using System;
using MySql.Data.MySqlClient;

namespace Co_LAB
{
    public static class DatabaseHelper
    {
        public static string ConnectionString = "server=localhost; database=db_colab; uid=root";

        public static MySqlConnection GetConnection()
        {
            return new MySqlConnection(ConnectionString);
        }

        /// <summary>
        /// Idempotently applies lightweight schema updates (Withdrawn status, tbl_blocked_students, Flagged normalization)
        /// so existing local databases work without requiring a full re-import.
        /// </summary>
        public static void EnsureSchema()
        {
            try
            {
                using MySqlConnection conn = GetConnection();
                conn.Open();

                using (MySqlCommand cmd = new MySqlCommand(
                    @"CREATE TABLE IF NOT EXISTS `tbl_blocked_students` (
                        `BlockId` INT AUTO_INCREMENT PRIMARY KEY,
                        `BlockerUserId` INT NOT NULL,
                        `BlockedUserId` INT NOT NULL,
                        `BlockedAt` DATETIME DEFAULT CURRENT_TIMESTAMP,
                        UNIQUE KEY `uq_blocker_blocked` (`BlockerUserId`, `BlockedUserId`),
                        FOREIGN KEY (`BlockerUserId`) REFERENCES `tbl_users`(`UserId`) ON DELETE CASCADE,
                        FOREIGN KEY (`BlockedUserId`) REFERENCES `tbl_users`(`UserId`) ON DELETE CASCADE
                    ) ENGINE=InnoDB;", conn))
                {
                    cmd.ExecuteNonQuery();
                }

                using (MySqlCommand checkEnum = new MySqlCommand(
                    @"SELECT COLUMN_TYPE FROM INFORMATION_SCHEMA.COLUMNS
                      WHERE TABLE_SCHEMA = DATABASE()
                        AND TABLE_NAME = 'tbl_traderequests'
                        AND COLUMN_NAME = 'Status' LIMIT 1", conn))
                {
                    string colType = checkEnum.ExecuteScalar()?.ToString() ?? "";
                    if (!string.IsNullOrEmpty(colType) && !colType.Contains("Withdrawn", StringComparison.OrdinalIgnoreCase))
                    {
                        using MySqlCommand alterCmd = new MySqlCommand(
                            "ALTER TABLE `tbl_traderequests` MODIFY COLUMN `Status` ENUM('Pending','Accepted','Declined','Completed','Withdrawn') DEFAULT 'Pending'", conn);
                        alterCmd.ExecuteNonQuery();
                    }
                }

                // Normalize any legacy 'Under Review' listings to 'Flagged'
                using (MySqlCommand normCmd = new MySqlCommand(
                    "UPDATE tbl_skills SET Status = 'Flagged' WHERE Status = 'Under Review'", conn))
                {
                    normCmd.ExecuteNonQuery();
                }

                conn.Close();
            }
            catch
            {
                // Ignore if database is offline at startup
            }
        }
    }
}