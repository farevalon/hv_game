#nullable enable

using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The task panel on the left (T-418; the Godot version's), from the most to the least urgent: a card with the current step,
    /// what it needs and the key to press; the station with its voltage, the briefing and the steps; the route as a strip of
    /// numbers, the next station, score and clocks. As high as its texts. In a low window only the middle part is cut, and
    /// follows the steps by itself (<see cref="TaskScroll"/>), as the panel ignores the mouse.
    /// </summary>
    internal sealed class TaskSidebar : VisualElement
    {
        private readonly VisualElement _card;
        private readonly Label _progress, _countdown, _now, _title, _voltage, _briefing, _weather, _next, _free, _head, _clock;
        private readonly VisualElement _view, _body, _steps, _strip;
        private readonly HelpLines _help = new HelpLines();
        private readonly VisualElement _ways;
        private readonly TaskRoom _room = new TaskRoom();
        private string _key = "", _route = "";
        private int _current = -1;
        private double _place;

        /// <summary>The panel, empty.</summary>
        public TaskSidebar()
        {
            name = "task-panel";
            pickingMode = PickingMode.Ignore;
            AddToClassList("dt-panel");
            AddToClassList("dt-task");

            _card = Dt.Box("dt-card", "task-now-card").In(this);
            var top = Dt.Box("dt-flow").In(_card);
            _progress = Dt.Text("", Dt.Small, bold: true, wrap: false).In(top, "dt-space");
            _countdown = Dt.Text("", Dt.Small, "zone-live", bold: true, wrap: false).In(top, "dt-gap");
            _now = Dt.Text("", Dt.Lead, bold: true).In(_card, "dt-gap");
            _now.name = "task-now";
            _ways = Dt.Box("dt-ways", "task-help").In(_card);
            _help.In(_ways);

            _view = Dt.Box("dt-task-view", "task-view").In(this);
            _body = Dt.Box("dt-task-body", "task-body").In(_view);
            var station = Dt.Box("dt-row dt-row--top dt-gap").In(_body);
            _title = Dt.Text("", Dt.Body, bold: true).In(station, "dt-grow dt-space");
            _title.name = "task-title";
            _voltage = Dt.Text("", Dt.Small, bold: true, wrap: false).In(station, "dt-badge");
            _briefing = Dt.Text("", Dt.Read).In(_body, "dt-gap");
            _weather = Dt.Text("", Dt.Small, "text-muted").In(_body, "dt-gap");
            _weather.name = "task-weather";
            _steps = Dt.Box(name: "task-steps").In(_body);
            foreach (var part in new[] { _view, _body, _steps })
            {
                part.RegisterCallback<GeometryChangedEvent>(_ => Follow()); // in the same picture, else a new step's lines jump one picture later (T-518)
            }

            var foot = Dt.Box("dt-fixed", "task-foot").In(this);
            _strip = Dt.Box("dt-flow", "task-route").In(foot);
            _next = Dt.Text("", Dt.Small, "text-muted").In(foot, "dt-gap");
            _free = Dt.Text("", Dt.Small, "text-muted").In(foot, "dt-gap");
            _free.name = "task-free";
            var state = Dt.Box("dt-flow dt-gap").In(foot);
            _head = Dt.Text("", Dt.Small, wrap: false).In(state, "dt-space");
            _clock = Dt.Text("", Dt.Small, wrap: false).In(state);
            var toggle = KeyedText.Of(TaskPanelView.Foot);
            var keys = Dt.Box("dt-row").In(foot);
            foreach (var key in toggle.Keys)
            {
                Dt.Key(key, Dt.Small, outline: true).In(keys);
            }
            Dt.Text(toggle.Head, Dt.Small, "text-muted", wrap: false).In(keys);
        }

        /// <summary>The current step's text in the card.</summary>
        public string Now => _now.text;

        /// <summary>Shows <paramref name="view"/> of <paramref name="flow"/> (only what changed) and keeps the steps in view.</summary>
        public void Show(TaskPanelView view, UiFlow flow)
        {
            var key = view.Key;
            if (key != _key)
            {
                _key = key;
                Redraw(view, flow);
            }
            Follow(); // another current step alone moves nothing in the layout
        }

        private void Redraw(TaskPanelView view, UiFlow flow)
        {
            var accent = view.Alarm ? "zone-live" : "accent-current";
            Dt.Edge(_card, accent);
            Dt.Show(_card, view.Now.Length > 0);
            Dt.Set(_progress, view.Alarm ? $"⚠ {view.Progress}" : view.Progress, view.Alarm ? "now--emergency" : "now--task");
            Dt.Set(_countdown, view.EmergencyClock == null ? "" : $"{view.EmergencyClock.Text}  {view.EmergencyClock.Caption}");
            Dt.Set(_now, Wording.Of(view.Now));
            _help.Show(TaskHelp.Of(view));
            if (_room.See(view, flow))
            {
                KeepRoom();
            }
            Dt.Set(_title, view.Title);
            Dt.Set(_voltage, view.Voltage);
            Dt.Set(_briefing, Wording.Of(view.Briefing));
            Dt.Set(_weather, Wording.Of(view.Weather?.PanelText ?? ""));
            Dt.Set(_free, view.FreeText);
            ShowSteps(view);
            ShowRoute(view);
            Dt.Set(_head, view.Head);
            Dt.Set(_clock, view.Clock == null ? "" : $"{view.Clock.Text}  {view.Clock.Caption}", view.Clock?.ClassName);
        }

        // Behind the lines shown lie, unseen, all that this step has shown.
        private void KeepRoom()
        {
            while (_ways.childCount > _room.Kept.Count + 1)
            {
                _ways.RemoveAt(_ways.childCount - 1);
            }
            for (var i = 0; i < _room.Kept.Count; i++)
            {
                if (i + 1 == _ways.childCount)
                {
                    new HelpLines().In(_ways, "dt-way--room");
                }
                ((HelpLines)_ways[i + 1]).Show(_room.Kept[i]);
            }
        }

        private void ShowSteps(TaskPanelView view)
        {
            _current = view.CurrentIndex;
            while (_steps.childCount > view.Steps.Count)
            {
                _steps.RemoveAt(_steps.childCount - 1);
            }
            for (var i = 0; i < view.Steps.Count; i++)
            {
                if (i == _steps.childCount)
                {
                    var made = Dt.Box("dt-row dt-row--top dt-step").In(_steps);
                    Dt.Text("", Dt.Small, wrap: false).In(made, "dt-mark");
                    Dt.Text("", Dt.Small).In(made, "dt-grow");
                }
                var row = _steps[i];
                var style = Palette.StyleOf(view.Steps[i].ClassName);
                Dt.Fill(row, style.Fill); // the whole line: the current step looks marked with a pen
                Dt.Ink(row[0], style.Text);
                Dt.Ink(row[1], style.Text);
                Dt.Set((Label)row[0], view.Steps[i].Mark);
                Dt.Set((Label)row[1], view.Steps[i].Text);
            }
        }

        private void ShowRoute(TaskPanelView view)
        {
            var next = view.Next;
            Dt.Set(_next, next == null ? "" : $"Next: {next.Number} {next.Title}{(next.Voltage.Length > 0 ? " · " + next.Voltage : "")}");
            var route = string.Join(";", view.Route.Select(r => $"{r.Chip}|{r.Status}"));
            if (route == _route)
            {
                return;
            }
            _route = route;
            _strip.Clear();
            Dt.Text("Route", Dt.Small, "text-muted", wrap: false).In(_strip, "dt-space");
            foreach (var entry in view.Route)
            {
                GuideStrip.Chip(entry.Chip, entry.Status == "outage" ? "missed" : entry.Status).In(_strip);
            }
        }

        private void Follow()
        {
            var (offset, place) = (0.0, 0.0);
            if (_current > 0 && _current < _steps.childCount) // at the first step the briefing has the place; the card shows the step
            {
                var step = _steps[_current].layout;
                var shown = _steps[System.Math.Min(_current + 1, _steps.childCount - 1)].layout;
                var top = _steps.layout.y;
                offset = TaskScroll.Offset(_view.layout.height, _body.layout.height, top + step.y, top + shown.yMax);
                place = TaskScroll.Place(offset, _place);
            }
            if (double.IsNaN(offset)) // not laid out yet
            {
                return;
            }
            if (place != _place)
            {
                _body.style.top = (float)(_place = place);
            }
        }
    }

    /// <summary>The lines below the current step (<see cref="TaskHelp"/>). The card has several of them in one place: the one shown and, unseen, those that keep the room (<see cref="TaskRoom"/>).</summary>
    internal sealed class HelpLines : VisualElement
    {
        private readonly VisualElement _items;
        private readonly Label _needs;
        private readonly KeyLine _action = new KeyLine(Dt.Read, false);
        private string _shown = "", _shownItems = "";

        /// <summary>Empty lines.</summary>
        public HelpLines()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("dt-way");
            _items = Dt.Box("dt-flow").In(this); // first: the words below differ on the way and at the station
            _needs = Dt.Text("", Dt.Read, "zone-vicinity").In(this, "dt-gap");
            _action.In(this);
            Dt.Show(_needs, false);
            Dt.Show(_action, false);
        }

        /// <summary>Shows <paramref name="help"/>.</summary>
        public void Show(TaskHelp help)
        {
            var shown = help.ToString();
            if (shown == _shown)
            {
                return;
            }
            _shown = shown;
            Dt.Set(_needs, help.Needs);
            _action.Show(help.Action);
            Dt.Show(_action, help.Hint.Length > 0);
            var items = string.Join("|", help.NeedIds);
            if (items == _shownItems)
            {
                return;
            }
            _shownItems = items;
            _items.Clear();
            foreach (var id in help.NeedIds)
            {
                new PictogramView(34).Show(id).In(_items, "dt-gap");
            }
        }
    }

    /// <summary>The stations' numbers or signs in the status panel, for when the task panel, which has them too, is hidden.</summary>
    internal sealed class GuideStrip : VisualElement
    {
        private string _key = "";

        /// <summary>The hidden strip.</summary>
        public GuideStrip()
        {
            name = "guide-strip";
            pickingMode = PickingMode.Ignore;
            AddToClassList("dt-flow");
            Dt.Show(this, false);
        }

        /// <summary>A number with the state of the marker above its station.</summary>
        public static Label Chip(string text, string state)
        {
            var badge = GuideBadge.OnPanel(state);
            var chip = Dt.Text(text, Dt.Small, badge.Text, bold: true, wrap: false);
            chip.AddToClassList("dt-chip");
            chip.EnableInClassList("dt-chip--current", state is "current" or "next");
            Dt.Fill(chip, badge.Fill);
            Dt.Edge(chip, badge.Ring);
            return chip;
        }

        /// <summary>Shows <paramref name="labels"/>; none hide the strip.</summary>
        public void Show(IReadOnlyList<HvGame.Rules.GuideLabel> labels)
        {
            var key = string.Join("|", labels.Select(l => l.State + l.Text));
            if (key == _key)
            {
                return;
            }
            _key = key;
            Dt.Show(this, labels.Count > 0);
            Clear();
            Dt.Text("GUIDE", Dt.Small, "text-muted", wrap: false).In(this, "dt-space");
            foreach (var label in labels.Where(l => l.State != "hidden"))
            {
                Chip(label.Text, label.State).In(this);
            }
        }
    }
}
