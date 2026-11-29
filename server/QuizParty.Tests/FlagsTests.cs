using QuizParty.Server.Game;

namespace QuizParty.Tests;

public class FlagsTests
{
    private static readonly QcmQuestion[] Questions = [new("Q", ["a", "b", "c", "d"], Answer: 0)];

    private static GameState GameReadyForFlags(int players)
    {
        var game = new GameState("ABCD", Questions, ["mot"], new Random(7));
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
    public void Near_identical_flags_never_appear_in_the_same_round_and_flags_are_not_reused()
    {
        var game = GameReadyForFlags(2);
        var seen = new HashSet<string>();
        for (var r = 0; r < 3; r++)
        {
            PlayRound(game, []);
            var round = game.FlagsRound!;
            var all = round.Shown.Concat(round.Grid).ToHashSet();
            Assert.False(all.Contains("id") && all.Contains("mc"));
            Assert.False(all.Contains("td") && all.Contains("ro"));
            Assert.False(all.Contains("nl") && all.Contains("lu"));
            Assert.Empty(round.Shown.Where(seen.Contains));
            seen.UnionWith(all);
        }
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
