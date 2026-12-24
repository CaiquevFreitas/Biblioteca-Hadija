using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BibliotecaHadija.Presentation.ViewModels;

public partial class MainWindowViewModel(BookService books, IBookDialogs dialogs) : ObservableObject
{
    private BookDetails? _editing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private IReadOnlyList<BookDetails> _books = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDetails), nameof(LocalCreatedAt))]
    private BookDetails? _selectedBook;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBrowse), nameof(ShowDetails), nameof(IsEmpty), nameof(EditorHeading))]
    private bool _isEditing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBrowse), nameof(IsEmpty), nameof(IsAvailable))]
    private bool _isBusy = true;

    [ObservableProperty]
    private string _draftTitle = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTitleError))]
    private string? _titleError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBrowse), nameof(IsEmpty))]
    private string? _error;

    public string EditorHeading => _editing is null ? "Novo livro" : "Editar livro";
    public DateTime? LocalCreatedAt => SelectedBook?.CreatedAt.ToLocalTime();
    public bool HasTitleError => TitleError is not null;
    public bool CanBrowse => !IsBusy && !IsEditing && Error is null;
    public bool IsAvailable => !IsBusy;
    public bool ShowDetails => !IsEditing && SelectedBook is not null;
    public bool IsEmpty => CanBrowse && Books.Count == 0;

    partial void OnDraftTitleChanged(string value) => TitleError = null;

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsBusy = true;
        Error = null;
        try
        {
            var selectedId = SelectedBook?.Id;
            Books = await books.ListAsync();
            SelectedBook = Books.FirstOrDefault(b => b.Id == selectedId) ?? Books.FirstOrDefault();
        }
        catch (Exception)
        {
            Error = "Não foi possível carregar os livros. Verifique o acesso ao disco e tente novamente.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void NewBook() => StartEditing(null);

    [RelayCommand]
    private void Edit()
    {
        if (SelectedBook is not null)
            StartEditing(SelectedBook);
    }

    private void StartEditing(BookDetails? book)
    {
        _editing = book;
        DraftTitle = book?.Title ?? "";
        TitleError = null;
        IsEditing = true;
    }

    public bool CanClose() => !IsBusy && (!IsEditing || DraftTitle == (_editing?.Title ?? "") || dialogs.ConfirmDiscard());

    [RelayCommand]
    private void Cancel()
    {
        if (CanClose())
        {
            IsEditing = false;
            Error = null;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        IsBusy = true;
        Error = null;
        try
        {
            SelectedBook = _editing is null
                ? await books.CreateAsync(DraftTitle)
                : await books.UpdateAsync(_editing.Id, DraftTitle);
            IsEditing = false;
            await LoadAsync();
        }
        catch (ValidationException ex)
        {
            TitleError = ex.Message;
        }
        catch (BookNotFoundException ex)
        {
            Error = ex.Message;
        }
        catch (Exception)
        {
            Error = "Não foi possível salvar. Verifique o espaço e as permissões do disco e tente novamente.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (SelectedBook is not { } book || !dialogs.ConfirmDeletion(book))
            return;

        IsBusy = true;
        try
        {
            await books.DeleteAsync(book.Id, confirmed: true);
            await LoadAsync();
        }
        catch (BookNotFoundException ex)
        {
            Error = ex.Message;
        }
        catch (Exception)
        {
            Error = "Não foi possível excluir o livro. Verifique o acesso ao disco e atualize a lista.";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
