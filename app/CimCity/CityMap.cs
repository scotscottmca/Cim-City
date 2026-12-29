using System.Collections.Generic;
using System.Linq;
using System.Threading;

enum Kind { Village, Town, City }
sealed record Building(string Class, Cell At, Cell Front);
sealed record District(string Name, IReadOnlyList<Building> Buildings, IReadOnlyList<Cell> Parks);
sealed record Settlement(Town Town, Kind Kind, Cell Centre, IReadOnlyList<District> Districts);

sealed class CityMap
{
    public IReadOnlyList<Settlement> Settlements { get; private init; } = [];
    public IReadOnlySet<Cell> Roads { get; } = new HashSet<Cell>();
    public string Fingerprint() => "";
    public static CityMap Lay(IReadOnlyList<Town> towns, ulong device, CancellationToken stop = default) =>
        new() { Settlements = towns.Select(t => new Settlement(t, Kind.Village, default, [])).ToList() };
}
