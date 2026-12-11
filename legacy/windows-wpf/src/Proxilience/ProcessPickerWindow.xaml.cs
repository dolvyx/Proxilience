using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using Proxilience.Shared;
using MessageBox = System.Windows.MessageBox;

namespace Proxilience;

public partial class ProcessPickerWindow : Window
{
    public sealed record ProcessItem(string Name, string Path);

    private readonly ObservableCollection<ProcessItem> _all = new();
    private readonly ObservableCollection<ProcessItem> _view = new();
    private bool _refreshing;

    public ProcessItem? Selected { get; private set; }

    public ProcessPickerWindow()
    {
        InitializeComponent();
        ProcessList.ItemsSource = _view;
        ApplyLocalization();
        Loaded += async (_, _) => await RefreshAsync();
    }

    private void ApplyLocalization()
    {
        Title = Loc.T("picker.title");
        PickTitle.Text = Loc.T("picker.pick");
        BtnRefresh.Content = Loc.T("picker.refresh");
        BtnCancel.Content = Loc.T("picker.cancel");
        BtnAdd.Content = Loc.T("picker.add");
        FilterBox.ToolTip = Loc.T("picker.filter");
        ColProcess.Header = Loc.T("picker.process");
        ColPath.Header = Loc.T("picker.path");
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private void FilterBox_OnTextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => ApplyFilter();

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Add_Click(object sender, RoutedEventArgs e) => AcceptSelection();

    private void ProcessList_OnMouseDoubleClick(object sender, MouseButtonEventArgs e) => AcceptSelection();

    private void AcceptSelection()
    {
        if (ProcessList.SelectedItem is not ProcessItem item || string.IsNullOrWhiteSpace(item.Path))
        {
            MessageBox.Show(this, Loc.T("picker.needPath"), "Proxilience",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        Selected = item;
        DialogResult = true;
        Close();
    }

    private async Task RefreshAsync()
    {
        if (_refreshing)
        {
            return;
        }

        _refreshing = true;
        BtnRefresh.IsEnabled = false;
        try
        {
            var items = await Task.Run(EnumerateProcesses);
            _all.Clear();
            foreach (var item in items)
            {
                _all.Add(item);
            }

            ApplyFilter();
        }
        finally
        {
            _refreshing = false;
            BtnRefresh.IsEnabled = true;
        }
    }

    private static List<ProcessItem> EnumerateProcesses()
    {
        var result = new List<ProcessItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses().OrderBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var path = p.MainModule?.FileName;
                if (string.IsNullOrWhiteSpace(path) || !seen.Add(path))
                {
                    continue;
                }

                result.Add(new ProcessItem(p.ProcessName + ".exe", path));
            }
            catch
            {
                // Access denied for some system processes
            }
            finally
            {
                p.Dispose();
            }
        }

        return result;
    }

    private void ApplyFilter()
    {
        var q = (FilterBox.Text ?? string.Empty).Trim();
        _view.Clear();
        foreach (var item in _all)
        {
            if (q.Length == 0
                || item.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || item.Path.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                _view.Add(item);
            }
        }
    }
}
