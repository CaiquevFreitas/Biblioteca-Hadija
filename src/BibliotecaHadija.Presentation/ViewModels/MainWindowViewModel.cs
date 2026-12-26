using System.ComponentModel.DataAnnotations;
using System.Reflection;
using BibliotecaHadija.Application.Backup;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Application.Ratings;
using BibliotecaHadija.Application.Statistics;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;
using BibliotecaHadija.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BibliotecaHadija.Presentation.ViewModels;

public enum LibraryPage { Home, Library, Organization, History, Statistics, Settings, Details, Editor, Rating }

public sealed record BookCard(BookDetails Book)
{
    public string Authors => Names(Book.Authors, "Autoria não informada");
    public string Genres => Names(Book.Genres, "Sem gênero");
    public string Series => (Book.Series?.Name ?? "Sem coleção ou série") +
        (Book.VolumeNumber is int volume ? $" · Volume {volume}" : "");
    public DateTime LocalCreatedAt => Book.CreatedAt.ToLocalTime();
    public string RatingAction => Book.Rating is null ? "Avaliar livro" : "Editar avaliação";
    public string RatingLabel => Book.Rating is { } rating
        ? $"{RatingEditorViewModel.Format(rating.FinalScore)} / 10 · {(rating.Mode == RatingMode.Direct ? "Nota direta" : "Por critérios")}"
        : "Sem avaliação";
    public IReadOnlyList<string> Marks { get; init; } = [];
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
    IBookDialogs dialogs, RatingService ratings, IStatisticsQuery statistics, BackupService backups) : ObservableObject
{
    public string VersionLabel => $"Biblioteca da Hadija  ·  Versão {typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion}";
    [ObservableProperty] private string? _backupStatus;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsAvailable))] private bool _recoveryRequired;
    public OrganizationViewModel Organization { get; } = new(dialogs);
    public BookGridViewModel LibraryGrid { get; } = new();
    public BookGridViewModel ReadingGrid { get; } = new();
    public CoverService CoverService => covers;
    private LibraryPage _returnPage;
    private BookSearch _applied = new();
    [ObservableProperty] private BookSearchViewModel _filters = new([], new());
    [ObservableProperty] private IReadOnlyList<BookCard> _inProgress = [];
    [ObservableProperty] private bool _isFiltered;
    [ObservableProperty] private RatingEditorViewModel? _ratingEditor;
    [ObservableProperty] private SummaryViewModel _summary = new(new(0, 0, 0, 0, 0, null, []));

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Heading))]
    private LibraryPage _page;

    [ObservableProperty] private IReadOnlyList<BookCard> _books = [];
    [ObservableProperty] private BookCard? _selected;
    [ObservableProperty] private BookEditorViewModel? _editor;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private bool _loadFailed;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsAvailable))]
    private bool _isBusy = true;

    public bool IsAvailable => !IsBusy && !RecoveryRequired;
    public string Heading => Page switch
    {
        LibraryPage.Home => "Início",
        LibraryPage.Editor => Editor?.Id == null ? "Novo livro" : "Editar livro",
        LibraryPage.Details => "Detalhes do livro",
        LibraryPage.History => "Histórico",
        LibraryPage.Statistics => "Estatísticas",
        LibraryPage.Settings => "Configurações",
        LibraryPage.Rating => "Avaliação do livro",
        LibraryPage.Organization => "Organização",
        _ => "Minha biblioteca"
    };

    public bool CanClose() => !IsBusy && (!(Editor?.IsDirty == true || Organization.IsDirty ||
        RatingEditor?.IsDirty == true) || dialogs.ConfirmDiscard());

    [RelayCommand]
    private void Navigate(LibraryPage page)
    {
        if (!IsAvailable || !CanClose())
            return;
        BackupStatus = null;
        Organization.Reset();
        Editor = null;
        RatingEditor = null;
        Selected = null;
        _returnPage = page;
        Filters = new(Organization.Catalog, _applied);
        if (!LoadFailed)
            Error = null;
        Page = page;
    }

    [RelayCommand]
    private async Task OpenBookAsync(long id)
    {
        IsBusy = true;
        Error = null;
        try
        {
            Selected = await GetCardAsync(id);
            Page = LibraryPage.Details;
        }
        catch (BookNotFoundException ex) { Error = ex.Message; }
        catch (Exception) { Error = "Não foi possível abrir o livro. Confira o acesso ao disco e tente novamente."; }
        finally { IsBusy = false; }
    }

    private async Task<BookCard> GetCardAsync(long id)
    {
        var book = await books.GetAsync(id);
        var marks = book.Rating?.Marks.ToDictionary(m => m.CriterionId) ?? [];
        return new BookCard(book)
        {
            Marks = Organization.Catalog.Where(c => c.Kind == CatalogKind.Criterion && marks.ContainsKey(c.Id))
                .Select(c => $"{c.Name} · {(marks[c.Id].Score is decimal score ? RatingEditorViewModel.Format(score) : "Não se aplica")}")
                .ToArray()
        };
    }

    [RelayCommand]
    private void EditRating()
    {
        Error = null;
        RatingEditor = new(Selected!.Book.Rating, Organization.Catalog);
        Page = LibraryPage.Rating;
    }

    [RelayCommand]
    private Task SaveRatingAsync() => RunAsync(async () =>
    {
        if (RatingEditor is not { } draft || Selected is not { } card)
            return;
        try
        {
            var value = draft.ToValue();
            if (draft.ModeChanged && !dialogs.ConfirmRatingChange())
                return;
            await ratings.SaveAsync(card.Book.Id, value, draft.ModeChanged);
            RatingEditor = null;
            Page = LibraryPage.Details;
            await RefreshAsync(card.Book.Id);
        }
        catch (ValidationException ex) { draft.Error = ex.Message; }
    });

    [RelayCommand]
    private async Task RemoveRatingAsync()
    {
        if (Selected is { } card && dialogs.ConfirmRatingRemoval())
            await RunAsync(async () =>
            {
                await ratings.RemoveAsync(card.Book.Id, true);
                await RefreshAsync(card.Book.Id);
            });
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
        RatingEditor = null;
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
            await QueryAsync(search, reset: true);
            Filters = new(Organization.Catalog, search);
        }
        catch (ValidationException ex) { Error = ex.Message; }
        catch (Exception) { Error = "Não foi possível pesquisar. Confira o acesso ao disco e tente novamente."; }
        finally { IsBusy = false; }
    }

    private async Task QueryAsync(BookSearch search, bool reset)
    {
        Books = (await books.SearchAsync(search)).Select(b => new BookCard(b)).ToArray();
        LibraryGrid.Update(Books, reset);
        _applied = search;
        IsFiltered = search != new BookSearch(Order: search.Order);
    }

    private async Task RefreshAsync(long? selectedId = null, bool reset = false)
    {
        try
        {
            var entries = await catalog.ListAsync();
            Organization.Refresh(entries);
            Filters = new(entries, _applied);
            await QueryAsync(Filters.ToSearch(), reset);
            InProgress = IsFiltered
                ? (await books.SearchAsync(new(Status: ReadingStatus.Reading))).Select(b => new BookCard(b)).ToArray()
                : Books.Where(c => c.Book.Reading.Status == ReadingStatus.Reading).ToArray();
            ReadingGrid.Update(InProgress, reset);
            Summary = new(await statistics.GetAsync());
            Selected = selectedId is long id ? await GetCardAsync(id) : null;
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
    private async Task ToggleCriterionAsync(CatalogItem item)
    {
        if (item.IsActive && !dialogs.ConfirmDeactivation(item))
            return;
        await RunAsync(async () =>
        {
            await catalog.SetCriterionActiveAsync(item.Id, !item.IsActive, confirmed: true);
            await RefreshAsync();
        });
    }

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

    [RelayCommand]
    private Task CreateBackupAsync() => RunAsync(async () =>
    {
        BackupStatus = null;
        if (dialogs.ChooseBackupDirectory() is not { } directory) return;
        BackupStatus = "Criando e verificando o backup…";
        var name = await backups.CreateAsync(directory);
        BackupStatus = $"Backup criado na pasta escolhida. Arquivo {name}";
    });

    [RelayCommand]
    private Task RestoreBackupAsync() => RunAsync(async () =>
    {
        BackupStatus = null;
        if (dialogs.ChooseBackup() is not { } archive) return;
        BackupStatus = "Verificando o banco e as capas…";
        var restored = await backups.RestoreAsync(archive, created =>
        {
            if (!dialogs.ConfirmRestore(created)) return false;
            BackupStatus = "Preservando o acervo atual e restaurando o backup…";
            return true;
        });
        if (!restored)
        {
            BackupStatus = "Restauração cancelada. Seu acervo foi mantido.";
            return;
        }
        _applied = new();
        await RefreshAsync(reset: true);
        BackupStatus = "Backup restaurado. O acervo anterior foi guardado na pasta de manutenção.";
    });

    private async Task RunAsync(Func<Task> operation)
    {
        if (!IsAvailable) return;
        IsBusy = true;
        Error = null;
        try { await operation(); }
        catch (Exception ex) when (ex is ValidationException or BookNotFoundException) { Error = ex.Message; }
        catch (RecoveryRequiredException ex)
        {
            RecoveryRequired = true;
            Error = ex.Message;
        }
        catch (Exception) { Error = "Não foi possível gravar as alterações. Verifique o espaço e as permissões do disco e tente novamente."; }
        finally
        {
            if (Error is not null) BackupStatus = null;
            IsBusy = false;
        }
    }
}
