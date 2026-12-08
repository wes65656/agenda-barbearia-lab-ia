namespace AgendaBarbearia.Catalogo;

public sealed class CatalogServiceValidationException : Exception
{
    public CatalogServiceValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("Os dados do serviço são inválidos.")
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
