using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using BibliotecaHadija.Presentation.ViewModels;

namespace BibliotecaHadija.Presentation;

public partial class MainWindow : Window
{
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Closing += (_, e) => e.Cancel = !viewModel.CanClose();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(viewModel.IsEditing) or nameof(viewModel.IsBusy) && !viewModel.IsBusy)
                Dispatcher.InvokeAsync(() => FocusCurrentAction(e.PropertyName == nameof(viewModel.IsEditing)),
                    DispatcherPriority.Loaded);
        };
    }

    private void FocusCurrentAction(bool enteringEditor)
    {
        if (TitleInput.IsVisible)
        {
            TitleInput.Focus();
            if (enteringEditor)
                TitleInput.SelectAll();
        }
        else if (RetryButton.IsVisible)
            RetryButton.Focus();
        else if (BookList.SelectedItem is { } book)
        {
            BookList.ScrollIntoView(book);
            BookList.UpdateLayout();
            (BookList.ItemContainerGenerator.ContainerFromItem(book) as ListBoxItem)?.Focus();
        }
        else
            NewBookButton.Focus();
    }
}
