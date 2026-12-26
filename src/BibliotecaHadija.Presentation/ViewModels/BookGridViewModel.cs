using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BibliotecaHadija.Presentation.ViewModels;

public partial class BookGridViewModel : ObservableObject
{
    // O WrapPanel cria um controle e solicita uma miniatura para cada item exibido.
    private const int PageSize = 24;
    private IReadOnlyList<BookCard> _cards = [];
    private int _page;

    [ObservableProperty] private BookCard[] _visibleCards = [];
    public bool HasPages => _cards.Count > PageSize;
    public string PageLabel => $"Página {_page + 1} de {LastPage + 1} · {_cards.Count} livros";
    private int LastPage => Math.Max(0, _cards.Count - 1) / PageSize;

    public void Update(IReadOnlyList<BookCard> cards, bool reset = false)
    {
        _cards = cards;
        OnPropertyChanged(nameof(HasPages));
        Show(reset ? 0 : _page);
    }

    private void Show(int page)
    {
        _page = Math.Clamp(page, 0, LastPage);
        VisibleCards = _cards.Skip(_page * PageSize).Take(PageSize).ToArray();
        OnPropertyChanged(nameof(PageLabel));
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
    }

    private bool CanGoBack => _page > 0;
    private bool CanGoForward => _page < LastPage;

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Previous() => Show(_page - 1);

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private void Next() => Show(_page + 1);
}
