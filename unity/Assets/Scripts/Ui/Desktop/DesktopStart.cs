#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The desktop version's start screen (T-418): the run, a typed seed, the release, the options, the controls and the zones.
    /// It lies over version 2's screen, whose elements stay (hidden) as the state that <see cref="StartScreen"/> keeps. A seed
    /// or a release starts Boot again with it, so there is one way into a run.
    /// </summary>
    internal sealed class DesktopStart : VisualElement
    {
        private readonly VisualElement _run = Dt.Box("dt-card", "start-run");
        private readonly VisualElement _releases = Dt.Box("dt-flow", "start-releases");
        private readonly Label _problem;
        private readonly Button _start;
        private readonly TextField _seed;
        private readonly OptionsBox _options;
        private BootResult? _result;

        private DesktopStart(Action start)
        {
            name = "desktop-start";
            AddToClassList("dt-layer");
            AddToClassList("dt-center");
            new VisualElement().In(this, "dt-layer dt-start");
            var card = new VisualElement().In(this, "dt-dialog");
            card.style.width = Length.Percent(94);
            card.style.height = Length.Percent(96);
            var head = Dt.Box("dt-dialog-head").In(card);
            Dt.Text(StartModel.Title, Dt.Title, bold: true).In(head);
            Dt.Text(StartModel.Intro, Dt.Read).In(head);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "start-scroll" }.In(card, "dt-dialog-scroll");
            var columns = Dt.Box("dt-columns").In(scroll);
            var left = Dt.Box("dt-grow dt-grow--wide dt-space").In(columns);
            _run.In(left);
            Dt.Edge(_run, "accent-current");
            _problem = Dt.Text("", Dt.Body, "on-fill", bold: true).In(left, "dt-tag dt-gap");
            _problem.name = "start-problem";
            Dt.Fill(_problem, "fill-danger");
            var seeds = Dt.Box("dt-flow dt-gap").In(left);
            _seed = new TextField { name = "start-seed", maxLength = 12 }.In(seeds, "dt-field");
            _seed.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    PlaySeed();
                }
            }, TrickleDown.TrickleDown);
            Dt.Button("start-seed-play", "Use this seed", PlaySeed).In(seeds);
            Dt.Button("start-new", "New random route", () => Reload(RunOptions.NewSeed())).In(seeds);
            _releases.In(left, "dt-gap");
            _options = new OptionsBox(DesktopSettings.Current, DesktopSettings.Apply).In(left);
            var right = Dt.Box("dt-grow").In(columns);
            Dt.Controls().In(right, "dt-gap--m");
            Dt.ZoneLegend().In(right); // beside the options: at 1280 x 720 all of it is in view
            var foot = Dt.Box("dt-dialog-foot").In(card);
            _start = Dt.Button("desktop-start-button", "Start", start, primary: true).In(foot);
            Dt.Button("desktop-quit-button", "Quit", () => DesktopApp.Quit()).In(foot);
            Dt.Text(StartModel.Disclaimer, Dt.Small, "text-muted").In(foot, "dt-grow");
            schedule.Execute(() => _options.ShowFullScreen(Screen.fullScreen)).Every(250); // F11 works here too
        }

        /// <summary>The start button.</summary>
        public Button StartButton => _start;

        /// <summary>The seed field.</summary>
        public TextField Seed => _seed;

        /// <summary>What is wrong with the typed seed or the run, or "".</summary>
        public string Problem => _problem.text;

        /// <summary>The query of the run asked for here.</summary>
        public string? ReloadQuery { get; private set; }

        /// <summary>Puts it over version 2's screen in <paramref name="root"/>.</summary>
        public static DesktopStart Over(StartScreen screen, PanelRenderer? panel, VisualElement root)
        {
            DesktopScale.Apply(panel != null ? panel.panelSettings : null);
            var before = root.Q<VisualElement>("start-screen");
            if (before != null)
            {
                before.style.display = DisplayStyle.None;
            }
            return new DesktopStart(screen.PressStart).In(root);
        }

        /// <summary>Shows Boot's <paramref name="result"/>; <paramref name="canStart"/> is false once Start was pressed.</summary>
        public void Show(BootResult? result, bool canStart)
        {
            _result = result;
            var ready = result?.Status == BootStatus.Ready;
            _run.Clear();
            _start.SetEnabled(ready && canStart);
            Dt.Set(_problem, result != null && (result.Status == BootStatus.LoadError || result.Status == BootStatus.UnknownRelease) ? result.Message : "");
            if (result == null || result.Status == BootStatus.Loading)
            {
                Dt.Text("Loading the stations ...").In(_run);
                return;
            }
            if (result.Options != null)
            {
                _seed.SetValueWithoutNotify(result.Options.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            ShowReleases(result);
            if (!ready)
            {
                Dt.Text("No run: choose what to draw from below.").In(_run);
                return;
            }
            var options = result.Options!;
            var model = StartModel.Of(result.Pool!, options.Seed, options.WholePool ? null : options.Release);
            Dt.Text($"{StartModel.CasesHeading} ({model.Run})", Dt.Body, "accent-current", bold: true).In(_run);
            for (var i = 0; i < model.Cases.Count; i++)
            {
                Dt.Text($"{i + 1}. {model.Cases[i]}", Dt.Read).In(_run);
            }
            Dt.Text($"{model.Emergency} Route clock: {model.Time}.", Dt.Small, "text-muted").In(_run);
            var unbuilt = StartModel.UnbuiltLine(result.Unbuilt, desktop: true);
            if (unbuilt.Length > 0)
            {
                Dt.Text(unbuilt, Dt.Small, "zone-vicinity", bold: true).In(_run).name = "start-unbuilt";
            }
            _start.schedule.Execute(_start.Focus);
        }

        private void ShowReleases(BootResult result)
        {
            _releases.Clear();
            if (result.Pool == null)
            {
                return;
            }
            var chosen = result.Status != BootStatus.Ready ? null : result.Options!.WholePool ? "" : result.Options.Release;
            foreach (var (name, text) in StartModel.Releases(result.Pool))
            {
                var release = name;
                new OptionsBox.Option(text, round: true, () => Reload(result.Options!.Seed, release)) { name = "release-" + name, On = name == chosen }
                    .In(_releases);
            }
        }

        private void PlaySeed()
        {
            if (StartModel.ParseSeed(_seed.value) is { } seed)
            {
                Reload(seed);
            }
            else
            {
                Dt.Set(_problem, StartModel.SeedError);
            }
        }

        private void Reload(long seed, string? release = null)
        {
            var options = _result?.Options;
            if (options == null)
            {
                return;
            }
            ReloadQuery = release != null ? StartModel.QueryFor(seed, release) : options.QueryFor(seed);
            Boot.Reload(ReloadQuery);
        }
    }
}
