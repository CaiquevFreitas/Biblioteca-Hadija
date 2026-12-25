using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;
using BibliotecaHadija.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BibliotecaHadija.Presentation.ViewModels;

public enum LibraryPage { Home, Library, Organization, Details, Editor }

public sealed record BookCard(BookDetails Book)
{
    public string Authors => Names(Book.Authors, "Autoria não informada");
    public string Genres => Names(Book.Genres, "Sem gênero");
    public string Series => (Book.Series?.Name ?? "Sem coleção ou série") +
        (Book.VolumeNumber is int volume ? $" · Volume {volume}" : "");
    public DateTime LocalCreatedAt => Book.CreatedAt.ToLocalTime();
    public string Status => Book.Reading.Status switch
    {
        ReadingStatus.Read => "Lido",
        ReadingStatus.Reading => "Lendo",
        _ => "Não iniciado"
    };
    public string FavoriteAction => Book.IsFavorite ? "Remover dos favoritos" : "Adicionar aos favoritos";
    public string Progress => Book.Reading.Percentage is decimal percent
        ? $"{Book.Reading.CurrentPage} de {Book.Reading.PageCount} · {percent:0.#}%"
        : $"Página {Book.Reading.CurrentPage} · total desconhecido";
    public string Dates => $"Início em {DateLabel(Book.Reading.StartedAt)}   ·   Conclusão em {DateLabel(Book.Reading.FinishedAt)}";

    private static string DateLabel(DateOnly? date) => date?.ToString("dd'/'MM'/'yyyy") ?? "—";

    private static string Names(IReadOnlyList<BookLabel> items, string fallback) =>
        items.Count == 0 ? fallback : string.Join(", ", items.Select(i => i.Name));
}

public partial class MainWindowViewModel(BookService books, CatalogService catalog, CoverService covers,
    IBookDialogs dialogs) : ObservableObject
{
    public OrganizationViewModel Organization { get; } = new(dialogs);
    public CoverService CoverService => covers;
    private LibraryPage _returnPage;
    private BookSearch _applied = new();
    [ObservableProperty] private BookSearchViewModel _filters = new([], new());
    [ObservableProperty] private IReadOnlyList<BookCard> _inProgress = [];
    [ObservableProperty] private bool _isFiltered;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Heading))]
    private LibraryPage _page;

    [ObservableProperty] private IReadOnlyList<BookCard> _books = [];
    [ObservableProperty] private BookCard? _selected;
    [ObservableProperty] private BookEditorViewModel? _editor;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private bool _loadFailed;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsAvailable))]
    private bool _isBusy = true;

    public bool IsAvailable => !IsBusy;
    public string Heading => Page switch
    {
        LibraryPage.Home => "Início",
        LibraryPage.Editor => Editor?.Id == null ? "Novo livro" : "Editar livro",
        LibraryPage.Details => "Detalhes do livro",
        LibraryPage.Organization => "Organização",
        _ => "Minha biblioteca"
    };

    public bool CanClose() => !IsBusy && (!(Editor?.IsDirty == true || Organization.IsDirty) || dialogs.ConfirmDiscard());

    [RelayCommand]
    private void Navigate(LibraryPage page)
    {
        if (!CanClose())
            return;
        Organization.Reset();
        Editor = null;
        Selected = null;
        _returnPage = page;
        Filters = new(Organization.Catalog, _applied);
        if (!LoadFailed)
            Error = null;
        Page = page;
    }

    [RelayCommand]
    private void OpenBook(BookCard card)
    {
        Error = null;
        Selected = card;
        Page = LibraryPage.Details;
    }

    [RelayCommand]
    private void StartEditing()
    {
        Error = null;
        Editor = new BookEditorViewModel(Selected?.Book, Organization.Catalog, dialogs);
        Page = LibraryPage.Editor;
    }

    [RelayCommand]
    private void Back()
    {
        if (!CanClose())
            return;

        if (Page == LibraryPage.Details)
            Selected = null;
        Editor = null;
        Page = Selected is null ? _returnPage : LibraryPage.Details;
        Error = null;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsBusy = true;
        Error = null;
        try
        {
            var selectedId = Selected?.Book.Id;
            await RefreshAsync(selectedId);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private Task SearchAsync() => ApplyAsync(Filters.ToSearch());

    [RelayCommand]
    private Task ClearFiltersAsync() => ApplyAsync(new());

    [RelayCommand]
    private Task ClearTermAsync() => ApplyAsync(Filters.ToSearch() with { Term = "" });

    private async Task ApplyAsync(BookSearch search)
    {
        IsBusy = true;
        Error = null;
        try
        {
            await QueryAsync(search);
            Filters = new(Organization.Catalog, search);
        }
        catch (ValidationException ex) { Error = ex.Message; }
        catch (Exception) { Error = "Não foi possível pesquisar. Confira o acesso ao disco e tente novamente."; }
        finally { IsBusy = false; }
    }

    private async Task QueryAsync(BookSearch search)
    {
        Books = (await books.SearchAsync(search)).Select(b => new BookCard(b)).ToArray();
        _applied = search;
        IsFiltered = search != new BookSearch(Order: search.Order);
    }

    private async Task RefreshAsync(long? selectedId = null)
    {
        try
        {
            var entries = await catalog.ListAsync();
            Organization.Refresh(entries);
            Filters = new(entries, _applied);
            await QueryAsync(Filters.ToSearch());
            InProgress = IsFiltered
                ? (await books.SearchAsync(new(Status: ReadingStatus.Reading))).Select(b => new BookCard(b)).ToArray()
                : Books.Where(c => c.Book.Reading.Status == ReadingStatus.Reading).ToArray();
            Selected = selectedId is long id ? new BookCard(await books.GetAsync(id)) : null;
            if (Page != LibraryPage.Organization)
                Page = Selected is null ? _returnPage : LibraryPage.Details;
            LoadFailed = false;
        }
        catch (Exception)
        {
            LoadFailed = true;
            Error = "Não foi possível atualizar a biblioteca. Verifique o acesso ao disco e tente novamente.";
        }
    }

    [RelayCommand]
    private async Task AddCoverAsync()
    {
        if (Editor is not { } draft || dialogs.ChooseCover() is not { } path)
            return;

        IsBusy = true;
        draft.CoverError = null;
        try { draft.Add(await covers.ImportAsync(path)); }
        catch (ValidationException ex) { draft.CoverError = ex.Message; }
        catch (Exception) { draft.CoverError = "Não foi possível abrir a imagem. Verifique o arquivo e as permissões de leitura."; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private Task SaveAsync() => RunAsync(async () =>
    {
        if (Editor is not { } draft)
            return;
        try
        {
            var id = await books.SaveAsync(draft.Id, draft.ToInput());
            Editor = null;
            Page = _returnPage;
            await RefreshAsync(id);
        }
        catch (InvalidTitleException ex) { draft.TitleError = ex.Message; }
        catch (InvalidVolumeException ex) { draft.VolumeError = ex.Message; }
        catch (InvalidReadingException ex) { draft.Reading.Error = ex.Message; }
    });

    [RelayCommand]
    private Task ToggleFavoriteAsync(BookCard card) => RunAsync(async () =>
    {
        await books.ToggleFavoriteAsync(card.Book.Id);
        await RefreshAsync(Selected?.Book.Id);
    });

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (Selected is { } card && dialogs.ConfirmDeletion(card.Book))
            await RunAsync(async () =>
            {
                await books.DeleteAsync(card.Book.Id, confirmed: true);
                Selected = null;
                Page = _returnPage;
                await RefreshAsync();
            });
    }

    [RelayCommand]
    private Task SaveItemAsync() => RunAsync(async () =>
    {
        try
        {
            await catalog.SaveAsync(Organization.Kind, Organization.Editing?.Id, Organization.Name, Organization.Description);
            Organization.Reset();
            await RefreshAsync();
        }
        catch (ValidationException ex) { Organization.NameError = ex.Message; }
    });

    [RelayCommand]
    private async Task DeleteItemAsync(CatalogItem item)
    {
        if (!dialogs.ConfirmRemoval(item))
            return;
        await RunAsync(async () =>
        {
            await catalog.DeleteAsync(item, confirmed: true);
            if (Organization.Editing?.Id == item.Id)
                Organization.Reset();
            await RefreshAsync();
        });
    }

    private async Task RunAsync(Func<Task> operation)
    {
        IsBusy = true;
        Error = null;
        try { await operation(); }
        catch (Exception ex) when (ex is ValidationException or BookNotFoundException) { Error = ex.Message; }
        catch (Exception) { Error = "Não foi possível gravar as alterações. Verifique o espaço e as permissões do disco e tente novamente."; }
        finally { IsBusy = false; }
    }
}
