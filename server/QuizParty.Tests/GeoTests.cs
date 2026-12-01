using QuizParty.Server.Game;

namespace QuizParty.Tests;

public class GeoTests
{
    private static readonly QcmQuestion[] Questions = [new("Q", ["a", "b", "c", "d"], Answer: 0)];

    private static readonly GeoCity[] Cities =
    [
        new("Paris", 48.853, 2.349),
        new("Tokyo", 35.69, 139.692),
        new("Sydney", -33.868, 151.207),
    ];

    private static GameState GameReadyForGeo(int players)
    {
        var game = new GameState("ABCD", Questions, ["mot"], new Random(11));
        for (var i = 0; i < players; i++) game.Join("ABCD", $"J{i}", $"p{i}");
        game.NextQuestion();
        game.Reveal();
        game.NextQuestion(); // Finished
        game.StartGeo(Cities);
        return game;
    }

    /// <summary>Manche où chaque joueur pose son repère à la distance (en degrés de latitude) voulue de la ville.</summary>
    private static void PlayRound(GameState game, Dictionary<string, double> offsetDegrees)
    {
        game.StartGeoRound();
        var city = game.GeoRound!.City;
        foreach (var (id, offset) in offsetDegrees)
            game.PlaceGeoGuess(id, city.Lat + offset, city.Lon);
        game.EndGeoRound();
    }

    [Fact]
    public void Distance_paris_tokyo_is_about_9700_km()
    {
        var d = GameState.DistanceKm(48.853, 2.349, 35.69, 139.692);
        Assert.InRange(d, 9600, 9800);
    }

    [Fact]
    public void Points_drop_with_distance()
    {
        Assert.Equal(1000, GameState.ScoreGeo(0).Points);
        Assert.InRange(GameState.ScoreGeo(500).Points, 590, 620);
        Assert.InRange(GameState.ScoreGeo(1000).Points, 360, 380);
        Assert.InRange(GameState.ScoreGeo(5000).Points, 0, 10);
    }

    [Fact]
    public void Exact_guess_scores_the_maximum_and_no_guess_scores_zero()
    {
        var game = GameReadyForGeo(2);
        PlayRound(game, new() { ["p0"] = 0 });

        Assert.Equal(1000, game.GeoRound!.Results["p0"].Points);
        Assert.Equal(0, game.GeoRound.Results["p1"].Points);
        Assert.Null(game.GeoRound.Results["p1"].DistanceKm);
        Assert.Equal(1000, game.Geo.Scores["p0"]);
    }

    [Fact]
    public void Guess_can_be_moved_until_the_end_of_the_round_only()
    {
        var game = GameReadyForGeo(2);
        game.StartGeoRound();
        var city = game.GeoRound!.City;
        game.PlaceGeoGuess("p0", 0, 0);
        game.PlaceGeoGuess("p0", city.Lat, city.Lon);
        game.EndGeoRound();

        Assert.Equal(1000, game.GeoRound.Results["p0"].Points);
        Assert.Throws<GameException>(() => game.PlaceGeoGuess("p0", 0, 0));
    }

    [Fact]
    public void Ten_rounds_by_default_and_cities_do_not_repeat_until_the_list_is_used_up()
    {
        var game = GameReadyForGeo(2);
        Assert.Equal(10, game.GeoSettings.Rounds);
        var seen = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            PlayRound(game, []);
            seen.Add(game.GeoRound!.City.Name);
        }
        Assert.Equal(3, seen.Distinct().Count());
    }

    [Fact]
    public void Warmup_does_not_count()
    {
        var game = GameReadyForGeo(2);
        game.StartGeoWarmup();
        var city = game.GeoRound!.City;
        game.PlaceGeoGuess("p0", city.Lat, city.Lon);
        game.EndGeoRound();
        Assert.Equal(1000, game.GeoRound.Results["p0"].Points);
        Assert.Equal(0, game.Geo.Scores["p0"]);

        game.StartGeoRound();
        Assert.Equal(1, game.GeoRound!.Number);
    }

    [Fact]
    public void Lowest_total_is_eliminated_after_the_last_round()
    {
        var game = GameReadyForGeo(3);
        game.UpdateGeoSettings(game.GeoSettings with { Rounds = 2 });
        PlayRound(game, new() { ["p0"] = 0, ["p1"] = 2, ["p2"] = 5 });
        PlayRound(game, new() { ["p0"] = 1, ["p1"] = 1, ["p2"] = 3 });
        game.ShowGeoResults();

        Assert.Equal("p2", Assert.Single(game.Geo.Losers));
        game.EliminateGeoLoser(null);
        Assert.True(game.FindPlayer("p2")!.Eliminated);
    }

    [Fact]
    public void Tie_is_settled_by_a_round_between_tied_players_or_by_the_host()
    {
        var game = GameReadyForGeo(3);
        game.UpdateGeoSettings(game.GeoSettings with { Rounds = 1 });
        PlayRound(game, new() { ["p0"] = 0 }); // p1 et p2 : aucun repère, 0 point chacun
        game.ShowGeoResults();
        Assert.Equal(2, game.Geo.Losers.Count);
        Assert.Throws<GameException>(() => game.EliminateGeoLoser(null));

        game.StartGeoRound();
        Assert.True(game.GeoRound!.IsTieBreak);
        Assert.DoesNotContain("p0", game.Geo.Participants);
        var city = game.GeoRound.City;
        game.PlaceGeoGuess("p1", city.Lat, city.Lon);
        game.EndGeoRound();
        game.ShowGeoResults();
        Assert.Equal("p2", Assert.Single(game.Geo.Losers));

        // L'animateur ne peut éliminer que l'un des derniers.
        Assert.Throws<GameException>(() => game.EliminateGeoLoser("p0"));
        game.EliminateGeoLoser("p2");
        Assert.True(game.FindPlayer("p2")!.Eliminated);
    }

    [Fact]
    public void Another_elimination_can_start_once_the_previous_one_is_done()
    {
        var game = GameReadyForGeo(3);
        game.UpdateGeoSettings(game.GeoSettings with { Rounds = 1 });
        PlayRound(game, new() { ["p0"] = 0, ["p1"] = 1 });
        game.ShowGeoResults();
        Assert.Throws<GameException>(game.StartFlags);
        game.EliminateGeoLoser(null);

        game.StartFlags();
        Assert.Equal(2, game.FlagsParticipants.Count);
    }
}
