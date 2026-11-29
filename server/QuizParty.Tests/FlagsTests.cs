using QuizParty.Server.Game;

namespace QuizParty.Tests;

public class FlagsTests
{
    private static readonly QcmQuestion[] Questions = [new("Q", ["a", "b", "c", "d"], Answer: 0)];

    private static GameState GameReadyForFlags(int players, int seed = 7)
    {
        var game = new GameState("ABCD", Questions, ["mot"], new Random(seed));
        for (var i = 0; i < players; i++) game.Join("ABCD", $"J{i}", $"p{i}").Score = 50 - i;
        game.NextQuestion();
        game.Reveal();
        game.NextQuestion(); // Finished
        game.StartFlags();
        return game;
    }

    /// <summary>Joue une manche complète : chaque joueur coche le nombre de bons drapeaux voulu.</summary>
    private static void PlayRound(GameState game, Dictionary<string, int> goodPicks)
    {
        game.StartFlagsRound();
        game.StartFlagsPicking();
        var round = game.FlagsRound!;
        foreach (var (id, good) in goodPicks)
            foreach (var code in round.Correct.Take(good))
                game.ToggleFlag(id, code);
        game.EndFlagsPicking();
    }

    [Fact]
    public void Round_shows_10_flags_and_a_grid_of_25_with_5_of_them()
    {
        var game = GameReadyForFlags(2);
        game.StartFlagsRound();
        var round = game.FlagsRound!;

        Assert.Equal(10, round.Shown.Count);
        Assert.Equal(25, round.Grid.Count);
        Assert.Equal(25, round.Grid.Distinct().Count());
        Assert.Equal(5, round.Correct.Count);
        Assert.True(round.Correct.All(round.Shown.Contains));
        Assert.True(round.Correct.All(round.Grid.Contains));
        // Les 5 autres drapeaux montrés ne sont pas dans la grille.
        Assert.Equal(5, round.Grid.Count(round.Shown.Contains));
    }

    [Fact]
    public void First_round_never_mixes_near_identical_flags()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var game = GameReadyForFlags(2, seed);
            game.StartFlagsRound();
            var round = game.FlagsRound!;
            Assert.False(round.IsHard);
            var all = round.Shown.Concat(round.Grid).ToHashSet();
            Assert.False(all.Contains("id") && all.Contains("mc"));
            Assert.False(all.Contains("td") && all.Contains("ro"));
            Assert.False(all.Contains("nl") && all.Contains("lu"));
        }
    }

    [Fact]
    public void From_round_two_twins_of_the_flags_to_find_are_hidden_in_the_grid()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var game = GameReadyForFlags(2, seed);
            PlayRound(game, []);
            game.StartFlagsRound();
            var round = game.FlagsRound!;

            Assert.True(round.IsHard);
            var trapped = round.Correct.Count(c =>
                FlagCatalog.HardPairs.Any(p => p.Contains(c) && p.Any(t => t != c && round.Grid.Contains(t) && !round.Shown.Contains(t))));
            Assert.True(trapped >= 3, $"seulement {trapped} jumeaux piégés");
            Assert.Equal(25, round.Grid.Distinct().Count());
            Assert.Equal(5, round.Grid.Count(round.Shown.Contains));
        }
    }

    [Fact]
    public void Harder_rounds_can_be_switched_off()
    {
        var game = GameReadyForFlags(2);
        game.UpdateFlagsSettings(game.FlagsSettings with { HarderFromRound2 = false });
        PlayRound(game, []);
        game.StartFlagsRound();
        Assert.False(game.FlagsRound!.IsHard);
    }

    [Fact]
    public void Warmup_round_is_played_but_does_not_count()
    {
        var game = GameReadyForFlags(2);
        game.StartFlagsWarmup();
        Assert.True(game.FlagsRound!.IsWarmup);
        Assert.False(game.FlagsRound.IsHard);
        game.StartFlagsPicking();
        foreach (var c in game.FlagsRound.Correct) game.ToggleFlag("p0", c);
        game.EndFlagsPicking();

        Assert.Equal(5, game.FlagsRound.Results["p0"]);
        Assert.Equal(0, game.FlagScores["p0"]);

        // On peut refaire un tour de chauffe, puis la vraie manche 1 démarre.
        game.StartFlagsWarmup();
        game.StartFlagsPicking();
        game.EndFlagsPicking();
        game.StartFlagsRound();
        Assert.Equal(1, game.FlagsRound!.Number);
        Assert.False(game.FlagsRound.IsWarmup);
    }

    [Fact]
    public void No_warmup_once_the_real_rounds_have_started()
    {
        var game = GameReadyForFlags(2);
        PlayRound(game, []);
        Assert.Throws<GameException>(game.StartFlagsWarmup);
    }

    [Fact]
    public void Settings_change_the_next_round_and_are_kept_in_playable_bounds()
    {
        var game = GameReadyForFlags(2);
        game.UpdateFlagsSettings(new FlagsSettings(FlagSeconds: 2.5, ShownCount: 6, CorrectCount: 4, MaxPicks: 4, Rounds: 2));
        game.StartFlagsRound();

        var round = game.FlagsRound!;
        Assert.Equal(6, round.Shown.Count);
        Assert.Equal(4, round.Correct.Count);
        Assert.Equal(25, round.Grid.Count);
        Assert.Equal(2.5, game.FlagsSettings.FlagSeconds);

        // Pas de changement de règles pendant le défilé ou la grille.
        Assert.Throws<GameException>(() => game.UpdateFlagsSettings(new FlagsSettings()));

        game.StartFlagsPicking();
        var grid = round.Grid;
        for (var i = 0; i < 4; i++) game.ToggleFlag("p0", grid[i]);
        Assert.Throws<GameException>(() => game.ToggleFlag("p0", grid[4]));

        // Valeurs absurdes : ramenées dans les bornes, et jamais plus de bons drapeaux que de drapeaux montrés.
        var weird = new FlagsSettings(FlagSeconds: 0.1, ShownCount: 4, CorrectCount: 9, MaxPicks: 0, PickSeconds: 1, Rounds: 9).Normalized();
        Assert.Equal(0.5, weird.FlagSeconds);
        Assert.Equal(4, weird.CorrectCount);
        Assert.Equal(1, weird.MaxPicks);
        Assert.Equal(FlagsSettings.MinPickSeconds, weird.PickSeconds);
        Assert.Equal(FlagsSettings.MaxRounds, weird.Rounds);
    }

    [Fact]
    public void Fewer_rounds_set_between_rounds_ends_the_event_sooner()
    {
        var game = GameReadyForFlags(2);
        PlayRound(game, []);
        Assert.True(game.HasNextFlagsRound);
        game.UpdateFlagsSettings(game.FlagsSettings with { Rounds = 1 });
        Assert.False(game.HasNextFlagsRound);
        game.ShowFlagsResults();
    }

    [Fact]
    public void At_most_5_picks_and_a_pick_can_be_undone()
    {
        var game = GameReadyForFlags(2);
        game.StartFlagsRound();
        game.StartFlagsPicking();
        var grid = game.FlagsRound!.Grid;

        for (var i = 0; i < 5; i++) game.ToggleFlag("p0", grid[i]);
        Assert.Throws<GameException>(() => game.ToggleFlag("p0", grid[5]));

        game.ToggleFlag("p0", grid[0]); // décoche
        game.ToggleFlag("p0", grid[5]);
        Assert.Equal(5, game.FlagsRound.Picks["p0"].Count);
    }

    [Fact]
    public void Good_flags_score_one_point_and_wrong_ones_nothing()
    {
        var game = GameReadyForFlags(2);
        game.StartFlagsRound();
        game.StartFlagsPicking();
        var round = game.FlagsRound!;
        var wrong = round.Grid.First(c => !round.Correct.Contains(c));

        foreach (var c in round.Correct.Take(3)) game.ToggleFlag("p0", c);
        game.ToggleFlag("p0", wrong);
        game.EndFlagsPicking();

        Assert.Equal(3, round.Results["p0"]);
        Assert.Equal(0, round.Results["p1"]);
        Assert.Equal(3, game.FlagScores["p0"]);
    }

    [Fact]
    public void Scores_restart_from_zero_for_the_event()
    {
        var game = GameReadyForFlags(3);
        Assert.All(game.FlagsRanking(), r => Assert.Equal(0, r.Score));
    }

    [Fact]
    public void After_three_rounds_the_last_player_is_eliminated()
    {
        var game = GameReadyForFlags(3);
        PlayRound(game, new() { ["p0"] = 5, ["p1"] = 3, ["p2"] = 2 });
        PlayRound(game, new() { ["p0"] = 4, ["p1"] = 3, ["p2"] = 3 });
        Assert.Throws<GameException>(game.ShowFlagsResults);
        PlayRound(game, new() { ["p0"] = 1, ["p1"] = 2, ["p2"] = 1 });

        Assert.False(game.HasNextFlagsRound);
        game.ShowFlagsResults();
        Assert.Equal("p2", Assert.Single(game.FlagsLosers));

        game.EliminateFlagsLoser();
        Assert.True(game.FindPlayer("p2")!.Eliminated);
        Assert.False(game.FindPlayer("p1")!.Eliminated);
    }

    [Fact]
    public void Tie_for_last_place_is_settled_by_a_tie_break_between_tied_players_only()
    {
        var game = GameReadyForFlags(3);
        for (var r = 0; r < 3; r++) PlayRound(game, new() { ["p0"] = 5, ["p1"] = 2, ["p2"] = 2 });
        game.ShowFlagsResults();

        Assert.Equal(2, game.FlagsLosers.Count);
        Assert.Throws<GameException>(game.EliminateFlagsLoser);

        PlayRound(game, new() { ["p1"] = 4, ["p2"] = 1 });
        Assert.True(game.FlagsInTieBreak);
        Assert.DoesNotContain("p0", game.FlagsParticipants);
        Assert.Throws<GameException>(() => game.ToggleFlag("p0", game.FlagsRound!.Grid[0]));

        game.ShowFlagsResults();
        Assert.Equal("p2", Assert.Single(game.FlagsLosers));
        game.EliminateFlagsLoser();
        Assert.True(game.FindPlayer("p2")!.Eliminated);
        // Le classement de l'épreuve n'est pas modifié par le départage.
        Assert.Equal(6, game.FlagScores["p1"]);
    }

    [Fact]
    public void Eliminated_players_do_not_take_part_in_the_next_event()
    {
        var game = GameReadyForFlags(3);
        for (var r = 0; r < 3; r++) PlayRound(game, new() { ["p0"] = 5, ["p1"] = 3, ["p2"] = 1 });
        game.ShowFlagsResults();
        game.EliminateFlagsLoser();

        game.StartFlags();
        Assert.Equal(2, game.FlagsParticipants.Count);
        Assert.DoesNotContain("p2", game.FlagsParticipants);
    }
}
