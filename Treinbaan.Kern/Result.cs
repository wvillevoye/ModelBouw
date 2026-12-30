namespace Treinbaan;

/// <summary>Uitkomst van een handeling, zonder exceptions voor verwachte fouten.</summary>
public readonly record struct Result(bool Gelukt, string? Fout)
{
    public static Result Ok() => new(true, null);
    public static Result Mislukt(string fout) => new(false, fout);
}
