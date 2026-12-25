using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Domain.Enums;

namespace BibliotecaHadija.Domain.Entities;

public sealed record ReadingProgress(ReadingStatus Status = ReadingStatus.NotStarted,
    int? PageCount = null, int CurrentPage = 0, DateOnly? StartedAt = null, DateOnly? FinishedAt = null)
{
    public decimal? Percentage => PageCount is > 0 ? CurrentPage * 100m / PageCount : null;
    public bool AtLastPage => Status == ReadingStatus.Reading && PageCount is > 0 && CurrentPage == PageCount;

    public bool RequiresConfirmation(ReadingStatus next) => next switch
    {
        ReadingStatus.NotStarted => CurrentPage != 0 || StartedAt.HasValue || FinishedAt.HasValue,
        ReadingStatus.Reading => FinishedAt.HasValue,
        _ => false
    };

    public ReadingProgress Validate(DateOnly today)
    {
        if (!Enum.IsDefined(Status))
            throw new InvalidReadingException("Selecione um status de leitura válido.");
        if (PageCount is <= 0)
            throw new InvalidReadingException("Informe um total de páginas positivo ou deixe o campo vazio.");
        if (CurrentPage < 0 || CurrentPage > PageCount)
            throw new InvalidReadingException("A página atual deve ser igual ou superior a zero e não pode ultrapassar o total.");
        if (Status == ReadingStatus.NotStarted && (CurrentPage != 0 || StartedAt.HasValue))
            throw new InvalidReadingException("Para registrar página ou data de início, selecione Lendo ou Lido.");
        if (Status != ReadingStatus.Read && FinishedAt.HasValue)
            throw new InvalidReadingException("A data de conclusão só pode ser registrada para livros lidos.");
        if (StartedAt > today || FinishedAt > today)
            throw new InvalidReadingException("As datas de leitura não podem ser futuras.");
        if (StartedAt > FinishedAt)
            throw new InvalidReadingException("A conclusão não pode ser anterior ao início da leitura.");

        return Status == ReadingStatus.Read && PageCount is int total ? this with { CurrentPage = total } : this;
    }
}

public sealed class InvalidReadingException(string message) : ValidationException(message);
