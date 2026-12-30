using Microsoft.Extensions.DependencyInjection;
using Treinbaan.Baan;
using Treinbaan.Z21;

namespace Treinbaan;

/// <summary>Wat per app verschilt: waar de instellingen staan en of het een telefoon-app is.</summary>
public sealed record AppOmgeving(string OpslagMap, bool Mobiel);

public static class Diensten
{
    /// <summary>De webapp en de Android-app gebruiken precies dezelfde diensten.</summary>
    public static IServiceCollection AddTreinbaan(this IServiceCollection s, AppOmgeving omgeving) => s
        .AddSingleton(omgeving)
        .AddSingleton<InstellingenOpslag>()
        .AddSingleton<Z21Client>()
        .AddSingleton<DemoBaan>()
        .AddSingleton<Rijder>()
        .AddSingleton<Dienstregeling>();
}
