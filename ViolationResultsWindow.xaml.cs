using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using Autodesk.Revit.DB;

namespace ZiguratHighlightViolations
{
    public partial class ViolationResultsWindow : Window
    {
        public List<ViolationRecord> Violations { get; set; }

        public ViolationResultsWindow(List<ViolationRecord> violations)
        {
            InitializeComponent();
            Violations = violations ?? new List<ViolationRecord>();
            dgViolations.ItemsSource = Violations;
        }

        private void ExportCSV_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string path = Path.Combine(desktop, $"Violations_{DateTime.Now:yyyyMMdd_HHmmss}.csv");

                using (var sw = new StreamWriter(path))
                {
                    sw.WriteLine("ElementId,Location,Rule,SuggestedFix");

                    foreach (var v in Violations)
                    {
                        string elementIdStr = v.ElementId == ElementId.InvalidElementId
                            ? "-1"
                            : v.ElementId.Value.ToString();

                        string esc(string s) => "\"" + (s?.Replace("\"", "\"\"") ?? "") + "\"";

                        sw.WriteLine($"{elementIdStr},{esc(v.Location)},{esc(v.Rule)},{esc(v.SuggestedFix)}");
                    }
                }

                MessageBox.Show($"CSV exported to:\n{path}", "Export Complete",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to export CSV:\n" + ex.Message, "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
