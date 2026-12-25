using System.ComponentModel.DataAnnotations;
using BibliotecaHadija.Domain.Enums;

namespace BibliotecaHadija.Domain.Entities;

public sealed class Book
{
    public const int MaxTitleLength = 250;

    private Book() { }

    public Book(string? title)
    {
        Title = ValidateTitle(title);
        CreatedAt = UpdatedAt = DateTime.UtcNow;
    }

    public long Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? Synopsis { get; private set; }
    public string? Review { get; private set; }
    public int? PageCount { get; private set; }
    public int CurrentPage { get; private set; }
    public ReadingStatus Status { get; private set; }
    public long? SeriesId { get; private set; }
    public int? VolumeNumber { get; private set; }
    public bool IsFavorite { get; private set; }
    public DateOnly? StartedAt { get; private set; }
    public DateOnly? FinishedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public ReadingProgress Reading => new(Status, PageCount, CurrentPage, StartedAt, FinishedAt);

    public void SetReading(ReadingProgress reading, DateOnly today, bool confirmed = false)
    {
        if (Reading.RequiresConfirmation(reading.Status) && !confirmed)
            throw new InvalidReadingException("Confirme a remoção dos dados de leitura antes de alterar o status.");

        var valid = reading.Validate(today);
        Status = valid.Status;
        PageCount = valid.PageCount;
        CurrentPage = valid.CurrentPage;
        StartedAt = valid.StartedAt;
        FinishedAt = valid.FinishedAt;
        UpdatedAt = DateTime.UtcNow;
    }

    public void ToggleFavorite()
    {
        IsFavorite = !IsFavorite;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetTexts(string? synopsis, string? review)
    {
        foreach (var text in new[] { synopsis, review })
            if (text is not null && (text.Contains('\0') || !System.Text.Unicode.Utf16.IsValid(text)))
                throw new ValidationException("Remova os caracteres inválidos da sinopse ou da resenha.");

        Synopsis = string.IsNullOrWhiteSpace(synopsis) ? null : synopsis;
        Review = string.IsNullOrWhiteSpace(review) ? null : review;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Rename(string? title)
    {
        Title = ValidateTitle(title);
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetSeries(long? seriesId, int? volumeNumber)
    {
        if (seriesId is <= 0 || volumeNumber is <= 0 || (volumeNumber.HasValue && !seriesId.HasValue))
            throw new InvalidVolumeException();

        SeriesId = seriesId;
        VolumeNumber = volumeNumber;
        UpdatedAt = DateTime.UtcNow;
    }

    private static string ValidateTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidTitleException("Informe o título do livro.");

        var trimmed = title.Trim();
        if (trimmed.Length > MaxTitleLength)
            throw new InvalidTitleException($"Use até {MaxTitleLength} caracteres no título.");
        if (trimmed.Contains('\0') || !System.Text.Unicode.Utf16.IsValid(trimmed))
            throw new InvalidTitleException("Remova os caracteres inválidos do título.");

        return trimmed;
    }
}

public sealed class InvalidTitleException(string message) : ValidationException(message);

public sealed class InvalidVolumeException() : ValidationException(
    "Selecione uma coleção ou série e informe um número inteiro positivo ou deixe o volume em branco.");
