using System;
using System.Collections.Generic;

sealed class Crews(CityMap map)
{
    public const int AtOnce = 6;
    public CityMap Map => map;
    public IEnumerable<Piece> Pieces => [];
    public void Call(Building b, int now, int band) { }
    public void Advance(double seconds, Action<Building, int> change) { }
}
