namespace QuizParty.Server.Game;

/// <summary>Une ville à placer sur la carte.</summary>
public sealed record GeoCity(string Name, double Lat, double Lon);

/// <summary>Règles de l'épreuve Géo, modifiables par l'animateur entre deux manches.</summary>
public sealed record GeoSettings(int RoundSeconds = 30, int Rounds = 10)
{
    public const int MinSeconds = 10, MaxSeconds = 120, MinRounds = 1, MaxRounds = 20;

    public GeoSettings Normalized() => this with
    {
        RoundSeconds = Math.Clamp(RoundSeconds, MinSeconds, MaxSeconds),
        Rounds = Math.Clamp(Rounds, MinRounds, MaxRounds),
    };
}

public sealed record GeoGuess(double Lat, double Lon);

/// <summary>Distance nulle = pas de repère posé.</summary>
public sealed record GeoResult(double? DistanceKm, int Points);

/// <summary>Une manche : une ville, le repère posé par chaque joueur, puis distances et points.</summary>
public sealed class GeoRound(int number, GeoCity city, bool isWarmup, bool isTieBreak)
{
    public int Number { get; } = number;
    public GeoCity City { get; } = city;
    public bool IsWarmup { get; } = isWarmup;
    public bool IsTieBreak { get; } = isTieBreak;
    public Dictionary<string, GeoGuess> Guesses { get; } = [];
    public Dictionary<string, GeoResult> Results { get; } = [];
}

public sealed partial class GameState
{
    /// <summary>Points d'une manche : 1000 pile sur la ville, ~600 à 500 km, ~370 à 1000 km, ~50 à 3000 km.</summary>
    public const int GeoMaxPoints = 1000;
    public const double GeoScaleKm = 1000;

    private readonly EliminationTracker _geo = new();
    private readonly Queue<GeoCity> _geoCities = new();
    private List<GeoCity> _geoAllCities = [];
    private int _geoRoundCount;

    public GeoSettings GeoSettings { get; private set; } = new();
    public GeoRound? GeoRound { get; private set; }
    public EliminationTracker Geo => _geo;
    public bool HasNextGeoRound => !_geo.InTieBreak && _geoRoundCount < GeoSettings.Rounds;

    /// <summary>
    /// Une épreuve d'élimination peut démarrer après le QCM, pendant les duos/Synonymes,
    /// ou après une autre épreuve d'élimination une fois son éliminé désigné.
    /// </summary>
    private bool CanStartElimination() =>
        Phase is Phase.Finished or Phase.Duos or Phase.SynonymsIdle
        || (Phase == Phase.FlagsResults && FlagsEliminatedId is not null)
        || (Phase == Phase.VoicesResults && VoicesEliminatedId is not null)
        || (Phase == Phase.GeoResults && _geo.EliminatedId is not null)
        || (Phase == Phase.ChronoResults && _chrono.EliminatedId is not null);

    private List<string> AlivePlayerIds()
    {
        var alive = _players.Where(p => !p.Eliminated).Select(p => p.Id).ToList();
        if (alive.Count < 2) throw new GameException("Il faut au moins 2 joueurs encore en jeu.");
        return alive;
    }

    public void StartGeo(IReadOnlyList<GeoCity> cities)
    {
        if (!CanStartElimination()) throw new GameException("Impossible de lancer l'épreuve Géo maintenant (termine d'abord l'épreuve en cours).");
        if (cities.Count == 0) throw new GameException("Aucune ville dans content/villes.json.");

        _geo.Start(AlivePlayerIds());
        _geoAllCities = [.. cities];
        _geoCities.Clear();
        _geoRoundCount = 0;
        GeoRound = null;
        Turn = null;
        Phase = Phase.GeoIntro;
    }

    public void UpdateGeoSettings(GeoSettings settings)
    {
        if (Phase == Phase.GeoPlaying) throw new GameException("Attends la fin de la manche pour changer les règles.");
        GeoSettings = settings.Normalized();
    }

    /// <summary>Tour de chauffe avant la manche 1 : points non comptés, rejouable.</summary>
    public void StartGeoWarmup()
    {
        var beforeFirst = Phase == Phase.GeoIntro || (Phase == Phase.GeoReveal && GeoRound?.IsWarmup == true);
        if (!beforeFirst) throw new GameException("Le tour de chauffe se joue avant la manche 1.");
        GeoRound = new GeoRound(0, NextGeoCity(), isWarmup: true, isTieBreak: false);
        Phase = Phase.GeoPlaying;
    }

    /// <summary>Manche suivante, ou manche de départage entre les ex æquo.</summary>
    public void StartGeoRound()
    {
        var tieBreak = Phase == Phase.GeoResults && _geo.HasTie;
        var next = Phase == Phase.GeoIntro
                   || (Phase == Phase.GeoReveal && (HasNextGeoRound || GeoRound?.IsWarmup == true));
        if (!tieBreak && !next) throw new GameException("Impossible de lancer une manche maintenant.");

        if (tieBreak)
        {
            _geo.BeginTieBreak();
            GeoRound = new GeoRound(0, NextGeoCity(), isWarmup: false, isTieBreak: true);
        }
        else
        {
            _geoRoundCount++;
            GeoRound = new GeoRound(_geoRoundCount, NextGeoCity(), isWarmup: false, isTieBreak: false);
        }
        Phase = Phase.GeoPlaying;
    }

    /// <summary>Le joueur pose (ou déplace) son repère tant que le chrono tourne.</summary>
    public void PlaceGeoGuess(string playerId, double lat, double lon)
    {
        if (Phase != Phase.GeoPlaying || GeoRound is null) throw new GameException("La carte n'est pas ouverte.");
        if (!_geo.Participants.Contains(playerId)) throw new GameException("Tu ne participes pas à cette manche.");
        if (double.IsNaN(lat) || double.IsNaN(lon)) throw new GameException("Position invalide.");
        GeoRound.Guesses[playerId] = new GeoGuess(Math.Clamp(lat, -90, 90), WrapLongitude(lon));
    }

    /// <summary>Fin du chrono : distance et points de chacun (0 sans repère).</summary>
    public void EndGeoRound()
    {
        if (Phase != Phase.GeoPlaying || GeoRound is null) return;
        foreach (var id in _geo.Participants)
        {
            var result = GeoRound.Guesses.TryGetValue(id, out var g)
                ? ScoreGeo(DistanceKm(g.Lat, g.Lon, GeoRound.City.Lat, GeoRound.City.Lon))
                : new GeoResult(null, 0);
            GeoRound.Results[id] = result;
            if (!GeoRound.IsWarmup) _geo.AddPoints(id, result.Points);
        }
        Phase = Phase.GeoReveal;
    }

    public void ShowGeoResults()
    {
        if (Phase != Phase.GeoReveal || HasNextGeoRound || GeoRound?.IsWarmup == true)
            throw new GameException("Toutes les manches n'ont pas été jouées.");
        _geo.ComputeLosers(id => FindPlayer(id) is not null);
        Phase = Phase.GeoResults;
    }

    public void EliminateGeoLoser(string? playerId)
    {
        if (Phase != Phase.GeoResults) throw new GameException("Pas de résultat à valider.");
        var id = _geo.Eliminate(playerId);
        FindPlayer(id)!.Eliminated = true;
    }

    public IReadOnlyList<RankingEntry> GeoRanking() => RankBy(_geo.Scores);

    public static GeoResult ScoreGeo(double distanceKm) =>
        new(distanceKm, (int)Math.Round(GeoMaxPoints * Math.Exp(-distanceKm / GeoScaleKm)));

    /// <summary>Distance à vol d'oiseau (formule de haversine), en km.</summary>
    public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusKm = 6371;
        static double Rad(double deg) => deg * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLon = Rad(lon2 - lon1);
        var a = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 2 * earthRadiusKm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    private static double WrapLongitude(double lon) => ((lon + 180) % 360 + 360) % 360 - 180;

    /// <summary>Villes tirées au hasard, sans répétition tant que la liste n'est pas épuisée.</summary>
    private GeoCity NextGeoCity()
    {
        if (_geoCities.Count == 0)
            foreach (var c in _geoAllCities.OrderBy(_ => _random.Next())) _geoCities.Enqueue(c);
        return _geoCities.Dequeue();
    }
}
