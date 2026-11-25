using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.Cards;
using FileAccess = Godot.FileAccess;

namespace SpireExtractor.Extract;

public static class CardRenders {
    private static readonly Vector2I ImgSize = new(734, 916);
    private const int MaxRenderedUpgrades = 6;
    private const int WitherLooks = 3;

    public static string[] Filter = [];

    private static bool PassesFilter(string name) => Filter.Length == 0 || Filter.Any(name.Contains);

    private static readonly (CardType Type, TinkerTime.RiderEffect[] Riders)[] MadScienceLooks = [
        (CardType.Attack, [TinkerTime.RiderEffect.Sapping, TinkerTime.RiderEffect.Violence, TinkerTime.RiderEffect.Choking]),
        (CardType.Skill, [TinkerTime.RiderEffect.Energized, TinkerTime.RiderEffect.Wisdom, TinkerTime.RiderEffect.Chaos]),
        (CardType.Power, [TinkerTime.RiderEffect.Expertise, TinkerTime.RiderEffect.Curious, TinkerTime.RiderEffect.Improvement]),
    ];

    public static void Enqueue(ExtractBatch batch, ExtractConfig config) {
        if (config.Cards)
            EnqueueSet(batch, "cards", config.BetaCardArt, recordManifest: true, config.Mock);
        if (config.Languages is not { Length: > 0 })
            return;
        string original = LocManager.Instance.Language;
        string finished = null;
        foreach (string language in config.Languages) {
            string lang = language;
            batch.AddPhase(() => {
                if (finished != null) Log.Info(finished);
                Log.Info($"[SpireExtractor] switching language to {lang} for card renders");
                LocManager.Instance.SetLanguage(lang);
                int start = batch.ImagesRequested;
                EnqueueSet(batch, $"cards/{lang}", betaArt: false, recordManifest: false, mockArt: true);
                int afterCards = batch.ImagesRequested;
                if (config.Enchantments)
                    AttachmentRenders.EnqueueCards(batch, lang, true, false);
                int afterEnchants = batch.ImagesRequested;
                if (config.Afflictions)
                    AttachmentRenders.EnqueueCards(batch, lang, false, true);
                finished = $"[SpireExtractor] finished language {lang} (cards and flame frames {afterCards - start}, enchant {afterEnchants - afterCards}, affliction {batch.ImagesRequested - afterEnchants})";
            });
        }
        batch.AddPhase(() => {
            if (finished != null) Log.Info(finished);
            LocManager.Instance.SetLanguage(original);
        });
    }

    public static IEnumerable<(CardModel Canonical, int Upgrades, string Name)> LibraryCardStates() {
        foreach (CardModel canonical in ModelDb.AllCards.Where(m => m.ShouldShowInCardLibrary)) {
            int maxUpgrades = canonical is Wither ? WitherLooks - 1 : Mathf.Clamp(canonical.MaxUpgradeLevel, 0, MaxRenderedUpgrades);
            for (int upgrades = 0; upgrades <= maxUpgrades; upgrades++) {
                string baseName = canonical.Id.Entry.ToLowerInvariant();
                string name = upgrades == 0 ? baseName : upgrades == 1 ? $"{baseName}_plus" : $"{baseName}_plus{upgrades}";
                if (PassesFilter(name))
                    yield return (canonical, upgrades, name);
            }
        }
    }

    private static readonly System.Reflection.MethodInfo UpgradeMethod = typeof(CardModel)
        .GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
        .Where(m => m.Name == "UpgradeInternal")
        .OrderBy(m => m.GetParameters().Length)
        .First();
    private static readonly object[] UpgradeArgs = UpgradeMethod.GetParameters()
        .Select(p => p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null)
        .ToArray();

    private static void Upgrade(CardModel model) => UpgradeMethod.Invoke(model, UpgradeArgs);

    public static CardModel StateModel(CardModel canonical, int upgrades) {
        CardModel model = canonical.ToMutable();
        for (int i = 0; i < upgrades; i++) {
            if (model is Wither wither)
                wither.FakeUpgrade();
            else
                Upgrade(model);
        }
        return model;
    }

    public static IEnumerable<(CardModel Model, string Name)> MadScienceStates() {
        if (ModelDb.AllCards.OfType<MadScience>().FirstOrDefault() is not { } canonical)
            yield break;
        foreach (var (type, riders) in MadScienceLooks) {
            string typeName = $"mad_science_{type.ToString().ToLowerInvariant()}";
            foreach (TinkerTime.RiderEffect rider in riders.Prepend(TinkerTime.RiderEffect.None)) {
                string baseName = rider == TinkerTime.RiderEffect.None ? typeName : $"{typeName}_{rider.ToString().ToLowerInvariant()}";
                if (!PassesFilter(baseName))
                    continue;
                for (int upgrades = 0; upgrades <= Mathf.Clamp(canonical.MaxUpgradeLevel, 0, 1); upgrades++) {
                    MadScience model = (MadScience)canonical.ToMutable();
                    model.TinkerTimeType = type;
                    model.TinkerTimeRider = rider;
                    for (int i = 0; i < upgrades; i++)
                        Upgrade(model);
                    yield return (model, upgrades == 0 ? baseName : $"{baseName}_plus");
                }
            }
        }
    }

    private static void EnqueueSet(ExtractBatch batch, string dir, bool betaArt, bool recordManifest, bool mockArt) {
        PackedScene cardScene = GD.Load<PackedScene>(NCard._scenePath);
        int flameFrames = FlameFrameCount(cardScene);
        HashSet<string> placeholders = [];
        if (recordManifest) {
            WriteFlameManifest(flameFrames);
            List<(string, string)> betaArts = [];
            foreach (CardModel canonical in ModelDb.AllCards.Where(m => m.ShouldShowInCardLibrary))
                if (canonical.HasBetaPortrait) {
                    BetaManifest.Card(canonical.Id.Entry);
                    betaArts.Add((canonical.Id.Entry, canonical.BetaPortraitPngPath));
                }
            foreach (string id in BetaManifest.FindPlaceholders(betaArts)) {
                BetaManifest.CardPlaceholder(id);
                placeholders.Add(id);
            }
        }
        foreach (var (canonical, upgrades, name) in LibraryCardStates()) {
            CardModel model = StateModel(canonical, upgrades);
            batch.Submit(Request(cardScene, model, $"{dir}/{name}", false));
            if (betaArt && model.HasBetaPortrait && (mockArt || !placeholders.Contains(canonical.Id.Entry)))
                batch.Submit(Request(cardScene, model, $"cards/beta/{name}", true));

            if (canonical.Rarity == CardRarity.Ancient)
                for (int f = 0; f < flameFrames; f++)
                    batch.Submit(Request(cardScene, model, $"animations/{dir}/{name}/{f:D3}", false, flameFrame: f));
        }
        foreach (var (model, name) in MadScienceStates())
            batch.Submit(Request(cardScene, model, $"{dir}/{name}", false));
        if (recordManifest && Filter.Length > 0)
            EnqueuePortraits(batch);
    }

    private static void EnqueuePortraits(ExtractBatch batch) {
        HashSet<string> seen = [];
        IEnumerable<CardModel> models = LibraryCardStates().Select(s => StateModel(s.Canonical, s.Upgrades))
            .Concat(MadScienceStates().Select(s => s.Model));
        foreach (CardModel model in models) {
            string path = model.PortraitPath;
            if (!seen.Add(path) || !ResourceLoader.Exists(path))
                continue;
            Texture2D texture = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
            if (texture == null)
                continue;
            batch.Submit(new((Vector2I)texture.GetSize(), $"card-portraits/{path.GetFile().GetBaseName()}",
                action: drawer => drawer.DrawTexture(texture, Vector2.Zero)));
        }
    }

    private static ViewportManager.DrawRequest Request(PackedScene scene, CardModel model, string path, bool betaArt, int flameFrame = 0) =>
        new(ImgSize, path, onStart: drawer => {
            NCard card = scene.Instantiate<NCard>();
            drawer.AddChild(card);
            card.Scale = Vector2.One * 2f;
            card.Modulate = Colors.White;
            card.Position = (Vector2)ImgSize / 2f;
            card.Model = model;
            card.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            if (betaArt)
                card.GetNode<TextureRect>(model.Rarity == CardRarity.Ancient ? "%AncientPortrait" : "%Portrait").Texture =
                    ResourceLoader.Load<Texture2D>(model.BetaPortraitPath, null, ResourceLoader.CacheMode.Reuse);
            FreezeFlame(card, flameFrame);
        });

    public static void FreezeFlame(NCard card, int frame) {
        if (card._ancientBanner?.GetNodeOrNull<AnimatedSprite2D>("Fire") is not { } fire)
            return;
        fire.Stop();
        int count = fire.SpriteFrames?.GetFrameCount("default") ?? 0;
        if (count > 0)
            fire.Frame = frame % count;
        fire.FrameProgress = 0;
    }

    private static int FlameFrameCount(PackedScene cardScene) {
        NCard probe = cardScene.Instantiate<NCard>();
        int count = probe.GetNodeOrNull<AnimatedSprite2D>("CardContainer/AncientBanner/Fire")
            ?.SpriteFrames?.GetFrameCount("default") ?? 10;
        probe.QueueFree();
        return count > 0 ? count : 10;
    }

    private static void WriteFlameManifest(int frames) {
        string dir = ExtractBatch.BaseDir.PathJoin("animations/cards");
        DirAccess.MakeDirRecursiveAbsolute(dir);
        var file = FileAccess.Open(dir.PathJoin("manifest.json"), FileAccess.ModeFlags.Write);
        file.StoreString($"{{ \"fps\": 10, \"frames\": {frames}, \"loop\": true }}\n");
        file.Close();
    }
}
