using Godot;
using SpireExtractor.Extract;

namespace SpireExtractor;

public partial class ExtractorScreen : Control {
    private ColorRect dim = new() { Color = new Color(0f, 0f, 0f, 0.6f) };
    private PanelContainer panel = new();
    private Label status = new() { Text = " ", HorizontalAlignment = HorizontalAlignment.Center };
    private CheckBox cards = new() { Text = "Cards (full renders, all upgrade levels)", ButtonPressed = true };
    private CheckBox betaCards = new() { Text = "+ beta card art variants", ButtonPressed = true };

    private MenuButton langMenu = new() { Flat = false };
    private readonly List<string> pickedLangs = [];
    private CheckBox skipBaseMatrix = new() { Text = "+ skip the no-language matrix when languages are picked", ButtonPressed = false };
    private CheckBox enchantCards = new() { Text = "+ enchanted versions of every card (enchant x card matrix, big)", ButtonPressed = true };
    private CheckBox afflictionCards = new() { Text = "+ afflicted versions of every card (affliction x card matrix)", ButtonPressed = true };
    private CheckBox cardFrames = new() { Text = "+ frame template pieces (site compositor, incl. ancient)", ButtonPressed = true };
    private CheckBox creatures = new() { Text = "Characters + monsters (Spine renders)", ButtonPressed = true };
    private CheckBox skinVariants = new() { Text = "+ skin variants (Byrdpip colors, phobia alts...)", ButtonPressed = true };
    private CheckBox formVfx = new() { Text = "+ character form VFX (demon/echo/serpent/void/reaper)", ButtonPressed = true };
    private CheckBox animations = new() { Text = "+ animation frames (per-frame PNGs, huge)", ButtonPressed = false };
    private CheckBox glowAlpha = new() { Text = "+ correct glows/transparency in animation frames (slower)", ButtonPressed = false };
    private CheckBox relics = new() { Text = "Relics", ButtonPressed = true };
    private CheckBox potions = new() { Text = "Potions", ButtonPressed = true };
    private CheckBox powers = new() { Text = "Powers (big art + combat icons)", ButtonPressed = true };
    private CheckBox backgrounds = new() { Text = "Backgrounds (composited scenes, e.g. char select)", ButtonPressed = true };
    private CheckBox misc = new() { Text = "Misc (treasure chests, odds and ends)", ButtonPressed = true };
    private CheckBox mock = new() { Text = "Mock/debug stuff (joke placeholder beta art, test monsters)", ButtonPressed = false };
    private CheckBox texDump = new() { Text = "Full texture dump (res:// + atlases, slow)", ButtonPressed = false };
    private LineEdit outputPath = new();
    private Button browseButton = new() { Text = "Browse" };
    private Button defaultButton = new() { Text = "Default" };
    private FileDialog browseDialog;
    private Button extractButton = new() { Text = "Extract!" };
    private Button openButton = new() { Text = "Open Folder" };
    private Button deleteButton = new() { Text = "Delete Folder" };
    private Button closeButton = new() { Text = "X" };

    private ExtractBatch batch;
    private ulong extractStartMs;
    private bool closing = false;
    private bool dragging = false;
    private bool userMoved = false;

    public override void _Ready() {
        base._Ready();

        if (OutputConfig.Load() is { } saved) ExtractBatch.BaseDir = saved;
        Modulate = Modulate with { A = 0f };
        SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(dim);
        dim.SetAnchorsPreset(LayoutPreset.FullRect);

        panel.AddThemeStyleboxOverride("panel", Skin.CardBox());
        if (ThemeDB.GetProjectTheme() is { } theme) panel.Theme = theme;
        panel.GuiInput += OnPanelInput;
        AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vbox);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 10);
        var brand = new RichTextLabel {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Text = $"[color=#{Skin.Accent.ToHtml(false)}][b]Spire[/b][/color] [b]Codex[/b] " +
                   $"[color=#{Skin.TextMuted.ToHtml(false)}]Exporter[/color]",
        };

        brand.AddThemeColorOverride("default_color", Skin.Text);
        brand.AddThemeFontSizeOverride("normal_font_size", 18);
        brand.AddThemeFontSizeOverride("bold_font_size", 18);
        header.AddChild(brand);
        closeButton.Flat = true;
        closeButton.AddThemeFontSizeOverride("font_size", 18);
        closeButton.AddThemeColorOverride("font_color", Skin.TextMuted);
        closeButton.AddThemeColorOverride("font_hover_color", Skin.AccentBright);
        closeButton.AddThemeColorOverride("font_pressed_color", Skin.AccentDim);
        header.AddChild(closeButton);
        vbox.AddChild(header);
        vbox.AddChild(Skin.Rule());

        vbox.AddChild(Skin.Head("Output"));
        var folderRow = new HBoxContainer();
        folderRow.AddThemeConstantOverride("separation", 8);
        StyleLineEdit(outputPath);
        outputPath.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        outputPath.CustomMinimumSize = new Vector2(380, 0);
        outputPath.Text = ExtractBatch.BaseDir;
        outputPath.TooltipText = "Where extracted files are written. Type/paste a path or Browse.";
        folderRow.AddChild(outputPath);
        Skin.Secondary(browseButton);
        Skin.Secondary(defaultButton);
        folderRow.AddChild(browseButton);
        folderRow.AddChild(defaultButton);
        vbox.AddChild(folderRow);
        browseButton.Connect(Button.SignalName.Pressed, Callable.From(OpenBrowseDialog));
        defaultButton.Connect(Button.SignalName.Pressed, Callable.From(() => outputPath.Text = ExtractBatch.DefaultDir));

        var selectRow = new HBoxContainer();
        selectRow.AddThemeConstantOverride("separation", 10);
        var extractHead = Skin.Head("What to extract");
        extractHead.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        extractHead.VerticalAlignment = VerticalAlignment.Center;
        selectRow.AddChild(extractHead);
        var selectAll = new Button { Text = "Check All" };
        var deselectAll = new Button { Text = "Uncheck All" };
        Skin.Small(selectAll);
        Skin.Small(deselectAll);
        selectRow.AddChild(selectAll);
        selectRow.AddChild(deselectAll);
        vbox.AddChild(selectRow);

        var allBoxes = new[] { cards, betaCards, enchantCards, afflictionCards, skipBaseMatrix, cardFrames, creatures, skinVariants, formVfx, animations, glowAlpha, relics, potions, powers, backgrounds, misc, mock, texDump };

        var subBoxes = new System.Collections.Generic.HashSet<CheckBox> { betaCards, enchantCards, afflictionCards, skipBaseMatrix, cardFrames, skinVariants, formVfx, animations, glowAlpha };

        selectAll.Connect(Button.SignalName.Pressed, Callable.From(() => { foreach (var b in allBoxes) b.ButtonPressed = b != skipBaseMatrix; PickLangs(GameLangs); }));
        deselectAll.Connect(Button.SignalName.Pressed, Callable.From(() => { foreach (var b in allBoxes) b.ButtonPressed = false; PickLangs([]); }));
        foreach (var cb in allBoxes) {
            bool sub = subBoxes.Contains(cb);
            int iconSize = sub ? 22 : 26;
            cb.AddThemeIconOverride("unchecked", MakeBoxIcon(false, iconSize));
            cb.AddThemeIconOverride("checked", MakeBoxIcon(true, iconSize));
            cb.AddThemeIconOverride("unchecked_disabled", MakeBoxIcon(false, iconSize));
            cb.AddThemeIconOverride("checked_disabled", MakeBoxIcon(true, iconSize));
            cb.AddThemeColorOverride("font_color", sub ? Skin.TextMuted : Skin.Text);
            cb.AddThemeColorOverride("font_hover_color", Skin.AccentBright);
            cb.AddThemeFontSizeOverride("font_size", sub ? 13 : 15);
            cb.AddThemeConstantOverride("h_separation", 10);
            Skin.UseKreon(cb);
            if (sub) {
                var indent = new MarginContainer();
                indent.AddThemeConstantOverride("margin_left", 32);
                indent.AddChild(cb);
                vbox.AddChild(indent);
            } else {
                vbox.AddChild(cb);
            }

            if (cb == betaCards) vbox.AddChild(LangRow());
        }

        RestoreSettings();

        vbox.AddChild(Skin.Rule());
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 14);
        Skin.Secondary(openButton);
        Skin.Secondary(deleteButton);
        Skin.Primary(extractButton);
        row.AddChild(openButton);
        row.AddChild(deleteButton);
        row.AddChild(extractButton);
        vbox.AddChild(row);

        status.AddThemeColorOverride("font_color", Skin.Text);
        status.AddThemeFontSizeOverride("font_size", 13);
        Skin.UseKreon(status);
        vbox.AddChild(status);

        var links = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        links.AddThemeConstantOverride("separation", 10);
        foreach (var (label, url) in new[] {
            ("spire-codex.com", "https://spire-codex.com"),
            ("Overwolf App", "https://www.overwolf.com/app/ptrlrd-spire_codex"),
            ("Spire Codex Mod", "https://steamcommunity.com/sharedfiles/filedetails/?id=3747536911"),
        }) {
            var link = new Button { Text = label, TooltipText = url };
            Skin.Small(link);
            link.Connect(Button.SignalName.Pressed, Callable.From(() => OS.ShellOpen(url)));
            links.AddChild(link);
        }
        vbox.AddChild(links);

        closeButton.Connect(Button.SignalName.Pressed, Callable.From(Close));
        openButton.Connect(Button.SignalName.Pressed, Callable.From(OpenDir));
        deleteButton.Connect(Button.SignalName.Pressed, Callable.From(DeleteDir));
        extractButton.Connect(Button.SignalName.Pressed, Callable.From(Extract));
        var tween = CreateTween();
        tween.TweenProperty(this, "modulate:a", 1f, 0.25f);
    }

    private static ImageTexture MakeBoxIcon(bool check, int size) {
        const int border = 2;
        int inset = size * 7 / 26;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        img.Fill(Skin.Accent);
        img.FillRect(new Rect2I(border, border, size - 2 * border, size - 2 * border), Skin.Field);
        if (check)
            img.FillRect(new Rect2I(inset, inset, size - 2 * inset, size - 2 * inset), Skin.Accent);
        return ImageTexture.CreateFromImage(img);
    }

    private static void StyleLineEdit(LineEdit le) {
        le.AddThemeColorOverride("font_color", Skin.Text);
        le.AddThemeColorOverride("caret_color", Skin.Accent);
        le.AddThemeFontSizeOverride("font_size", 13);
        static StyleBoxFlat Box(Color border) {
            var s = new StyleBoxFlat { BgColor = Skin.Field, BorderColor = border };
            s.SetBorderWidthAll(1);
            s.SetCornerRadiusAll(4);
            s.ContentMarginLeft = 8; s.ContentMarginRight = 8;
            s.ContentMarginTop = 5; s.ContentMarginBottom = 5;
            return s;
        }
        le.AddThemeStyleboxOverride("normal", Box(Skin.Border));
        le.AddThemeStyleboxOverride("focus", Box(Skin.Accent));
        le.AddThemeStyleboxOverride("read_only", Box(Skin.Border with { A = 0.6f }));
    }

    private void OpenBrowseDialog() {
        if (browseDialog == null) {
            browseDialog = new FileDialog {
                FileMode = FileDialog.FileModeEnum.OpenDir,
                Access = FileDialog.AccessEnum.Filesystem,
                Title = "Choose output folder",
                Size = new Vector2I(760, 520),
            };
            AddChild(browseDialog);
            browseDialog.DirSelected += path => outputPath.Text = path;
        }
        string cur = outputPath.Text.Trim().Replace("\\", "/");
        if (!string.IsNullOrEmpty(cur))
            browseDialog.CurrentDir = cur;
        browseDialog.PopupCentered();
    }

    private void ApplyOutputDir() {
        string p = outputPath.Text.Trim().Replace("\\", "/");
        if (string.IsNullOrEmpty(p)) p = ExtractBatch.DefaultDir;
        if (p.Length > 1 && p.EndsWith('/')) p = p.TrimEnd('/');
        ExtractBatch.BaseDir = p;
        outputPath.Text = p;
        OutputConfig.Save(p);
    }

    private void OnPanelInput(InputEvent e) {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) {
            dragging = true;
            userMoved = true;
        }
    }

    public override void _Input(InputEvent e) {
        if (!dragging) return;
        if (e is InputEventMouseMotion motion)
            panel.Position += motion.Relative;
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
            dragging = false;
    }

    public override void _Process(double delta) {
        Size = GetParent<Control>().Size;
        if (!userMoved)
            panel.Position = Size / 2f - panel.Size / 2f;
        UpdateProgress();
    }

    private void UpdateProgress() {
        if (batch == null) return;
        if (batch.ImagesSaved >= batch.ImagesRequested) {
            if (batch.TryStartNextPhase()) {
                ShowStatus($"{batch.ImagesSaved} images saved, starting next phase...");
                return;
            }
            SetBusy(false);
            KeepAwake.Off();
            if (ViewportManager.LastError == null)
                ShowStatus($"Done! Saved {batch.ImagesSaved} images in {Elapsed()}.", Skin.Good);
            else
                ShowStatus($"Finished with errors in {Elapsed()}, {batch.ImagesSaved} images saved. First error: {ViewportManager.LastError} (details in godot.log)", Skin.Danger);
            batch = null;
            return;
        }
        batch.SelfHealIfIdle();
        string phasesNote = batch.HasPendingPhases ? $" ({batch.PendingPhases} more passes queued: languages/texdump)" : "";
        ShowStatus(ViewportManager.LastError == null
            ? $"{batch.ImagesSaved}/{batch.ImagesRequested} images saved, {Elapsed()}{phasesNote}"
            : $"{batch.ImagesSaved}/{batch.ImagesRequested} images saved, {Elapsed()}{phasesNote}. Errors! First: {ViewportManager.LastError}", ViewportManager.LastError == null ? null : Skin.Danger);
    }

    private string Elapsed() {
        ulong s = (Time.GetTicksMsec() - extractStartMs) / 1000;
        return s >= 3600 ? $"{s / 3600}h {s % 3600 / 60:D2}m {s % 60:D2}s" : $"{s / 60}m {s % 60:D2}s";
    }

    private void Close() {
        if (closing) return;
        closing = true;
        PersistSettings();
        var tween = CreateTween();
        tween.TweenProperty(this, "modulate:a", 0f, 0.25f);
        tween.TweenCallback(Callable.From(QueueFree));
    }

    private void OpenDir() {
        ApplyOutputDir();
        if (ExtractBatch.OpenDir()) return;
        ShowError("Folder does not exist yet! Extract something first.");
    }

    private void DeleteDir() {
        ApplyOutputDir();
        ShowStatus(ExtractBatch.DeleteDir() ? "Deleted the output folder." : "Nothing to delete.");
    }

    private void Extract() {
        ApplyOutputDir();
        PersistSettings();
        if (ExtractBatch.DirHasContent()) {
            ShowError("Output folder isn't empty! Delete it first so old files can't go stale.");
            return;
        }
        SetBusy(true);
        ViewportManager.LastError = null;
        extractStartMs = Time.GetTicksMsec();
        batch = new();
        batch.Run(new ExtractConfig {
            Cards = cards.ButtonPressed,
            BetaCardArt = betaCards.ButtonPressed,
            Languages = pickedLangs.ToArray(),
            SkipBaseMatrix = skipBaseMatrix.ButtonPressed,
            Enchantments = enchantCards.ButtonPressed,
            Afflictions = afflictionCards.ButtonPressed,
            CardFrames = cardFrames.ButtonPressed,

            Creatures = creatures.ButtonPressed || skinVariants.ButtonPressed || animations.ButtonPressed,
            SkinVariants = skinVariants.ButtonPressed,
            FormVfx = formVfx.ButtonPressed,
            Animations = animations.ButtonPressed,
            CardsFilter = OutputConfig.LoadSettings().TryGetValue("cardsFilter", out string cardsFilter)
                ? cardsFilter.ToLowerInvariant().Split(',', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries)
                : [],
            AnimationsFilter = OutputConfig.LoadSettings().TryGetValue("animationsFilter", out string filter)
                ? filter.ToLowerInvariant().Split(',', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries)
                : [],
            GlowAlpha = glowAlpha.ButtonPressed,
            Relics = relics.ButtonPressed,
            Potions = potions.ButtonPressed,
            Powers = powers.ButtonPressed,
            Backgrounds = backgrounds.ButtonPressed,
            Misc = misc.ButtonPressed,
            Mock = mock.ButtonPressed,
            TexDump = texDump.ButtonPressed,
        });
        if (batch.ImagesRequested == 0 && !batch.HasPendingPhases) {
            SetBusy(false);
            ShowStatus("Done! (nothing selected)");
            batch = null;
        }
    }

    private void SetBusy(bool busy) {
        extractButton.Disabled = busy;
        deleteButton.Disabled = busy;
        closeButton.Disabled = busy;
        outputPath.Editable = !busy;
        browseButton.Disabled = busy;
        defaultButton.Disabled = busy;
        langMenu.Disabled = busy;
    }

    private static readonly System.Collections.Generic.Dictionary<string, string> LangNames = new() {
        ["eng"] = "English", ["zhs"] = "Chinese (Simplified)", ["zht"] = "Chinese (Traditional)",
        ["deu"] = "German", ["esp"] = "Spanish (Latin America)", ["fra"] = "French",
        ["ind"] = "Indonesian", ["ita"] = "Italian", ["jpn"] = "Japanese", ["kor"] = "Korean",
        ["pol"] = "Polish", ["ptb"] = "Portuguese (Brazil)", ["rus"] = "Russian",
        ["spa"] = "Spanish (Spain)", ["tha"] = "Thai", ["tur"] = "Turkish",
    };

    private static IReadOnlyList<string> GameLangs => MegaCrit.Sts2.Core.Localization.LocManager.Languages.ToArray();

    private void PickLangs(IEnumerable<string> langs) {
        pickedLangs.Clear();
        pickedLangs.AddRange(langs);
        RefreshLangMenu();
    }

    private void RefreshLangMenu() {
        var langs = GameLangs;
        PopupMenu popup = langMenu.GetPopup();
        for (int i = 0; i < langs.Count; i++)
            popup.SetItemChecked(i, pickedLangs.Contains(langs[i]));
        langMenu.Text = pickedLangs.Count == 0 ? "current only"
            : pickedLangs.Count == langs.Count ? $"all {langs.Count} languages"
            : string.Join(", ", pickedLangs);
    }

    private Control LangRow() {
        var langs = GameLangs;
        PopupMenu popup = langMenu.GetPopup();
        popup.HideOnCheckableItemSelection = false;
        foreach (string lang in langs)
            popup.AddCheckItem(LangNames.TryGetValue(lang, out var name) ? $"{name} ({lang})" : lang);
        popup.Connect(PopupMenu.SignalName.IndexPressed, Callable.From<long>(i => {
            string lang = langs[(int)i];
            if (!pickedLangs.Remove(lang))
                pickedLangs.Add(lang);
            RefreshLangMenu();
        }));
        langMenu.TooltipText = "Tick any number of languages. None ticked means the current game language only.";
        Skin.Small(langMenu);
        RefreshLangMenu();
        var label = new Label { Text = "+ card text languages:" };
        label.AddThemeColorOverride("font_color", Skin.TextMuted);
        label.AddThemeFontSizeOverride("font_size", 13);
        Skin.UseKreon(label);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(label);
        row.AddChild(langMenu);
        var indent = new MarginContainer();
        indent.AddThemeConstantOverride("margin_left", 32);
        indent.AddChild(row);
        return indent;
    }

    private (string Key, CheckBox Box)[] SettingBoxes() => [
        ("cards", cards), ("betaCards", betaCards), ("enchantCards", enchantCards),
        ("afflictionCards", afflictionCards), ("skipBaseMatrix", skipBaseMatrix), ("cardFrames", cardFrames),
        ("creatures", creatures), ("skinVariants", skinVariants), ("formVfx", formVfx),
        ("animations", animations), ("glowAlpha", glowAlpha), ("relics", relics),
        ("potions", potions), ("powers", powers), ("backgrounds", backgrounds), ("misc", misc), ("mock", mock), ("texDump", texDump),
    ];

    private void RestoreSettings() {
        var saved = OutputConfig.LoadSettings();
        if (saved.Count == 0) return;
        foreach (var (key, box) in SettingBoxes())
            if (saved.TryGetValue(key, out string v))
                box.ButtonPressed = v == "1";
        if (saved.TryGetValue("languages", out string lang)) {
            var langs = GameLangs;
            List<string> picked = [];
            if (lang == "all")
                picked.AddRange(langs);
            else if (lang != "current")
                foreach (string id in lang.ToLowerInvariant().Split(',', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries)) {
                    if (!langs.Contains(id))
                        MegaCrit.Sts2.Core.Logging.Log.Info($"[SpireExtractor] skipping unknown language '{id}' from settings.txt (known: {string.Join(", ", langs)})");
                    else if (!picked.Contains(id))
                        picked.Add(id);
                }
            PickLangs(picked);
        }
    }

    private void PersistSettings() {
        var map = OutputConfig.LoadSettings();
        foreach (var (key, box) in SettingBoxes())
            map[key] = box.ButtonPressed ? "1" : "0";
        map["languages"] = pickedLangs.Count == 0 ? "current"
            : pickedLangs.Count == GameLangs.Count ? "all"
            : string.Join(",", pickedLangs);
        OutputConfig.SaveSettings(map);
    }

    private void ShowError(string text) => ShowStatus(text, Skin.Danger);
    private void ShowStatus(string text, Color? color = null) {
        status.Text = text;
        status.Modulate = color ?? Colors.White;
    }
}
