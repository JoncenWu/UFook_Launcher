using Avalonia.Controls;
using UFookLauncher.ViewModels;

namespace UFookLauncher.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (DataContext is MainViewModel viewModel)
        {
            _ = viewModel.LoadAccountCommand.ExecuteAsync(null);
        }
    }
}
