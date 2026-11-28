using System.Collections.Concurrent;
using System.Threading;
using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes;
using FileAccess = Godot.FileAccess;

namespace SpireExtractor.Extract;

public class ExtractBatch {
    public static string DefaultDir => OS.GetExecutablePath().GetBaseDir().PathJoin("extractor-out");
    public static string BaseDir { get; set; } = DefaultDir;

    private int imagesSaved;
    private int imagesRequested;
    public int ImagesSaved => imagesSaved;
    public int ImagesRequested => imagesRequested;

    private readonly Queue<Action> phases = [];
    public bool HasPendingPhases => phases.Count > 0;
    public int PendingPhases => phases.Count;

    private const ulong IdleLeakTimeoutMs = 60000;
    private int lastSeenSaved = -1;
    private ulong idleSinceMs;

    public void SelfHealIfIdle() {
        if (imagesSaved >= imagesRequested) return;
        bool idle = ViewportManager.QueueCount == 0 && !ViewportManager.AnyBusy;
        if (!idle || imagesSaved != lastSeenSaved) {
            lastSeenSaved = imagesSaved;
            idleSinceMs = Time.GetTicksMsec();
            return;
        }
        if (Time.GetTicksMsec() - idleSinceMs < IdleLeakTimeoutMs) return;
        int leaked = imagesRequested - imagesSaved;
        var leakedPaths = new List<string>();
        foreach (var kv in outstanding)
            if (kv.Value != 0)
                leakedPaths.Add($"{kv.Key} x{kv.Value}");
        Log.Info(
            $"[SpireExtractor] counter leak: {leaked} requests unaccounted for with empty queue and idle windows " +
            $"(busy: '{ViewportManager.BusyPaths}'). Leaked paths: {string.Join("; ", leakedPaths.Take(40))}. " +
            "Reconciling so the run can finish");
        ViewportManager.LastError ??= $"{leaked} renders leaked (see godot.log)";
        Interlocked.Exchange(ref imagesRequested, imagesSaved);
    }

    public void AddPhase(Action phase) => phases.Enqueue(phase);

    public bool TryStartNextPhase() {
        if (phases.Count == 0) return false;
        phases.Dequeue().Invoke();
        return true;
    }

    public void Run(ExtractConfig config) {
        KeepAwake.On();
        DirAccess.MakeDirRecursiveAbsolute(BaseDir);
        NGame._window.Size = new(1920, 1080);
        BetaManifest.Reset();
        CardRenders.Filter = config.CardsFilter ?? [];
        if (config.Cards || config.Languages is { Length: > 0 }) CardRenders.Enqueue(this, config);
        bool skipBaseMatrix = config.SkipBaseMatrix && config.Languages is { Length: > 0 };
        if ((config.Enchantments || config.Afflictions) && !skipBaseMatrix)
            AttachmentRenders.Enqueue(this, config.Enchantments, config.Afflictions);
        if (config.CardFrames) CardFrameRenders.Enqueue(this);
        if (config.Creatures) CreatureRenders.Enqueue(this, config);
        if (config.FormVfx) FormVfxRenders.Enqueue(this, config);
        if (config.Relics) RelicRenders.Enqueue(this, config.Mock);
        if (config.Potions) PotionRenders.Enqueue(this);
        if (config.Powers) PowerRenders.Enqueue(this, config.Mock);
        if (config.Backgrounds) BackgroundRenders.Enqueue(this);
        if (config.Misc) {
            TreasureChestRenders.Enqueue(this, config);
            SovereignBladeRenders.Enqueue(this, config);
            BossNodeRenders.Enqueue(this, config);
        }
        if (config.TexDump) AddPhase(() => TextureDump.Run(this));
        BetaManifest.Write();
        CopyReleaseInfo();
    }

    private readonly ConcurrentDictionary<string, int> outstanding = new();

    private void Track(string path, int delta) {
        if (path == null) return;
        outstanding.AddOrUpdate(path, delta, (_, v) => v + delta);
    }

    public void Submit(ViewportManager.DrawRequest request, bool trim = false, int trimAlphaThreshold = 0) {
        Interlocked.Increment(ref imagesRequested);
        Track(request.Path, +1);
        ViewportManager.RequestDraw(request).ContinueWith(task => {
            Image captured = task.Result;
            Image img = captured;
            try {
                if (captured == null) {
                    Interlocked.Decrement(ref imagesRequested);
                    return;
                }
                if (trim) {
                    Rect2I content = trimAlphaThreshold > 0
                        ? UsedRectAboveAlpha(img, trimAlphaThreshold)
                        : img.GetUsedRect();
                    int grow = trimAlphaThreshold > 0 ? 16 : 2;
                    Rect2I used = content.Grow(grow).Intersection(new Rect2I(Vector2I.Zero, img.GetSize()));
                    if (used.HasArea() && used.Size != img.GetSize())
                        img = img.GetRegion(used);
                }
                Save(img, request.Path);
            } catch (Exception e) {
                Interlocked.Decrement(ref imagesRequested);
                ViewportManager.LastError ??= $"{request.Path}: save failed ({e.Message})";
                GD.PushError($"[SpireExtractor] threadpool save failed for '{request.Path}': {e}");
            } finally {
                if (img != null && !ReferenceEquals(img, captured))
                    img.Dispose();
                if (captured != null) {
                    captured.Dispose();
                    Interlocked.Decrement(ref ViewportManager.PendingSaves);
                }
                Track(request.Path, -1);
            }
        });
    }

    public void SubmitSequence(ViewportManager.DrawRequest request) {
        Interlocked.Add(ref imagesRequested, request.FrameCount);
        Track(request.Path, request.FrameCount);
        _ = ViewportManager.RequestDraw(request);
    }

    public void SaveFrame(Image img, string relPath) {
        string sequencePath = relPath[..relPath.LastIndexOf('/')];
        if (img == null) {
            Interlocked.Decrement(ref imagesRequested);
            Track(sequencePath, -1);
            return;
        }
        Task.Run(() => {
            try {
                Save(img, relPath);
            } catch (Exception e) {
                Interlocked.Decrement(ref imagesRequested);
                ViewportManager.LastError ??= $"{relPath}: save failed ({e.Message})";
                GD.PushError($"[SpireExtractor] threadpool save failed for '{relPath}': {e}");
            } finally {
                img.Dispose();
                Interlocked.Decrement(ref ViewportManager.PendingSaves);
                Track(sequencePath, -1);
            }
        });
    }

    private static Rect2I UsedRectAboveAlpha(Image img, int threshold) {
        if (img.GetFormat() != Image.Format.Rgba8)
            return img.GetUsedRect();
        byte[] data = img.GetData();
        int w = img.GetWidth(), h = img.GetHeight();
        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++) {
            int row = y * w * 4;
            for (int x = 0; x < w; x++) {
                if (data[row + x * 4 + 3] < threshold) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        if (maxX < 0)
            return img.GetUsedRect();
        return new Rect2I(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    public void SaveDirect(Image img, string relPath) {
        Interlocked.Increment(ref imagesRequested);
        Save(img, relPath);
    }

    public void SaveRawBytes(byte[] data, string relPath) {
        Interlocked.Increment(ref imagesRequested);
        string path = BaseDir.PathJoin(relPath);
        DirAccess.MakeDirRecursiveAbsolute(path[..path.LastIndexOf('/')]);
        var f = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        f.StoreBuffer(data);
        f.Close();
        Interlocked.Increment(ref imagesSaved);
    }

    private void Save(Image img, string relPath) {
        string path = BaseDir.PathJoin(relPath + ".png");
        DirAccess.MakeDirRecursiveAbsolute(path[..path.LastIndexOf('/')]);
        img.SavePng(path);
        Interlocked.Increment(ref imagesSaved);
    }

    private void CopyReleaseInfo() {
        string releaseInfo = OS.GetExecutablePath().GetBaseDir().PathJoin("release_info.json");
        if (!FileAccess.FileExists(releaseInfo)) return;
        var src = FileAccess.Open(releaseInfo, FileAccess.ModeFlags.Read);
        var dst = FileAccess.Open(BaseDir.PathJoin("release_info.json"), FileAccess.ModeFlags.Write);
        dst.StoreString(src.GetAsText());
        src.Close();
        dst.Close();
    }

    public static bool OpenDir() {
        if (!DirAccess.DirExistsAbsolute(BaseDir)) return false;
        OS.ShellOpen(BaseDir);
        return true;
    }

    public static bool DirHasContent() =>
        DirAccess.DirExistsAbsolute(BaseDir) &&
        (DirAccess.GetFilesAt(BaseDir).Length > 0 || DirAccess.GetDirectoriesAt(BaseDir).Length > 0);

    public static bool DeleteDir() {
        if (!DirAccess.DirExistsAbsolute(BaseDir)) return false;
        DeleteRecursive(BaseDir);
        return true;

        static void DeleteRecursive(string dir) {
            foreach (string d in DirAccess.GetDirectoriesAt(dir))
                DeleteRecursive(dir.PathJoin(d));
            foreach (string f in DirAccess.GetFilesAt(dir))
                DirAccess.RemoveAbsolute(dir.PathJoin(f));
            DirAccess.RemoveAbsolute(dir);
        }
    }
}
