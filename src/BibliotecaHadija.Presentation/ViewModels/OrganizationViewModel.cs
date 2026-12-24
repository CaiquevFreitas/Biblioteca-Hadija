using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BibliotecaHadija.Presentation.ViewModels;

public partial class OrganizationViewModel(IBookDialogs dialogs) : ObservableObject
{
    private IReadOnlyList<CatalogItem> _catalog = [];
    public IReadOnlyList<CatalogItem> Catalog => _catalog;
    public IEnumerable<CatalogItem> Items => _catalog.Where(c => c.Kind == Kind);
    public bool IsDirty => Name != (Editing?.Name ?? "") || Description != (Editing?.Description ?? "");
    public bool IsSeries => Kind == CatalogKind.Series;
    public string Heading => Editing is null ? "Novo cadastro" : "Editar cadastro";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Items), nameof(IsSeries))]
    private CatalogKind _kind;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Heading))]
    private CatalogItem? _editing;

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private string? _nameError;

    partial void OnNameChanged(string value) => NameError = null;

    public void Refresh(IReadOnlyList<CatalogItem> catalog)
    {
        _catalog = catalog;
        OnPropertyChanged(nameof(Items));
    }

    [RelayCommand]
    private void SelectKind(CatalogKind kind)
    {
        if (kind != Kind && (!IsDirty || dialogs.ConfirmDiscard()))
        {
            Reset();
            Kind = kind;
        }
    }

    [RelayCommand]
    private void EditItem(CatalogItem? item)
    {
        if (!IsDirty || dialogs.ConfirmDiscard())
            Reset(item);
    }

    public void Reset(CatalogItem? item = null)
    {
        Editing = item;
        Name = item?.Name ?? "";
        Description = item?.Description ?? "";
        NameError = null;
    }
}
