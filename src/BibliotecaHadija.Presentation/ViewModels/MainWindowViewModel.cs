using CommunityToolkit.Mvvm.Input;

namespace BibliotecaHadija.Presentation.ViewModels;

public partial class MainWindowViewModel
{
    public string Title => "Biblioteca da Hadija";
    public string Status => "A biblioteca está em preparação.";

    public event EventHandler? CloseRequested;

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);
}
