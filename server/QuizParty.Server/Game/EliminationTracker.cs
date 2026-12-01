namespace QuizParty.Server.Game;

/// <summary>
/// Mécanique commune aux épreuves d'élimination : participants, classement remis à zéro,
/// départage entre les ex æquo à la dernière place, élimination du dernier.
/// </summary>
public sealed class EliminationTracker
{
    private readonly HashSet<string> _participants = [];
    private readonly Dictionary<string, int> _scores = [];
    private readonly Dictionary<string, int> _tieScores = [];

    public IReadOnlySet<string> Participants => _participants;
    public IReadOnlyDictionary<string, int> Scores => _scores;
    public bool InTieBreak { get; private set; }
    /// <summary>Joueurs à la dernière place (plusieurs = égalité à départager).</summary>
    public IReadOnlyList<string> Losers { get; private set; } = [];
    public string? EliminatedId { get; private set; }
    public bool HasTie => Losers.Count > 1 && EliminatedId is null;

    public void Start(IEnumerable<string> alivePlayerIds)
    {
        _participants.Clear();
        _participants.UnionWith(alivePlayerIds);
        _scores.Clear();
        _tieScores.Clear();
        foreach (var id in _participants) _scores[id] = 0;
        InTieBreak = false;
        Losers = [];
        EliminatedId = null;
    }

    /// <summary>Départage : seuls les ex æquo rejouent, sur des points à part.</summary>
    public void BeginTieBreak()
    {
        if (!HasTie) throw new GameException("Pas d'égalité à départager.");
        InTieBreak = true;
        _participants.Clear();
        _participants.UnionWith(Losers);
        _tieScores.Clear();
        foreach (var id in Losers) _tieScores[id] = 0;
    }

    public void AddPoints(string playerId, int points)
    {
        var scores = InTieBreak ? _tieScores : _scores;
        if (scores.ContainsKey(playerId)) scores[playerId] += points;
    }

    /// <summary>Le ou les derniers, sur le classement de l'épreuve (ou du départage en cours).</summary>
    public void ComputeLosers(Func<string, bool> stillInGame)
    {
        var scores = (InTieBreak ? _tieScores : _scores).Where(kv => stillInGame(kv.Key)).ToList();
        if (scores.Count == 0) throw new GameException("Plus aucun joueur dans l'épreuve.");
        var min = scores.Min(kv => kv.Value);
        Losers = scores.Where(kv => kv.Value == min).Select(kv => kv.Key).ToList();
    }

    /// <summary>Élimine le dernier, ou celui que l'animateur désigne parmi les ex æquo.</summary>
    public string Eliminate(string? playerId)
    {
        if (EliminatedId is not null) throw new GameException("L'élimination est déjà faite.");
        var target = playerId ?? (Losers.Count == 1 ? Losers[0] : null);
        if (target is null || !Losers.Contains(target))
            throw new GameException("Égalité : joue un départage ou choisis qui éliminer parmi les derniers.");
        EliminatedId = target;
        return target;
    }

    public void Remove(string playerId)
    {
        _participants.Remove(playerId);
        _scores.Remove(playerId);
        _tieScores.Remove(playerId);
    }
}
