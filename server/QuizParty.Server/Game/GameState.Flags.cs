namespace QuizParty.Server.Game;

/// <summary>Une manche : 10 drapeaux montrés, puis une grille de 25 dont 5 ont été montrés.</summary>
public sealed class FlagsRound(int number, bool isTieBreak, IReadOnlyList<string> shown, IReadOnlyList<string> grid, IReadOnlySet<string> correct)
{
    public int Number { get; } = number;
    public bool IsTieBreak { get; } = isTieBreak;
    public IReadOnlyList<string> Shown { get; } = shown;
    public IReadOnlyList<string> Grid { get; } = grid;
    public IReadOnlySet<string> Correct { get; } = correct;
    public Dictionary<string, HashSet<string>> Picks { get; } = [];
    /// <summary>Points de la manche par joueur, calculés à la fin du chrono.</summary>
    public Dictionary<string, int> Results { get; } = [];
}

public sealed partial class GameState
{
    private readonly HashSet<string> _flagsParticipants = [];
    private readonly Dictionary<string, int> _flagScores = [];
    private readonly Dictionary<string, int> _tieScores = [];
    private int _flagsRoundCount;

    public FlagsRound? FlagsRound { get; private set; }
    public FlagsSettings FlagsSettings { get; private set; } = new();
    public IReadOnlySet<string> FlagsParticipants => _flagsParticipants;
    public IReadOnlyDictionary<string, int> FlagScores => _flagScores;
    public bool FlagsInTieBreak { get; private set; }
    /// <summary>Joueurs à la dernière place à l'issue des manches (plusieurs = égalité à départager).</summary>
    public IReadOnlyList<string> FlagsLosers { get; private set; } = [];
    public string? FlagsEliminatedId { get; private set; }
    public bool HasNextFlagsRound => !FlagsInTieBreak && _flagsRoundCount < FlagsSettings.Rounds;

    /// <summary>Lance l'épreuve des drapeaux : classement remis à zéro pour les joueurs encore en jeu.</summary>
    public void StartFlags()
    {
        if (Phase is not (Phase.Finished or Phase.Duos or Phase.SynonymsIdle or Phase.FlagsResults))
            throw new GameException("Impossible de lancer l'épreuve des drapeaux maintenant.");
        if (Phase == Phase.FlagsResults && FlagsEliminatedId is null)
            throw new GameException("Termine d'abord l'élimination en cours.");

        var alive = _players.Where(p => !p.Eliminated).Select(p => p.Id).ToList();
        if (alive.Count < 2) throw new GameException("Il faut au moins 2 joueurs encore en jeu.");

        _flagsParticipants.Clear();
        _flagsParticipants.UnionWith(alive);
        _flagScores.Clear();
        _tieScores.Clear();
        foreach (var id in alive) _flagScores[id] = 0;
        _flagsRoundCount = 0;
        FlagsInTieBreak = false;
        FlagsLosers = [];
        FlagsEliminatedId = null;
        FlagsRound = null;
        Turn = null;
        Phase = Phase.FlagsIntro;
    }

    /// <summary>Nouvelle manche : défilé des 10 drapeaux.</summary>
    public void StartFlagsRound()
    {
        var tieBreak = Phase == Phase.FlagsResults && FlagsLosers.Count > 1 && FlagsEliminatedId is null;
        if (!tieBreak && !(Phase is Phase.FlagsIntro || (Phase == Phase.FlagsRoundEnd && HasNextFlagsRound)))
            throw new GameException("Impossible de lancer une manche maintenant.");

        if (tieBreak)
        {
            // Départage : seuls les ex æquo rejouent, sur une manche à part.
            FlagsInTieBreak = true;
            _flagsParticipants.Clear();
            _flagsParticipants.UnionWith(FlagsLosers);
            _tieScores.Clear();
            foreach (var id in FlagsLosers) _tieScores[id] = 0;
        }
        else
        {
            _flagsRoundCount++;
        }

        FlagsRound = DrawFlagsRound(tieBreak ? 0 : _flagsRoundCount, tieBreak);
        Phase = Phase.FlagsShowing;
    }

    /// <summary>Fin du défilé : la grille apparaît.</summary>
    public void StartFlagsPicking()
    {
        if (Phase != Phase.FlagsShowing) return;
        Phase = Phase.FlagsPicking;
    }

    /// <summary>Le joueur coche / décoche un drapeau de la grille (5 au maximum).</summary>
    public void ToggleFlag(string playerId, string code)
    {
        if (Phase != Phase.FlagsPicking || FlagsRound is null) throw new GameException("La grille n'est pas ouverte.");
        if (!_flagsParticipants.Contains(playerId)) throw new GameException("Tu ne participes pas à cette manche.");
        if (!FlagsRound.Grid.Contains(code)) throw new GameException("Drapeau inconnu.");

        if (!FlagsRound.Picks.TryGetValue(playerId, out var picks))
            FlagsRound.Picks[playerId] = picks = [];

        if (!picks.Remove(code))
        {
            if (picks.Count >= FlagsSettings.MaxPicks) throw new GameException($"{FlagsSettings.MaxPicks} drapeaux maximum.");
            picks.Add(code);
        }
    }

    /// <summary>Fin du chrono de la grille : +1 par bon drapeau, rien pour une erreur.</summary>
    public void EndFlagsPicking()
    {
        if (Phase != Phase.FlagsPicking || FlagsRound is null) return;
        var scores = FlagsInTieBreak ? _tieScores : _flagScores;
        foreach (var id in _flagsParticipants)
        {
            var good = FlagsRound.Picks.TryGetValue(id, out var picks) ? picks.Count(FlagsRound.Correct.Contains) : 0;
            FlagsRound.Results[id] = good;
            scores[id] = scores.GetValueOrDefault(id) + good;
        }
        Phase = Phase.FlagsRoundEnd;
    }

    /// <summary>
    /// Change les règles de l'épreuve. Interdit pendant le défilé et la grille ;
    /// les manches déjà jouées gardent leurs points.
    /// </summary>
    public void UpdateFlagsSettings(FlagsSettings settings)
    {
        if (Phase is Phase.FlagsShowing or Phase.FlagsPicking)
            throw new GameException("Attends la fin de la manche pour changer les règles.");
        FlagsSettings = settings.Normalized();
    }

    /// <summary>Après la dernière manche (ou un départage) : qui est dernier ?</summary>
    public void ShowFlagsResults()
    {
        if (Phase != Phase.FlagsRoundEnd || HasNextFlagsRound)
            throw new GameException("Toutes les manches n'ont pas été jouées.");

        var scores = FlagsInTieBreak ? _tieScores : _flagScores;
        var present = scores.Where(kv => FindPlayer(kv.Key) is not null).ToList();
        var min = present.Min(kv => kv.Value);
        FlagsLosers = present.Where(kv => kv.Value == min).Select(kv => kv.Key).ToList();
        Phase = Phase.FlagsResults;
    }

    /// <summary>L'animateur confirme l'élimination du dernier (une seule personne).</summary>
    public void EliminateFlagsLoser()
    {
        if (Phase != Phase.FlagsResults) throw new GameException("Pas de résultat à valider.");
        if (FlagsEliminatedId is not null) throw new GameException("L'élimination est déjà faite.");
        if (FlagsLosers.Count != 1) throw new GameException("Égalité : joue d'abord une manche de départage.");

        var loser = FindPlayer(FlagsLosers[0]) ?? throw new GameException("Joueur introuvable.");
        loser.Eliminated = true;
        FlagsEliminatedId = loser.Id;
    }

    /// <summary>Classement de l'épreuve (repart de zéro, joueurs encore en lice au départ de l'épreuve).</summary>
    public IReadOnlyList<RankingEntry> FlagsRanking() => RankBy(_flagScores);

    private IReadOnlyList<RankingEntry> RankBy(IReadOnlyDictionary<string, int> scores)
    {
        var ordered = scores
            .Select(kv => (Player: FindPlayer(kv.Key), Score: kv.Value))
            .Where(x => x.Player is not null)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Player!.Pseudo, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var result = new List<RankingEntry>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            var rank = i > 0 && ordered[i].Score == ordered[i - 1].Score ? result[i - 1].Rank : i + 1;
            result.Add(new RankingEntry(rank, ordered[i].Player!.Id, ordered[i].Player!.Pseudo, ordered[i].Score));
        }
        return result;
    }

    /// <summary>
    /// Tire une manche au hasard (les drapeaux peuvent revenir d'une manche à l'autre) :
    /// N drapeaux montrés, dont quelques-uns cachés dans la grille de 25, complétée par des pièges jamais montrés
    /// dans cette manche (des sosies en priorité si l'option est active).
    /// </summary>
    private FlagsRound DrawFlagsRound(int number, bool tieBreak)
    {
        var rules = FlagsSettings;
        var blocked = new HashSet<string>();
        bool Free(string c) => !blocked.Contains(c);
        void Take(string c) => blocked.UnionWith(FlagCatalog.ConflictsWith(c));

        var shown = new List<string>();
        foreach (var c in FlagCatalog.Codes.OrderBy(_ => _random.Next()))
        {
            if (shown.Count == rules.ShownCount) break;
            if (!Free(c)) continue;
            shown.Add(c);
            Take(c);
        }

        var correct = shown.OrderBy(_ => _random.Next()).Take(rules.CorrectCount).ToHashSet();

        var decoyCount = FlagsSettings.GridSize - correct.Count;
        var lookalikes = rules.Lookalikes
            ? shown.SelectMany(FlagCatalog.LookalikesOf).Distinct().OrderBy(_ => _random.Next())
            : Enumerable.Empty<string>();
        var decoys = new List<string>();
        foreach (var c in lookalikes.Concat(FlagCatalog.Codes.OrderBy(_ => _random.Next())))
        {
            if (decoys.Count == decoyCount) break;
            if (!Free(c)) continue;
            decoys.Add(c);
            Take(c);
        }

        var grid = correct.Concat(decoys).OrderBy(_ => _random.Next()).ToList();
        return new FlagsRound(number, tieBreak, shown, grid, correct);
    }
}
