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
        else if (viewModel.Page == LibraryPage.Settings &&
                 PageHost.ContentTemplate?.FindName("CreateBackupButton", PageHost) is Button backup)
            backup.Focus();
        else if (viewModel.Page is LibraryPage.Editor or LibraryPage.Organization)
        {
            var name = viewModel.Page == LibraryPage.Organization ? "NameInput" : addingCover ? "AddCoverButton" :
                viewModel.Editor?.TitleError is not null ? "TitleInput" :
                viewModel.Editor?.VolumeError is not null ? "VolumeInput" :
                viewModel.Editor?.Reading.Error is not null ? "PageCountInput" : "TitleInput";
            if (PageHost.ContentTemplate?.FindName(name, PageHost) is Control input)
            {
                input.Focus();
                if (name == "PageCountInput" && PageHost.ContentTemplate.FindName("ReadingPanel", PageHost) is Border panel)
                    panel.BringIntoView();
                else
                    input.BringIntoView();
            }
        }
        else if (viewModel.Page is LibraryPage.Rating or LibraryPage.History or LibraryPage.Statistics)
        {
            var name = viewModel.Page != LibraryPage.Rating ? "PageScroll" :
                viewModel.RatingEditor?.Mode == Domain.Enums.RatingMode.Criteria ? "CriteriaMode" : "DirectInput";
            if (PageHost.ContentTemplate?.FindName(name, PageHost) is Control target)
                target.Focus();
        }
        else if (BackButton.IsVisible)
            BackButton.Focus();
        else if (viewModel.Page == LibraryPage.Library &&
                 PageHost.ContentTemplate?.FindName("SearchInput", PageHost) is TextBox search)
            search.Focus();
        else
            NewBookButton.Focus();
    }
}
