using System.Windows;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Domain.Enums;
using Microsoft.Win32;

namespace BibliotecaHadija.Presentation.Services;

public interface IBookDialogs
{
    bool ConfirmDeletion(BookDetails book);
    bool ConfirmRemoval(CatalogItem item);
    bool ConfirmDiscard();
    bool ConfirmCoverRemoval();
    bool ConfirmReadingChange(ReadingStatus status);
    string? ChooseCover();
}

internal sealed class BookDialogs : IBookDialogs
{
    public bool ConfirmDeletion(BookDetails book) =>
        Confirm($"Excluir o livro nº {book.Id}, “{book.Title}”, e suas capas da biblioteca? Os arquivos originais serão preservados. Esta ação não pode ser desfeita.", "Excluir livro");

    public bool ConfirmRemoval(CatalogItem item)
    {
        var impact = item.Kind == CatalogKind.Series ? "Os vínculos e números de volume" : "Os vínculos";
        return Confirm($"Excluir “{item.Name}”? {impact} serão removidos. Livros vinculados: {item.BookCount}. Nenhum livro será excluído.", "Excluir cadastro");
    }

    public bool ConfirmCoverRemoval() =>
        Confirm("Remover esta capa ao salvar o livro? O arquivo original será preservado.", "Remover capa");

    public bool ConfirmDiscard() =>
        Confirm("Descartar as alterações não salvas?", "Sair da edição");

    public bool ConfirmReadingChange(ReadingStatus status) =>
        Confirm(status == ReadingStatus.NotStarted
            ? "Voltar a Não iniciado? A página atual voltará a zero e as datas de leitura serão apagadas. O total de páginas será mantido."
            : "Voltar a Lendo? A data de conclusão será apagada. A página atual e o início serão mantidos.",
            "Alterar status de leitura");

    public string? ChooseCover()
    {
        var picker = new OpenFileDialog { Title = "Escolher capa", Filter = "Imagens JPEG ou PNG|*.jpg;*.jpeg;*.png" };
        return picker.ShowDialog(App.Current.MainWindow) == true ? picker.FileName : null;
    }

    private static bool Confirm(string message, string title) =>
        MessageBox.Show(App.Current.MainWindow, message, title, MessageBoxButton.YesNo,
            MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
}
