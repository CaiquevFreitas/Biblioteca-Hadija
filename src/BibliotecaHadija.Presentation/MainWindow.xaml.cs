using System.Windows;
using BibliotecaHadija.Presentation.ViewModels;

namespace BibliotecaHadija.Presentation;

public partial class MainWindow : Window
{
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.CloseRequested += (_, _) => Close();
    }
}
