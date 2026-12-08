using System.Collections.ObjectModel;

namespace AgendaBarbearia.Catalogo;

public sealed class CatalogService
{
    public const int MaxDurationMinutes = 300;

    private CatalogService()
    {
    }

    private CatalogService(Guid id, CatalogServiceDraft draft)
    {
        Id = id;
        Apply(draft);
        IsActive = true;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public int DurationMinutes { get; private set; }

    public int? PriceInCents { get; private set; }

    public bool IsActive { get; private set; }

    public int DisplayOrder { get; private set; }

    public static CatalogService Create(CatalogServiceDraft draft, Guid? id = null)
    {
        Validate(draft);
        return new CatalogService(id ?? Guid.NewGuid(), draft);
    }

    public void Update(CatalogServiceDraft draft)
    {
        Validate(draft);
        Apply(draft);
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private void Apply(CatalogServiceDraft draft)
    {
        Name = draft.Name!.Trim();
        Description = string.IsNullOrWhiteSpace(draft.Description) ? null : draft.Description.Trim();
        DurationMinutes = draft.DurationMinutes;
        PriceInCents = draft.PriceInCents;
        DisplayOrder = draft.DisplayOrder;
    }

    private static void Validate(CatalogServiceDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var name = draft.Name?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            errors.Add("name", ["O nome do serviço é obrigatório."]);
        }
        else if (name.Length > 100)
        {
            errors.Add("name", ["O nome do serviço deve ter no máximo 100 caracteres."]);
        }

        if (draft.Description?.Trim().Length > 500)
        {
            errors.Add("description", ["A descrição deve ter no máximo 500 caracteres."]);
        }

        if (draft.DurationMinutes <= 0 || draft.DurationMinutes > MaxDurationMinutes || draft.DurationMinutes % 30 != 0)
        {
            errors.Add("durationMinutes", [$"A duração deve ser de 30 a {MaxDurationMinutes} minutos, em múltiplos de 30."]);
        }

        if (draft.PriceInCents < 0)
        {
            errors.Add("priceInCents", ["O preço não pode ser negativo."]);
        }

        if (draft.DisplayOrder < 0)
        {
            errors.Add("displayOrder", ["A posição de exibição não pode ser negativa."]);
        }

        if (errors.Count > 0)
        {
            throw new CatalogServiceValidationException(new ReadOnlyDictionary<string, string[]>(errors));
        }
    }
}
