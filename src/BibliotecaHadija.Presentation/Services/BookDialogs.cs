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
    bool ConfirmRatingChange();
    bool ConfirmRatingRemoval();
    bool ConfirmDeactivation(CatalogItem item);
    bool ConfirmCoverRemoval();
    bool ConfirmReadingChange(ReadingStatus status);
    string? ChooseCover();
    string? ChooseBackupDirectory();
    string? ChooseBackup();
    bool ConfirmRestore(DateTimeOffset created);
}

internal sealed class BookDialogs : IBookDialogs
{
    public bool ConfirmDeletion(BookDetails book)
    {
        var volume = book.VolumeNumber is int number ? $" (Volume {number})" : "";
        return Confirm($"Excluir o livro “{book.Title}”{volume}, suas capas, textos e avaliação? Os arquivos originais serão preservados. Esta ação não pode ser desfeita.", "Excluir livro");
    }

    public bool ConfirmRatingChange() =>
        Confirm("Salvar no novo modo? As notas da avaliação anterior serão substituídas.", "Alterar modo de avaliação");

    public bool ConfirmRatingRemoval() =>
        Confirm("Remover a avaliação e suas notas? A resenha será preservada.", "Remover avaliação");

    public bool ConfirmDeactivation(CatalogItem item) =>
        Confirm($"Desativar “{item.Name}”? O critério ficará indisponível para novas avaliações. As avaliações existentes serão preservadas.", "Desativar critério");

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

    public string? ChooseBackupDirectory()
    {
        var picker = new OpenFolderDialog { Title = "Escolher pasta para o backup" };
        return picker.ShowDialog(App.Current.MainWindow) == true ? picker.FolderName : null;
    }

    public string? ChooseBackup()
    {
        var picker = new OpenFileDialog { Title = "Escolher backup", Filter = "Backup da biblioteca (*.zip)|*.zip" };
        return picker.ShowDialog(App.Current.MainWindow) == true ? picker.FileName : null;
    }

    public bool ConfirmRestore(DateTimeOffset created) =>
        Confirm($"Substituir todo o acervo atual pelo backup de {created.ToLocalTime():dd'/'MM'/'yyyy 'às' HH:mm}? " +
            "Os livros, capas, avaliações e demais cadastros serão substituídos. Uma cópia do acervo atual será guardada no computador.",
            "Restaurar backup");

    private static bool Confirm(string message, string title) =>
        MessageBox.Show(App.Current.MainWindow, message, title, MessageBoxButton.YesNo,
            MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
}
