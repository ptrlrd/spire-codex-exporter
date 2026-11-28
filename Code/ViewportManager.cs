using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace SpireExtractor;

public partial class ViewportManager : Node {
    private static ViewportManager instance = new();
    private const int NumViewportsAvailable = 5;

    public static string LastError;

    private static ulong framesDrawn;

    public static int PendingSaves;
    public const int MaxPendingSaves = 48;

    private const ulong StuckAfterDrawnFrames = 900;

    private VP[] viewports = new VP[NumViewportsAvailable];
    private static readonly Queue<DrawRequest> drawQueue = [];
    private int nextViewport;
    private bool AllViewportsBusy() => nextViewport >= NumViewportsAvailable;

    public static int QueueCount => drawQueue.Count;
    public static bool AnyBusy {
        get {
            if (instance == null) return false;
            foreach (VP vp in instance.viewports)
                if (vp != null && vp.Doing) return true;
            return false;
        }
    }
    public static string BusyPaths {
        get {
            if (instance == null) return "";
            var parts = new List<string>();
            foreach (VP vp in instance.viewports)
                if (vp != null && vp.Doing)
                    parts.Add(vp.CurrentPath ?? "?");
            return string.Join(", ", parts);
        }
    }

    public override void _Ready() {
        instance = this;
        RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw, Callable.From(() => framesDrawn++));
        for (int i = 0; i < viewports.Length; i++) {
            VP viewport = new();
            AddChild(viewport);
            viewports[i] = viewport;
        }
    }

    public static void AddToTree(SceneTree tree) {
        if (instance.IsInsideTree()) return;
        tree.Root.AddChild(instance);
    }

    public override void _Process(double delta) {
        foreach (VP vp in viewports)
            if (vp != null && vp.Doing && framesDrawn - vp.LastProgressFrame > StuckAfterDrawnFrames)
                vp.AbortStuck();
        nextViewport = -1;
        while (viewports[++nextViewport].Doing && nextViewport + 1 < NumViewportsAvailable);
        while (drawQueue.Count > 0 && TakeRequest());
    }

    private bool TakeRequest() {
        if (AllViewportsBusy() || viewports[0] == null) return false;
        while (viewports[nextViewport++].Doing)
            if (nextViewport >= NumViewportsAvailable)
                return false;
        viewports[nextViewport - 1].TakeRequest(drawQueue.Dequeue());
        return true;
    }

    public static Task<Image> RequestDraw(DrawRequest request) {
        drawQueue.Enqueue(request);
        instance?.TakeRequest();
        return request.Task.Task;
    }

    public readonly struct DrawRequest(
        Vector2I dimensions,
        string path = null,
        Action<VP.Drawer> action = null,
        Action<VP.Drawer> onStart = null,
        int waitExtraFrames = 0,
        int frameCount = 1,
        Action<VP.Drawer, int> onFrame = null,
        Action<Image, int> onFrameCaptured = null,
        bool alphaRecover = false,
        Func<bool> ready = null) {
        public readonly TaskCompletionSource<Image> Task = new();
        public readonly Vector2I Dimensions = dimensions;
        public readonly string Path = path;
        public readonly Action<VP.Drawer> Action = action;
        public readonly Action<VP.Drawer> OnStart = onStart;
        public readonly int WaitExtraFrames = waitExtraFrames;
        public readonly int FrameCount = frameCount;
        public readonly Action<VP.Drawer, int> OnFrame = onFrame;
        public readonly Action<Image, int> OnFrameCaptured = onFrameCaptured;
        public readonly bool AlphaRecover = alphaRecover;
        public readonly Func<bool> Ready = ready;
    }

    public partial class VP : Window {
        private Drawer drawer = new();
        private ColorRect bg = new() { Visible = false };
        public bool Doing;
        public ulong LastProgressFrame;
        public string CurrentPath => Doing ? currentRequest.Path : null;
        private DrawRequest currentRequest;
        private int currentFrame;

        private int generation;

        public void AbortStuck() {
            if (!Doing) return;
            LastError ??= $"{currentRequest.Path}: stalled, abandoned by watchdog";
            GD.PushError($"[SpireExtractor] request '{currentRequest.Path}' made no progress across {StuckAfterDrawnFrames} drawn frames; abandoning hung render");
            if (currentRequest.OnFrameCaptured != null)
                for (int i = currentFrame; i < currentRequest.FrameCount; i++)
                    currentRequest.OnFrameCaptured(null, i);
            currentRequest.Task.TrySetResult(null);
            generation++;
            foreach (Node n in drawer.GetChildren()) {
                drawer.RemoveChild(n);
                n.QueueFree();
            }
            Hide();
            Doing = false;
        }

        public override void _Ready() {
            base._Ready();
            TransparentBg = true;
            AddChild(bg);
            AddChild(drawer);
            Hide();
        }

        public async void TakeRequest(DrawRequest request) {
            Doing = true;
            int gen = ++generation;
            currentRequest = request;
            currentFrame = 0;
            LastProgressFrame = framesDrawn;
            Show();
            int f = 0;
            try {
                if (Size != request.Dimensions)
                    Size = request.Dimensions;

                bg.Position = new Vector2(-8, -8);
                bg.Size = (Vector2)request.Dimensions + new Vector2(16, 16);
                bg.Visible = request.AlphaRecover;
                drawer.DrawAction = request.Action;
                drawer.ImageSize = request.Dimensions;
                request.OnStart?.Invoke(drawer);
                while (request.Ready != null && !request.Ready()) {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    if (gen != generation) return;
                }
                for (; f < request.FrameCount; f++) {
                    currentFrame = f;
                    while (PendingSaves >= MaxPendingSaves) {
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        if (gen != generation) return;
                        LastProgressFrame = framesDrawn;
                    }
                    request.OnFrame?.Invoke(drawer, f);
                    if (request.AlphaRecover)
                        bg.Color = Colors.Black;
                    drawer.QueueRedraw();
                    for (int i = 0; i < 1 + (f == 0 ? request.WaitExtraFrames : 0); i++) {
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        if (gen != generation) return;
                    }
                    var img = GetTexture().GetImage();
                    if (request.AlphaRecover) {
                        bg.Color = Colors.White;
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        if (gen != generation) return;
                        Image black = img, white = GetTexture().GetImage();
                        img = RecoverAlpha(black, white);
                        black.Dispose();
                        white.Dispose();
                    }
                    LastProgressFrame = framesDrawn;
                    if (img != null)
                        Interlocked.Increment(ref PendingSaves);
                    if (request.OnFrameCaptured != null)
                        request.OnFrameCaptured(img, f);
                    else
                        request.Task.TrySetResult(img);
                }
            } catch (Exception e) {
                LastError ??= $"{request.Path}: {e.Message}";
                GD.PushError($"[SpireExtractor] request '{request.Path}' failed: {e}");
                if (request.OnFrameCaptured != null)
                    for (int i = f; i < request.FrameCount; i++)
                        request.OnFrameCaptured(null, i);
            } finally {
                if (gen == generation) {
                    request.Task.TrySetResult(null);
                    bg.Visible = false;
                    foreach (Node n in drawer.GetChildren()) {
                        drawer.RemoveChild(n);
                        n.QueueFree();
                    }
                    Hide();
                    Doing = false;
                }
            }
        }

        private static Image RecoverAlpha(Image black, Image white) {
            black.Convert(Image.Format.Rgba8);
            white.Convert(Image.Format.Rgba8);
            if (white.GetSize() != black.GetSize())
                white.Resize(black.GetWidth(), black.GetHeight());
            byte[] b = black.GetData();
            byte[] w = white.GetData();
            int len = Mathf.Min(b.Length, w.Length) / 4 * 4;
            for (int i = 0; i < len; i += 4) {
                int diff = (w[i] - b[i] + w[i + 1] - b[i + 1] + w[i + 2] - b[i + 2]) / 3;
                int a = Mathf.Clamp(255 - diff, 0, 255);
                if (a == 0) {
                    b[i] = 0; b[i + 1] = 0; b[i + 2] = 0;
                } else {
                    b[i] = (byte)Mathf.Min(255, b[i] * 255 / a);
                    b[i + 1] = (byte)Mathf.Min(255, b[i + 1] * 255 / a);
                    b[i + 2] = (byte)Mathf.Min(255, b[i + 2] * 255 / a);
                }
                b[i + 3] = (byte)a;
            }
            return Image.CreateFromData(black.GetWidth(), black.GetHeight(), false, Image.Format.Rgba8, b);
        }

        public partial class Drawer : Node2D {
            public Action<Drawer> DrawAction;
            public Vector2I ImageSize;

            public override void _Draw() {
                base._Draw();
                if (DrawAction == null) return;
                DrawSetTransform(Vector2.Zero, 0, Vector2.One);
                DrawAction(this);
            }
        }
    }
}
