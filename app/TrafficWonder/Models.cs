using System.Text.Json.Serialization;

namespace TrafficWonder;

// ---------------------------------------------------------------------------
// Data model — mirrors extracted/levels/level_NN.json (generated from the SWF's
// DefineBinaryData level XML). Field names match the JSON case-insensitively.
// ---------------------------------------------------------------------------

public sealed class LevelData
{
    public string Source { get; set; }
    public string Name { get; set; } = "";
    public int MaxFuel { get; set; }
    public int MinMedalScore { get; set; }
    public bool ColoredPath { get; set; }
    public List<CarSpec> Cars { get; set; } = new();
    public List<Knot> Knots { get; set; } = new();
    public List<TrafficLightSpec> TrafficLights { get; set; } = new();
    public List<DestinationSpec> Destinations { get; set; } = new();
    public Bounds Bounds { get; set; }
    public int Index { get; set; }
}

public sealed class Bounds
{
    public double MinX { get; set; }
    public double MaxX { get; set; }
    public double MinY { get; set; }
    public double MaxY { get; set; }
}

public sealed class Knot
{
    public int Id { get; set; }
    public int Type { get; set; }
    public List<int> Links { get; set; } = new();
    public List<int> Stops { get; set; } = new();
    public double X { get; set; }
    public double Y { get; set; }
    public bool IsDestination { get; set; }

    [JsonIgnore] public bool IsJunction => Type == 0 || Type == 1;
    [JsonIgnore] public bool IsDest => Type >= 2 && Type <= 8;
    [JsonIgnore] public int DestColor => Type - 2;
    [JsonIgnore] public bool IsBox => Type >= 10 && Type <= 16;
    [JsonIgnore] public int BoxColor => Type - 10;
    [JsonIgnore] public bool IsGarage => Type == 17;
    [JsonIgnore] public bool IsBridge => Type == 18;
    [JsonIgnore] public bool CanHoldStopHand => Type <= 1 && Links.Count >= 2;
}

public sealed class CarSpec
{
    public int Type { get; set; }
    public int Knot { get; set; }
    public int Link { get; set; }
    public double Pos { get; set; }
    public int Loops { get; set; }
    public List<int> Path { get; set; } = new();
}

public sealed class TrafficLightSpec
{
    public int Type { get; set; }
    public int Knot { get; set; }
    public int StopAt { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Rotation { get; set; }
    public int Counter { get; set; }
    public int RedLimit { get; set; }
    public int GreenLimit { get; set; }
}

public sealed class DestinationSpec
{
    public int Knot { get; set; }
    public string Movie { get; set; } = "";
    public double? Rotation { get; set; }
    public bool SkipAdd { get; set; }
}

public sealed class LevelIndexEntry
{
    public int Index { get; set; }
    public string Name { get; set; } = "";
    public string File { get; set; } = "";
    public int Cars { get; set; }
    public int Knots { get; set; }
    public int Destinations { get; set; }
    public int MaxFuel { get; set; }
    public int MinMedalScore { get; set; }
    public bool ColoredPath { get; set; }
    public int StopHands { get; set; }
    public int TrafficLights { get; set; }
}

public sealed class LevelIndex
{
    public int LevelCount { get; set; }
    public List<LevelIndexEntry> Levels { get; set; } = new();
}

// ---------------------------------------------------------------------------
// Vehicle classes. Derived from the YoCar constructor branches (see GAME_RULES §2.1).
//   type = colour + 8 * classSlot ; classSlot 4 = truck, 5 = large car
// ---------------------------------------------------------------------------

public sealed class CarInfo
{
    public int Slot { get; init; }
    public string ClassName { get; init; } = "";
    public string ClassKey { get; init; } = "";
    public double MaxSpeed { get; init; }
    public double MinSpeed { get; init; }        // dead data in the original; kept for reference
    public double MinCurveSpeed { get; init; }
    public double Length { get; init; }
    public double Length2 { get; init; }
    public double CarCc { get; init; }
    public double MinCrashDistance { get; init; }
    public double Acc { get; init; }
    public bool IsTruck { get; init; }
    public double Width { get; init; }
    public double BrakeDivisor { get; init; }

    public static CarInfo For(int type)
    {
        if (type <= 7)  return Small;
        if (type <= 15) return Van;
        if (type <= 23) return Sports;
        if (type <= 31) return Fast;
        if (type <= 39) return Truck;
        return Large;
    }

    public static readonly CarInfo Small = new()
    {
        Slot = 0, ClassName = "Small car", ClassKey = "A", MaxSpeed = 3, MinSpeed = 0.5, MinCurveSpeed = 1,
        Length = 24, CarCc = 1, MinCrashDistance = 66, Acc = 0.025, Width = 15, BrakeDivisor = 60
    };
    public static readonly CarInfo Van = new()
    {
        Slot = 1, ClassName = "Van", ClassKey = "B", MaxSpeed = 2, MinSpeed = 0.25, MinCurveSpeed = 0.75,
        Length = 26, CarCc = 3.6, MinCrashDistance = 72, Acc = 0.015, Width = 17.5, BrakeDivisor = 60
    };
    public static readonly CarInfo Sports = new()
    {
        Slot = 2, ClassName = "Sports car", ClassKey = "C", MaxSpeed = 4, MinSpeed = 0.75, MinCurveSpeed = 1.5,
        Length = 24, CarCc = 2.2, MinCrashDistance = 64, Acc = 0.0333, Width = 15.5, BrakeDivisor = 50
    };
    public static readonly CarInfo Fast = new()
    {
        Slot = 3, ClassName = "Fast car", ClassKey = "D", MaxSpeed = 5, MinSpeed = 1, MinCurveSpeed = 2,
        Length = 25, CarCc = 5.6, MinCrashDistance = 62, Acc = 0.05, Width = 16.5, BrakeDivisor = 45
    };
    public static readonly CarInfo Truck = new()
    {
        Slot = 4, ClassName = "Truck", ClassKey = "F", MaxSpeed = 1.5, MinSpeed = 0.1, MinCurveSpeed = 0.3,
        Length = 75, Length2 = 35, CarCc = 12, MinCrashDistance = 240, Acc = 0.01, Width = 27, BrakeDivisor = 110,
        IsTruck = true
    };
    public static readonly CarInfo Large = new()
    {
        Slot = 5, ClassName = "Large car", ClassKey = "E", MaxSpeed = 2.5, MinSpeed = 0.3333, MinCurveSpeed = 1,
        Length = 27, CarCc = 2.8, MinCrashDistance = 62, Acc = 0.02, Width = 19.5, BrakeDivisor = 60
    };
}

public static class Palette
{
    // Utils.getCarColor, indexed by type % 8
    public static readonly uint[] CarArgb =
    {
        0xFFFFCC00, 0xFF0000FF, 0xFFFF0000, 0xFFAA11EE, 0xFF33CCFF, 0xFFBF6000, 0xFF11DD11, 0xFF666666
    };

    public static readonly string[] ColorNames =
    {
        "Yellow", "Blue", "Red", "Purple", "Sky blue", "Orange", "Green", "Grey"
    };

    public static readonly string[] ColorKeys = { "yel", "blu", "red", "pur", "sea", "ora", "gre", "other" };

    public static int MovieColor(string movie)
    {
        if (string.IsNullOrEmpty(movie)) return -1;
        string m = movie.ToLowerInvariant();
        for (int i = 0; i < ColorKeys.Length; i++)
            if (m.StartsWith(ColorKeys[i])) return i;
        return -1;
    }
}
