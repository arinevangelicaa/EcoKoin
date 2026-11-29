using System.Windows;
using EcoKoin.WPF.Views;

namespace EcoKoin.WPF
{
    public partial class MainWindow
    {
        public void ShowFullLogin()
        {
            var login = new LoginWindow();
            EcoKoin.WPF.Models.WindowPlacement.Inherit(this, login);

            Application.Current.MainWindow = login;

            login.Show();

            Close();
        }
    }
}