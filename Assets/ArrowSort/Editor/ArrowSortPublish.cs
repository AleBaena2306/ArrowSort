using KovusPride.Publishing;
using UnityEditor;

// ARROW SORT > Build > <portal>: una build lista para subir a cada portal web (ver KovusPridePublish).
// El portfolio sigue con ARROW SORT > Build > Web (móvil + PC).
public static class ArrowSortPublish
{
    private const string Game = "ArrowSort";

    [MenuItem("ARROW SORT/Build/CrazyGames", priority = 100)]
    public static void CrazyGames() => KovusPridePublish.Build(Store.CrazyGames, Game);

    [MenuItem("ARROW SORT/Build/Playgama", priority = 101)]
    public static void Playgama() => KovusPridePublish.Build(Store.Playgama, Game);

    [MenuItem("ARROW SORT/Build/Playgama · subir la última build", priority = 111)]
    public static void PlaygamaUpload() => KovusPridePublish.UploadLast(Store.Playgama, Game);

    [MenuItem("ARROW SORT/Build/GameDistribution", priority = 102)]
    public static void GameDistribution() => KovusPridePublish.Build(Store.GameDistribution, Game);

    [MenuItem("ARROW SORT/Build/itch.io", priority = 103)]
    public static void Itch() => KovusPridePublish.Build(Store.Itch, Game);

    [MenuItem("ARROW SORT/Build/Todos los portales", priority = 120)]
    public static void All() => KovusPridePublish.BuildAll(Game);
}
