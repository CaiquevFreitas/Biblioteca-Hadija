using System.ComponentModel.DataAnnotations;
using System.Globalization;
using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Domain.Entities;
using BibliotecaHadija.Domain.Enums;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BibliotecaHadija.Presentation.ViewModels;

public partial class CriterionRow(CatalogItem item, CriterionMark? original) : ObservableObject
{
    public long Id => item.Id;
    public string Name => item.Name + (item.IsActive ? "" : " (inativo)");
    public bool IsDirty => Text != RatingEditorViewModel.Format(original?.Score) ||
        NotApplicable != (original is { Score: null });

    [ObservableProperty] private string _text = RatingEditorViewModel.Format(original?.Score);
    [ObservableProperty] private bool _notApplicable = original is { Score: null };
}

public partial class RatingEditorViewModel : ObservableObject
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("pt-BR");
    private readonly RatingValue? _original;
    public CriterionRow[] Rows { get; }
    public bool HasCriteria => Rows.Length > 0;
    public bool ModeChanged => _original != null && _original.Mode != Mode;
    public bool IsDirty => ModeChanged || DirectText != InitialText || Rows.Any(r => r.IsDirty);
    private string InitialText => _original?.Mode == RatingMode.Direct ? Format(_original.FinalScore) : "";

    [ObservableProperty] private RatingMode _mode;
    [ObservableProperty] private string _directText;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private string _preview = "";

    public RatingEditorViewModel(RatingValue? original, IReadOnlyList<CatalogItem> catalog)
    {
        _original = original;
        _directText = InitialText;
        _mode = original?.Mode ?? RatingMode.Direct;
        var marks = original?.Marks.ToDictionary(m => m.CriterionId) ?? [];
        Rows = catalog.Where(c => c.Kind == CatalogKind.Criterion && (c.IsActive || marks.ContainsKey(c.Id)))
            .Select(c => new CriterionRow(c, marks.GetValueOrDefault(c.Id))).ToArray();
        foreach (var row in Rows)
            row.PropertyChanged += (_, _) => RefreshPreview();
        RefreshPreview();
    }

    [RelayCommand]
    private void SelectMode(RatingMode mode) => Mode = mode;

    partial void OnModeChanged(RatingMode value) => RefreshPreview();
    partial void OnDirectTextChanged(string value) => RefreshPreview();

    internal static string Format(decimal? score) => score?.ToString("0.0", Culture) ?? "";

    private static decimal Parse(string text, string label)
    {
        var number = text.Trim().Replace('.', ',');
        var separator = number.IndexOf(',');
        if ((separator >= 0 && separator != number.Length - 2) ||
            !decimal.TryParse(number, NumberStyles.AllowDecimalPoint, Culture, out var score) || score > 10)
            throw new ValidationException($"Informe uma nota de 0 a 10 com até uma casa decimal em “{label}”.");
        return score;
    }

    public RatingValue ToValue() => Mode == RatingMode.Direct
        ? RatingValue.Direct(Parse(DirectText, "Nota direta"))
        : RatingValue.ByCriteria(Rows.Where(r => r.NotApplicable || !string.IsNullOrWhiteSpace(r.Text))
            .Select(r => new CriterionMark(r.Id, r.NotApplicable ? null : Parse(r.Text, r.Name))));

    private void RefreshPreview()
    {
        Error = null;
        try { Preview = Format(ToValue().FinalScore); }
        catch (ValidationException) { Preview = "—"; }
    }
}
