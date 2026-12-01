using System.Text.Json;

namespace QuizParty.Server.Game;

public sealed record GeoFile(List<GeoCity> Cities);

/// <summary>Lecture de content/villes.json (villes à placer sur la carte).</summary>
public static class GeoContent
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static List<GeoCity> Load(string path)
    {
        if (!File.Exists(path)) throw new QcmContentException($"Fichier des villes introuvable : {Path.GetFullPath(path)}");
        GeoFile? file;
        try
        {
            file = JsonSerializer.Deserialize<GeoFile>(File.ReadAllText(path), Options);
        }
        catch (JsonException ex)
        {
            var where = ex.LineNumber is { } line ? $" (ligne {line + 1})" : "";
            throw new QcmContentException($"villes.json : JSON invalide{where} : {ex.Message}");
        }

        var cities = file?.Cities ?? [];
        var errors = new List<string>();
        for (var i = 0; i < cities.Count; i++)
        {
            var c = cities[i];
            if (c is null || string.IsNullOrWhiteSpace(c.Name)) errors.Add($"Ville {i + 1} : nom manquant.");
            else if (c.Lat is < -90 or > 90 || c.Lon is < -180 or > 180)
                errors.Add($"{c.Name} : coordonnées invalides (lat entre -90 et 90, lon entre -180 et 180).");
        }
        if (cities.Count == 0) errors.Add("villes.json ne contient aucune ville (clé \"cities\").");
        if (errors.Count > 0) throw new QcmContentException(string.Join(Environment.NewLine, errors));
        return cities;
    }
}
