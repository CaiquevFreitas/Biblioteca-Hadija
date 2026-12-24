using System.Windows;
using BibliotecaHadija.Application.Books;

namespace BibliotecaHadija.Presentation.Services;

public interface IBookDialogs
{
    bool ConfirmDeletion(BookDetails book);
    bool ConfirmDiscard();
}

internal sealed class BookDialogs : IBookDialogs
{
    public bool ConfirmDeletion(BookDetails book) =>
        Confirm($"Excluir o livro nº {book.Id}, “{book.Title}”, da biblioteca? Esta ação não pode ser desfeita.", "Excluir livro");

    public bool ConfirmDiscard() =>
        Confirm("Descartar as alterações não salvas?", "Sair da edição");

    private static bool Confirm(string message, string title) =>
        MessageBox.Show(App.Current.MainWindow, message, title, MessageBoxButton.YesNo,
            MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
}
