using System.Windows.Controls;
using System.Windows.Input;
using UmaParser.Themes;
using UmaParser.ViewModels;

namespace UmaParser.Views;

public partial class PerformanceView : UserControl
{
    public PerformanceView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            AppTheme.Changed -= OnThemeChanged;
            AppTheme.Changed += OnThemeChanged;
        };
        Unloaded += (_, _) => AppTheme.Changed -= OnThemeChanged;
    }

    private void NameFilterBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || DataContext is not PerformanceViewModel viewModel)
        {
            return;
        }

        viewModel.ClearNameFilterCommand.Execute(null);
        e.Handled = true;
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        LegendView.InvalidateVisual();
        AxisView.InvalidateVisual();
        ChartView.InvalidateVisual();
    }
}
