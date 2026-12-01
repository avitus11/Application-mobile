using System.Text.Json;

namespace QuizParty.Server.Game;

/// <summary>
/// Un événement historique daté (année négative = avant J.-C.), illustré par un emoji
/// ou par une image facultative déposée dans content/chronologie/.
/// </summary>
public sealed record ChronoEvent(string Label, int Year, string? Emoji = null, string? Image = null);

public sealed record ChronoFile(List<ChronoEvent> Events);

/// <summary>Règles de l'épreuve Chronologie, modifiables par l'animateur entre deux manches.</summary>
public sealed record ChronoSettings(int RoundSeconds = 30, int Rounds = 12, int EventsPerRound = 4)
{
    public const int MinSeconds = 10, MaxSeconds = 120, MinRounds = 1, MaxRounds = 20, MinEvents = 3, MaxEvents = 6;

    public ChronoSettings Normalized() => this with
    {
        RoundSeconds = Math.Clamp(RoundSeconds, MinSeconds, MaxSeconds),
        Rounds = Math.Clamp(Rounds, MinRounds, MaxRounds),
        EventsPerRound = Math.Clamp(EventsPerRound, MinEvents, MaxEvents),
    };
}

/// <summary>
/// Une manche : quelques événements affichés dans un ordre mélangé (numérotés 0, 1, 2…),
/// l'ordre proposé par chaque joueur, puis la correction.
/// </summary>
public sealed class ChronoRound(int number, IReadOnlyList<ChronoEvent> events, bool isWarmup, bool isTieBreak)
{
    public int Number { get; } = number;
    /// <summary>Événements dans l'ordre d'affichage (mélangé) ; un événement est désigné par sa position ici.</summary>
    public IReadOnlyList<ChronoEvent> Events { get; } = events;
    public bool IsWarmup { get; } = isWarmup;
    public bool IsTieBreak { get; } = isTieBreak;
    /// <summary>Bon ordre : indices des événements du plus ancien au plus récent.</summary>
    public IReadOnlyList<int> CorrectOrder { get; } =
        Enumerable.Range(0, events.Count).OrderBy(i => events[i].Year).ToList();
    public Dictionary<string, int[]> Orders { get; } = [];
    /// <summary>Nombre d'événements bien placés par joueur, calculé à la fin du chrono.</summary>
    public Dictionary<string, int> Results { get; } = [];
}

public sealed partial class GameState
{
    private readonly EliminationTracker _chrono = new();
    private List<ChronoEvent> _chronoEvents = [];
    private int _chronoRoundCount;

    public ChronoSettings ChronoSettings { get; private set; } = new();
    public ChronoRound? ChronoRound { get; private set; }
    public EliminationTracker Chrono => _chrono;
    public bool HasNextChronoRound => !_chrono.InTieBreak && _chronoRoundCount < ChronoSettings.Rounds;

    public void StartChrono(IReadOnlyList<ChronoEvent> events)
    {
        if (!CanStartElimination())
            throw new GameException("Impossible de lancer la Chronologie maintenant (termine d'abord l'épreuve en cours).");
        if (events.Select(e => e.Year).Distinct().Count() < ChronoSettings.EventsPerRound)
            throw new GameException($"Il faut au moins {ChronoSettings.EventsPerRound} événements d'années différentes dans chronologie.json.");

        _chrono.Start(AlivePlayerIds());
        _chronoEvents = [.. events];
        _chronoRoundCount = 0;
        ChronoRound = null;
        Turn = null;
        Phase = Phase.ChronoIntro;
    }

    public void UpdateChronoSettings(ChronoSettings settings)
    {
        if (Phase == Phase.ChronoPlaying) throw new GameException("Attends la fin de la manche pour changer les règles.");
        ChronoSettings = settings.Normalized();
    }

    public void StartChronoWarmup()
    {
        var beforeFirst = Phase == Phase.ChronoIntro || (Phase == Phase.ChronoReveal && ChronoRound?.IsWarmup == true);
        if (!beforeFirst) throw new GameException("Le tour de chauffe se joue avant la manche 1.");
        ChronoRound = new ChronoRound(0, DrawChronoEvents(), isWarmup: true, isTieBreak: false);
        Phase = Phase.ChronoPlaying;
    }

    public void StartChronoRound()
    {
        var tieBreak = Phase == Phase.ChronoResults && _chrono.HasTie;
        var next = Phase == Phase.ChronoIntro
                   || (Phase == Phase.ChronoReveal && (HasNextChronoRound || ChronoRound?.IsWarmup == true));
        if (!tieBreak && !next) throw new GameException("Impossible de lancer une manche maintenant.");

        if (tieBreak)
        {
            _chrono.BeginTieBreak();
            ChronoRound = new ChronoRound(0, DrawChronoEvents(), isWarmup: false, isTieBreak: true);
        }
        else
        {
            _chronoRoundCount++;
            ChronoRound = new ChronoRound(_chronoRoundCount, DrawChronoEvents(), isWarmup: false, isTieBreak: false);
        }
        Phase = Phase.ChronoPlaying;
    }

    /// <summary>Le joueur valide son ordre (indices des événements, du plus ancien au plus récent). Il peut le changer jusqu'à la fin du chrono.</summary>
    public void SubmitChronoOrder(string playerId, int[] order)
    {
        if (Phase != Phase.ChronoPlaying || ChronoRound is null) throw new GameException("Les réponses sont fermées.");
        if (!_chrono.Participants.Contains(playerId)) throw new GameException("Tu ne participes pas à cette manche.");
        var n = ChronoRound.Events.Count;
        if (order is null || order.Length != n || order.Distinct().Count() != n || order.Any(i => i < 0 || i >= n))
            throw new GameException("Ordre invalide.");
        ChronoRound.Orders[playerId] = [.. order];
    }

    /// <summary>Fin du chrono : 1 point par événement à la bonne place (0 sans ordre validé).</summary>
    public void EndChronoRound()
    {
        if (Phase != Phase.ChronoPlaying || ChronoRound is null) return;
        foreach (var id in _chrono.Participants)
        {
            var good = ChronoRound.Orders.TryGetValue(id, out var order)
                ? order.Where((eventIndex, position) => ChronoRound.CorrectOrder[position] == eventIndex).Count()
                : 0;
            ChronoRound.Results[id] = good;
            if (!ChronoRound.IsWarmup) _chrono.AddPoints(id, good);
        }
        Phase = Phase.ChronoReveal;
    }

    public void ShowChronoResults()
    {
        if (Phase != Phase.ChronoReveal || HasNextChronoRound || ChronoRound?.IsWarmup == true)
            throw new GameException("Toutes les manches n'ont pas été jouées.");
        _chrono.ComputeLosers(id => FindPlayer(id) is not null);
        Phase = Phase.ChronoResults;
    }

    public void EliminateChronoLoser(string? playerId)
    {
        if (Phase != Phase.ChronoResults) throw new GameException("Pas de résultat à valider.");
        var id = _chrono.Eliminate(playerId);
        FindPlayer(id)!.Eliminated = true;
    }

    public IReadOnlyList<RankingEntry> ChronoRanking() => RankBy(_chrono.Scores);

    /// <summary>
    /// Tirage au hasard (les événements peuvent revenir d'une manche à l'autre),
    /// jamais deux événements de la même année dans une manche : l'ordre serait ambigu.
    /// </summary>
    private List<ChronoEvent> DrawChronoEvents()
    {
        var picked = new List<ChronoEvent>();
        foreach (var e in _chronoEvents.OrderBy(_ => _random.Next()))
        {
            if (picked.Count == ChronoSettings.EventsPerRound) break;
            if (picked.Any(p => p.Year == e.Year)) continue;
            picked.Add(e);
        }
        // L'ordre d'affichage est déjà mélangé par le tirage.
        return picked;
    }
}

/// <summary>Lecture de content/chronologie.json.</summary>
public static class ChronoContent
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static readonly IReadOnlySet<string> ImageExtensions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".svg", ".avif" };

    public static List<ChronoEvent> Load(string path, string imageFolder)
    {
        if (!File.Exists(path)) throw new QcmContentException($"Fichier des événements introuvable : {Path.GetFullPath(path)}");
        ChronoFile? file;
        try
        {
            file = JsonSerializer.Deserialize<ChronoFile>(File.ReadAllText(path), Options);
        }
        catch (JsonException ex)
        {
            var where = ex.LineNumber is { } line ? $" (ligne {line + 1})" : "";
            throw new QcmContentException($"chronologie.json : JSON invalide{where} : {ex.Message}");
        }

        var events = file?.Events ?? [];
        var errors = events
            .Select((e, i) => e is null || string.IsNullOrWhiteSpace(e.Label) ? $"Événement {i + 1} : texte manquant (\"label\")." : null)
            .OfType<string>()
            .ToList();
        foreach (var e in events.Where(e => !string.IsNullOrWhiteSpace(e?.Image)))
        {
            if (!ImageExtensions.Contains(Path.GetExtension(e.Image!)))
                errors.Add($"{e.Label} : format d'image non pris en charge ({e.Image}).");
            else if (!File.Exists(Path.Combine(imageFolder, e.Image!)))
                errors.Add($"{e.Label} : image introuvable dans content/chronologie/ : {e.Image}");
        }
        if (events.Count == 0) errors.Add("chronologie.json ne contient aucun événement (clé \"events\").");
        if (errors.Count > 0) throw new QcmContentException(string.Join(Environment.NewLine, errors));
        return events;
    }
}
