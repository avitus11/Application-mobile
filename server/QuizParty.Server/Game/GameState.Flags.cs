namespace QuizParty.Server.Game;

/// <summary>Une manche : N drapeaux montrés, puis une grille de 25 dont quelques-uns ont été montrés.</summary>
public sealed class FlagsRound(int number, bool isTieBreak, bool isWarmup, bool isHard,
    IReadOnlyList<string> shown, IReadOnlyList<string> grid, IReadOnlySet<string> correct)
{
    /// <summary>Numéro de manche (0 pour le tour de chauffe et le départage).</summary>
    public int Number { get; } = number;
    public bool IsTieBreak { get; } = isTieBreak;
    /// <summary>Tour de chauffe : joué normalement, mais les points ne comptent pas.</summary>
    public bool IsWarmup { get; } = isWarmup;
    /// <summary>Manche difficile : sosies quasi identiques mélangés.</summary>
    public bool IsHard { get; } = isHard;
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
        if (Phase is not (Phase.Finished or Phase.Duos or Phase.SynonymsIdle or Phase.FlagsResults or Phase.VoicesResults))
            throw new GameException("Impossible de lancer l'épreuve des drapeaux maintenant.");
        if ((Phase == Phase.FlagsResults && FlagsEliminatedId is null) || (Phase == Phase.VoicesResults && VoicesEliminatedId is null))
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

    /// <summary>Tour de chauffe avant la manche 1 : mêmes règles, points non comptés. Rejouable autant de fois que voulu.</summary>
    public void StartFlagsWarmup()
    {
        var beforeFirstRound = Phase == Phase.FlagsIntro || (Phase == Phase.FlagsRoundEnd && FlagsRound?.IsWarmup == true);
        if (!beforeFirstRound) throw new GameException("Le tour de chauffe se joue avant la manche 1.");
        FlagsRound = DrawFlagsRound(0, tieBreak: false, warmup: true);
        Phase = Phase.FlagsShowing;
    }

    /// <summary>Nouvelle manche : défilé des drapeaux.</summary>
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

        FlagsRound = DrawFlagsRound(tieBreak ? 0 : _flagsRoundCount, tieBreak, warmup: false);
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
            if (!FlagsRound.IsWarmup) scores[id] = scores.GetValueOrDefault(id) + good;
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
    /// Tire une manche au hasard (les drapeaux peuvent revenir d'une manche à l'autre).
    /// Manche 1 et tour de chauffe : jamais deux drapeaux quasi identiques ensemble.
    /// Manche 2 et suivantes (et départage) : jusqu'à 3 paires de jumeaux. Un drapeau de chaque paire défile et
    /// est à retrouver ; son jumeau, jamais montré, est caché dans la grille. Le reste du défilé pioche surtout
    /// parmi les drapeaux qui ont des sosies.
    /// </summary>
    private FlagsRound DrawFlagsRound(int number, bool tieBreak, bool warmup)
    {
        var rules = FlagsSettings;
        var hard = !warmup && rules.HarderFromRound2 && (tieBreak || number >= 2);
        IEnumerable<string> Shuffled(IEnumerable<string> codes) => codes.OrderBy(_ => _random.Next());

        var shown = new List<string>();
        var correct = new HashSet<string>();
        var decoys = new List<string>();
        // Codes interdits dans le défilé (jumeaux réservés à la grille, ou drapeaux quasi identiques en mode normal).
        var notShowable = new HashSet<string>();

        void Show(string c)
        {
            shown.Add(c);
            if (!hard) notShowable.UnionWith(FlagCatalog.ConflictsWith(c));
            else notShowable.Add(c);
        }

        if (hard)
        {
            var pairs = FlagCatalog.HardPairs
                .Select(p => _random.Next(2) == 0 ? p : [p[1], p[0]])
                .OrderBy(_ => _random.Next());
            foreach (var pair in pairs)
            {
                if (correct.Count == Math.Min(3, rules.CorrectCount)) break;
                var (target, twin) = (pair[0], pair[1]);
                if (notShowable.Contains(target) || notShowable.Contains(twin) || decoys.Contains(target)) continue;
                Show(target);
                correct.Add(target);
                decoys.Add(twin);
                notShowable.Add(twin);
            }
        }

        // Reste du défilé : surtout des drapeaux à sosies en mode difficile, du hasard sinon.
        var pool = hard
            ? Shuffled(FlagCatalog.Confusable).Concat(Shuffled(FlagCatalog.Codes))
            : Shuffled(FlagCatalog.Codes);
        foreach (var c in pool)
        {
            if (shown.Count == rules.ShownCount) break;
            if (notShowable.Contains(c)) continue;
            Show(c);
        }
        shown = Shuffled(shown).ToList();

        foreach (var c in Shuffled(shown.Where(c => !correct.Contains(c))))
        {
            if (correct.Count >= rules.CorrectCount) break;
            correct.Add(c);
        }

        // Pièges : jumeaux déjà choisis, puis sosies des drapeaux montrés, puis hasard. Jamais un drapeau du défilé.
        var decoyCount = FlagsSettings.GridSize - correct.Count;
        var blocked = hard ? new HashSet<string>() : shown.SelectMany(FlagCatalog.ConflictsWith).ToHashSet();
        var lookalikes = rules.Lookalikes || hard ? Shuffled(shown.SelectMany(FlagCatalog.LookalikesOf)) : [];
        foreach (var c in lookalikes.Concat(Shuffled(FlagCatalog.Codes)))
        {
            if (decoys.Count >= decoyCount) break;
            if (shown.Contains(c) || decoys.Contains(c) || blocked.Contains(c)) continue;
            decoys.Add(c);
            if (!hard) blocked.UnionWith(FlagCatalog.ConflictsWith(c));
        }

        var grid = correct.Concat(decoys.Take(decoyCount)).OrderBy(_ => _random.Next()).ToList();
        return new FlagsRound(number, tieBreak, warmup, hard, shown, grid, correct);
    }
}
