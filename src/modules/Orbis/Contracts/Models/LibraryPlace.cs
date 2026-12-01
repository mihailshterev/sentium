namespace Sentium.Orbis.Contracts.Models;

/// <summary>
/// A place on the offline map (<see cref="Kind"/> country, region, locality… with <see cref="LocalName"/> in the local
/// script) or a library article with coordinates (<see cref="Kind"/> <c>article</c>; <see cref="Link"/> opens it in
/// the portal's reader). <see cref="MapLink"/> opens the offline map centred on it.
/// </summary>
public sealed record LibraryPlace(
    string Title,
    string? LocalName,
    string Kind,
    string? KindDetail,
    double Latitude,
    double Longitude,
    string? Book,
    string? Article,
    string? Link,
    string MapLink);
