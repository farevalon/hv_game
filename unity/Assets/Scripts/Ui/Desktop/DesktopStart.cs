#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;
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
        private readonly VisualElement _orders = Dt.Box("dt-flow", "start-orders");
        private readonly VisualElement _lists = Dt.Box("dt-flow", "start-lists");
        private readonly VisualElement _weather = Dt.Box("dt-gap", "start-weather");
        private readonly Label _problem;
        private readonly Label _floor, _hands;
        private readonly Button _start;
        private readonly TextField _seed;
        private readonly OptionsBox _options;
        private BootResult? _result;
        private SeedEntry? _typed; // since the seed of the run was shown

        private DesktopStart(Action start)
        {
            name = "desktop-start";
            AddToClassList("dt-layer");
            AddToClassList("dt-center");
            new VisualElement().In(this, "dt-layer dt-start");
            var card = new VisualElement().In(this, "dt-dialog");
            card.style.width = Length.Percent(94);
            card.style.height = Length.Percent(98);
            var head = Dt.Box("dt-dialog-head").In(card);
            Dt.Text(StartModel.Title, Dt.Title, bold: true).In(head);
            Dt.Text(Wording.Of(StartModel.Intro), Dt.Read).In(head);
            (_floor, _hands) = (Dt.Text(HeadsetText.NoFloor, Dt.Read, bold: true), Dt.Text(HeadsetText.NoHands, Dt.Read, bold: true));
            if (Headset.Is) // in the head, which never scrolls away
            {
                Dt.Text(HeadsetText.FlashingLight, Dt.Read, bold: true).In(head).name = "start-flashing";
                _floor.In(head).name = "start-no-floor";
                _hands.In(head).name = "start-no-hands";
                ShowFloor(true);
                ShowHands(true);
            }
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
            var fresh = Dt.Button("start-new", "New random route", () => Reload(RunOptions.NewSeed())).In(seeds);
            if (Headset.Is)
            {
                Dt.Show(fresh, false); // it is among the digits
                SeedPad().In(left);
            }
            var ways = Dt.Box("dt-flow").In(left); // one line at 1280 x 720: then all options are in view
            _releases.In(ways);
            _orders.In(ways);
            _lists.In(left, "dt-gap"); // weather and mood beside each other, as in version 3
            _options = new OptionsBox(DesktopSettings.Current, DesktopSettings.Apply).In(left);
            var right = Dt.Box("dt-grow").In(columns);
            _weather.In(right); // beside the stations: the options stay above the fold
            Dt.Controls().In(right, "dt-gap--m");
            Dt.ZoneLegend().In(right); // beside the options: at 1280 x 720 all of it is in view
            var foot = Dt.Box("dt-dialog-foot").In(card);
            _start = Dt.Button("desktop-start-button", "Start", start, primary: true).In(foot);
            Dt.Button("desktop-quit-button", "Quit", () => DesktopApp.Quit()).In(foot);
            Dt.Text(StartModel.Disclaimer, Dt.Small, "text-muted").In(foot, "dt-grow");
            Dt.Text(StartModel.VersionLine(Application.version), Dt.Small, "text-muted", wrap: false).In(foot).name = "start-version";
            schedule.Execute(() => _options.ShowFullScreen(Screen.fullScreen)).Every(250); // F11 works here too
        }

        // The digits as buttons, because a headset has no keyboard (HeadsetText); the field only shows them. Random also uses the new seed.
        private VisualElement SeedPad()
        {
            (_seed.isReadOnly, _seed.focusable, _seed.pickingMode) = (true, false, PickingMode.Ignore);
            var pad = Dt.Box("dt-flow dt-gap", "start-digits");
            void Key(string key, string text, Func<SeedEntry, string> press) => Dt.Button("digit-" + key, text, () =>
            {
                _typed ??= new SeedEntry(_seed.value);
                _seed.SetValueWithoutNotify(press(_typed));
            }).In(pad, "dt-digit");
            for (var digit = 0; digit <= 9; digit++)
            {
                var d = digit;
                Key($"{d}", $"{d}", e => e.Add(d));
            }
            Key("delete", HeadsetText.Delete, e => e.Delete());
            Dt.Button("start-random", HeadsetText.Random, () => Reload(RunOptions.NewSeed())).In(pad);
            return pad;
        }

        /// <summary>Another number whenever it shows something else (<see cref="XrControls.Read"/>).</summary>
        public int Page { get; private set; }

        /// <summary>Whether the headset knows the floor; if not, the board says what is used instead.</summary>
        public void ShowFloor(bool known) => Dt.Show(_floor, !known);

        /// <summary>Whether both controllers are tracked; if not, the board says what to do, as there may be no ray.</summary>
        public void ShowHands(bool both) => Dt.Show(_hands, !both);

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
            return new DesktopStart(screen.PressStart).In(Headset.Is ? XrPicture.HostOf(root, XrPart.Dialog) : root);
        }

        /// <summary>Shows Boot's <paramref name="result"/>; <paramref name="canStart"/> is false once Start was pressed.</summary>
        public void Show(BootResult? result, bool canStart)
        {
            Page++;
            _result = result;
            var ready = result?.Status == BootStatus.Ready;
            _run.Clear();
            _weather.Clear();
            _start.SetEnabled(ready && canStart);
            var failed = result?.Status == BootStatus.LoadError;
            Dt.Set(_problem, failed || result?.Status == BootStatus.UnknownRelease
                ? failed && Headset.Is ? $"{HeadsetText.Failed}. {result!.Message} {HeadsetText.FailedHelp}" : result!.Message : "");
            if (result == null || result.Status == BootStatus.Loading)
            {
                Dt.Text("Loading the stations ...").In(_run);
                return;
            }
            if (result.Options != null)
            {
                _typed = null;
                _seed.SetValueWithoutNotify(result.Options.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            ShowReleases(result);
            ShowConditions(result);
            if (!ready)
            {
                Dt.Text("No run: choose what to draw from below.").In(_run);
                return;
            }
            var options = result.Options!;
            var model = StartModel.Of(result.Pool!, options.Seed, options.WholePool ? null : options.Release, result.Game);
            Dt.Text($"{StartModel.CasesHeading} ({model.Run})", Dt.Body, "accent-current", bold: true).In(_run);
            for (var i = 0; i < model.Cases.Count; i++)
            {
                Dt.Text($"{i + 1}. {model.Cases[i]}", Dt.Read).In(_run);
            }
            Dt.Text($"{model.Emergency} Route clock: {model.Time}.", Dt.Small, "text-muted").In(_run);
            if (model.Weather is { } weather)
            {
                Dt.Text(weather.Heading, Dt.Body, "accent-current", bold: true).In(_weather).name = "start-weather-name";
                Dt.Text(weather.ShortAdvice, Dt.Small).In(_weather);
            }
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
            if (result.Pool == null || Headset.Is) // the headset draws from all cases, as version 3's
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

        // The rules take weather and order at the start of a run, so a choice sets the run up again with the same seed.
        private void ShowConditions(BootResult result)
        {
            _orders.Clear();
            _lists.Clear();
            if (result.Status != BootStatus.Ready)
            {
                return;
            }
            var seed = result.Options!.Seed;
            var asked = result.Options.Weather ?? "";
            void Order(string order, string text, string hint) =>
                new OptionsBox.Option(text, round: true, () =>
                {
                    DesktopSettings.Current.FreeOrder = order == RunChoice.Free;
                    Reload(seed, order: order);
                }) { name = "order-" + order, On = (order == RunChoice.Free) == result.FreeOrder, tooltip = hint }.In(_orders);
            Order(RunChoice.Guided, StartModel.GuidedLabel, StartModel.GuidedHint);
            Order(RunChoice.Free, StartModel.FreeLabel, StartModel.FreeHint);
            var weathers = RunChoice.Weathers(result.Pool!);
            var chosen = Math.Max(0, weathers.ToList().FindIndex(w => w.Id == asked));
            new DropList("weather", StartModel.WeatherLabel + ": ", StartModel.WeatherHint, weathers, chosen, i => Reload(seed, weather: weathers[i].Id)).In(_lists, "dt-space");
            // No new run for it: the rules do not know the mood.
            new DropList("mood", "", "", MoodChoice.Ids.Zip(MoodChoice.Labels, (id, text) => (id, text)).ToList(), Math.Max(0, MoodChoice.Ids.ToList().IndexOf(DesktopSettings.Current.Mood)),
                i => DesktopSettings.ChooseMood(MoodChoice.Ids[i])).In(_lists);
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

        private void Reload(long seed, string? release = null, string? weather = null, string? order = null)
        {
            var options = _result?.Options;
            if (options == null)
            {
                return;
            }
            ReloadQuery = options.QueryFor(seed, release, weather, order);
            Boot.Reload(ReloadQuery);
        }
    }
}
