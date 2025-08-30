using System.Windows;

namespace ZiguratHighlightViolations
{
    public partial class RuleSelectionWindow : Window
    {
        public bool CheckDoorWidth => chkDoorWidth.IsChecked ?? false;
        public bool CheckDoorHeight => chkDoorHeight.IsChecked ?? false;
        public bool CheckCorridorWidth => chkCorridorWidth.IsChecked ?? false;
        public bool CheckDeadEndCorridor => chkDeadEndCorridor.IsChecked ?? false;
        public bool CheckTravelDistance => chkTravelDistance.IsChecked ?? false;

        public RuleSelectionWindow()
        {
            InitializeComponent();
        }

        private void OK_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}