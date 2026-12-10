using System.Text.RegularExpressions;
using AirportManagement.Core.Entities;
using AirportManagement.Core.Enums;

namespace AirportManagement.Application.Common;

/// <summary>
/// Uçağın koltuk düzenini hesaplar.
/// Düzen: önde First Class sıraları, sonra Business, en arkada Economy.
/// Örnek: SeatsPerRow = 6 → her sırada A,B,C,D,E,F koltukları.
/// </summary>
public sealed partial class SeatLayout
{
    public int SeatsPerRow { get; }
    public int FirstRows { get; }
    public int BusinessRows { get; }
    public int EconomyRows { get; }
    public int TotalRows => FirstRows + BusinessRows + EconomyRows;

    public SeatLayout(Aircraft aircraft)
    {
        SeatsPerRow = Math.Clamp(aircraft.SeatsPerRow, 2, 10);
        FirstRows = RowsFor(aircraft.FirstClassSeats);
        BusinessRows = RowsFor(aircraft.BusinessSeats);
        EconomyRows = RowsFor(aircraft.EconomySeats);
    }

    private int RowsFor(int seats) => seats <= 0 ? 0 : (int)Math.Ceiling(seats / (double)SeatsPerRow);

    [GeneratedRegex(@"^(\d{1,2})([A-K])$")]
    private static partial Regex SeatRegex();

    /// <summary>Koltuk numarası bu uçakta geçerli mi ve hangi sınıfa ait?</summary>
    public bool TryGetClass(string seatNumber, out SeatClass seatClass)
    {
        seatClass = SeatClass.Economy;
        var match = SeatRegex().Match(seatNumber.Trim().ToUpperInvariant());
        if (!match.Success) return false;

        var row = int.Parse(match.Groups[1].Value);
        var letterIndex = match.Groups[2].Value[0] - 'A';
        if (row < 1 || row > TotalRows || letterIndex >= SeatsPerRow) return false;

        seatClass = row <= FirstRows ? SeatClass.First
                  : row <= FirstRows + BusinessRows ? SeatClass.Business
                  : SeatClass.Economy;
        return true;
    }

    /// <summary>İstenen sınıftaki tüm koltuklar (sıra sırasıyla).</summary>
    public IEnumerable<string> SeatsOf(SeatClass seatClass)
    {
        var (start, count) = seatClass switch
        {
            SeatClass.First => (1, FirstRows),
            SeatClass.Business => (FirstRows + 1, BusinessRows),
            _ => (FirstRows + BusinessRows + 1, EconomyRows)
        };
        for (var row = start; row < start + count; row++)
            for (var i = 0; i < SeatsPerRow; i++)
                yield return $"{row}{(char)('A' + i)}";
    }

    public static string Normalize(string seatNumber) => seatNumber.Trim().ToUpperInvariant();

    /// <summary>Sınıfa göre fiyat çarpanı.</summary>
    public static decimal PriceMultiplier(SeatClass seatClass) => seatClass switch
    {
        SeatClass.First => 4.0m,
        SeatClass.Business => 2.5m,
        _ => 1.0m
    };

    public static int CapacityOf(Aircraft aircraft, SeatClass seatClass) => seatClass switch
    {
        SeatClass.First => aircraft.FirstClassSeats,
        SeatClass.Business => aircraft.BusinessSeats,
        _ => aircraft.EconomySeats
    };
}
