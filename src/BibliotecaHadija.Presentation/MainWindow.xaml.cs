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
        SizeChanged += (_, _) => Workspace.Margin = new Thickness(ActualWidth < 1050 ? 16 : 24);
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(viewModel.Page) or nameof(viewModel.IsBusy) && !viewModel.IsBusy)
            {
                Dispatcher.InvokeAsync(() => FocusCurrentAction(viewModel), DispatcherPriority.Loaded);
            }
        };
        viewModel.AddCoverCommand.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(viewModel.AddCoverCommand.ExecutionTask) && !viewModel.AddCoverCommand.IsRunning)
                Dispatcher.InvokeAsync(() => FocusCurrentAction(viewModel, true), DispatcherPriority.ContextIdle);
        };
        viewModel.Organization.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(OrganizationViewModel.Editing) or nameof(OrganizationViewModel.Kind))
                Dispatcher.InvokeAsync(() => FocusCurrentAction(viewModel), DispatcherPriority.Loaded);
        };
    }

    private void FocusCurrentAction(MainWindowViewModel viewModel, bool addingCover = false)
    {
        if (RetryButton.IsVisible)
            RetryButton.Focus();
        else if (viewModel.Page is LibraryPage.Editor or LibraryPage.Organization)
        {
            var name = viewModel.Page == LibraryPage.Organization ? "NameInput" : addingCover ? "AddCoverButton" :
                viewModel.Editor?.VolumeError is not null ? "VolumeInput" : "TitleInput";
            if (PageHost.ContentTemplate?.FindName(name, PageHost) is Control input)
            {
                input.Focus();
                input.BringIntoView();
            }
        }
        else if (BackButton.IsVisible)
            BackButton.Focus();
        else
            NewBookButton.Focus();
    }
}
