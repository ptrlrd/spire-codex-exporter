using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace SpireExtractor.Extract;

public static class CreatureRenders {
    public static void Enqueue(ExtractBatch batch, ExtractConfig config) {
        pendingVariants.Clear();
        foreach (CharacterModel character in ModelDb.AllCharacters)
            Submit(batch, config, null, (CharacterModel)character.MutableClone(), $"characters/{character.Id.Entry.ToLowerInvariant()}");
        foreach (MonsterModel monster in AllMonsterModels().OrderBy(m => m.Id.Entry)) {
            if (!config.Mock && (monster is BigDummy or DeprecatedMonster
                    || monster.GetType().Namespace?.EndsWith(".Mocks") == true))
                continue;
            if (monster is Crusher) KaiserCrabRenders.Enqueue(batch, config);
            if (monster is PhantasmalGardener or Crusher or Rocket) continue;

            if (!ResourceLoader.Exists(monster.VisualsPath)) continue;

            if (monster is ToughEgg) {
                Submit(batch, config, monster, null, "monsters/tough_egg", poseOverride: "egg_idle_loop");
                Submit(batch, config, monster, null, "monsters/tough_egg_hatchling", poseOverride: "idle_loop", discover: false);
                continue;
            }
            if (monster is TestSubject) {
                Submit(batch, config, monster, null, "monsters/test_subject", poseOverride: "idle_loop1");
                Submit(batch, config, monster, null, "monsters/test_subject_phase2", poseOverride: "idle_loop2", discover: false);
                Submit(batch, config, monster, null, "monsters/test_subject_phase3", poseOverride: "idle_loop3", discover: false);
                continue;
            }

            Submit(batch, config, monster, null, $"monsters/{monster.Id.Entry.ToLowerInvariant()}");
        }

        batch.AddPhase(() => FlushSkinVariants(batch, config));
    }

    private static IEnumerable<MonsterModel> AllMonsterModels() =>
        ModelDb.AllAbstractModelSubtypes
            .Where(static t => t.IsSubclassOf(typeof(MonsterModel)) && !t.IsAbstract)
            .Select(static t => (MonsterModel)ModelDb.Get(t));

    private const float BoundsMarginMin = 64f;

    private static readonly Vector2I ProvisionalCanvas = new(1024, 1024);

    private static void Submit(ExtractBatch batch, ExtractConfig config, MonsterModel monster, CharacterModel character, string path, string skinOverride = null, Rect2? measuredRect = null, string poseOverride = null, bool discover = true) {
        Vector2I bounds;
        Vector2 origin;
        if (measuredRect is { } rect) {
            bounds = (Vector2I)rect.Size.Ceil();
            origin = -rect.Position;
        } else {
            bounds = ProvisionalCanvas;
            origin = new Vector2(bounds.X / 2f, bounds.Y);
        }
        batch.Submit(new(bounds, path, onStart: drawer => {
            NCreatureVisuals visuals = monster != null ? monster.CreateVisuals() : character.CreateVisuals();
            drawer.AddChild(visuals);
            if (visuals.HasSpineAnimation) {
                var animState = visuals.SpineBody.GetAnimationState();
                animState.SetTimeScale(0f);
                visuals.SpineBody.GetSkeleton().GetBounds();

                if (monster != null) {
                    SetUpMonsterSkin(visuals, monster, path);

                    if (monster is PaelsLegion && skinOverride == null)
                        ClearSkin(visuals);
                }
                if (skinOverride == null && measuredRect == null && discover) {
                    if (config.SkinVariants) CollectSkinVariants(monster, character, visuals, poseOverride);
                    if (config.Animations) AnimationRenders.EnqueueFor(batch, config, monster, character, visuals);
                }
                if (skinOverride != null)
                    ApplySkin(visuals, skinOverride);

                var animNames = visuals.SpineBody.GetSkeleton().GetData().GetAnimationNames();

                if (skinOverride == null && measuredRect == null && discover && poseOverride == null && animNames.Contains("low_health_loop")) {
                    Submit(batch, config, monster, character, $"{path}_low_health", poseOverride: "low_health_loop", discover: false);
                    if (!config.Animations || !AnimationRenders.PassesFilter(config, (monster != null ? monster.Id : character.Id).Entry.ToLowerInvariant()))
                        AnimationRenders.EnqueueLowHealthOnly(batch, config, monster, character, visuals);
                }
                string idle = poseOverride != null && animNames.Contains(poseOverride) ? poseOverride
                    : animNames.Contains("idle_loop") ? "idle_loop"
                    : animNames.FirstOrDefault(n => n.Contains("idle") && !n.StartsWith("_"))
                    ?? animNames.FirstOrDefault(n => n.EndsWith("_loop") && !n.StartsWith("_"));
                if (idle != null) {
                    animState.SetAnimation(idle);

                    using MegaTrackEntry entry = animState.GetCurrent(0);
                    entry?.SetMixDuration(0f);
                }
                if (measuredRect == null) {
                    Rect2 contentRect = visuals.GetCurrentBody().Transform * visuals.SpineBody.GetSkeleton().GetBounds();
                    MaybeResubmit(batch, config, monster, character, path, skinOverride, poseOverride, origin, bounds, contentRect);
                }
            } else if (visuals.GetNodeOrNull<Node2D>("%Visuals") is { } body) {
                body.Show();
                if (measuredRect == null && body is Sprite2D sprite && sprite.Texture != null)
                    MaybeResubmit(batch, config, monster, character, path, skinOverride, poseOverride, origin, bounds, body.Transform * sprite.GetRect());
            }
            visuals.Position = origin;
            visuals.Show();
            visuals.Modulate = Colors.White;
        }, waitExtraFrames: 1, alphaRecover: true), trim: true);
    }

    private static void MaybeResubmit(ExtractBatch batch, ExtractConfig config, MonsterModel monster, CharacterModel character, string path, string skinOverride, string poseOverride, Vector2 origin, Vector2I canvas, Rect2 contentRect) {
        float margin = Mathf.Max(BoundsMarginMin, 0.25f * Mathf.Max(contentRect.Size.X, contentRect.Size.Y));
        Rect2 needed = contentRect.Grow(margin);
        Rect2 mapped = new(origin + needed.Position, needed.Size);
        bool sane = needed.Size.X is > 1 and < 4096 && needed.Size.Y is > 1 and < 4096;
        if (sane && !new Rect2(Vector2.Zero, canvas).Encloses(mapped))
            Submit(batch, config, monster, character, path, skinOverride, needed, poseOverride);
    }

    private sealed record PendingVariants(MonsterModel Monster, CharacterModel Character, List<string> Names, string Chosen, string SkeletonKey, string PoseOverride);
    private static readonly List<PendingVariants> pendingVariants = [];

    private static void CollectSkinVariants(MonsterModel monster, CharacterModel character, NCreatureVisuals visuals, string poseOverride) {
        List<string> names = SkinNames(visuals);
        string kind = monster != null ? "monsters" : "characters";
        string id = (monster != null ? monster.Id : character.Id).Entry;
        if (names.Count > 0)
            Log.Info($"[SpireExtractor] skins for {kind}/{id}: {string.Join(", ", names)}");

        if (names.Count < 2) return;
        string key = string.Join("|", names.OrderBy(n => n, StringComparer.Ordinal));
        pendingVariants.Add(new(monster, character, names, CurrentSkinName(visuals), key, poseOverride));
    }

    private static void FlushSkinVariants(ExtractBatch batch, ExtractConfig config) {
        var claims = new Dictionary<string, HashSet<string>>();
        foreach (PendingVariants p in pendingVariants)
            if (p.Chosen != null && p.Names.Contains(p.Chosen)) {
                if (!claims.TryGetValue(p.SkeletonKey, out var set)) claims[p.SkeletonKey] = set = [];
                set.Add(p.Chosen);
            }
        foreach (PendingVariants p in pendingVariants) {
            string kind = p.Monster != null ? "monsters" : "characters";
            string id = (p.Monster != null ? p.Monster.Id : p.Character.Id).Entry;
            List<string> names = p.Names;
            if (claims.TryGetValue(p.SkeletonKey, out var taken)) {
                var dropped = names.Where(n => taken.Contains(n) && n != p.Chosen).ToList();
                if (dropped.Count > 0) {
                    Log.Info($"[SpireExtractor] skins for {kind}/{id}: dropping {string.Join(", ", dropped)} (claimed by sibling monsters on the same skeleton)");
                    names = names.Except(dropped).ToList();
                }
            }

            foreach (string name in names)
                Submit(batch, config, p.Monster, p.Character, $"{kind}-skins/{id.ToLowerInvariant()}_{Sanitize(name)}", skinOverride: name, poseOverride: p.PoseOverride, discover: false);
        }
        pendingVariants.Clear();
    }

    private static string CurrentSkinName(NCreatureVisuals visuals) {
        Variant current = visuals.SpineBody.GetSkeleton().BoundObject.Call("get_skin");
        return current.AsGodotObject()?.Call("get_name").AsString();
    }

    internal static void SetUpMonsterSkin(NCreatureVisuals visuals, MonsterModel monster, string path) {
        try {
            visuals.SetUpSkin(monster);

            visuals.UpdatePhobiaMode(monster);
        } catch (Exception e) {
            Log.Info($"[SpireExtractor] SetUpSkin failed for {path} ({e.Message}); applying first named skin");
            if (SkinNames(visuals) is { Count: > 0 } fallback)
                ApplySkin(visuals, fallback[0]);
        }
    }

    public static List<string> SkinNames(NCreatureVisuals visuals) {
        var skins = visuals.SpineBody.GetSkeleton().GetData().GetSkins();
        List<string> names = [];
        foreach (GodotObject skin in skins)
            names.Add(skin.Call("get_name").AsString());
        GC.KeepAlive(skins);
        names.RemoveAll(n => n == "default");
        return names;
    }

    public static void ApplySkin(NCreatureVisuals visuals, string skinName) {
        var sprite = visuals.SpineBody;
        var skeleton = sprite.GetSkeleton();
        var data = skeleton.GetData();
        Variant current = skeleton.BoundObject.Call("get_skin");
        string currentName = current.AsGodotObject()?.Call("get_name").AsString();
        bool composed = currentName != null && data.FindSkin(currentName) == null;
        if (composed) {
            MegaCrit.Sts2.Core.Bindings.MegaSpine.MegaSkin combined = sprite.NewSkin("extractor-combined");
            combined.AddSkin(new MegaCrit.Sts2.Core.Bindings.MegaSpine.MegaSkin(current));
            combined.AddSkin(data.FindSkin(skinName));
            skeleton.SetSkin(combined);
        } else {
            skeleton.SetSkin(data.FindSkin(skinName));
        }
        skeleton.SetSlotsToSetupPose();
        GC.KeepAlive(current);
    }

    private static void ClearSkin(NCreatureVisuals visuals) {
        var skeleton = visuals.SpineBody.GetSkeleton();
        if (skeleton.GetData().FindSkin("default") is { } bare)
            skeleton.SetSkin(bare);
        else
            skeleton.BoundObject.Call("set_skin", default(Variant));
        skeleton.SetSlotsToSetupPose();
    }

    public static string Sanitize(string name) {
        var chars = name.Select(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-' or ' ' ? c : '-').ToArray();
        return new string(chars).ToLowerInvariant();
    }
}
