using System.Windows;
using System.Windows.Controls;
using AutoIME.Fluent.Models;
using Wpf.Ui.Controls;

namespace AutoIME.Fluent.Views
{
    public partial class RuleEditWindow : FluentWindow
    {
        public TargetRule ResultRule { get; private set; }

        public RuleEditWindow(TargetRule? existingRule = null)
        {
            InitializeComponent();

            if (existingRule != null)
            {
                DialogTitleText.Text = "编辑目标软件规则";
                NameTextBox.Text = existingRule.Name;
                ExeTextBox.Text = existingRule.Exe;
                LangComboBox.SelectedIndex = existingRule.TargetLang.Equals("zh", System.StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                ShieldSwitch.IsChecked = existingRule.Shield;
                ResultRule = new TargetRule
                {
                    Id = existingRule.Id,
                    Name = existingRule.Name,
                    Exe = existingRule.Exe,
                    TargetLang = existingRule.TargetLang,
                    Shield = existingRule.Shield,
                    Desc = existingRule.Desc
                };
            }
            else
            {
                DialogTitleText.Text = "添加目标软件规则";
                ResultRule = new TargetRule();
            }
        }

        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            string name = NameTextBox.Text?.Trim() ?? "";
            string exe = ExeTextBox.Text?.Trim().ToLower() ?? "";

            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(exe))
            {
                System.Windows.MessageBox.Show("请完整填写软件名称与可执行文件名！", "提示", System.Windows.MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            ResultRule.Name = name;
            ResultRule.Exe = exe;
            ResultRule.TargetLang = (LangComboBox.SelectedItem is ComboBoxItem item && item.Tag?.ToString() == "zh") ? "zh" : "en";
            ResultRule.Shield = ShieldSwitch.IsChecked ?? true;
            ResultRule.Desc = $"目标进程: {exe}";

            DialogResult = true;
            Close();
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
