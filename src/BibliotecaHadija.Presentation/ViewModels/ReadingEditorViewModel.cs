using System.Globalization;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;
using BibliotecaHadija.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BibliotecaHadija.Presentation.ViewModels;

public partial class ReadingEditorViewModel(ReadingProgress original, IBookDialogs dialogs) : ObservableObject
{
    private const string DateFormat = "dd'/'MM'/'yyyy";
    public bool LossConfirmed { get; private set; }
    public bool IsDirty => Status != original.Status || Total != Format(original.PageCount) ||
        Page != Format(original.CurrentPage) || Start != FormatDate(original.StartedAt) || Finish != FormatDate(original.FinishedAt);

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasStarted), nameof(IsRead), nameof(CanEditPage), nameof(AtLastPage))]
    private ReadingStatus _status = original.Status;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanEditPage), nameof(AtLastPage))]
    private string _total = Format(original.PageCount);
    [ObservableProperty, NotifyPropertyChangedFor(nameof(AtLastPage))]
    private string _page = Format(original.CurrentPage);
    [ObservableProperty] private string _start = FormatDate(original.StartedAt);
    [ObservableProperty] private string _finish = FormatDate(original.FinishedAt);
    [ObservableProperty] private string? _error;

    public bool HasStarted => Status != ReadingStatus.NotStarted;
    public bool IsRead => Status == ReadingStatus.Read;
    public bool CanEditPage => HasStarted && (!IsRead || string.IsNullOrWhiteSpace(Total));
    public bool AtLastPage => int.TryParse(Total, out var total) && int.TryParse(Page, out var page)
        && new ReadingProgress(Status, total, page).AtLastPage;

    partial void OnTotalChanged(string value)
    {
        Error = null;
        if (IsRead && int.TryParse(value, out var total) && total > 0)
            Page = Format(total);
    }

    partial void OnPageChanged(string value) => Error = null;
    partial void OnStartChanged(string value) => Error = null;
    partial void OnFinishChanged(string value) => Error = null;

    [RelayCommand]
    private void ChangeStatus(ReadingStatus next)
    {
        if (Status == next)
            return;

        var losesDraft = next == ReadingStatus.NotStarted && (Page.Trim() != "0" || Start.Length > 0) ||
                         next != ReadingStatus.Read && Finish.Length > 0;
        if (losesDraft || original.RequiresConfirmation(next))
        {
            if (!dialogs.ConfirmReadingChange(next))
                return;
            LossConfirmed = true;
        }

        Status = next;
        Error = null;
        if (IsRead)
        {
            if (int.TryParse(Total, out var total) && total > 0)
                Page = Format(total);
            if (string.IsNullOrWhiteSpace(Finish))
                Finish = FormatDate(DateOnly.FromDateTime(DateTime.Today));
        }
        else
        {
            Finish = "";
            if (!HasStarted)
            {
                Start = "";
                Page = "0";
            }
        }
    }

    public ReadingProgress ToProgress()
    {
        int? total = null;
        if (!string.IsNullOrWhiteSpace(Total))
        {
            if (!int.TryParse(Total, out var count))
                throw new InvalidReadingException("Informe um número inteiro positivo para o total de páginas.");
            total = count;
        }
        if (!int.TryParse(Page, out var page))
            throw new InvalidReadingException("Informe um número inteiro para a página atual, a partir de zero.");
        return new(Status, total, page, ParseDate(Start, "início"), ParseDate(Finish, "conclusão"));
    }

    private static string Format(int? number) => number?.ToString() ?? "";
    private static string FormatDate(DateOnly? date) => date?.ToString(DateFormat, CultureInfo.InvariantCulture) ?? "";

    private static DateOnly? ParseDate(string text, string field)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        if (DateOnly.TryParseExact(text.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        throw new InvalidReadingException($"Informe uma data de {field} válida em dd/mm/aaaa ou deixe o campo vazio.");
    }
}
