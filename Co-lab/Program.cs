using System;
using System.Windows.Forms;

namespace Co_LAB
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) =>
            {
                MessageBox.Show(
                    "Something went wrong. Please try again or restart Co-LAB.",
                    "Co-LAB",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };

            ApplicationConfiguration.Initialize();
            DatabaseHelper.EnsureSchema();
            Application.ApplicationExit += (s, e) => { UserSession.EndSession(); };

            while (true)
            {
                using (LoginForm loginForm = new LoginForm())
                {
                    DialogResult result = loginForm.ShowDialog();
                    if (result != DialogResult.OK)
                    {
                        break;
                    }
                }

                if (!UserSession.IsLoggedIn)
                {
                    break;
                }

                StudentMainForm.CurrentStudentName = UserSession.FullName;

                if (UserSession.Role == "Student")
                {
                    Application.Run(new StudentMainForm());

                    if (UserSession.SignedOut)
                    {
                        UserSession.SignedOut = false;
                        continue;
                    }
                    else
                    {
                        break;
                    }
                }
                else if (UserSession.Role == "Admin")
                {
                    Application.Run(new AdminMainForm());

                    if (UserSession.SignedOut)
                    {
                        UserSession.SignedOut = false;
                        continue;
                    }
                    else
                    {
                        break;
                    }
                }
                else
                {
                    break;
                }
            }
        }
    }
}
