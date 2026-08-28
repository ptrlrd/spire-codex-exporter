using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace SpireExtractor;

[ModInitializer(nameof(Initialize))]
public class MainFile {
    public const string ModId = "SpireExtractor";

    public static void Initialize() {
        new Harmony(ModId).PatchAll();
        Log.Info("Spire Codex Exporter loaded");
    }
}
