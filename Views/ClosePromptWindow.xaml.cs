using System.Windows;
using Wpf.Ui.Controls;

namespace AutoIME.Fluent.Views
{
    public enum CloseAction
    {
        None,
        MinimizeToTray,
        ExitApplication
    }

    public partial class ClosePromptWindow : FluentWindow
    {
        public CloseAction ChosenAction { get; private set; } = CloseAction.None;
        public bool RememberChoice => RememberCheckBox.IsChecked == true;

        public ClosePromptWindow()
        {
            InitializeComponent();
        }

        private void OnMinimizeToTrayClick(object sender, RoutedEventArgs e)
        {
            ChosenAction = CloseAction.MinimizeToTray;
            DialogResult = true;
            Close();
        }

        private void OnExitAppClick(object sender, RoutedEventArgs e)
        {
            ChosenAction = CloseAction.ExitApplication;
            DialogResult = true;
            Close();
        }
    }
}
