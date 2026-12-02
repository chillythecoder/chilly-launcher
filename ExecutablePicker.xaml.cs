
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;

namespace ChillyLauncher;

public partial class ExecutablePicker : Window
{
    public string? SelectedPath { get; private set; }

    public ExecutablePicker(IEnumerable<string> paths)
    {
        InitializeComponent();

        ExeList.ItemsSource = paths
            .Select(p => new ExeOption(p))
            .ToList();

        ExeList.SelectedIndex = 0;
    }

    private void Choose_Click(object sender, RoutedEventArgs e)
    {
        if (ExeList.SelectedItem is not ExeOption option)
        {
            System.Windows.MessageBox.Show(
                "Select an EXE first.",
                "Choose executable",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            return;
        }

        SelectedPath = option.Path;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private sealed class ExeOption
    {
        public string Path { get; }
        public string Name { get; }

        public ExeOption(string path)
        {
            Path = path;

            Name = System.IO.Path.GetFileName(path)
                + "   —   "
                + System.IO.Path.GetDirectoryName(path);
        }
    }
}
